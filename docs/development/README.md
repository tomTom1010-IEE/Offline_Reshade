# Offline ReShade 工程文档

接手当前开发可从[最近一次 ReLight 验证](2026-12-07-relight-editor.md)开始。追溯设计决定时，按下表的开发顺序阅读。表中日期取自工程记录、Git 提交和发行标签。

| 时间 | 开发阶段 | 阅读入口 |
| --- | --- | --- |
| 2026-06-27 至 07-28 | 从静态图像渲染原型到 WinUI 工作区。原生宿主通过命名管道接收命令，随后接入 KK 深度配置、Add-on 控件捕获和原生预览表面。 | [原型提交](https://github.com/tomTom1010-IEE/Offline_Reshade/commit/0d52e3a1) · [Add-on 控件代理](https://github.com/tomTom1010-IEE/Offline_Reshade/commit/d3c1dfb5) |
| 2026-11-02 至 11-03 | 0.8.1 验证输出与深度输入，0.8.2 修整 GPU 预览与恢复，0.8.3 固定上游代码、依赖和接口版本。 | [三步稳定性计划与验证](../STABILITY_PLAN.md) · [维护基线](../MAINTENANCE.md) |
| 2026-11-03 至 11-04 | 第一次重构从交互与架构审查出发，依次处理状态、会话、操作反馈、素材、导出、编辑历史、布局与批处理。执行记录列有各步证据及待用户验收项。 | [交互审查](../UX_IMPROVEMENTS.md) · [架构审查](../ARCHITECTURE_RECOMMENDATIONS.md) · [执行计划](../FIRST_REFACTOR_PLAN.md) · [执行记录](../FIRST_REFACTOR_PROGRESS.md) |
| 2026-11-03 至 11-18 | Add-on 写入确认、Marty 服务、ReLight 选灯和 FX 知识工具随 0.9.0 交付。 | [Add-on 接口与已验证能力](../ADDON_SERVICES.md) · [0.9.0 发行记录](https://github.com/tomTom1010-IEE/Offline_Reshade/releases/tag/offline-v0.9.0) |
| 2026-11-30 | PR #2 至 #5 依次合入主线。PR #5 补齐本地 FX 修改后的重载、编译报告和图像比较。 | [开发交接](2026-11-30-mcp-handoff.md) |
| 2026-12-07 | 在发行版与主线复核 ReLight 编辑器，记录复现条件、修复和回归方法。 | [ReLight 编辑器验证记录](2026-12-07-relight-editor.md) |

## 日常入口

- 操作应用、安装着色器、准备颜色和深度输入，见[中文用户手册](../../README.zh-CN.md)。
- agent 接手运行中的渲染会话，见 [MCP 工具说明](../MCP.md)和 [FX 操作指南](../AGENT_GUIDE.md)。
- 构建、验证、打包与兼容性检查，见[维护手册](../MAINTENANCE.md)和[机器可读的版本基线](../../maintenance/baseline.json)。
- 查询某项行为随哪个版本交付，见[更新记录](../../CHANGELOG.md)。

后续交接在本目录新增日期开头的记录，并在表末追加入口。记录起点提交、变更原因、验证结果及尚待确认的事项，方便下一位维护者在同一条件下复查。
