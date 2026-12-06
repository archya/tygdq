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

### 全局热键

原有 F3/F4/F6 等热键不变，新增：

| 热键 | 功能 |
| --- | --- |
| Alt+B | 默写模式：对照区背景在黑色与上一色之间切换 |

由于对照区在初始化时给全文设过字符级背景色，切换时只处理「尚未输入」的那一段；回改与重打时的重置着色会跟随当前背景色，避免把浅色底刷回来。

## 编译

- 目标框架 .NET Framework 4.6.1，需要 VS2022 BuildTools（或 VS18 Community）的 MSBuild。
- 引用程序集位于 `refasm/build/.NETFramework/v4.6.1/`，来自官方 `Microsoft.NETFramework.ReferenceAssemblies.net461` 包。
- 在项目根目录运行 `build.bat`，产物输出到 `build_out/`；可传第 1 参数指定其它输出目录（旧 exe 被进程占用时使用）。
- 运行时数据（`Ttyping.ty`、`Resources`、`pic`）由脚本从 `Release/` 复制到输出目录。

## 说明

添雨跟打器开发于 2012 年，是原作者的第一个完整程序。

## LICENSE

[Apache License Version 2.0](LICENSE)
