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
    }

    /// <summary>
    /// 本地账号只用于区分练习成绩归属，不是安全边界：
    /// 密码经 PBKDF2 加盐后只存哈希，ini 与将来的 db 仍是可读的本地明文文件。
    /// 账号存 Ttyping.ty 的 [本地账号]，数据库保持「一张成绩表」不变。
    /// </summary>
    public sealed class LocalAccountStore
    {
        private const string 节名 = "本地账号";
        private const string 键设备 = "设备标识";
        private const string 键账号 = "账号列表";
        private const string 键上次 = "上次账号";
        public const string 访客Id = "guest";
        private const int 迭代次数 = 10000;
        private const int 最多账号 = 16;

        private readonly _Ini ini = new _Ini("Ttyping.ty");
        private readonly List<LocalAccount> 列表 = new List<LocalAccount>();

        public string DeviceId { get; private set; }
        public IList<LocalAccount> Accounts { get { return 列表; } }

        public LocalAccountStore()
        {
            DeviceId = ini.IniReadValue(节名, 键设备, "");
            if (string.IsNullOrEmpty(DeviceId))
            {
                DeviceId = Guid.NewGuid().ToString("N");
                ini.IniWriteValue(节名, 键设备, DeviceId);
            }

            string 串 = ini.IniReadValue(节名, 键账号, "");
            if (string.IsNullOrEmpty(串)) return;
            foreach (string 条 in 串.Split(','))
            {
                if (string.IsNullOrEmpty(条)) continue;
                string[] p = 条.Split('|');
                if (p.Length != 4) continue;
                列表.Add(new LocalAccount { Name = p[0], Id = p[1], Salt = p[2], Hash = p[3] });
            }
        }

        private void 保存()
        {
            StringBuilder sb = new StringBuilder();
            foreach (LocalAccount a in 列表)
            {
                if (sb.Length > 0) sb.Append(',');
                sb.Append(a.Name).Append('|').Append(a.Id).Append('|').Append(a.Salt).Append('|').Append(a.Hash);
            }
            ini.IniWriteValue(节名, 键账号, sb.ToString());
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
                Hash = Convert.ToBase64String(hash)
            };
            列表.Add(新);
            保存();
            return 新;
        }

        /// <summary>
        /// 删除本地账号：只移除 ini 里的账号条目，不触碰成绩数据。
        /// P0b 之后 practice.account_id 是写入瞬间的 GUID 字符串快照，账号消失后
        /// 历史行仍可查；同名新建会拿到新 GUID，不会「继承」旧成绩。
        /// 调用方负责二次确认，这里再校验一次密码以防误用；同时清掉可能指向
        /// 已删账号的「上次账号」启动指针，避免 ini 里留下幽灵账号。
        /// </summary>
        public void 删除(LocalAccount a, string 密码)
        {
            if (a == null) throw new ArgumentException("请先选择要删除的账号。");
            if (!校验(a, 密码)) throw new ArgumentException("密码不正确，无法删除该账号。");
            if (!列表.Remove(a)) throw new ArgumentException("该账号不在本机账号列表中。");
            if (读上次账号() == a.Id) 写上次账号(访客Id);
            保存();
        }
    }
}
