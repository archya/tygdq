# 添雨跟打器

![version](https://img.shields.io/badge/version-0.94.18-orange.svg)

本仓库 fork 自 [taliove/tygdq](https://github.com/taliove/tygdq)，用于维护一份可在本机编译运行的版本，并记录日常跟打中修复的问题。原程序由原作者开发于 2012 年。

## 当前版本

v0.94.18

### 修改内容

- 跟打输入栏回车直接换行（原需 Ctrl+回车）；修正回车后多行文段的索引换算、错误标记与 F3 重打。
- 移除输入处理中的 `Application.DoEvents`；速度曲线按 1 秒间隔补采样；修正 F1/F2/F3/F5/F6 热键转发。
- 性能优化：复用位图并用 `using` 释放 GDI；`FWords` 改用 List + HashSet 影子索引；对照区增量着色、输入区增量文本同步。
- 修复跟打区自动换行溢出：`TextBoxEx.SetBoundsCore` 钳住被布局撑宽的输入框（实测 847px → 父容器 602px），右内边距清零。
- 移除 `IWshRuntimeLibrary` COM 引用，改后期绑定创建快捷方式（本机缺 AxImp.exe 也能编译）。
- 新增全局热键 **Alt+B**：对照区背景在黑色（与黑色正文同色，隐藏尚未输入的原文，便于默写）与最近一次的非黑底色之间来回切换；已输入部分仍保留打对/打错标记。后续修复：连续两次把对照区设成黑色时，旧实现会把黑色也当成「上一色」记下来，导致按 Alt+B 两端都是黑、屏幕毫无反应；现在只记忆非黑颜色、按控件实际底色判定，黑色永远不会成为切换目标之一。
- 设置窗口颜色对话框的「自定义颜色」保存到 `Ttyping.ty` 的 `[外观] 自定义颜色`，重开设置窗口后不再被清空。
- 补全「帮助 → 快捷键列表」：从原来只列 F3/F4/F5，扩为覆盖 F1~F9、Alt 组合、Ctrl 组合与切换键的完整说明表，并按「跟打与设置 / 载文与文章处理 / 发文与成绩 / 窗口与切换」分成 4 个二级子菜单；对照区启动提示也指向该表。新增条目仅作说明，不注册快捷键、不改变原有按键处理。
- 新增「菜单 → 本地账号」：可新建本地账号、登录 / 切换 / 退出登录，并在登录窗口内删除账号（需该账号密码 + 二次确认）；账号名与加盐 PBKDF2 密码哈希存 `Ttyping.ty` 的 `[本地账号]`，不强制登录，未登录时成绩归属 `guest`，启动流程与跟打手感不变。
- **P0b 每段成绩落盘**：打完一段写入运行目录 `Ttyping.db` 的 `practice` 单表（39 列），含 UTC 口径、三层身份、outbox 与两阶段软删除列；写入静默隔离，任何异常都不影响跟打主流程。新增界面为零。

### 全局热键

原有 F3/F4/F6 等热键不变，新增：

| 热键 | 功能 |
| --- | --- |
| Alt+B | 默写模式：对照区背景在黑色与最近一次非黑底色之间切换 |

由于对照区在初始化时给全文设过字符级背景色，切换时只处理「尚未输入」的那一段；回改与重打时的重置着色会跟随当前背景色，避免把浅色底刷回来。实现上不用布尔开关（设置窗口会直接改写控件底色，布尔状态会与显示脱节），而是读 `richTextBox1.BackColor`：当前是黑就切回记忆中的非黑色（从未见过非黑时用程序默认浅色 RGB 244,247,252 兜底），当前非黑就先记住它再切黑；重置着色与 `Initialize(2)` 统一走这个实际底色，因此配置色本身是黑色时也不会把黑色刷回来。

## 练习成绩持久化（分阶段）

目标是把每次练习的成绩存入本地 SQLite，同时为将来迁移到 Linux / 安卓或转成网络服务客户端留好边界。

- **`Practice.Core/` 是共享源码目录，不是类库**：`PracticeRecord`（纯 POCO）与 `IPracticeStore`（端口接口）经 csproj 的 `<Compile Include=".."><Link>` 链进本工程；将来 MAUI / Avalonia 工程链接同一批 `.cs` 即可，代码零改动。Core 不引用 WinForms、SQLite 或任何网络类型。新增源码文件需同步更新 csproj 的 `<Compile Include>`。
- **本地优先**：跟打与计分仍全部在本机完成，成绩先落本地库、再考虑同步；离线可用，输入延迟不受网络影响。「只识别物理键盘」属于后续输入采集层的约束，当前不改动按键路径。
- **三层身份**：`account_id`（本地登录产生的逻辑用户）、`device_id`（每安装一份的 GUID，存 ini）、`client_id`（每条练习一个 GUID，同步幂等键）。三者互不替代；内核只消费 `account_id` 字符串，不认识「登录」概念。
- **UTC 口径**：存 `finished_at_utc` + `tz_offset_minutes`，`stat_date` 由 UTC 加偏移还原为客户端本地日历日，跨零点按完成时刻归属。
- **outbox 预留**：`sync_state / remote_id / retry_count / synced_at_utc` 现在就建列，P0 不实现同步，将来服务端按 `client_id` 去重。

当前完成 **P0a + P0b + P0.5**，进入 **P1**：P0a 提供本地账号与 Core 骨架；P0b 引入 SQLite、建 `practice` 单表，并在 `FormType.cs` 结算块里加**一处** `Append` 快照调用 —— 位置选在本段 13 列成绩行刚写完、累计平均行（用 `Glob.Per_*` 算）追加之前，也赶在自动发文模式调 `F3()` 重置全局状态之前。本段数值直接读成绩表末行，**不能取 `Glob.Per_*`**（那是累计平均）。**P0b 零 UI**，历史成绩窗口与删除确认框留到 P1（已在 P1-1 / P1-2 落地）。

### P0.5 用户权限体系（已完成，先于 P1）

三角色 `guest` / `user` / `admin`，无「只读观察者」。`guest` 可查看 `guest` 段、可自建账号；**成绩不可变**（不提供任何改数值的入口，纠错 = 软删该段后重打）；**不做 Purge 物理抹除**，`delete_state=2` 的行永久保留、只由 `Query` 过滤。权限判定放 `Practice.Core/AccessPolicy.cs`（纯逻辑、零平台类型），`IPracticeStore` 继续不认识「登录」；查询条件由策略生成，UI 不自己拼。本地权限只是自律边界，防不住直接改 ini / db 文件。

为此 db 由 1 张表变 3 张表：`practice`（39 列，零改动）、`local_account`（账号 / 角色 / `must_change_password`）、`audit_log`（append-only，只 INSERT，不记密码与成绩原文）。`ini [本地账号]` 退为**只读兼容**，仅保留设备标识、上次账号与一次性迁移来源；迁移在程序启动时自动执行，复用 `_Ini` 读 `Ttyping.ty`（Win32 API 负责本地编码），salt / hash 原样搬、密码不变、角色默认 `user`，用 `PRAGMA user_version` 标记只做一次 —— 即使账号被删光也不会把旧 ini 账号搬回来。**不删除 ini 里的旧条目**，以便运行目录中并存的历史备份 exe 仍能读到账号；但 P0.5 之后账号以 db 为准，旧 exe 的账号改动不再生效。

管理员引导只在首次或迁移后触发：无任何 `admin` 权限用户时，若已有名为 `admin` 但无权限的账号就提升它（**保留原密码、不弹设密框**），否则创建初始密码为用户名 `admin` 的账号并**立刻弹出一次强制设密框**。新密码若仍是初始密码则继续弹（撞库判定用原 salt 重算明文，不能比两个 hash 字符串，因为改密会换新 salt）。设密框不可取消、不可关闭；强杀进程后 `must_change_password` 仍在 db 里，下次启动继续弹。这是启动不弹框原则的唯一例外，且只发生一次。UI 层禁用最后一个 admin 的删除按钮，store 里再用 `AccessPolicy` 兜底拦一次，所以不会出现「删了又自动冒出来」。审计日志在 P1 之前全量接入。

权限收口（第 5 步）：登录窗口的账号栏改为**可选择 + 可手动输入**，下拉列表只列当前主体按 `AccessPolicy` 有权 `Read` 的账号名（访客为空、普通用户只有自己、管理员全部），不再为「认证前账号选择器」显式豁免列出全部账号；列表里没有的账号直接输入名称 + 密码即可登录 —— 这一步是**认证**而非授权，只暴露名称字符串，不把 salt / hash / role 交给 UI，名称必须精确匹配。成绩写入点不插策略检查（`Create` 恒放行，且 `IPracticeStore` 没有 `Update` 方法，「成绩 U 禁止」天然成立）；将来 P1 的历史成绩窗口一律通过 `练习成绩/PracticeQueryPolicy.生成()` 取查询条件，由 `AccessPolicy.ScopeOf()` 决定可见范围，UI 不自己拼 `account_id`。`PracticeQuery` 现在带 `Offset` 分页与 `IncludeDeleted`（默认仍只看 `delete_state<2`，置 true 才连已软删行一起返回），避免 P1 再改接口签名。

审计全量接入（第 6 步）：`audit_log` append-only、只 INSERT，底层写入自带 `try/catch` 静默隔离（审计失败绝不阻断登录或跟打）。事件清单 = 已有的 `account_migrate` / `admin_bootstrap` / `account_create` / `account_delete(_denied)` / `password_change(_rejected)`，加上新增的三类会话事件 `account_login` / `account_switch` / `account_logout`，以及两类 `result=denied` 失败留痕 `login_failed` / `account_delete_password_failed`。**actor 必须是切换前的身份快照**：登录由 guest 发起（actor=guest、target=新账号）、切换由旧账号发起、登出由被登出账号发起；启动静默恢复**不记审计**，避免 append-only 表被每次启动刷屏。审计绝不记录密码明文、哈希或成绩原文；**成绩软删**已在 P1-2 接入（新增 `practice_delete_*` 四类事件），**恢复**已在 P1-3 接入（新增 `practice_restore` / `practice_restore_denied`），**导出**已在 P1-4 接入（新增 `practice_export` / `practice_export_denied`），**角色变更**已在 P1-5 接入（新增 `account_role_change` / `account_role_change_denied`），**审计查看 UI** 已在 P1-6 落地（只读窗口 + 过滤分页，打开 / 翻页 / 筛选均不写审计）；P1 阶段到此收口。

### P1-1 历史成绩窗口（1a / 1b 已交付）

**P1-1a 身份消歧（保留名 + 显示 ID）**：内置访客不是 db 条目而是保留字符串 `guest`，若允许注册同名账号，`account_display_name` 与审计 detail「会话：访客 → guest」会分不清两者；更关键的是 `管理员引导()` 在 0 个 admin 时按 `a.Name == "admin"` 找候选并提升，允许新建同名 `admin` 等于开了一条提权路径。因此 `LocalAccountStore.新建()` 禁用保留名 `guest / admin / 访客 / system`（忽略大小写），**校验只作用于新建，存量同名账号一律不改动、不删用户数据**；管理员引导走内部 `新建核心(..., 允许保留名=true)`，否则 bootstrap 会被自己的规则拦死。身份显示上，菜单「当前」直接带完整 `account_id`（访客标注「内置访客 guest」），登录窗口账号栏旁显示解析到账号的 ID 前缀；P1-1b 的历史成绩窗口会加完整 `account_id` 列来区分同名账号产生的段。

**P1-1b 只读历史成绩窗口（已交付）**：新增纯代码 `练习成绩/HistoryForm.cs`，沿用 `挂载本地账号菜单()` 的模式挂到 `TSMI1.DropDownItems`，不动 Designer；1b 阶段**不放删除按钮**，删除入口由 P1-2 在同一窗口补上。查询一律走 `PracticeQueryPolicy.生成()`：访客强制只看 `guest` 段、普通用户强制只看自己、管理员看全部，**不提供跨账号开关**，逐行再用 `AccessPolicy.Check(Read)` 兜一次。列表带完整 `account_id` 列与「内置访客段 / 具名账号段」标识列 —— 判定看 ID 不看显示名，这是同名账号混淆的最终落点。默认 `IncludeDeleted=false`，`Limit=500 + Offset` 做上一页 / 下一页；`delete_state=1` 仍会查出并标注「待确认删除」，`state=2` 需 `IncludeDeleted=true` 才可见。详情区展示 UTC 与按 `tz_offset_minutes` 还原的本地时间、`account_display_name` 快照（**不回查账号表**）、软删状态与 `client_id`；`raw_goal` 为空时明确标注「原文未刷新」，改展示 `detail_json` 里必定新鲜的 13 列屏幕成绩（列序沿用 `FormType.Designer.cs` 的 序 / 时间 / 段号 / 速度 / 击键 / 码长 / 回改 / 错字 / 键数 / 字数 / 打词 / 用时 / 群）。1b 阶段窗口全程只读，读取失败只在本窗口内提示，不影响跟打主流程。

表结构要点：39 列，`client_id UNIQUE`；速度 / 击键 / 码长等派生值与字数 / 键数 / 用时等原始量双存，口径变化后可用 SQL 重算；`stat_date` 按完成时刻的 UTC 加偏移还原的本地日历日归属；`raw_goal` 存成绩全文（可能含 QQ 号 / 群名），`detail_json` 另存本段 13 列原始文本 —— 因为原程序只在生成发文文本时才刷新 `Glob.theLastGoal`，它不一定属于本段，原始行才是必定新鲜、可回溯的屏幕证据。

### P1-2 两阶段软删除确认框（本步）

**状态机跨会话，不是一次操作里连弹两个框**：`delete_state` 0 正常 → 1 待确认删除 → 2 已逻辑删除，另有 `1 → 0` 撤销。申请只是把行标成「待确认删除」，该段仍会被 `Query` 查出、仍可反悔；之后（可以隔次打开窗口，也可以由管理员代确认）再点「确认删除」才让它从列表消失。这样 `state=1` 是看得见、可审计的中间态，而不是一闪而过的瞬时值。恢复（`2 → 0`）与「显示已逻辑删除记录」开关**本步不做**，留后续增量（已在 P1-3 落地），因此 P1-2 的窗口仍固定 `IncludeDeleted=false`，也没有 `Restore` 接口。

**权限与密码**：申请 / 确认 / 撤销三个动作都先过 `AccessPolicy.Check(Delete)`（admin 全段、user 自己段、guest 禁止；`must_change_password` 的账号除改密与写成绩外一律被拦），按钮按选中行状态动态启用。只有「确认删除」消费 `Decision.RequiresReauth`：用当前登录账号的密码走 `LocalAccountStore.校验()`（原 salt 重算 PBKDF2），验证通过才调 `ConfirmDelete`。申请是可逆的低风险动作，不重复输密码。确认框是纯代码 `练习成绩/DeleteActionForm.cs`：申请模式收可选删除原因（≤100 字），确认模式显示已填原因并收密码；两种模式都**不设 `AcceptButton`**、默认落在「取消」，回车不会误提交。

**存储层**：`IPracticeStore.RequestDelete` 补一个 `string reason` 参数（Core 仍只有字符串、零平台类型），`SqlitePracticeStore` 把 `delete_reason` 写进表；`CancelDelete` 连同 `delete_reason / delete_operator / delete_requested_at_utc / delete_confirmed_at_utc` 一起清空。三个方法都检查 `ExecuteNonQuery()` 影响行数 —— `client_id UNIQUE` 正常必为 1，返回 0 说明状态已被别的会话改过（跨会话两阶段天然有竞态），抛异常让窗口提示刷新，避免「点了没反应还以为成功」。确认时间戳沿用 `SqlitePracticeStore.Utc()` 的 `ToString("o")` 口径。操作后按 `client_id` 重新定位选中行。

**审计**：新增 `practice_delete_request / confirm / cancel / denied` 四类，`target_type=practice_record`、`target_id=client_id`，actor 取当前会话（这几个动作都不切换会话）；`detail` 只写段号 / 完成时间 / 原因摘要，**绝不写成绩数值、`raw_goal` 或密码**。权限拒绝、密码验证失败也按 `result=denied` 留痕。底层写审计自带 `try/catch`，失败绝不阻断操作或跟打。

表结构层面：`practice` 仍是 39 列零改动，`delete_state` 0 / 1 / 2 与 `delete_requested_at_utc / delete_confirmed_at_utc / delete_operator / delete_reason` 四列早已建好；`Query` 只返回 `< 2`，不做物理 DELETE。将来做同步时 `delete_state=2` 应发 tombstone 而非成绩正文，否则远端会把已删记录同步回来。软删除不抹除明文：要真正抹掉需物理 DELETE + VACUUM，与「可恢复」二选一。

删账号只移除 `Ttyping.db` 的 `local_account` 条目与 ini 里可能指向它的 `上次账号` 指针；若删的是当前登录账号，会话立即退回访客。**不级联删除成绩**：`practice.account_id` 是写入瞬间的 GUID 字符串快照，账号消失后历史行仍可查，同名新建账号会拿到新 GUID，不会继承旧成绩。

注意：现有 `[记录]` / `[今日跟打]` 累计量仍是**全机合计**，不按账号拆分；SQLite 明细按 `account_id` 区分。启用前的历史累计无法回填为逐段明细。`Ttyping.db`（与 `-wal` / `-shm`）和 `Ttyping.ty` 一样是本地个人数据，可能含成绩全文里的 QQ 号 / 群名，不提交到仓库。数据库走 WAL + `busy_timeout=3000` + 每次写入一条短连接，同目录多个不同名 exe 并存也不会互相卡死。

### P1-3 恢复与「显示已逻辑删除」开关（本步）

**范围**：只做「恢复 + 显示开关」，补齐 P1-2 定稿时明确留的口子；统计 / 导出已在 P1-4 落地，角色变更已在 P1-5 落地，审计查看 UI 已在 P1-6 落地，P1 阶段到此收口。

**显示开关**：`HistoryForm` 顶部新增 `显示已逻辑删除（仅管理员）` 复选框，只有 `Principal.IsAdmin` 为真时可用；切换时把 `offset` 归零，避免换查询集合后落到空页。查询仍走 `PracticeQueryPolicy.生成()`：`IncludeDeleted` 原样透传到 `SqlitePracticeStore.Query`（默认带 `AND delete_state<2`，勾选后省略该条件），而 `AccountId` 仍由 `AccessPolicy.ScopeOf()` 覆盖，逐行再用 `Check(Read)` 兜一次 —— 即使手工传入 `IncludeDeleted=true` 也看不到别人的段。窗口层还把 `IncludeDeleted` 与 `IsAdmin` 相与，双重保险。开关是纯显示动作，不写库、不记审计；非管理员的状态栏会提示「仅管理员可用」。

**恢复 2 → 0**：`IPracticeStore` 新增 `void Restore(string clientId)`（Core 仍零平台类型），`SqlitePracticeStore.Restore` 一条 `UPDATE ... SET delete_state=0` 并把 `delete_requested_at_utc / delete_confirmed_at_utc / delete_operator / delete_reason` 四列全部清空，与 `CancelDelete` 的清法一致；`WHERE client_id=@id AND delete_state=2` 且检查 `ExecuteNonQuery()!=1` 抛「该段状态已变化，请刷新后重试。」防跨会话竞态。**不走 `2 → 1`**：恢复是管理员的最终决定，再经过一次「待确认删除」没有意义，旧原因残留还会污染详情区。恢复只迁移 `delete_state`，不碰任何成绩数值 —— 与「成绩 U 一律禁止」的定稿不冲突，纠错仍然是软删 + 重打。

**按钮与密码**：`state=2` 的行只启用「恢复该段」，三个删除按钮全灰；点击先过 `AccessPolicy.Check(Restore)`（Core 已定稿：仅 admin + `AllowWithReauth`），再弹纯代码 `练习成绩/RestoreActionForm.cs`（显示段概要 + 原删除原因 + 当前管理员密码，与 P1-2 的 `DeleteActionForm` 分开新建，不动已验收的删除链路；同样不设 `AcceptButton`、默认落在「取消」，回车不会误提交），用当前登录账号的 `LocalAccountStore.校验()` 原 salt 重算 PBKDF2 验密。成功后按 `client_id` 重新定位选中行，状态列回到「正常」。

**审计**：新增 `practice_restore`（ok）与 `practice_restore_denied`（无权限 / 无会话 / 密码错），`target_type=practice_record`、`target_id=client_id`，actor 取当前会话；`detail` 复用 P1-2 的 `动作细节()`，只记段号 / 完成时间 / 原删除原因摘要，绝不记成绩数值、`raw_goal` 或密码。底层写审计自带 `try/catch`，失败绝不阻断操作或跟打。

### P1-4 统计与导出（本步）

**范围**：统计窗口 + CSV 导出，共用一次「可见范围全量」读取；不碰软删 / 恢复链路、不改 `AccessPolicy` 判定、不动 Designer。统计计算放 `Practice.Core/PracticeStatistics.cs`（纯计算 POCO，零平台类型，MAUI / Avalonia 可直接复用），文件 IO 与 CSV 序列化留在平台层 `练习成绩/PracticeExport.cs`。

**取全量**：`SqlitePracticeStore.Query` 固定 `ORDER BY id DESC LIMIT @limit OFFSET @offset`（缺省 500），因此 `PracticeExport.取全量()` 循环分页 `Offset += 500` 直到返回不足一页，最多 200 页（10 万段）防止死循环。查询条件一律由 `PracticeQueryPolicy.生成()` 产出（`ScopeOf()` 覆盖 `AccountId`），再逐行用 `AccessPolicy.Check(PracticeRecord, Export)` 兜一次；**固定 `IncludeDeleted=false`**，不受窗口「显示已逻辑删除」开关影响，`state=2` 永不进入统计或 CSV，`state=1` 会查出并在 CSV 里标注删除状态。

**权限**：导出先过 `AccessPolicy.Check(ResourceKind.Export, Operation.Export)` 总门槛 —— admin = `AllowWithReauth`（弹 `练习成绩/ExportActionForm.cs` 验当前管理员密码，仿 P1-2 / P1-3 范式，不设 `AcceptButton`、默认落在取消）、普通用户 / 访客 = `Allow`（免验密，但逐行判定仍限定为自己的段 / guest 段）；`must_change_password` 的主体被总门槛拦下。统计是纯内存展示，**不验密、不记审计**（与 P1-3 显示开关一致）。

**统计口径**：`PracticeStatistics.计算()` 汇总段数 / 总字数 / 总键数 / 总用时 / 总打词 / 总回改 / 总退格 / 总错字 / 重打段数 / 待确认删除段数；速度、击键、码长**按段简单平均**（与屏幕成绩列同口径，不加权）并给出最快 / 最慢；按 `stat_date` 升序分组展示。`练习成绩/StatisticsForm.cs` 为纯代码只读窗口，只做格式化，不写库。

**CSV**：UTF-8 with BOM（Excel 直接打开中文不乱码）、逗号分隔、字段含 `,` / `"` / 回车 / 换行时双引号包裹并把内部 `"` 写成 `""`、行尾 `\r\n`、数字用 `InvariantCulture`。26 个结构化列，含完整 `account_id` / `client_id` / 身份标识 / 删除状态；**不导出 `raw_goal`（实测恒空、可能含 QQ 号 / 群名）与 `detail_json`（JSON 内嵌逗号引号）**。落盘走 `SaveFileDialog`（默认「我的文档」、文件名 `添雨跟打器_成绩_yyyyMMdd_HHmmss.csv`），先在内存拼完整文本再一次 `File.WriteAllText`，写失败不留半成品。CSV 属本地个人数据，请自行保管。

**审计**：新增 `practice_export`（ok）与 `practice_export_denied`（无权限 / 无会话 / 密码错 / 写文件失败），`target_type=practice_export`、`target_id=文件名`，`detail` 只记可见范围、行数、日期跨度、文件名，**绝不记成绩数值、成绩全文、密码或完整路径**；保存对话框取消不记审计。所有异常只在历史成绩窗口状态栏提示，不弹框、不影响跟打。

### P1-5 角色变更（本步）

**范围**：把已定稿的 `Operation.Grant` 判定接上真正的对外 API 与界面，只做 `user ⇄ admin`，**不产生 `role='guest'` 的 db 条目**（`guest` 是内置访客的保留串，不是账号角色；同名账号仍按 `account_id` 物理隔离）。不改 `AccessPolicy` 任何判定，不动 Designer，不碰成绩表。

**与 `删除()` 的关键差别**：删账号沿用 `当前主体(a)` —— 目标账号凭自己的密码做 step-up，才保留「访客也能删自己账号」的既有行为；角色变更若照抄同一个写法，任何用户都能借目标账号绕过「仅 admin」，因此 `变更角色()` 必须取 `LocalAccountSession.当前主体()`。reauth 验的是**当前管理员自己的密码**，不是目标账号密码（与 P1-3 恢复、P1-4 导出一致）；`must_change_password` 的主体被 Core 总门槛拦下。

**存储层**：`SqliteAccountStore.设置角色(id, role)` 一条 `UPDATE local_account SET role=@role, updated_at_utc=@t WHERE account_id=@id`，**只改 2 列**，绝不触碰 `salt / hash / must_change_password / name / account_id`；`ExecuteNonQuery()!=1` 抛「该账号状态已变化，请刷新后重试。」防跨会话删除竞态。成功后同步内存列表里的 `a.Role` 即可 —— `当前主体()` 每次动态读它，**自我降权立即生效**，会话 ID 不需要改。

**界面**：新增纯代码 `本地账号/RoleChangeForm.cs`，挂「菜单 → 本地账号 → 角色变更...（仅管理员）」，`DropDownOpening` 按 `当前主体().IsAdmin` 启用，窗口内再判一次；账号下拉按 `Check(Read)` 过滤、绑定账号对象并显示完整 `account_id`（避免同名混淆），只显示名称 / ID / 角色，不显示 salt / hash。与 P1-2 / P1-3 / P1-4 确认框同范式：**不设 `AcceptButton`、默认落在取消**。「角色无变化」与「降权最后一个管理员」先在 UI 禁用，Core 的 `Check(Grant)` 再兜一次；降权自己允许（Core 只禁最后一个 admin），但提交前额外二次确认并明确提示会失去管理员权限。

**审计**：新增 `account_role_change`（ok）与 `account_role_change_denied`（仅权限拒绝与密码验证失败：无权限 / 无会话 / 最后一个 admin / 管理员密码错），`target_type=local_account`、`target_id=目标 account_id`，actor 取当前会话（不切换会话），`detail` 只记目标账号名与原→新角色，**绝不记密码、哈希或成绩数据**。参数无效、角色无变化、并发状态变化不是权限拒绝，由窗口 / store 直接抛出提示，不写审计；底层写审计自带 `try/catch`，失败绝不阻断账号操作。

### P1-6 审计查看 UI（本步，P1 收口）

**范围**：给已定稿的 `ResourceKind.AuditLog` / `Operation.Read` 判定接上唯一对外读取接口与只读界面；不改 `AccessPolicy`、不动 Designer、不碰成绩表，不提供审计导出 / 修改 / 删除。

**权限双层**：菜单「本地账号 → 审计日志...（仅管理员）」在 `DropDownOpening` 按 `IsAdmin && !MustChangePassword` 启用（与角色变更同一道门槛）；窗口构造函数再调 `AccessPolicy.Check(当前主体(), AuditLog, Read, null, false, false)`，被拒时**不查库**、禁用全部控件、只在状态栏显示原因。打开窗口**不记审计** —— 查看动作不该把 append-only 表刷屏。

**存储层**：`SqliteAccountStore.查询审计(AuditLogQuery)` 是唯一读取入口，返回 `AuditLogPage`（总数 + 当前页 + 动作 / 操作者下拉项）。连接上开 `PRAGMA query_only=ON`，方法内只有 `SELECT`；WHERE 是**一条固定参数化 SQL**，条件为 NULL 即不过滤（动作 / 结果 / 操作者 / UTC 下界 / 详情关键词），关键词 LIKE 先转义 `% _ \` 再拼 `%…%`，杜绝按 UI 输入拼 SQL。排序用 `ORDER BY rowid DESC`（`event_id` 是 GUID，不是写入顺序），`LIMIT @limit OFFSET @offset` 分页，每页 200、上限 500。下拉项取 `audit_log` 自身的 `DISTINCT`，**不回查账号表** —— 审计里的 actor 是快照，账号删除后仍可筛出历史记录。

**界面**：新增纯代码 `本地账号/AuditLogForm.cs` + `AuditLogModels.cs`（POCO）。8 列只读表格（时间按 UTC 还原本地、动作、结果、操作者、目标类型、目标 ID、详情、版本），底部详情区给出完整 `account_id` / `event_id` / UTC 与详情原文；过滤栏支持动作、结果、时间（全部 / 今天 / 近 7 天 / 近 30 天）、操作者、详情包含，另有查询 / 重置 / 上一页 / 下一页 / 刷新。查询异常只在状态栏提示，不弹框、不影响跟打。查询只取审计表 10 列，**绝不读取 salt / hash / 成绩原文**。

**审计**：无新增事件类型 —— 查看、翻页、筛选都是纯读动作，不写 `audit_log`；`audit_log` 仍保持 append-only，只由既有账号 / 成绩 / 导出 / 角色操作写入。

### 长文性能 · 第 1 步：按键链文本快照（A + B，零行为变化）

**现象与归因**：打 1000 字以上长文时「越打越卡」。`TextChanged` 是在 EDIT 处理完 `WM_CHAR` **之后、仍在同一条同步消息栈**里触发的，处理器跑完消息循环才能取下一个按键或 `WM_PAINT`，所以此处每一毫秒都直接变成上屏延迟。原文每键要多次跨 Win32 / RichEdit 边界索取整篇文本、把 `textBoxEx1` 全文从头 `CompareOrdinal` 到尾、并做一次「折行到全文末尾」的布局查询；开销随**已输入字数 n** 线性增长，叠加全文上千个字符格式段后常数还在变大，这就是「越打越卡」而非「一上来就卡」的原因。两个长度变量要分开看：文章长度 N 解释「长文才卡」，已输入字数 n 解释「越打越卡」。

**本轮范围**：只做缓存化与死代码删除，**不改按键路径、不改判定逻辑、不碰 Chart、不碰任何开关，Core / db / Designer 零改动**。7 处等价替换（全在 `跟打部分/FormType.cs`）：

1. 新增 3 个按键链快照字段：`_按键链有效` / `_按键链原文`（`textBoxEx1.Text`，CRLF 空间）/ `_按键链镜像`（仅 `AppendText` 成功后等于控件文本，LF 空间）。
2. `输入光标转比对索引()` 在链内复用 `_按键链原文`，省掉每键 1~2 次全文 getter；链外（载文 / 定时器）仍读控件真实值。
3. `richTextBox2_TextChanged` 的 `TextType` 在链内复用 `_按键链镜像`，并校验 `_按键链镜像.Length == richTextBox2.TextLength` —— 万一 `EM_REPLACESEL` 被拒却仍触发事件，自动回退控件取值，快照永不与控件脱节；全量赋值、载文、重打、独立事件同样读控件真实值。
4. 删除 `int getExend = richTextBox1.GetLineFromCharIndex(TextLen - 1)` —— **定义后从未被使用**，却是长文里每键最贵的一次「折行到全文末尾」布局查询。
5. 错误比对处的两处 `Substring` 改用本函数开头已取的 `TextType` / `TextAlticle`（已核对 `richTextBox2_TextChanged` 段内 **0 处文本赋值**，不会读到过期快照）。
6. 打词统计处的 `richTextBox1.Text.Substring(HisSave[0], iP)` 同样改用 `TextAlticle`。
7. `textBoxEx1_TextChanged` 在写 `richTextBox2` 前建立快照，`try/finally` 保存并恢复旧值（兼容重入），**保证快照绝不泄漏到链外事件**；`AppendText` 失败兜底与全量赋值分支把 `_按键链镜像` 置回 `null`，自动回退控件取值。

**为什么撤回「文末像素高度缓存」**：`GetPositionFromCharIndex(TextLen)` 位于「行号变化才 `BeginInvoke`」的异步委托里，是**每换行一次**而非每键；缓存它收益小，却必须覆盖窗口宽度变化、同长度换文等失效条件才敢保证零行为变化。按小步原则本轮不动，留待实测后单独评估。

**验证**：静态自检核对 7 处替换、`try/finally` 与失效路径、BOM / CRLF、既有文件零删改；离线等价性演练用「原实现 vs 快照实现」对随机操作序列（单字追加 / 粘贴 / 退格 / 中间插入 / 回车 / 连续回车 / 清空 / 重打 / AppendText 失败兜底）逐步比对镜像文本、下游 `TextType` 与光标索引换算结果。

**明确未做（第 2 步及以后）**：`textBoxEx1_TextChanged` 判断「是否纯末尾追加」的 `string.CompareOrdinal(now, 0, old, 0, old.Length)` 仍是 **O(n) 全文比较**，且 `textBoxEx1.Text` / `richTextBox2.Text` 每键各取一次全文（可改长度差 + 尾部校验 / 缓存索引）；`GetLineFromCharIndex(TextLenNow)` 仍是每键一次随 n 增长的布局查询；`Initialize(2)` 之后每字新增 `SelectionBackColor` 段导致的格式段膨胀（B 类常数放大）；`chartSpeed.Update()` 同步强制重绘每秒一次的顿挫（主因 C）；`TextBoxEx` 撤销栈每键存一份整篇文本副本；编码提示 / 分词下划线两个开关相关开销。本轮只消除**下游重复**的全文 getter 与一次到文末的死查询，属零行为变化的第一小步，长文手感改善幅度需实测确认。

### 长文性能 · 第 2 步：对照区全文快照（零行为变化）

**为什么单独做这一处**：`richTextBox2_TextChanged` 里的 `TextAlticle = richTextBox1.Text` 是每键最贵的一次全文取值——对照区 `richTextBox1` 恰是格式段最密集的控件（`Initialize(2)` 给全文设底色后，每键 `_着色.结束()` 往里加字符格式 run，千字段就有上千 run），RichEdit 取全文要按当前布局遍历这些 run 重建字符串，所以不只是 O(n)，常数还随打过的字数变大。用户验收第 1 步后「明显缓解」但仍「前 300 字顺、后面逐渐粘」，形状正对应这一项。

**复用已有快照，不新增缓存字段**：`Glob.TypeText` 的唯一写入点是 `GetInfo()`（`FormType.cs` 的 `Glob.TypeText = richTextBox1.Text`），而 `GetInfo()` 的全部调用点都在换文 / 重打 / 标点替换 / 打开文段 / 测速点「重打当前」等路径上，**按键链内没有任何 `GetInfo()` 调用**；按键链只改字符格式、不改文本。因此它就是天然的对照区全文快照——不用新增字段，也不用给 13 处 `richTextBox1.Text = ...` 写点逐一加失效逻辑（`SpeedCheckPoint` 写回主窗体后也紧跟 `frm.GetInfo()`）。

**改动**：仅 `richTextBox2_TextChanged` 一处，`TextAlticle` 改为读 `Glob.TypeText`，并带 `null` 与 `Glob.TypeText.Length == richTextBox1.TextLength` 双校验；任一不符即回退控件真实取值，任何未预见的换文路径都不会用到过期文本。Core / db / 按键路径 / 着色 / Chart / 开关零改动。

**验证**：静态自检证明 `Glob.TypeText` 唯一写入在 `GetInfo`、按键链内无 `GetInfo` 调用、13 处文本写点均被覆盖、替换仅一处且 BOM / CRLF 保持；离线演练对随机换文 / 着色 / 回改序列比对快照与控件文本逐字一致（含长度不符回退分支）。

**收益边界**：每键跨边界全文取值由 3 次降为 2 次（`textBoxEx1.Text` 输入源、`richTextBox2.Text` 镜像仍各一次）。第 1 步列的「明确未做」其余各项（纯内存 `CompareOrdinal`、每键到当前位置的布局查询、格式段膨胀、Chart 强绘、撤销栈整篇副本）本轮均未动，仍需单独拍板。

### 长文换行 + 编码提示：索引空间错配崩溃修复（非性能改动）

**现象**：开启编码提示（`[程序控制] 编码=True`）后打含换行的长文，约 2000 字时 `查询当前编码ToolStripMenuItem2_Click` 抛 `IndexOutOfRangeException`，点「继续」后每键都弹。

**根因（2018 年原始代码即有，非性能第 1/2 步引入）**：`Glob.TypeTextCount = textBoxEx1.TextLength` 是 CRLF 空间（换行占 2 字符），而唯一消费者 `查询当前编码` 用它索引 `Glob.TypeText`（来自 `richTextBox1.Text`，LF 空间，换行占 1 字符）。文章含换行时前者持续大于后者，越过文末即越界。演练 2000 字 / 29 换行在第 1972 字首次越界，与报告吻合。两个必要条件——编码提示开启 + 文章含换行——解释了为何此前超 2000 字未触发。

**改动（两处）**：`TypeTextCount` 改写 `输入长度转比对长度()`（复用第 1 步的 CRLF→LF 映射，与 `Glob.TypeText` / `Glob.TextLen` 同空间）；`查询当前编码` 加 null / 空串 / 负索引 / 超长兜底（菜单可被用户直接点击）。无换行时新旧计数逐字相等，正常路径零行为变化。

**验证**：静态 9 项（相对备份恰好 2 个 hunk、BOM/CRLF、写入点唯一、兜底齐全）+ 演练 23 条断言 0 FAIL；编译 0 错误（仅原有 5 类警告）；部署 4 项逐字节一致；只读库 diff 434 行 0 差异。

### 性能第 3 步 #1：镜像框全文缓存

**问题**：按键链 `textBoxEx1_TextChanged` 每键仍取 `old = richTextBox2.Text`（镜像框全文，O(n) getter）。

**关键前提**：镜像框全部写点只有 4 处（`FormType.cs` 的 2927/2937/2942/2947），且全在 `textBoxEx1_TextChanged` 函数内——可跨按键缓存，不存在函数外写点失效。

**改动**：仅 `FormType.cs` 三处——新增 `_镜像全文缓存` 字段；`old` 优先读缓存，带 `richTextBox2.TextLength` 校验，任一不符即回退控件真实取值；try 末尾统一把 4 处写点后的文本写回缓存。Core / db / 着色 / Chart / 开关零改动。

**验证**：静态 10 项（恰好 3 个 hunk、写点唯一、BOM/CRLF）+ 演练 21 条断言 0 FAIL（7 seed × 600 步，覆盖 AppendText 被拒、换文全量赋值、外部改动回退）；编译 0 错误（仅原有 5 类警告）；部署 4 项逐字节一致；验收后只读核库 0 FAIL（成绩 30→35 新增 5 段正常、账号/审计零改动）。

**收益边界**：用户验收 1500 字后卡顿仍明显，关闭实时曲线图后有缓解但未消除。说明每键全文字段已不是唯一瓶颈；格式段膨胀、`GetLineFromCharIndex` 布局查询、Chart 强绘、撤销栈整篇副本仍在，需分别拍板。

### 性能第 4 步 #7：Chart 限流（折叠早退 + Points 上限）

**为什么不是 GPU / 全量绘制**：WinForms/.NET 4.6.1 控件绘制走 GDI/GDI+（CPU 软件渲染），DWM 只做桌面合成；换 WPF/SkiaSharp 是重写 UI 层，且解决不了「每秒重绘几百点」。跟打区 / 对照区都是标准 RichEdit，只渲染可视区行，不存在「绘制全部输入内容」——记事本数万字符不卡正是同一机制。真正随内容增长的是**速度曲线**：`Points.AddY()` 无上限累积、`chartSpeed.Update()` 每帧重绘全部点；开关「不显示曲线界面」原先只折叠面板、不停采样，所以「缓解但没消除」。

**改动（只动 `FormType.cs` 的 `曲线采样()`）**：① 曲线界面折叠时（`Glob.isShowSpline=true`）直接早退，完全跳过 AddY + Update，符合「不显示曲线界面」语义；② 新增 `曲线点数上限=300`，超出丢弃最老点，防止 Update 重绘点数无限增长；③ 保留 `上次曲线采样` 更新时间，避免按键链重复补采。

**已否决的候选**：「格式段膨胀」（#5）经离线实测证伪——RichEdit 自动合并相邻同色 run，逐字设同色 1500 字后 run 数恒为 1，跨键扩展选区反而每键重刷整段更慢；撤销栈增量（#6）与全文 getter 先取新旧做 diff 同样 O(n)，无收益。二者均未改码。

**验证**：静态 + 行为 21 断言 0 FAIL（折叠态 0 AddY、1500 点窗口恒 300、折叠→展开首点正确）；编译 0 错误（仅原有 5 类警告），exe 583,680 B 与上一版不同；部署 4 项逐字节一致；只读库 diff 0 行。

**自动验收（替代真人长打）**：`verify/auto_bench.py` 用 SendInput 逐字注入原文对照区字符、独立线程每 20ms 测 UI 线程 `SendMessageTimeout(WM_NULL)` 响应，无需真人手打。2000 字四段 mean 约 8.7–9.1ms、p95 约 14–21ms、四段平坦无随字数增长；方向键 120 次 mean 4.68ms。注入序列跳过 `\r` 只发 `\n`（对齐程序 `maKeyPress` 的回车改写，否则每行多一个空行），自检 1936 字逐字 `first_mismatch=none`。验收后只读核库 0 FAIL（成绩 35 / 账号 2 / 审计 71 均未变，4 项产物一致）。

## 编译

- 目标框架 .NET Framework 4.6.1，需要 VS2022 BuildTools（或 VS18 Community）的 MSBuild。
- 引用程序集位于 `refasm/build/.NETFramework/v4.6.1/`，来自官方 `Microsoft.NETFramework.ReferenceAssemblies.net461` 包。
- 在项目根目录运行 `build.bat`，产物输出到 `build_out/`；可传第 1 参数指定其它输出目录（旧 exe 被进程占用时使用）。
- 运行时数据（`Ttyping.ty`、`Resources`、`pic`）由脚本从 `Release/` 复制到输出目录。
- SQLite 依赖本地化在 `lib/`：`System.Data.SQLite.dll`（AnyCPU）+ `lib/x64`、`lib/x86` 下的 `SQLite.Interop.dll`，取自 NuGet `Stub.System.Data.SQLite.Core.NetFramework` 1.0.118.0 的 net46 版（`System.Data.SQLite.Core` 本身是元包）。工程没有 NuGet 还原链路，csproj 用 `<HintPath>` 显式引用。
- `build.bat` 会把托管 dll 与 `x64/`、`x86/` 两个原生 dll 一起复制到输出目录。**部署时除 exe 外必须同步这 3 个 dll 与 2 个子目录**，否则启动时会报「无法加载 SQLite.Interop.dll」。

## 说明

添雨跟打器开发于 2012 年，是原作者的第一个完整程序。

## LICENSE

[Apache License Version 2.0](LICENSE)
