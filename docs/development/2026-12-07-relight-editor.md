# 2026-12-07 · ReLight 的 Open editor

**结论**　`offline-v0.9.0`（`b84f90d8`）和测试开始时的远端 `main`（`1c0b7976`）均可复现。WinUI 选中了 ReLight 的事件叠加层，着色器自己的编辑窗口仍然关闭。修复点在 WinUI 的 Add-ons 页面。

## 复现条件

1. 使用本机已有的 ReLight Add-on、对应的 `MartysMods_RELIGHT.fx`、Launchpad 和一组配对的颜色及深度图。本次使用 Geo01 样本和单独的测试预设。
2. 在测试预设中启用 Launchpad 和 ReLight（按此顺序），关闭 **Always show addon window when shader is enabled**。用该预设启动新的预览会话，启用全局效果，保持 **Native compatibility controls** 折叠。
3. 切到 **Add-ons**，在 **ImGui compatibility controls** 下点击 ReLight 的 **Open editor**。检查是否出现 **Light Management**。

## 原因与修复

旧快捷按钮只选中原生的 `@event` 叠加层。在两个基线上，窗口都显示 `opening…`，连续三次采样只读到叠加层标记，实际编辑控件数为零。在同一会话触发 FX 的 `SHOW_ADDON_OVERLAY` 布尔按钮后，WinUI 立即显示编辑器。回读确认 `ALWAYS_SHOW_ADDON_OVERLAY` 仍为 false。

现在 WinUI 先选择叠加层、读取该编辑器的控件。如果 ReLight 仍未绘制编辑器，就通过已有的 `press_uniform` 操作触发它公开的 **Open Addon Window** 按钮。Core 在渲染帧处理后释放按钮。WinUI 再读取控件，关闭面板或切换选择会使先前的等待失效。效果未启用、缺少按钮或等待超时会给出错误并允许重试。

## 验证记录

| 构建与设置 | 窗口和运行时读回 |
| --- | --- |
| 0.9.0 发行包，Always show 关 | 点击后停在 `opening…`，事件叠加层没有编辑控件。 |
| 0.9.0 发行包，以 Always show 开启动，再在同一会话关闭 | 读回为 false，但本次点击能打开编辑器，捕获到 19 条记录。复查故障时应从关闭该选项的预设新开会话。 |
| 从 `1c0b7976` 构建，Always show 关 | 相同输入和预设下复现相同行为。 |
| 修复构建，Always show 关 | 出现 Light Management。该样本捕获到 19 条编辑器记录，关闭后为 0，再次打开为 19。切到 Effects 再返回通过。两项布尔值最终均为 false。 |
| 修复构建，Always show 开 | 首次打开、关闭再开和切页返回均通过。Always show 保持 true，一次性按钮回到 false。 |
| 修复构建，ReLight 技术关闭 | WinUI 提示先启用 ReLight 和全局效果，恢复 Open editor 按钮；两项布尔值均为 false。 |

本机使用 .NET SDK 9.0.315、VS 18 的 MSBuild 和已安装的 v143 工具集构建 Release/x64。复现使用本地授权素材，发行包来源记录指向干净的 `b84f90d8`。Core 测试、源代码与接口基线检查、8 项维护测试全部通过。[维护手册](../MAINTENANCE.md)

## 如何复跑

按照上面的条件准备 WinUI 预览，保留展开的效果侧栏和关闭的 ReLight 编辑器。在 **Windows PowerShell** 中，从仓库根目录运行以下命令。若同时打开了多个窗口，从进程列表选择本次测试窗口的 ID。

```powershell
Get-Process OfflineReShadeWinUI | Select-Object Id, MainWindowTitle
.\tests\check_relight_editor.ps1 -AppProcessId <窗口进程ID>
```

脚本通过 WinUI 自动化控件点击 Open editor，等待真正的 Light Management，然后检查切页返回、关闭和重开。用 Always show 关闭和开启的独立预览各运行一次。该检查使用实际窗口和本地插件，适合在具备素材的 Windows 机器上复跑。[回归脚本](../../tests/check_relight_editor.ps1) · [Add-on 接口说明](../ADDON_SERVICES.md)
