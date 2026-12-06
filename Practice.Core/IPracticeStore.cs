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

        /// <summary>只返回未逻辑删除的记录（delete_state &lt; 2）。</summary>
        IReadOnlyList<PracticeRecord> Query(PracticeQuery query);

        // 删除确认的状态迁移：0 → 1（发起，等待 UI 二次确认）→ 2（确认删除）；
        // P0b 只预留接口与列，确认框随 P1 的历史成绩窗口一起做。
        void RequestDelete(string clientId, string operatorAccountId);
        void ConfirmDelete(string clientId, string confirmedAtUtc);
        void CancelDelete(string clientId);
    }
}
