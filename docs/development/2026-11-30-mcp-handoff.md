# 2026-11-30 开发交接 · 本地 FX 编辑回归

当日开发结束时，`main` 位于 `1c0b7976`。对外发布的 0.9.0 对应 11 月 18 日的标签 `offline-v0.9.0`（`b84f90d8`）。安装该发行包和从 11 月 30 日主线构建，得到的 MCP 工具集有所不同。[0.9.0 到交接提交的差异](https://github.com/tomTom1010-IEE/Offline_Reshade/compare/offline-v0.9.0...1c0b7976)

| 合入顺序 | 主线变更 |
| --- | --- |
| [PR #2](https://github.com/tomTom1010-IEE/Offline_Reshade/pull/2) | 合入第一次重构分支上的后续工作及 0.9.0 发行提交。 |
| [PR #3](https://github.com/tomTom1010-IEE/Offline_Reshade/pull/3) | 中英文 README 对齐重新设计的窗口。 |
| [PR #4](https://github.com/tomTom1010-IEE/Offline_Reshade/pull/4) | Offline ReShade 采用 AGPL-3.0-only，ReShade 上游代码保留 BSD 许可。 |
| [PR #5](https://github.com/tomTom1010-IEE/Offline_Reshade/pull/5) | `02753175` 以 tomTom1010EEE 署名，同日合入 `main`。 |

Playground 提出的需求是让 agent 修改用户的本地 FX 后，能确认编译情况和像素变化。新工具 `reload_effects` 重载并返回编译报告，`compare_images` 比较两张 PNG，`image_stats` 读取区域统计量。配合渲染与知识笔记，可以记录哪次修改产生了预期结果。[工具参数](../MCP.md) · [操作示例](../AGENT_GUIDE.md)

交接时 Core 测试、FX 编辑 GPU 回归、WinUI 构建和 GitHub CI 均已通过。当时本地检出 `mcp/reload-and-compare`，工作树干净，本地 `main` 落后四个提交。接手时以远端主线和实际工作树为准，后续更改经 PR 合入。[GPU 回归脚本](https://github.com/tomTom1010-IEE/Offline_Reshade/blob/02753175/tests/run_fx_edit_loop.py)

12 月 5 日的 Showcase 属于 Playground 的展示工作。Playground 当时观察到关闭 Always show 后 ReLight 编辑器停在 opening…，随后在开发仓库完成核实。[12 月 7 日验证记录](2026-12-07-relight-editor.md)
