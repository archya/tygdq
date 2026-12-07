using System.Collections.Generic;

namespace TypingPractice.Core
{
    /// <summary>
    /// 成绩存储端口。实现可以换成本地 SQLite、内存或远端 HTTP；
    /// 接口签名里不得出现 DbConnection、HttpClient、IntPtr 等平台类型。
    /// </summary>
    public interface IPracticeStore
    {
        void Append(PracticeRecord record);

        /// <summary>
        /// 默认只返回未逻辑删除的记录（delete_state &lt; 2）。
        /// P0.5 第 5 步：PracticeQuery 带 Offset 分页与 IncludeDeleted；
        /// account_id 过滤由平台层按 AccessPolicy.ScopeOf 生成，UI 不自己拼。
        /// </summary>
        IReadOnlyList<PracticeRecord> Query(PracticeQuery query);

        // 删除确认的状态迁移：0 → 1（发起，等待跨会话二次确认）→ 2（确认删除）；
        // 1 → 0 由 CancelDelete 撤销。P1-2：reason 只放删除缘由摘要，
        // 绝不传成绩正文或密码；Core 接口签名里仍然只有字符串。
        void RequestDelete(string clientId, string operatorAccountId, string reason);
        void ConfirmDelete(string clientId, string confirmedAtUtc);
        void CancelDelete(string clientId);

        // P1-3：2 → 0 直接恢复为「正常」，并清空四个删除列。
        // 只迁移 delete_state，不改任何成绩数值 —— 与「成绩 U 一律禁止」的定稿不冲突：
        // 纠错仍然是软删 + 重打，恢复只是撤销一次删除决定，不是修改成绩。
        void Restore(string clientId);
    }
}
