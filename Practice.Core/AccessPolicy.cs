using System;

namespace TypingPractice.Core
{
    /// <summary>
    /// 角色名用字符串常量而不是整数枚举：服务端、MAUI 或其它语言读同一个库时
    /// 不需要对照表，也不会因为枚举顺序调整而错位。
    /// </summary>
    public static class Roles
    {
        public const string Guest = "guest";
        public const string User = "user";
        public const string Admin = "admin";
    }

    public enum ResourceKind
    {
        Account,
        PracticeRecord,
        AuditLog,
        Export
    }

    /// <summary>成绩没有「改数值」的合法入口，Update 只对账号数据有意义。</summary>
    public enum Operation
    {
        Create,
        Read,
        Update,
        Delete,
        Restore,
        Purge,
        Export,
        Grant
    }

    /// <summary>查询可见范围，供平台层生成 PracticeQuery；UI 不自己拼过滤条件。</summary>
    public enum VisibleScope
    {
        Own,
        Guest,
        All
    }

    /// <summary>
    /// 当前主体，由平台层会话填充。Core 不认识「登录」「窗体」「数据库」。
    /// MustChangePassword 对应 09:09 定稿的「初始 admin 强制改密」。
    /// </summary>
    public sealed class Principal
    {
        public string AccountId { get; set; }
        public string DisplayName { get; set; }
        public string Role { get; set; }
        public bool MustChangePassword { get; set; }

        public bool IsGuest { get { return Role == Roles.Guest || AccountId == Roles.Guest; } }
        public bool IsAdmin { get { return Role == Roles.Admin; } }

        public static Principal Guest()
        {
            return new Principal { AccountId = Roles.Guest, DisplayName = "访客", Role = Roles.Guest };
        }
    }

    public sealed class Decision
    {
        public bool Allowed { get; private set; }
        public bool RequiresReauth { get; private set; }
        public string Reason { get; private set; }

        public static Decision Allow(string reason)
        {
            return new Decision { Allowed = true, RequiresReauth = false, Reason = reason };
        }

        public static Decision AllowWithReauth(string reason)
        {
            return new Decision { Allowed = true, RequiresReauth = true, Reason = reason };
        }

        public static Decision Deny(string reason)
        {
            return new Decision { Allowed = false, RequiresReauth = false, Reason = reason };
        }
    }

    /// <summary>
    /// 09:03 / 09:09 定稿的权限矩阵。纯逻辑，零 WinForms / SQLite / 网络类型。
    /// 注意：本地权限只是自律边界，能直接改 ini 或 db 的人不受此约束。
    /// </summary>
    public static class AccessPolicy
    {
        /// <summary>决定查询条件里 account_id 怎么填，避免 UI 自己拼过滤。</summary>
        public static VisibleScope ScopeOf(Principal actor)
        {
            if (actor == null) return VisibleScope.Guest;
            if (actor.IsAdmin) return VisibleScope.All;
            if (actor.IsGuest) return VisibleScope.Guest;
            return VisibleScope.Own;
        }

        /// <summary>
        /// ownerAccountId 是被操作对象的归属账号（成绩行写的是 GUID 快照）。
        /// targetIsAdmin / targetIsLastAdmin 由平台层数出来后传入，Core 不查存储。
        /// </summary>
        public static Decision Check(Principal actor, ResourceKind resource, Operation op,
            string ownerAccountId, bool targetIsAdmin, bool targetIsLastAdmin)
        {
            if (actor == null) actor = Principal.Guest();
            string owner = string.IsNullOrEmpty(ownerAccountId) ? Roles.Guest : ownerAccountId;

            // 初始 admin 未改密：放行「写成绩」（不能阻断跟打）与「改自己密码」，其余先拦。
            if (actor.MustChangePassword
                && !IsPasswordChange(actor, resource, op, owner)
                && !(resource == ResourceKind.PracticeRecord && op == Operation.Create))
            {
                return Decision.Deny("请先修改初始密码。");
            }

            switch (resource)
            {
                case ResourceKind.PracticeRecord:
                    return CheckPractice(actor, op, owner);
                case ResourceKind.Account:
                    return CheckAccount(actor, op, owner, targetIsAdmin, targetIsLastAdmin);
                case ResourceKind.AuditLog:
                    return (actor.IsAdmin && op == Operation.Read)
                        ? Decision.Allow("仅管理员可查看审计日志。")
                        : Decision.Deny("审计日志为 append-only，仅管理员可读。");
                case ResourceKind.Export:
                    return actor.IsAdmin
                        ? Decision.AllowWithReauth("全量导出需重新输入密码。")
                        : Decision.Allow("只能导出自己可见范围内的成绩。");
                default:
                    return Decision.Deny("未知客体。");
            }
        }

        private static bool IsPasswordChange(Principal actor, ResourceKind resource, Operation op, string owner)
        {
            return resource == ResourceKind.Account && op == Operation.Update && owner == actor.AccountId;
        }

        private static Decision CheckPractice(Principal actor, Operation op, string owner)
        {
            switch (op)
            {
                case Operation.Create:
                    // 跟打主流程优先：任何主体产生的成绩都要能落盘，权限只管「看到什么、能删什么」。
                    return Decision.Allow("成绩写入不受权限阻断。");
                case Operation.Update:
                    return Decision.Deny("成绩不可变：纠错请软删该段后重打。");
                case Operation.Purge:
                    return Decision.Deny("不做物理抹除，delete_state=2 的行永久保留。");
                case Operation.Read:
                case Operation.Export:
                    if (actor.IsAdmin) return Decision.Allow("管理员可查看全部成绩，含孤儿段。");
                    if (actor.IsGuest)
                        return owner == Roles.Guest
                            ? Decision.Allow("访客只能查看 guest 段。")
                            : Decision.Deny("访客不能查看具名账号的成绩。");
                    return owner == actor.AccountId
                        ? Decision.Allow("只能查看自己的成绩。")
                        : Decision.Deny("不能查看他人成绩。");
                case Operation.Delete:
                    if (actor.IsAdmin) return Decision.AllowWithReauth("删除任意段需重新输入密码。");
                    if (actor.IsGuest) return Decision.Deny("访客不能删除成绩。");
                    return owner == actor.AccountId
                        ? Decision.AllowWithReauth("删除自己的段需重新输入密码。")
                        : Decision.Deny("不能删除他人成绩。");
                case Operation.Restore:
                    return actor.IsAdmin
                        ? Decision.AllowWithReauth("恢复软删记录需重新输入密码。")
                        : Decision.Deny("只有管理员可恢复已软删记录。");
                default:
                    return Decision.Deny("成绩不支持该操作。");
            }
        }

        private static Decision CheckAccount(Principal actor, Operation op, string owner,
            bool targetIsAdmin, bool targetIsLastAdmin)
        {
            bool self = owner == actor.AccountId;
            switch (op)
            {
                case Operation.Create:
                    return Decision.Allow("访客与普通用户均可自建账号，新账号固定为 user。");
                case Operation.Read:
                    if (actor.IsAdmin || self) return Decision.Allow("账号列表不显示密码哈希。");
                    if (actor.IsGuest && owner == Roles.Guest) return Decision.Allow("访客没有账号条目。");
                    return Decision.Deny("不能查看他人账号。");
                case Operation.Update:
                    if (self || actor.IsAdmin)
                        return Decision.AllowWithReauth("改名 / 改密 / 重置密码需重新输入密码。");
                    return Decision.Deny("不能修改他人账号。");
                case Operation.Delete:
                    // 09:09 定稿：UI 层禁止删除最后一个 admin，这里作为策略兜底再挡一次。
                    if (targetIsLastAdmin && targetIsAdmin)
                        return Decision.Deny("不能删除最后一个管理员。");
                    if (actor.IsGuest) return Decision.Deny("访客不能删除账号。");
                    if (self || actor.IsAdmin)
                        return Decision.AllowWithReauth("删除账号需重新输入密码，成绩不级联删除。");
                    return Decision.Deny("不能删除他人账号。");
                case Operation.Grant:
                    if (!actor.IsAdmin) return Decision.Deny("只有管理员可以变更角色。");
                    if (targetIsLastAdmin && targetIsAdmin)
                        return Decision.Deny("不能降权最后一个管理员。");
                    return Decision.AllowWithReauth("变更角色需重新输入密码。");
                default:
                    return Decision.Deny("账号不支持该操作。");
            }
        }
    }
}
