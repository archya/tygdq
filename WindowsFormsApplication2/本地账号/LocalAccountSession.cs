namespace WindowsFormsApplication2.本地账号
{
    /// <summary>
    /// 当前会话身份。启动时静默恢复上次登录，不弹窗、不阻断跟打；
    /// 内核只消费 AccountId 字符串，不认识「登录」这个概念。
    /// P0.5 第 2 步：账号改由 SQLite 读取，数据库异常时退回访客，不阻断启动。
    /// </summary>
    public static class LocalAccountSession
    {
        private static LocalAccountStore store;

        public static LocalAccountStore Store { get { return store; } }
        public static string CurrentAccountId { get; private set; }
        public static string CurrentDisplayName { get; private set; }
        public static string DeviceId { get { return store == null ? "" : store.DeviceId; } }
        public static bool IsGuest { get { return CurrentAccountId == LocalAccountStore.访客Id; } }

        public static void Initialize()
        {
            try
            {
                store = new LocalAccountStore();
                设为(store.按Id查找(store.读上次账号()));
            }
            catch
            {
                store = null;
                CurrentAccountId = LocalAccountStore.访客Id;
                CurrentDisplayName = "访客";
            }
        }

        public static void 登录(LocalAccount a)
        {
            设为(a);
        }

        public static void 切到访客()
        {
            设为(null);
        }

        private static void 设为(LocalAccount a)
        {
            CurrentAccountId = a == null ? LocalAccountStore.访客Id : a.Id;
            CurrentDisplayName = a == null ? "访客" : a.Name;
            if (store != null) store.写上次账号(CurrentAccountId);
        }
    }
}
