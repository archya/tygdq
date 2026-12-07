using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using TypingPractice.Core;

namespace WindowsFormsApplication2.本地账号
{
    public sealed class LocalAccount
    {
        public string Name { get; set; }
        public string Id { get; set; }
        public string Salt { get; set; }
        public string Hash { get; set; }
        public string Role { get; set; }
        public bool MustChangePassword { get; set; }
    }

    /// <summary>
    /// 本地账号只用于区分练习成绩归属，不是安全边界：
    /// 密码经 PBKDF2 加盐后只存哈希，db 与 ini 仍是本机可读文件。
    ///
    /// P0.5 第 2 步：账号本体迁到 Ttyping.db 的 local_account 表；
    /// ini [本地账号] 退为只读兼容，只留设备标识、上次账号与一次性迁移来源。
    /// P0.5 第 4 步：新增管理员引导与初始密码强制改密，权限判定复用 Core 的 AccessPolicy。
    /// </summary>
    public sealed class LocalAccountStore
    {
        private const string 节名 = "本地账号";
        private const string 键设备 = "设备标识";
        private const string 键上次 = "上次账号";
        public const string 访客Id = "guest";
        private const int 迭代次数 = 10000;
        private const int 最多账号 = 16;

        /// <summary>
        /// P1-1a 保留名：内置访客不是 db 条目而是保留字符串 "guest"，"访客" 是它的显示名，
        /// "admin" 会被管理员引导按名称找候选并提升，"system" 是迁移审计的 actor。
        /// 允许注册这些名称会造成身份 / 审计混淆，其中 admin 还等于一条提权路径。
        /// 校验只作用于「新建」，存量同名账号一律不改动（不删用户数据）。
        /// </summary>
        private static readonly string[] 保留名 = { "guest", "admin", "访客", "system" };

        public static bool 是保留名(string 名称)
        {
            if (名称 == null) return false;
            string s = 名称.Trim();
            foreach (string r in 保留名)
                if (string.Equals(s, r, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private readonly _Ini ini = new _Ini("Ttyping.ty");
        private readonly SqliteAccountStore db;
        private readonly List<LocalAccount> 列表 = new List<LocalAccount>();

        public string DeviceId { get; private set; }
        public IList<LocalAccount> Accounts { get { return 列表; } }

        /// <summary>bootstrap 创建初始管理员后为 true，由会话在启动时弹设密框。</summary>
        public bool NeedSetPassword { get; private set; }
        public LocalAccount PendingAccount { get; private set; }

        public LocalAccountStore()
        {
            db = new SqliteAccountStore(ini);
            DeviceId = ini.IniReadValue(节名, 键设备, "");
            if (string.IsNullOrEmpty(DeviceId))
            {
                DeviceId = Guid.NewGuid().ToString("N");
                ini.IniWriteValue(节名, 键设备, DeviceId);
            }
            db.确保并迁移(DeviceId);
            刷新();
        }

        private void 刷新()
        {
            列表.Clear();
            列表.AddRange(db.读全部());
        }

        public string 读上次账号()
        {
            return ini.IniReadValue(节名, 键上次, 访客Id);
        }

        public void 写上次账号(string id)
        {
            ini.IniWriteValue(节名, 键上次, string.IsNullOrEmpty(id) ? 访客Id : id);
        }

        public LocalAccount 按Id查找(string id)
        {
            foreach (LocalAccount a in 列表)
                if (a.Id == id) return a;
            return null;
        }

        /// <summary>
        /// P0.5 第 5 步：认证用途的按名查找。登录窗口允许手动输入账号名，
        /// 这是「验证明文密码」而不是「浏览他人账号」，因此不走账号 Read 策略；
        /// 返回的完整对象只在本进程内供 校验() / 删除() 做 step-up。
        /// 名称必须精确匹配，输错只会得到 null，不会枚举出账号。
        /// </summary>
        public LocalAccount 按名称查找(string 名称)
        {
            if (名称 == null) return null;
            名称 = 名称.Trim();
            foreach (LocalAccount a in 列表)
                if (a.Name == 名称) return a;
            return null;
        }

        /// <summary>
        /// P0.5 第 5 步：登录窗口下拉列表只暴露当前主体有权 Read 的账号名。
        /// 不再为「认证前账号选择器」显式豁免列出全部账号：访客看到空列表、
        /// 普通用户只看到自己、管理员看到全部；看不到的账号可手动输入名称登录。
        /// 只返回名称字符串，UI 拿不到 salt / hash / role。
        /// </summary>
        public IList<string> 可见账号名称()
        {
            List<string> 名称 = new List<string>();
            Principal actor = 当前主体();
            int 管理员数 = db.管理员数量();
            foreach (LocalAccount a in 列表)
            {
                Decision d = AccessPolicy.Check(actor, ResourceKind.Account, Operation.Read,
                    a.Id, a.Role == Roles.Admin, a.Role == Roles.Admin && 管理员数 <= 1);
                if (d.Allowed) 名称.Add(a.Name);
            }
            return 名称;
        }

        public bool 校验(LocalAccount a, string 密码)
        {
            if (a == null || string.IsNullOrEmpty(a.Salt) || string.IsNullOrEmpty(a.Hash)) return false;
            try
            {
                byte[] salt = Convert.FromBase64String(a.Salt);
                byte[] 期望 = Convert.FromBase64String(a.Hash);
                using (Rfc2898DeriveBytes k = new Rfc2898DeriveBytes(密码, salt, 迭代次数))
                {
                    byte[] 实际 = k.GetBytes(期望.Length);
                    for (int i = 0; i < 期望.Length; i++)
                        if (期望[i] != 实际[i]) return false;
                }
                return true;
            }
            catch { return false; }
        }

        /// <summary>
        /// 唯一的 PBKDF2 凭据生成入口：新建账号与强制改密共用，
        /// 保证「撞初始密码」判定用的仍是同一套 salt / hash 口径。
        /// </summary>
        private static void 生成凭据(string 密码, out string salt, out string hash)
        {
            byte[] 盐 = new byte[16];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider()) rng.GetBytes(盐);
            byte[] 摘要;
            using (Rfc2898DeriveBytes k = new Rfc2898DeriveBytes(密码, 盐, 迭代次数)) 摘要 = k.GetBytes(20);
            salt = Convert.ToBase64String(盐);
            hash = Convert.ToBase64String(摘要);
        }

        /// <summary>对外的新建入口：一律禁用保留名，登录窗口会直接显示异常提示。</summary>
        public LocalAccount 新建(string 名称, string 密码)
        {
            return 新建核心(名称, 密码, false);
        }

        /// <summary>
        /// P1-1a：管理员引导要创建内置 admin，必须绕过保留名校验，
        /// 否则 bootstrap 会被自己的规则拦死。仅本类内部可调用。
        /// </summary>
        private LocalAccount 新建核心(string 名称, string 密码, bool 允许保留名)
        {
            if (名称 == null) 名称 = "";
            名称 = 名称.Trim();
            if (名称.Length == 0) throw new ArgumentException("请输入账号名称。");
            if (名称.Length > 20) throw new ArgumentException("账号名称请不超过 20 个字。");
            if (!允许保留名 && 是保留名(名称))
                throw new ArgumentException("该名称是系统保留名（guest / admin / 访客 / system），请换一个。");
            if (名称.IndexOfAny(new char[] { '|', ',', '=', ';', '\r', '\n' }) >= 0)
                throw new ArgumentException("账号名称不能包含 | , = ; 和换行。");
            if (string.IsNullOrEmpty(密码) || 密码.Length < 4) throw new ArgumentException("密码至少 4 位。");
            if (列表.Count >= 最多账号) throw new ArgumentException("本地账号最多 16 个。");
            foreach (LocalAccount a in 列表)
                if (a.Name == 名称) throw new ArgumentException("该账号名称已存在。");

            string salt, hash;
            生成凭据(密码, out salt, out hash);

            LocalAccount 新 = new LocalAccount
            {
                Name = 名称,
                Id = Guid.NewGuid().ToString("N"),
                Salt = salt,
                Hash = hash,
                Role = Roles.User,
                MustChangePassword = false
            };
            db.插入(新);
            列表.Add(新);
            写审计("account_create", "local_account", 新.Id, "新建账号 " + 新.Name, "ok");
            return 新;
        }

        /// <summary>
        /// 09:09 / 09:19 定稿的管理员引导状态机，每次启动、会话恢复之前执行。
        ///   1) 已有带 must_change_password 的 admin（上次强杀设密框）→ 继续弹框，不重复建账号
        ///   2) 无任何 admin 且存在名为 admin 的普通账号 → 提升它，保留原密码、不弹框
        ///   3) 无任何 admin 且无该账号 → 创建 admin（初始密码 = 用户名），弹框强制设密
        ///   4) 已有 admin → 什么都不做
        /// 引导本身失败也不阻断启动；标记还在，下次启动会重试。
        /// </summary>
        public void 管理员引导()
        {
            NeedSetPassword = false;
            PendingAccount = null;
            try
            {
                foreach (LocalAccount a in 列表)
                    if (a.Role == Roles.Admin && a.MustChangePassword)
                    {
                        PendingAccount = a;
                        NeedSetPassword = true;
                        return;
                    }

                if (db.管理员数量() > 0) return;

                LocalAccount 候选 = null;
                foreach (LocalAccount a in 列表)
                    if (a.Name == "admin") { 候选 = a; break; }

                if (候选 != null)
                {
                    db.提升为管理员(候选.Id);
                    候选.Role = Roles.Admin;
                    写审计("admin_bootstrap", "local_account", 候选.Id,
                        "提升现有 admin 为管理员（保留原密码、不强制改密）", "ok");
                    return;
                }

                // 内置 admin 是引导自己创建的，走内部通道绕过保留名校验。
                LocalAccount 新 = 新建核心("admin", "admin", true);
                db.设为初始管理员(新.Id);
                新.Role = Roles.Admin;
                新.MustChangePassword = true;
                PendingAccount = 新;
                NeedSetPassword = true;
                写审计("admin_bootstrap", "local_account", 新.Id,
                    "创建初始管理员 admin（初始密码与用户名相同，强制改密）", "ok");
            }
            catch { }
        }

        /// <summary>
        /// 强制改密。返回 false 表示新密码与初始密码相同，调用方必须继续弹设密框。
        /// 撞库判定必须复用原 salt / hash 重算明文（校验），不能比较两个 hash 字符串：
        /// 改密会换随机 salt，同一明文的两个哈希字节必然不同。
        /// </summary>
        public bool 设置初始密码(LocalAccount a, string 新密码)
        {
            if (a == null) throw new ArgumentException("账号不存在。");
            if (string.IsNullOrEmpty(新密码) || 新密码.Length < 4)
                throw new ArgumentException("密码至少 4 位。");

            if (校验(a, 新密码))
            {
                写审计("password_change_rejected", "local_account", a.Id,
                    "新密码与初始密码相同，已拒绝", "denied");
                return false;
            }

            string salt, hash;
            生成凭据(新密码, out salt, out hash);
            db.改密(a.Id, salt, hash);
            a.Salt = salt;
            a.Hash = hash;
            a.MustChangePassword = false;
            写审计("password_change", "local_account", a.Id, "初始管理员完成强制改密", "ok");
            return true;
        }

        public bool 是最后一个管理员(LocalAccount a)
        {
            if (a == null || a.Role != Roles.Admin) return false;
            return db.管理员数量() <= 1;
        }

        /// <summary>
        /// 把平台层会话翻译成 Core 的纯逻辑主体，供 AccessPolicy 兜底判定、
        /// 可见账号列表与查询策略共用。P0.5 第 5 步起公开给会话层调用。
        /// </summary>
        public Principal 当前主体(LocalAccount 已验证 = null)
        {
            // 登录窗口用密码框验证了目标账号，等价于 step-up 后以该账号身份操作：
            // 保持 P0a 已验收的「访客也能凭本人密码删账号」不回归，同时仍受策略约束。
            LocalAccount 当前 = 已验证 ?? 按Id查找(LocalAccountSession.CurrentAccountId);
            if (当前 == null) return Principal.Guest();
            return new Principal
            {
                AccountId = 当前.Id,
                DisplayName = 当前.Name,
                Role = string.IsNullOrEmpty(当前.Role) ? Roles.User : 当前.Role,
                MustChangePassword = 当前.MustChangePassword
            };
        }

        /// <summary>
        /// 删除本地账号：只移除 db 里的账号条目，不触碰成绩数据。
        /// 仍复用密码框校验 + 二次确认（二次确认在 LocalLoginForm）；
        /// 清掉可能指向已删账号的「上次账号」启动指针，避免留下幽灵账号。
        /// 「不能删除最后一个 admin」由 AccessPolicy 策略兜底 + UI 层禁用双重拦截。
        /// </summary>
        public void 删除(LocalAccount a, string 密码)
        {
            if (a == null) throw new ArgumentException("请先选择要删除的账号。");
            if (!校验(a, 密码)) throw new ArgumentException("密码不正确，无法删除该账号。");
            if (!列表.Contains(a)) throw new ArgumentException("该账号不在本机账号列表中。");

            Decision d = AccessPolicy.Check(当前主体(a), ResourceKind.Account, Operation.Delete,
                a.Id, a.Role == Roles.Admin, 是最后一个管理员(a));
            if (!d.Allowed)
            {
                写审计("account_delete_denied", "local_account", a.Id, d.Reason, "denied");
                throw new ArgumentException(d.Reason);
            }

            db.删除(a.Id);
            列表.Remove(a);
            if (读上次账号() == a.Id) 写上次账号(访客Id);
            写审计("account_delete", "local_account", a.Id, "删除账号 " + a.Name, "ok");
        }

        /// <summary>
        /// P1-5 角色变更（仅管理员）。与 删除() 的关键差别：
        /// 删除用 当前主体(a) —— 目标账号凭自己的密码做 step-up，才保留
        /// 「访客也能删自己账号」的既有行为；角色变更必须用当前会话主体，
        /// 否则任何用户都能借目标账号绕过「仅 admin」判定。
        /// reauth 验的是操作者（当前管理员）自己的密码，不是目标账号密码。
        /// 只改 role，不动凭据与 must_change_password；审计 detail 只记角色变化。
        /// </summary>
        public void 变更角色(LocalAccount 目标, string 新角色, string 操作者密码)
        {
            if (目标 == null) throw new ArgumentException("请先选择要变更角色的账号。");
            if (!列表.Contains(目标)) throw new ArgumentException("该账号不在本机账号列表中。");
            if (新角色 != Roles.User && 新角色 != Roles.Admin)
                throw new ArgumentException("角色只能是普通用户或管理员。");
            if (目标.Role == 新角色) throw new ArgumentException("该账号已经是这个角色，无需变更。");

            Principal actor = 当前主体();
            Decision d = AccessPolicy.Check(actor, ResourceKind.Account, Operation.Grant,
                目标.Id, 目标.Role == Roles.Admin, 是最后一个管理员(目标));
            if (!d.Allowed)
            {
                写审计("account_role_change_denied", "local_account", 目标.Id,
                    d.Reason + "（账号 " + 目标.Name + "）", "denied");
                throw new ArgumentException(d.Reason);
            }

            if (d.RequiresReauth)
            {
                LocalAccount 操作者 = 按Id查找(LocalAccountSession.CurrentAccountId);
                if (操作者 == null || !校验(操作者, 操作者密码))
                {
                    写审计("account_role_change_denied", "local_account", 目标.Id,
                        "变更角色时管理员密码验证失败（账号 " + 目标.Name + "）", "denied");
                    throw new ArgumentException("管理员密码不正确，无法变更角色。");
                }
            }

            db.设置角色(目标.Id, 新角色);
            string 原角色 = 目标.Role;
            目标.Role = 新角色;
            // 会话 ID 不变：当前主体() 每次从内存列表读 Role，自我降权会立即生效。
            写审计("account_role_change", "local_account", 目标.Id,
                "账号 " + 目标.Name + " 角色：" + 原角色 + " → " + 新角色, "ok");
        }

        /// <summary>
        /// P0.5 第 6 步：显式 actor 版本。会话切换类事件必须在「改会话之前」
        /// 捕获旧身份快照传入，否则 actor 会错记成切换后的新账号。
        /// 底层 SqliteAccountStore.写审计 自带 try/catch，失败静默不阻断任何操作。
        /// </summary>
        public void 写审计事件(string action, string targetType, string targetId,
            string detail, string result, string actorId, string actorName)
        {
            db.写审计(action, actorId, actorName, targetType, targetId, detail, result);
        }

        /// <summary>既有账号操作的审计：actor 取当前会话（这些操作不切换会话）。</summary>
        private void 写审计(string action, string targetType, string targetId, string detail, string result)
        {
            写审计事件(action, targetType, targetId, detail, result,
                string.IsNullOrEmpty(LocalAccountSession.CurrentAccountId) ? 访客Id : LocalAccountSession.CurrentAccountId,
                string.IsNullOrEmpty(LocalAccountSession.CurrentDisplayName) ? "访客" : LocalAccountSession.CurrentDisplayName);
        }
    }
}
