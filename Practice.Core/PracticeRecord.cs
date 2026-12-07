using System;
using System.Collections.Generic;

namespace TypingPractice.Core
{
    /// <summary>
    /// 一段跟打练习的完整快照。纯数据，不含任何 WinForms、SQLite 或网络类型，
    /// 供当前 WinForms 工程与将来的 MAUI / Avalonia 工程以「共享源码」方式链接。
    /// </summary>
    public sealed class PracticeRecord
    {
        public string ClientId { get; set; }
        public string DeviceId { get; set; }
        public string AccountId { get; set; }
        public string AccountDisplayName { get; set; }

        public string StartedAtUtc { get; set; }
        public string FinishedAtUtc { get; set; }
        public int TzOffsetMinutes { get; set; }
        public string StatDate { get; set; }

        public string ArticleTitle { get; set; }
        public string ArticleKey { get; set; }
        public string SegmentNo { get; set; }
        public string GroupName { get; set; }
        public bool IsRetype { get; set; }

        public double? Speed { get; set; }
        public double? KeystrokeRate { get; set; }
        public double? CodeLength { get; set; }
        public int? CharCount { get; set; }
        public int? Keystrokes { get; set; }
        public int? Backspaces { get; set; }
        public int? Corrections { get; set; }
        public int? Errors { get; set; }
        public string ErrorChars { get; set; }
        public double? DurationSec { get; set; }
        public int? TypedWords { get; set; }
        public int? EnterCount { get; set; }

        public string RawGoal { get; set; }
        public int? IniTotalAtFinish { get; set; }
        public string AppVersion { get; set; }

        public int SyncState { get; set; }
        public string RemoteId { get; set; }
        public int RetryCount { get; set; }
        public string SyncedAtUtc { get; set; }
        public string DetailJson { get; set; }

        // 两阶段软删除：0 正常 / 1 待确认 / 2 已逻辑删除。
        // 不做物理 DELETE，可按 ClientId 恢复；Query 默认只返回 delete_state < 2。
        public int DeleteState { get; set; }
        public string DeleteRequestedAtUtc { get; set; }
        public string DeleteConfirmedAtUtc { get; set; }
        public string DeleteOperator { get; set; }
        public string DeleteReason { get; set; }
    }

    /// <summary>
    /// 查询条件。放在 Core 里，接口签名不泄露任何存储实现。
    /// </summary>
    public sealed class PracticeQuery
    {
        public string AccountId { get; set; }
        public string FromStatDate { get; set; }
        public string ToStatDate { get; set; }
        public int Limit { get; set; }

        /// <summary>P0.5 第 5 步：分页偏移。纯整数，接口签名不泄露任何平台类型。</summary>
        public int Offset { get; set; }

        /// <summary>
        /// 默认 false：只看 delete_state &lt; 2；
        /// true 时连已逻辑删除（state=2）的行一起返回，供 P1 回收站 / 审计用。
        /// </summary>
        public bool IncludeDeleted { get; set; }
    }
}
