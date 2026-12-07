using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace WindowsFormsApplication2.本地账号
{
    /// <summary>
    /// 账号与审计的 SQLite 存储。P0.5 第 2 步：Ttyping.db 由 1 张表变 3 张表
    /// （practice 零改动 + local_account + audit_log）。
    /// ini [本地账号] 退为只读兼容：只保留设备标识、上次账号与一次性迁移来源。
    /// 全项目只有这里持有账号表 / 审计表的建表 SQL 与参数化语句。
    /// </summary>
    public sealed class SqliteAccountStore
    {
        private const string 建账号表 = @"
CREATE TABLE IF NOT EXISTS local_account (
  account_id TEXT PRIMARY KEY,
  name TEXT NOT NULL UNIQUE,
  salt TEXT NOT NULL DEFAULT '',
  hash TEXT NOT NULL DEFAULT '',
  role TEXT NOT NULL DEFAULT 'user',
  must_change_password INTEGER NOT NULL DEFAULT 0,
  created_at_utc TEXT NOT NULL,
  updated_at_utc TEXT,
  device_id TEXT
)";

        private const string 建审计表 = @"
CREATE TABLE IF NOT EXISTS audit_log (
  event_id TEXT NOT NULL UNIQUE,
  occurred_at_utc TEXT NOT NULL,
  actor_account_id TEXT NOT NULL,
  actor_display_name TEXT,
  action TEXT NOT NULL,
  target_type TEXT,
  target_id TEXT,
  detail TEXT,
  result TEXT NOT NULL DEFAULT 'ok',
  device_id TEXT,
  app_version TEXT,
  sync_state INTEGER NOT NULL DEFAULT 0
)";

        private const string 插入账号Sql = @"
INSERT OR IGNORE INTO local_account
  (account_id, name, salt, hash, role, must_change_password, created_at_utc, device_id)
VALUES
  (@account_id, @name, @salt, @hash, @role, @must_change_password, @created_at_utc, @device_id)";

        private const string 插入审计Sql = @"
INSERT INTO audit_log
  (event_id, occurred_at_utc, actor_account_id, actor_display_name,
   action, target_type, target_id, detail, result, device_id, app_version, sync_state)
VALUES
  (@event_id, @occurred_at_utc, @actor_account_id, @actor_display_name,
   @action, @target_type, @target_id, @detail, @result, @device_id, @app_version, 0)";

        private readonly string 连接串;
        private readonly _Ini ini;
        private readonly object 初始化锁 = new object();
        private string 设备标识 = "";
        private bool 已初始化;

        public SqliteAccountStore(_Ini ini)
            : this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Ttyping.db"), ini)
        {
        }

        public SqliteAccountStore(string dbPath, _Ini ini)
        {
            this.ini = ini;
            连接串 = "Data Source=" + dbPath + ";";
        }

        public static string Utc(DateTime t)
        {
            return t.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);
        }

        private SQLiteConnection 打开()
        {
            SQLiteConnection c = new SQLiteConnection(连接串);
            c.Open();
            执行(c, "PRAGMA busy_timeout=3000;");
            return c;
        }

        private static void 执行(SQLiteConnection c, string sql)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(sql, c)) cmd.ExecuteNonQuery();
        }

        private static void 加参(SQLiteCommand cmd, string 名, object 值)
        {
            cmd.Parameters.AddWithValue(名, 值 == null ? (object)DBNull.Value : 值);
        }

        private static object 取标量(SQLiteConnection c, string sql)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(sql, c)) return cmd.ExecuteScalar();
        }

        private static string 取串(SQLiteDataReader rd, string 列)
        {
            object v = rd[列];
            return v == null || v == DBNull.Value ? null : Convert.ToString(v);
        }

        private static int 取整(SQLiteDataReader rd, string 列)
        {
            object v = rd[列];
            if (v == null || v == DBNull.Value) return 0;
            int i;
            return int.TryParse(Convert.ToString(v), NumberStyles.Integer, CultureInfo.InvariantCulture, out i) ? i : 0;
        }

        /// <summary>
        /// 建两张表并做一次性 ini → db 迁移。用 PRAGMA user_version 做幂等标记：
        /// 哪怕用户把账号全删光、表变空，下次启动也不会把 ini 里的旧账号又搬回来。
        /// 迁移来源必须用 _Ini 读（Win32 API 负责 Ttyping.ty 的本地编码），不能用外部工具。
        /// </summary>
        public void 确保并迁移(string deviceId)
        {
            if (已初始化) return;
            lock (初始化锁)
            {
                if (已初始化) return;
                设备标识 = deviceId ?? "";
                using (SQLiteConnection c = 打开())
                {
                    执行(c, "PRAGMA journal_mode=WAL;");
                    执行(c, 建账号表);
                    执行(c, "CREATE INDEX IF NOT EXISTS idx_local_account_role ON local_account(role)");
                    执行(c, 建审计表);
                    执行(c, "CREATE INDEX IF NOT EXISTS idx_audit_time ON audit_log(occurred_at_utc)");
                    执行(c, "CREATE INDEX IF NOT EXISTS idx_audit_actor ON audit_log(actor_account_id)");

                    int 版本 = Convert.ToInt32(取标量(c, "PRAGMA user_version"));
                    if (版本 == 0)
                    {
                        int 条数 = 迁移(c);
                        执行(c, "PRAGMA user_version=1");
                        try
                        {
                            写审计(c, "account_migrate", "system", "system",
                                "local_account", "*", "从 ini 迁移账号 " + 条数 + " 个", "ok");
                        }
                        catch { }
                    }
                }
                已初始化 = true;
            }
        }

        private int 迁移(SQLiteConnection c)
        {
            string 串 = ini == null ? "" : ini.IniReadValue("本地账号", "账号列表", "");
            if (string.IsNullOrEmpty(串)) return 0;
            string now = Utc(DateTime.UtcNow);
            int n = 0;
            foreach (string 条 in 串.Split(','))
            {
                if (string.IsNullOrEmpty(条)) continue;
                string[] p = 条.Split('|');
                if (p.Length != 4) continue;
                using (SQLiteCommand cmd = new SQLiteCommand(插入账号Sql, c))
                {
                    加参(cmd, "@account_id", p[1]);
                    加参(cmd, "@name", p[0]);
                    加参(cmd, "@salt", p[2]);
                    加参(cmd, "@hash", p[3]);
                    加参(cmd, "@role", "user");
                    加参(cmd, "@must_change_password", 0);
                    加参(cmd, "@created_at_utc", now);
                    加参(cmd, "@device_id", 设备标识);
                    n += cmd.ExecuteNonQuery();
                }
            }
            return n;
        }

        public List<LocalAccount> 读全部()
        {
            List<LocalAccount> r = new List<LocalAccount>();
            using (SQLiteConnection c = 打开())
            using (SQLiteCommand cmd = new SQLiteCommand(
                "SELECT account_id, name, salt, hash, role, must_change_password " +
                "FROM local_account ORDER BY created_at_utc, name", c))
            using (SQLiteDataReader rd = cmd.ExecuteReader())
            {
                while (rd.Read())
                {
                    r.Add(new LocalAccount
                    {
                        Id = 取串(rd, "account_id"),
                        Name = 取串(rd, "name"),
                        Salt = 取串(rd, "salt"),
                        Hash = 取串(rd, "hash"),
                        Role = 取串(rd, "role"),
                        MustChangePassword = 取整(rd, "must_change_password") != 0
                    });
                }
            }
            return r;
        }

        public void 插入(LocalAccount a)
        {
            using (SQLiteConnection c = 打开())
            using (SQLiteCommand cmd = new SQLiteCommand(插入账号Sql, c))
            {
                加参(cmd, "@account_id", a.Id);
                加参(cmd, "@name", a.Name);
                加参(cmd, "@salt", a.Salt);
                加参(cmd, "@hash", a.Hash);
                加参(cmd, "@role", string.IsNullOrEmpty(a.Role) ? "user" : a.Role);
                加参(cmd, "@must_change_password", a.MustChangePassword ? 1 : 0);
                加参(cmd, "@created_at_utc", Utc(DateTime.UtcNow));
                加参(cmd, "@device_id", 设备标识);
                cmd.ExecuteNonQuery();
            }
        }

        public void 删除(string accountId)
        {
            using (SQLiteConnection c = 打开())
            using (SQLiteCommand cmd = new SQLiteCommand(
                "DELETE FROM local_account WHERE account_id=@id", c))
            {
                加参(cmd, "@id", accountId);
                cmd.ExecuteNonQuery();
            }
        }

        public int 管理员数量()
        {
            using (SQLiteConnection c = 打开())
                return Convert.ToInt32(取标量(c, "SELECT COUNT(*) FROM local_account WHERE role='admin'"));
        }

        /// <summary>bootstrap 提升分支：只改角色，不动密码、不动 must_change_password。</summary>
        public void 提升为管理员(string accountId)
        {
            using (SQLiteConnection c = 打开())
            using (SQLiteCommand cmd = new SQLiteCommand(
                "UPDATE local_account SET role='admin', updated_at_utc=@t WHERE account_id=@id", c))
            {
                加参(cmd, "@id", accountId);
                加参(cmd, "@t", Utc(DateTime.UtcNow));
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// bootstrap 创建分支：新建() 已插入 role=user 的条目，这里把它改成
        /// 待强制改密的初始管理员。密码仍是初始密码「admin」的哈希，供撞库校验使用。
        /// </summary>
        public void 设为初始管理员(string accountId)
        {
            using (SQLiteConnection c = 打开())
            using (SQLiteCommand cmd = new SQLiteCommand(
                "UPDATE local_account SET role='admin', must_change_password=1, updated_at_utc=@t " +
                "WHERE account_id=@id", c))
            {
                加参(cmd, "@id", accountId);
                加参(cmd, "@t", Utc(DateTime.UtcNow));
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// P1-5 角色变更：只改 role 与 updated_at_utc 两列，绝不触碰
        /// salt / hash / must_change_password / name / account_id。
        /// 影响行数保护：账号被别的会话删掉时返回 0，避免「点了没反应还以为成功」。
        /// </summary>
        public void 设置角色(string accountId, string role)
        {
            using (SQLiteConnection c = 打开())
            using (SQLiteCommand cmd = new SQLiteCommand(
                "UPDATE local_account SET role=@role, updated_at_utc=@t WHERE account_id=@id", c))
            {
                加参(cmd, "@id", accountId);
                加参(cmd, "@role", role);
                加参(cmd, "@t", Utc(DateTime.UtcNow));
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("该账号状态已变化，请刷新后重试。");
            }
        }

        /// <summary>强制改密：换新 salt / hash 并清标记。不提供改回初始密码的旁路。</summary>
        public void 改密(string accountId, string salt, string hash)
        {
            using (SQLiteConnection c = 打开())
            using (SQLiteCommand cmd = new SQLiteCommand(
                "UPDATE local_account SET salt=@salt, hash=@hash, must_change_password=0, " +
                "updated_at_utc=@t WHERE account_id=@id", c))
            {
                加参(cmd, "@id", accountId);
                加参(cmd, "@salt", salt);
                加参(cmd, "@hash", hash);
                加参(cmd, "@t", Utc(DateTime.UtcNow));
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// P1-6 审计只读查看。一条固定参数化 SQL 覆盖全部可选过滤条件：
        /// 参数为 NULL 即该条件不过滤，绝不按 UI 输入拼 WHERE，杜绝注入。
        /// 排序用 rowid 而不是 event_id —— event_id 是 GUID，按它排序不是写入顺序。
        /// </summary>
        private const string 审计条件Sql = @"
WHERE (@action IS NULL OR action = @action)
  AND (@result IS NULL OR result = @result)
  AND (@actor  IS NULL OR actor_account_id = @actor)
  AND (@from   IS NULL OR occurred_at_utc >= @from)
  AND (@kw IS NULL OR detail LIKE @kw ESCAPE '\' OR action LIKE @kw ESCAPE '\' OR target_id LIKE @kw ESCAPE '\')";

        private const string 审计列Sql = @"
SELECT event_id, occurred_at_utc, actor_account_id, actor_display_name,
       action, target_type, target_id, detail, result, app_version
FROM audit_log ";

        private static string 转义Like(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        }

        private static void 加审计参数(SQLiteCommand cmd, AuditLogQuery q)
        {
            加参(cmd, "@action", q.Action);
            加参(cmd, "@result", q.Result);
            加参(cmd, "@actor", q.ActorAccountId);
            加参(cmd, "@from", q.FromUtc);
            加参(cmd, "@kw", string.IsNullOrEmpty(q.Keyword)
                ? null : "%" + 转义Like(q.Keyword) + "%");
        }

        /// <summary>
        /// 只读查询一页审计。本连接额外开 PRAGMA query_only=ON：
        /// 就算以后有人误改这里的 SQL，也不可能写库。
        /// 过滤项取 audit_log 自身的 distinct（审计是快照，账号删了也能筛历史 actor）。
        /// </summary>
        public AuditLogPage 查询审计(AuditLogQuery q)
        {
            if (q == null) q = new AuditLogQuery();
            int limit = q.Limit <= 0 ? 200 : (q.Limit > 500 ? 500 : q.Limit);
            int offset = q.Offset < 0 ? 0 : q.Offset;
            AuditLogPage page = new AuditLogPage();

            using (SQLiteConnection c = 打开())
            {
                执行(c, "PRAGMA query_only=ON;");

                using (SQLiteCommand cmd = new SQLiteCommand(
                    "SELECT COUNT(*) FROM audit_log " + 审计条件Sql, c))
                {
                    加审计参数(cmd, q);
                    page.Total = Convert.ToInt32(cmd.ExecuteScalar());
                }

                using (SQLiteCommand cmd = new SQLiteCommand(
                    审计列Sql + 审计条件Sql + " ORDER BY rowid DESC LIMIT @limit OFFSET @offset", c))
                {
                    加审计参数(cmd, q);
                    加参(cmd, "@limit", limit);
                    加参(cmd, "@offset", offset);
                    using (SQLiteDataReader rd = cmd.ExecuteReader())
                    {
                        while (rd.Read())
                        {
                            AuditLogRow r = new AuditLogRow();
                            r.EventId = 取串(rd, "event_id");
                            r.OccurredAtUtc = 取串(rd, "occurred_at_utc");
                            r.ActorAccountId = 取串(rd, "actor_account_id");
                            r.ActorDisplayName = 取串(rd, "actor_display_name");
                            r.Action = 取串(rd, "action");
                            r.TargetType = 取串(rd, "target_type");
                            r.TargetId = 取串(rd, "target_id");
                            r.Detail = 取串(rd, "detail");
                            r.Result = 取串(rd, "result");
                            r.AppVersion = 取串(rd, "app_version");
                            page.Rows.Add(r);
                        }
                    }
                }

                using (SQLiteCommand cmd = new SQLiteCommand(
                    "SELECT DISTINCT action FROM audit_log ORDER BY action", c))
                using (SQLiteDataReader rd = cmd.ExecuteReader())
                {
                    while (rd.Read())
                    {
                        string a = 取串(rd, "action");
                        if (!string.IsNullOrEmpty(a)) page.Actions.Add(a);
                    }
                }

                using (SQLiteCommand cmd = new SQLiteCommand(
                    "SELECT DISTINCT actor_account_id, actor_display_name FROM audit_log ORDER BY actor_account_id", c))
                using (SQLiteDataReader rd = cmd.ExecuteReader())
                {
                    while (rd.Read())
                    {
                        AuditLogActor a = new AuditLogActor();
                        a.Id = 取串(rd, "actor_account_id");
                        a.Name = 取串(rd, "actor_display_name");
                        page.Actors.Add(a);
                    }
                }
            }
            return page;
        }

        /// <summary>审计 append-only：只 INSERT，不提供任何 UPDATE / DELETE 接口。</summary>
        public void 写审计(string action, string actorId, string actorName,
            string targetType, string targetId, string detail, string result)
        {
            // 审计失败绝不阻断账号操作或跟打主流程。
            try
            {
                using (SQLiteConnection c = 打开())
                    写审计(c, action, actorId, actorName, targetType, targetId, detail, result);
            }
            catch { }
        }

        private void 写审计(SQLiteConnection c, string action, string actorId, string actorName,
            string targetType, string targetId, string detail, string result)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(插入审计Sql, c))
            {
                加参(cmd, "@event_id", Guid.NewGuid().ToString("N"));
                加参(cmd, "@occurred_at_utc", Utc(DateTime.UtcNow));
                加参(cmd, "@actor_account_id", string.IsNullOrEmpty(actorId) ? "guest" : actorId);
                加参(cmd, "@actor_display_name", actorName);
                加参(cmd, "@action", action);
                加参(cmd, "@target_type", targetType);
                加参(cmd, "@target_id", targetId);
                加参(cmd, "@detail", detail);
                加参(cmd, "@result", result);
                加参(cmd, "@device_id", 设备标识);
                加参(cmd, "@app_version", Assembly.GetExecutingAssembly().GetName().Version.ToString());
                cmd.ExecuteNonQuery();
            }
        }
    }
}
