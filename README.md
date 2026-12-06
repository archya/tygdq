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
- 新增全局热键 **Alt+B**：对照区背景在黑色（与黑色正文同色，隐藏尚未输入的原文，便于默写）与切换前的颜色之间来回切换；已输入部分仍保留打对/打错标记。
- 设置窗口颜色对话框的「自定义颜色」保存到 `Ttyping.ty` 的 `[外观] 自定义颜色`，重开设置窗口后不再被清空。
- 补全「帮助 → 快捷键列表」：从原来只列 F3/F4/F5，扩为覆盖 F1~F9、Alt 组合、Ctrl 组合与切换键的完整说明表，并按「跟打与设置 / 载文与文章处理 / 发文与成绩 / 窗口与切换」分成 4 个二级子菜单；对照区启动提示也指向该表。新增条目仅作说明，不注册快捷键、不改变原有按键处理。
- 新增「菜单 → 本地账号」：可新建本地账号、登录 / 切换 / 退出登录，并在登录窗口内删除账号（需该账号密码 + 二次确认）；账号名与加盐 PBKDF2 密码哈希存 `Ttyping.ty` 的 `[本地账号]`，不强制登录，未登录时成绩归属 `guest`，启动流程与跟打手感不变。

### 全局热键

原有 F3/F4/F6 等热键不变，新增：

| 热键 | 功能 |
| --- | --- |
| Alt+B | 默写模式：对照区背景在黑色与上一色之间切换 |

由于对照区在初始化时给全文设过字符级背景色，切换时只处理「尚未输入」的那一段；回改与重打时的重置着色会跟随当前背景色，避免把浅色底刷回来。

## 练习成绩持久化（分阶段）

目标是把每次练习的成绩存入本地 SQLite，同时为将来迁移到 Linux / 安卓或转成网络服务客户端留好边界。

- **`Practice.Core/` 是共享源码目录，不是类库**：`PracticeRecord`（纯 POCO）与 `IPracticeStore`（端口接口）经 csproj 的 `<Compile Include=".."><Link>` 链进本工程；将来 MAUI / Avalonia 工程链接同一批 `.cs` 即可，代码零改动。Core 不引用 WinForms、SQLite 或任何网络类型。新增源码文件需同步更新 csproj 的 `<Compile Include>`。
- **本地优先**：跟打与计分仍全部在本机完成，成绩先落本地库、再考虑同步；离线可用，输入延迟不受网络影响。「只识别物理键盘」属于后续输入采集层的约束，当前不改动按键路径。
- **三层身份**：`account_id`（本地登录产生的逻辑用户）、`device_id`（每安装一份的 GUID，存 ini）、`client_id`（每条练习一个 GUID，同步幂等键）。三者互不替代；内核只消费 `account_id` 字符串，不认识「登录」概念。
- **UTC 口径**：存 `finished_at_utc` + `tz_offset_minutes`，`stat_date` 由 UTC 加偏移还原为客户端本地日历日，跨零点按完成时刻归属。
- **outbox 预留**：`sync_state / remote_id / retry_count / synced_at_utc` 现在就建列，P0 不实现同步，将来服务端按 `client_id` 去重。

当前完成 **P0a（本地账号 + Core 骨架）**：账号存 ini、访客 `guest`、菜单切换，登录窗口内可删除账号；成绩表尚未接入。P0b 再引 SQLite 依赖、建表、在结算处写入。

删除账号只移除 `Ttyping.ty` 的账号条目与可能指向它的 `上次账号` 指针；若删的是当前登录账号，会话立即退回访客。**不级联删除成绩**：P0b 之后 `practice.account_id` 是写入瞬间的 GUID 字符串快照，账号消失后历史行仍可查，同名新建账号会拿到新 GUID，不会继承旧成绩。

注意：现有 `[记录]` / `[今日跟打]` 累计量仍是**全机合计**，不按账号拆分；SQLite 明细按 `account_id` 区分。启用前的历史累计无法回填为逐段明细。`Ttyping.db`（P0b 起生成）与 `Ttyping.ty` 一样是本地个人数据，可能含成绩全文里的 QQ 号 / 群名，不提交到仓库。

## 编译

- 目标框架 .NET Framework 4.6.1，需要 VS2022 BuildTools（或 VS18 Community）的 MSBuild。
- 引用程序集位于 `refasm/build/.NETFramework/v4.6.1/`，来自官方 `Microsoft.NETFramework.ReferenceAssemblies.net461` 包。
- 在项目根目录运行 `build.bat`，产物输出到 `build_out/`；可传第 1 参数指定其它输出目录（旧 exe 被进程占用时使用）。
- 运行时数据（`Ttyping.ty`、`Resources`、`pic`）由脚本从 `Release/` 复制到输出目录。

## 说明

添雨跟打器开发于 2012 年，是原作者的第一个完整程序。

## LICENSE

[Apache License Version 2.0](LICENSE)
