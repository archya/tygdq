using TypingPractice.Core;
using WindowsFormsApplication2.本地账号;

namespace WindowsFormsApplication2.练习成绩
{
    /// <summary>
    /// P0.5 第 5 步：把 Core 的可见范围翻译成平台层查询条件。
    /// UI 不自己拼 account_id：访客强制 guest、普通用户强制自己的 GUID，
    /// 管理员可看全部、也可显式缩小到某个账号。
    /// 「成绩 U 禁止」由 IPracticeStore 没有 Update 方法天然保证，不再加形式主义检查。
    /// </summary>
    public static class PracticeQueryPolicy
    {
        /// <summary>
        /// 过滤参数里除 AccountId 以外的条件原样保留；AccountId 一律由策略覆盖，
        /// 只有管理员（VisibleScope.All）才允许显式指定 account_id 缩小范围。
        /// </summary>
        public static PracticeQuery 生成(PracticeQuery 过滤)
        {
            PracticeQuery q = new PracticeQuery();
            if (过滤 != null)
            {
                q.FromStatDate = 过滤.FromStatDate;
                q.ToStatDate = 过滤.ToStatDate;
                q.Limit = 过滤.Limit;
                q.Offset = 过滤.Offset;
                q.IncludeDeleted = 过滤.IncludeDeleted;
            }

            VisibleScope scope = AccessPolicy.ScopeOf(LocalAccountSession.当前主体());
            if (scope == VisibleScope.Guest)
                q.AccountId = LocalAccountStore.访客Id;
            else if (scope == VisibleScope.Own)
                q.AccountId = LocalAccountSession.CurrentAccountId;
            else if (过滤 != null)
                q.AccountId = 过滤.AccountId;
            return q;
        }
    }
}
