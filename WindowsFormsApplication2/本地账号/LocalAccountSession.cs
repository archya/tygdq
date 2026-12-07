using TypingPractice.Core;

namespace WindowsFormsApplication2.本地账号
{
    /// <summary>
    /// 当前会话身份。启动时静默恢复上次登录，不弹窗、不阻断跟打；
    /// 内核只消费 AccountId 字符串，不认识「登录」这个概念。
    /// P0.5 第 2 步：账号改由 SQLite 读取，数据库异常时退回访客，不阻断启动。
    /// P0.5 第 4 步：启动时执行管理员引导；仅在创建初始 admin 时弹出一次强制设密框。
    /// P0.5 第 5 步：向平台层查询策略暴露 Core 的纯逻辑主体。
    /// P0.5 第 6 步：会话切换统一写审计，actor 用切换前的身份快照。
    /// </summary>
    public static class LocalAccountSession
    {
        private static LocalAccountStore store;
        private static bool 需要设置初始密码;

        public static LocalAccountStore Store { get { return store; } }
        public static string CurrentAccountId { get; private set; }
        public static string CurrentDisplayName { get; private set; }
        public static string DeviceId { get { return store == null ? "" : store.DeviceId; } }
        public static bool IsGuest { get { return CurrentAccountId == LocalAccountStore.访客Id; } }

        /// <summary>
        /// P0.5 第 5 步：把平台层会话翻译成 Core 主体，供 AccessPolicy.ScopeOf()
        /// 与 PracticeQueryPolicy 使用；store 不可用时就是访客。
        /// 这里不传「已验证账号」，因此不含删除操作的 step-up 语义。
        /// </summary>
        public static Principal 当前主体()
        {
            return store == null ? Principal.Guest() : store.当前主体();
        }

        public static void Initialize()
        {
            需要设置初始密码 = false;
            try
            {
                store = new LocalAccountStore();
                store.管理员引导();
                需要设置初始密码 = store.NeedSetPassword;
                LocalAccount 恢复 = store.按Id查找(store.读上次账号());
                // 手改 ini 指针也不能绕过初始 admin 的强制改密；设为(null) 会把指针清成 guest。
                if (恢复 != null && 恢复.MustChangePassword) 恢复 = null;
                // 启动静默恢复不记审计：append-only 表不该被每次启动刷屏。
                设为(恢复, false);
            }
            catch
            {
                store = null;
                需要设置初始密码 = false;
                CurrentAccountId = LocalAccountStore.访客Id;
                CurrentDisplayName = "访客";
            }
        }

        /// <summary>
        /// 启动弹框的唯一例外：只在 bootstrap 创建初始 admin 时发生一次。
        /// 必须在 EnableVisualStyles / SetCompatibleTextRenderingDefault 之后调用。
        /// 设密框不可取消；强杀进程后 must_change_password 仍在，下次启动继续弹。
        /// </summary>
        public static void 执行启动设密()
        {
            if (!需要设置初始密码 || store == null || store.PendingAccount == null) return;
            using (SetPasswordForm f = new SetPasswordForm(store, store.PendingAccount))
                f.ShowDialog();
            需要设置初始密码 = false;
        }

        public static void 登录(LocalAccount a)
        {
            设为(a, true);
        }

        public static void 切到访客()
        {
            设为(null, true);
        }

        /// <summary>
        /// P0.5 第 6 步：认证失败等 denied 事件的统一入口。
        /// actor 取当前会话（此时尚未切换），detail 由调用方给出，绝不记录密码明文。
        /// </summary>
        public static void 写拒绝审计(string action, string targetId, string detail)
        {
            if (store == null) return;
            store.写审计事件(action, "local_account", targetId, detail, "denied",
                string.IsNullOrEmpty(CurrentAccountId) ? LocalAccountStore.访客Id : CurrentAccountId,
                string.IsNullOrEmpty(CurrentDisplayName) ? "访客" : CurrentDisplayName);
        }

        /// <summary>
        /// 冲突② 的落点：审计的 actor 必须是「切换前」的身份快照。
        /// 旧身份在改会话之前先取出来，登录由 guest 发起、切换由旧账号发起、
        /// 登出由被登出的账号发起；actor 绝不能变成切换后的新账号。
        /// 会话没变（如已是访客再点访客继续）不记，避免无意义留痕。
        /// </summary>
        private static void 设为(LocalAccount a, bool 记审计)
        {
            string 旧Id = string.IsNullOrEmpty(CurrentAccountId) ? LocalAccountStore.访客Id : CurrentAccountId;
            string 旧名 = string.IsNullOrEmpty(CurrentDisplayName) ? "访客" : CurrentDisplayName;
            string 新Id = a == null ? LocalAccountStore.访客Id : a.Id;
            string 新名 = a == null ? "访客" : a.Name;

            bool 变化 = 旧Id != 新Id;
            CurrentAccountId = 新Id;
            CurrentDisplayName = 新名;

            if (记审计 && store != null && 变化)
            {
                string action = a == null ? "account_logout"
                    : (旧Id == LocalAccountStore.访客Id ? "account_login" : "account_switch");
                store.写审计事件(action, "local_account", 新Id,
                    "会话：" + 旧名 + " → " + 新名, "ok", 旧Id, 旧名);
            }

            if (store != null) store.写上次账号(CurrentAccountId);
        }
    }
}
