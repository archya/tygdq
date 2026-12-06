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
        IReadOnlyList<PracticeRecord> Query(PracticeQuery query);
    }
}
