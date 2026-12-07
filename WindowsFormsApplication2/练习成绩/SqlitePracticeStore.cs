using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Text;
using TypingPractice.Core;

namespace WindowsFormsApplication2.练习成绩
{
    /// <summary>
    /// 练习成绩存储端口的 SQLite 实现。这里是全项目唯一持有连接串、建表 SQL 与
    /// 参数化 INSERT 的地方；上层只通过 IPracticeStore 调用，Core 不认识任何 SQLite 类型。
    ///
    /// 每次 Append 开一条短连接（不做进程级长连接），配合 WAL 与 busy_timeout，
    /// 让同目录多个不同名的备份 exe 同时运行时也不会互相卡死。
    /// </summary>
    public sealed class SqlitePracticeStore : IPracticeStore
    {
        private const string 建表Sql = @"
CREATE TABLE IF NOT EXISTS practice (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  client_id TEXT NOT NULL UNIQUE,
  device_id TEXT NOT NULL,
  account_id TEXT NOT NULL DEFAULT 'guest',
  account_display_name TEXT,
  started_at_utc TEXT NOT NULL,
  finished_at_utc TEXT NOT NULL,
  tz_offset_minutes INTEGER NOT NULL,
  stat_date TEXT NOT NULL,
  article_title TEXT,
  article_key TEXT,
  segment_no TEXT,
  group_name TEXT,
  is_retype INTEGER NOT NULL DEFAULT 0,
  speed REAL,
  keystroke_rate REAL,
  code_length REAL,
  char_count INTEGER,
  keystrokes INTEGER,
  backspaces INTEGER,
  corrections INTEGER,
  errors INTEGER,
  error_chars TEXT,
  duration_sec REAL,
  typed_words INTEGER,
  enter_count INTEGER,
  raw_goal TEXT,
  ini_total_at_finish INTEGER,
  app_version TEXT,
  sync_state INTEGER NOT NULL DEFAULT 0,
  remote_id TEXT,
  retry_count INTEGER NOT NULL DEFAULT 0,
  synced_at_utc TEXT,
  detail_json TEXT,
  delete_state INTEGER NOT NULL DEFAULT 0,
  delete_requested_at_utc TEXT,
  delete_confirmed_at_utc TEXT,
  delete_operator TEXT,
  delete_reason TEXT
)";

        private const string 插入Sql = @"
INSERT INTO practice (
  client_id, device_id, account_id, account_display_name,
  started_at_utc, finished_at_utc, tz_offset_minutes, stat_date,
  article_title, article_key, segment_no, group_name, is_retype,
  speed, keystroke_rate, code_length, char_count, keystrokes, backspaces,
  corrections, errors, error_chars, duration_sec, typed_words, enter_count,
  raw_goal, ini_total_at_finish, app_version,
  sync_state, remote_id, retry_count, synced_at_utc, detail_json,
  delete_state, delete_requested_at_utc, delete_confirmed_at_utc,
  delete_operator, delete_reason
) VALUES (
  @client_id, @device_id, @account_id, @account_display_name,
  @started_at_utc, @finished_at_utc, @tz_offset_minutes, @stat_date,
  @article_title, @article_key, @segment_no, @group_name, @is_retype,
  @speed, @keystroke_rate, @code_length, @char_count, @keystrokes, @backspaces,
  @corrections, @errors, @error_chars, @duration_sec, @typed_words, @enter_count,
  @raw_goal, @ini_total_at_finish, @app_version,
  @sync_state, @remote_id, @retry_count, @synced_at_utc, @detail_json,
  @delete_state, @delete_requested_at_utc, @delete_confirmed_at_utc,
  @delete_operator, @delete_reason
)";

        private readonly string 连接串;
        private readonly object 建表锁 = new object();
        private bool 已建表;

        public SqlitePracticeStore()
            : this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Ttyping.db"))
        {
        }

        public SqlitePracticeStore(string dbPath)
        {
            // 只使用最保守的连接串关键字；WAL 与 busy_timeout 一律用 PRAGMA 设置，
            // 避免依赖特定版本对连接串关键字的支持情况。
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
            using (SQLiteCommand cmd = new SQLiteCommand("PRAGMA busy_timeout=3000;", c))
            {
                cmd.ExecuteNonQuery();
            }
            return c;
        }

        private void 确保表()
        {
            if (已建表) return;
            lock (建表锁)
            {
                if (已建表) return;
                using (SQLiteConnection c = 打开())
                {
                    using (SQLiteCommand cmd = new SQLiteCommand("PRAGMA journal_mode=WAL;", c))
                        cmd.ExecuteScalar();
                    执行(c, 建表Sql);
                    执行(c, "CREATE INDEX IF NOT EXISTS idx_practice_account_date ON practice(account_id, stat_date)");
                    执行(c, "CREATE INDEX IF NOT EXISTS idx_practice_sync ON practice(sync_state, id)");
                    执行(c, "CREATE INDEX IF NOT EXISTS idx_practice_delete ON practice(delete_state, delete_requested_at_utc)");
                }
                已建表 = true;
            }
        }

        private static void 执行(SQLiteConnection c, string sql)
        {
            using (SQLiteCommand cmd = new SQLiteCommand(sql, c))
                cmd.ExecuteNonQuery();
        }

        private static void 加参(SQLiteCommand cmd, string 名, object 值)
        {
            cmd.Parameters.AddWithValue(名, 值 == null ? (object)DBNull.Value : 值);
        }

        public void Append(PracticeRecord r)
        {
            if (r == null) return;
            确保表();
            using (SQLiteConnection c = 打开())
            using (SQLiteCommand cmd = new SQLiteCommand(插入Sql, c))
            {
                加参(cmd, "@client_id", r.ClientId);
                加参(cmd, "@device_id", r.DeviceId);
                加参(cmd, "@account_id", r.AccountId);
                加参(cmd, "@account_display_name", r.AccountDisplayName);
                加参(cmd, "@started_at_utc", r.StartedAtUtc);
                加参(cmd, "@finished_at_utc", r.FinishedAtUtc);
                加参(cmd, "@tz_offset_minutes", r.TzOffsetMinutes);
                加参(cmd, "@stat_date", r.StatDate);
                加参(cmd, "@article_title", r.ArticleTitle);
                加参(cmd, "@article_key", r.ArticleKey);
                加参(cmd, "@segment_no", r.SegmentNo);
                加参(cmd, "@group_name", r.GroupName);
                加参(cmd, "@is_retype", r.IsRetype ? 1 : 0);
                加参(cmd, "@speed", r.Speed);
                加参(cmd, "@keystroke_rate", r.KeystrokeRate);
                加参(cmd, "@code_length", r.CodeLength);
                加参(cmd, "@char_count", r.CharCount);
                加参(cmd, "@keystrokes", r.Keystrokes);
                加参(cmd, "@backspaces", r.Backspaces);
                加参(cmd, "@corrections", r.Corrections);
                加参(cmd, "@errors", r.Errors);
                加参(cmd, "@error_chars", r.ErrorChars);
                加参(cmd, "@duration_sec", r.DurationSec);
                加参(cmd, "@typed_words", r.TypedWords);
                加参(cmd, "@enter_count", r.EnterCount);
                加参(cmd, "@raw_goal", r.RawGoal);
                加参(cmd, "@ini_total_at_finish", r.IniTotalAtFinish);
                加参(cmd, "@app_version", r.AppVersion);
                加参(cmd, "@sync_state", r.SyncState);
                加参(cmd, "@remote_id", r.RemoteId);
                加参(cmd, "@retry_count", r.RetryCount);
                加参(cmd, "@synced_at_utc", r.SyncedAtUtc);
                加参(cmd, "@detail_json", r.DetailJson);
                加参(cmd, "@delete_state", r.DeleteState);
                加参(cmd, "@delete_requested_at_utc", r.DeleteRequestedAtUtc);
                加参(cmd, "@delete_confirmed_at_utc", r.DeleteConfirmedAtUtc);
                加参(cmd, "@delete_operator", r.DeleteOperator);
                加参(cmd, "@delete_reason", r.DeleteReason);
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// 默认只返回未逻辑删除的记录；IncludeDeleted=true 时连 state=2 一起返回。
        /// P0.5 第 5 步：补 Limit/Offset 分页，避免 P1 的历史成绩窗口再改接口签名。
        /// </summary>
        public IReadOnlyList<PracticeRecord> Query(PracticeQuery q)
        {
            List<PracticeRecord> 结果 = new List<PracticeRecord>();
            确保表();
            using (SQLiteConnection c = 打开())
            using (SQLiteCommand cmd = new SQLiteCommand("", c))
            {
                StringBuilder sb = new StringBuilder("SELECT * FROM practice WHERE 1=1");
                if (q == null || !q.IncludeDeleted) sb.Append(" AND delete_state < 2");
                if (q != null)
                {
                    if (!string.IsNullOrEmpty(q.AccountId))
                    {
                        sb.Append(" AND account_id=@account_id");
                        加参(cmd, "@account_id", q.AccountId);
                    }
                    if (!string.IsNullOrEmpty(q.FromStatDate))
                    {
                        sb.Append(" AND stat_date>=@from_date");
                        加参(cmd, "@from_date", q.FromStatDate);
                    }
                    if (!string.IsNullOrEmpty(q.ToStatDate))
                    {
                        sb.Append(" AND stat_date<=@to_date");
                        加参(cmd, "@to_date", q.ToStatDate);
                    }
                }
                sb.Append(" ORDER BY id DESC LIMIT @limit OFFSET @offset");
                加参(cmd, "@limit", q == null || q.Limit <= 0 ? 500 : q.Limit);
                加参(cmd, "@offset", q == null || q.Offset <= 0 ? 0 : q.Offset);
                cmd.CommandText = sb.ToString();
                using (SQLiteDataReader rd = cmd.ExecuteReader())
                {
                    while (rd.Read()) 结果.Add(映射(rd));
                }
            }
            return 结果;
        }

        private static PracticeRecord 映射(SQLiteDataReader rd)
        {
            return new PracticeRecord
            {
                ClientId = 取串(rd, "client_id"),
                DeviceId = 取串(rd, "device_id"),
                AccountId = 取串(rd, "account_id"),
                AccountDisplayName = 取串(rd, "account_display_name"),
                StartedAtUtc = 取串(rd, "started_at_utc"),
                FinishedAtUtc = 取串(rd, "finished_at_utc"),
                TzOffsetMinutes = 取整(rd, "tz_offset_minutes") ?? 0,
                StatDate = 取串(rd, "stat_date"),
                ArticleTitle = 取串(rd, "article_title"),
                ArticleKey = 取串(rd, "article_key"),
                SegmentNo = 取串(rd, "segment_no"),
                GroupName = 取串(rd, "group_name"),
                IsRetype = (取整(rd, "is_retype") ?? 0) != 0,
                Speed = 取双(rd, "speed"),
                KeystrokeRate = 取双(rd, "keystroke_rate"),
                CodeLength = 取双(rd, "code_length"),
                CharCount = 取整(rd, "char_count"),
                Keystrokes = 取整(rd, "keystrokes"),
                Backspaces = 取整(rd, "backspaces"),
                Corrections = 取整(rd, "corrections"),
                Errors = 取整(rd, "errors"),
                ErrorChars = 取串(rd, "error_chars"),
                DurationSec = 取双(rd, "duration_sec"),
                TypedWords = 取整(rd, "typed_words"),
                EnterCount = 取整(rd, "enter_count"),
                RawGoal = 取串(rd, "raw_goal"),
                IniTotalAtFinish = 取整(rd, "ini_total_at_finish"),
                AppVersion = 取串(rd, "app_version"),
                SyncState = 取整(rd, "sync_state") ?? 0,
                RemoteId = 取串(rd, "remote_id"),
                RetryCount = 取整(rd, "retry_count") ?? 0,
                SyncedAtUtc = 取串(rd, "synced_at_utc"),
                DetailJson = 取串(rd, "detail_json"),
                DeleteState = 取整(rd, "delete_state") ?? 0,
                DeleteRequestedAtUtc = 取串(rd, "delete_requested_at_utc"),
                DeleteConfirmedAtUtc = 取串(rd, "delete_confirmed_at_utc"),
                DeleteOperator = 取串(rd, "delete_operator"),
                DeleteReason = 取串(rd, "delete_reason")
            };
        }

        private static string 取串(SQLiteDataReader rd, string 列)
        {
            object v = rd[列];
            return v == null || v == DBNull.Value ? null : Convert.ToString(v);
        }

        private static double? 取双(SQLiteDataReader rd, string 列)
        {
            object v = rd[列];
            if (v == null || v == DBNull.Value) return null;
            double d;
            return double.TryParse(Convert.ToString(v), NumberStyles.Float, CultureInfo.InvariantCulture, out d)
                ? (double?)d : null;
        }

        private static int? 取整(SQLiteDataReader rd, string 列)
        {
            object v = rd[列];
            if (v == null || v == DBNull.Value) return null;
            int i;
            return int.TryParse(Convert.ToString(v), NumberStyles.Integer, CultureInfo.InvariantCulture, out i)
                ? (int?)i : null;
        }

        // 两阶段软删除：只改状态，不做物理 DELETE，Query 会自动过滤 delete_state=2 的行。
        // P1-2：三个方法都检查影响行数 —— client_id 唯一，正常必为 1；
        // 返回 0 说明状态已被别的会话改过（跨会话两阶段天然有竞态），抛异常让 UI 提示刷新，
        // 避免「按钮点了却什么都没发生还以为成功了」。审计由调用方按 ok/denied 写。
        public void RequestDelete(string clientId, string operatorAccountId, string reason)
        {
            确保表();
            using (SQLiteConnection c = 打开())
            using (SQLiteCommand cmd = new SQLiteCommand(
                "UPDATE practice SET delete_state=1, delete_requested_at_utc=@t, " +
                "delete_operator=@op, delete_reason=@reason " +
                "WHERE client_id=@id AND delete_state=0", c))
            {
                加参(cmd, "@t", Utc(DateTime.UtcNow));
                加参(cmd, "@op", operatorAccountId);
                加参(cmd, "@reason", reason);
                加参(cmd, "@id", clientId);
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("该段状态已变化，请刷新后重试。");
            }
        }

        public void ConfirmDelete(string clientId, string confirmedAtUtc)
        {
            确保表();
            using (SQLiteConnection c = 打开())
            using (SQLiteCommand cmd = new SQLiteCommand(
                "UPDATE practice SET delete_state=2, delete_confirmed_at_utc=@t " +
                "WHERE client_id=@id AND delete_state=1", c))
            {
                加参(cmd, "@t", confirmedAtUtc);
                加参(cmd, "@id", clientId);
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("该段状态已变化，请刷新后重试。");
            }
        }

        public void CancelDelete(string clientId)
        {
            确保表();
            using (SQLiteConnection c = 打开())
            using (SQLiteCommand cmd = new SQLiteCommand(
                "UPDATE practice SET delete_state=0, delete_requested_at_utc=NULL, " +
                "delete_operator=NULL, delete_reason=NULL, delete_confirmed_at_utc=NULL " +
                "WHERE client_id=@id AND delete_state=1", c))
            {
                加参(cmd, "@id", clientId);
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("该段状态已变化，请刷新后重试。");
            }
        }

        /// <summary>
        /// P1-3 恢复：2 → 0 一步到位，四个删除列与 CancelDelete 一样全部清空，
        /// 不保留旧原因 / 操作者，避免恢复后详情区残留一次已撤销的删除决定。
        /// 成绩数值列一个都不碰（成绩不可变）；WHERE 带 delete_state=2 且检查
        /// 影响行数，防止并发下把别人的新删除又改回正常。审计由调用方按 ok/denied 写。
        /// </summary>
        public void Restore(string clientId)
        {
            确保表();
            using (SQLiteConnection c = 打开())
            using (SQLiteCommand cmd = new SQLiteCommand(
                "UPDATE practice SET delete_state=0, delete_requested_at_utc=NULL, " +
                "delete_operator=NULL, delete_reason=NULL, delete_confirmed_at_utc=NULL " +
                "WHERE client_id=@id AND delete_state=2", c))
            {
                加参(cmd, "@id", clientId);
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("该段状态已变化，请刷新后重试。");
            }
        }
    }
}
