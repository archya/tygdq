using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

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
    /// 对外接口保持不变，LocalLoginForm / LocalAccountSession 无需改动。
    /// </summary>
    public sealed class LocalAccountStore
    {
        private const string 节名 = "本地账号";
        private const string 键设备 = "设备标识";
        private const string 键上次 = "上次账号";
        public const string 访客Id = "guest";
        private const int 迭代次数 = 10000;
        private const int 最多账号 = 16;

        private readonly _Ini ini = new _Ini("Ttyping.ty");
        private readonly SqliteAccountStore db;
        private readonly List<LocalAccount> 列表 = new List<LocalAccount>();

        public string DeviceId { get; private set; }
        public IList<LocalAccount> Accounts { get { return 列表; } }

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

        public LocalAccount 新建(string 名称, string 密码)
        {
            if (名称 == null) 名称 = "";
            名称 = 名称.Trim();
            if (名称.Length == 0) throw new ArgumentException("请输入账号名称。");
            if (名称.Length > 20) throw new ArgumentException("账号名称请不超过 20 个字。");
            if (名称.IndexOfAny(new char[] { '|', ',', '=', ';', '\r', '\n' }) >= 0)
                throw new ArgumentException("账号名称不能包含 | , = ; 和换行。");
            if (string.IsNullOrEmpty(密码) || 密码.Length < 4) throw new ArgumentException("密码至少 4 位。");
            if (列表.Count >= 最多账号) throw new ArgumentException("本地账号最多 16 个。");
            foreach (LocalAccount a in 列表)
                if (a.Name == 名称) throw new ArgumentException("该账号名称已存在。");

            byte[] salt = new byte[16];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider()) rng.GetBytes(salt);
            byte[] hash;
            using (Rfc2898DeriveBytes k = new Rfc2898DeriveBytes(密码, salt, 迭代次数)) hash = k.GetBytes(20);

            LocalAccount 新 = new LocalAccount
            {
                Name = 名称,
                Id = Guid.NewGuid().ToString("N"),
                Salt = Convert.ToBase64String(salt),
                Hash = Convert.ToBase64String(hash),
                Role = "user",
                MustChangePassword = false
            };
            db.插入(新);
            列表.Add(新);
            写审计("account_create", "local_account", 新.Id, "新建账号 " + 新.Name, "ok");
            return 新;
        }

        /// <summary>
        /// 删除本地账号：只移除 db 里的账号条目，不触碰成绩数据。
        /// 仍复用密码框校验 + 二次确认（二次确认在 LocalLoginForm）；
        /// 清掉可能指向已删账号的「上次账号」启动指针，避免留下幽灵账号。
        /// 「不能删除最后一个 admin」由 AccessPolicy 与 UI 层拦，第 5 步接入策略。
        /// </summary>
        public void 删除(LocalAccount a, string 密码)
        {
            if (a == null) throw new ArgumentException("请先选择要删除的账号。");
            if (!校验(a, 密码)) throw new ArgumentException("密码不正确，无法删除该账号。");
            if (!列表.Contains(a)) throw new ArgumentException("该账号不在本机账号列表中。");

            db.删除(a.Id);
            列表.Remove(a);
            if (读上次账号() == a.Id) 写上次账号(访客Id);
            写审计("account_delete", "local_account", a.Id, "删除账号 " + a.Name, "ok");
        }

        private void 写审计(string action, string targetType, string targetId, string detail, string result)
        {
            db.写审计(action,
                string.IsNullOrEmpty(LocalAccountSession.CurrentAccountId) ? 访客Id : LocalAccountSession.CurrentAccountId,
                string.IsNullOrEmpty(LocalAccountSession.CurrentDisplayName) ? "访客" : LocalAccountSession.CurrentDisplayName,
                targetType, targetId, detail, result);
        }
    }
}
