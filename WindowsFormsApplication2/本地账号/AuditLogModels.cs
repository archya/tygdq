using System.Collections.Generic;

namespace WindowsFormsApplication2.本地账号
{
    /// <summary>
    /// P1-6 审计查看的查询条件。纯 POCO：不含 SQL、不含 WinForms / SQLite 类型。
    /// 所有可空字段为 null 时表示「不过滤」，由 SqliteAccountStore 的固定参数化 SQL 处理。
    /// </summary>
    public sealed class AuditLogQuery
    {
        public int Limit { get; set; }
        public int Offset { get; set; }
        public string Action { get; set; }
        public string Result { get; set; }
        public string ActorAccountId { get; set; }
        /// <summary>UTC ISO 字符串下界；occurred_at_utc >= @from，按字典序比较即可。</summary>
        public string FromUtc { get; set; }
        /// <summary>详情 / 动作 / 目标 ID 的包含匹配；调用方负责转义 LIKE 通配符。</summary>
        public string Keyword { get; set; }
    }

    /// <summary>审计里的操作者快照：账号被删除后历史 actor 仍要能筛出来，所以不回查账号表。</summary>
    public sealed class AuditLogActor
    {
        public string Id { get; set; }
        public string Name { get; set; }
    }

    /// <summary>一页审计记录。只取展示需要的列，绝不取 salt / hash / 成绩原文。</summary>
    public sealed class AuditLogRow
    {
        public string EventId { get; set; }
        public string OccurredAtUtc { get; set; }
        public string ActorAccountId { get; set; }
        public string ActorDisplayName { get; set; }
        public string Action { get; set; }
        public string TargetType { get; set; }
        public string TargetId { get; set; }
        public string Detail { get; set; }
        public string Result { get; set; }
        public string AppVersion { get; set; }
    }

    /// <summary>查询结果：总数 + 当前页 + 下拉过滤项（都来自 audit_log 自身）。</summary>
    public sealed class AuditLogPage
    {
        public int Total { get; set; }
        public IList<AuditLogRow> Rows { get; set; }
        public IList<string> Actions { get; set; }
        public IList<AuditLogActor> Actors { get; set; }

        public AuditLogPage()
        {
            Rows = new List<AuditLogRow>();
            Actions = new List<string>();
            Actors = new List<AuditLogActor>();
        }
    }
}
