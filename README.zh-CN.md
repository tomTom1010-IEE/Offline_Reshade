# Offline ReShade 中文使用说明

**0.10.0** 为 MCP 增加了着色器重载和图像分析。Agent 可以根据预览逐轮调参，也可以用编码工具修改本地 FX 副本，在当前会话中重新编译，再通过导出对比和区域统计验证改动。

[下载 Windows x64 客户端](https://github.com/tomTom1010-IEE/Offline_Reshade/releases/latest) · [查看 Rainline 案例与 MCP 工作流](https://tomtom1010-iee.github.io/Offline_Reshade/?lang=zh#mcp) · [连接 Agent](docs/MCP.md)

0.9.0 重新设计了主窗口：命令移到标题栏，底部新增状态栏，效果合并为每行带开关的单一列表。打开图片、导出、预设、撤销历史和批处理由应用与 MCP 共用同一套流程。Add-on 的修改经确认后才算生效；已验证版本的 Marty Add-on 提供私有控件，ReLight 可在应用内任选一盏灯编辑。MCP 代理可以读取 technique 注解、参数默认值和 FX 源码，并为每个效果记录经过验证的笔记。详见 [更新记录](CHANGELOG.md)、[MCP 说明](docs/MCP.md)、[Add-on 接口](docs/ADDON_SERVICES.md)、[维护与升级流程](docs/MAINTENANCE.md) 和 [三步计划](docs/STABILITY_PLAN.md)。

设备失效时会尝试重建会话，30 秒内最多自动恢复 3 次；持续失败会明确报错。源图与输出上限为单边 16384、总计 64×1024² 像素，还需通过可用内存/显存预算检查。CPU 预览默认最长边 1920，仅影响显示，不会暗中降低成品尺寸。

正式便携包同时包含 .NET 和 Windows App SDK 运行依赖。设置保存到 `%LOCALAPPDATA%\OfflineReShade\settings.json`；新设置不存在时会读取程序旁旧的 `OfflineReShadeWinUI.settings.json`。

统一使用标题栏的 `Export`（`Ctrl+E`）导出。默认 ReShade 截图会触发截图 Add-on 事件；高级选项中的 Direct PNG 不触发这些事件。两种方式都会等待参数提交、FX 编译及实际预热帧，并排除界面；失败时不会静默切换方式。

FX 编辑支持 `Undo` / `Redo`、逐参数 `Reset` 和未保存提示。一次滑块拖动是一条撤销记录，MCP 修改进入同一份历史；切图或调整输出尺寸保留当前参数。`Save preset` 保存源预设，没有源文件时会要求选择另存位置；`Save preset as…` 保存并绑定新源文件。导出图片不会代替保存预设。加载预设和关闭时提供保存、放弃或取消，保存失败保留修改。第三方 Add-on 私有状态及着色器管理的只读值不包含在这套保存/撤销承诺中。数值填写非法时，修正该值、复位该参数，或使用 `Restore controls from renderer` 恢复实际值后再导出。

图库使用统一的 `Batch export…` 入口。先选择全部或选中范围、输出目录、文件名后缀及冲突策略，查看路径/设置检查的有效与无效数量；图像解码、编译、贴图及深度检查在逐项渲染时执行。高级选项保留 ReShade 截图兼容方式和按实际渲染帧计数的 `Warmup frames`。宽高同时留空时保留每张源图尺寸，显式填写则统一输出尺寸。

启动时固定效果预设和输出设置，任务文件位于输出目录的 `.OfflineReShade.jobs/<id>/job.json`。结果分别显示新导出、指纹验证后复用、主动跳过、失败及取消；单项失败不会停止后续项目。可定位成品、重试失败项，或通过 `Resume saved task…` 选择任务文件续跑。任务目录内的预设副本应与任务文件一起保留；效果依赖改变时需重新建立任务。结束或取消后恢复原素材、未保存 FX、编辑历史及待应用配置。第三方 Add-on 私有状态不在恢复承诺内，含不透明 Add-on 的结果不会跨次复用。

`Add-ons` 选项卡优先显示 WinUI 镜像控件；只在编辑器打开时才绘制的 Add-on 提供 `Open editor` 按钮。`Native compatibility controls` 保留原生界面，`Add-on diagnostics` 与 ImGui 捕获调试默认折叠。

FX 列表采用虚拟化，仅在展开效果时创建参数控件。搜索框支持 FX 文件名及参数名称。

开发者可运行 `tools/build_offline_release.ps1 -RunIntegrationTests` 构建完整便携包并运行控制层、Native 和 MCP 集成测试，需要 Python 和 Pillow。输出包含版本、源提交和文件哈希清单；增加 `-BaselineArchive <旧版.zip>` 可生成增量包。

<p align="center">
  <img src="offlineReshadelogo.png" alt="Offline ReShade logo" width="480">
</p>

> 这是使用者说明，只覆盖安装、导出、客户端使用和排错。开发、构建和架构细节请看英文 README。

Offline ReShade 是一个 Windows 工具，用于把 ReShade FX 效果应用到已经导出的静态图片或视频帧序列。它面向 Koikatu (KK) 和 Koikatsu Sunshine (KKS) 的离线截图流程：

- 游戏端插件导出 color 和 depth 文件；
- `OfflineReShadeWinUI.exe` 提供编辑界面；
- `OfflineReShadePrototype.exe` 承载全分辨率 D3D11 ReShade runtime；
- UI 中显示缩放预览，截图和批处理输出使用全分辨率 runtime。

发布包不会包含第三方 shader 或 add-on。发布包提供空的 `Effects`、`Textures` 和 `Addons` 文件夹，用户可以直接按默认相对路径安装自己的资源。

## 快速开始

1. 安装与你的游戏匹配的 Offline ReShade 游戏端插件。
2. 把 Offline ReShade 客户端发布包解压到游戏目录之外的任意位置。
3. 运行 `OfflineReShadeWinUI.exe`。
4. 把 `.fx` / `.fxh` 放入 `Effects`，把效果需要的图片资源放入 `Textures`，把 `.addon64` 放入 `Addons`。也可以在 `⋯` › `Settings` 中选择外部 shader 文件夹。
5. 点开窗口顶部的图片菜单（初始显示 `No image`），选择 `Open image…`（`Ctrl+O`）打开 color PNG。唯一匹配的 depth 会自动关联，也支持无深度图片。
6. 需要核对 `KKS` / `KK`、深度、预设或输出尺寸时，在图片菜单选择 `Input, depth and size…`，或点击底部状态栏的素材摘要；手动修改后点击 `Apply files to preview`。
7. 持续接收游戏输出时，在图片菜单选择 `Listen for game output…`，选择游戏导出目录并核对路径，再点击 `Start listening`。文件尚未生成时也可先监听。
8. 在左侧 `Effects` 选项卡打开效果开关、展开调整参数，然后点击标题栏的 `Export`（`Ctrl+E`），核对目标路径、最终尺寸和文件冲突策略后导出。

干净的发布包应该只包含程序二进制和 runtime DLL，不应包含：

- `.fx` / `.fxh` shader 文件；
- 第三方 `.addon64` DLL；
- 付费或私有 ReShade preset；
- 本地用户设置；
- ReShade 日志；
- PDB/import-library 等开发文件。

如果你下载到的包里包含这些内容，说明它可能不是可靠来源的发布包，建议删除后从 GitHub 重新下载。

## 必需的游戏端插件

Offline ReShade 客户端本身不会直接捕获游戏画面。游戏端必须先导出匹配的 color 和 depth 文件。

请先为对应游戏安装 BepInEx 5 和常规 BepisPlugins 依赖，然后把匹配的 Offline ReShade 插件 DLL 放入 `BepInEx\plugins`。

完整的静态截图和 VideoExport 工作流需要以下三类 DLL：

1. Screencap/ScreenshotManager：
   - KK：`Screencap.dll`
   - KKS：`KKS_Screencap.dll`
   - KK 有两个 Screencap 发布变体：
     - `KK Stable Path`：较轻量的 D3D11 bridge 路径，建议优先尝试。
     - `KK Compatibility Bridge`：会在多次 capture 之间重新确认并修复 D3D11 context hook。如果 stable 包能正常加载但无法生成 `depthoutput.rfloat`、只有第一张图有深度，或 VideoExport 偶发缺 depth，请换用这个版本。
   - 不要混用两个 KK 包中的 DLL。也就是说，不要把 stable 的 `Screencap.dll` 搭配 compatibility 的 bridge DLL，反过来也一样。请安装同一个 release package 里的匹配组合。
2. KK native depth bridge：
   - `OfflineDepthD3D11Bridge.dll`
   - KK 高质量 D3D11 device depth 必需。
   - 把它放在 `Screencap.dll` 旁边，或在插件设置 `Offline ReShade Export > D3D11 bridge DLL path` 中填写它的绝对路径。
   - KKS 不使用这个 bridge。
3. VideoExport 集成：
   - KK：使用 KK build 的 `VideoExport.dll`。
   - KKS：使用 KKS build 的 `VideoExport.dll`。

如果其中任意 DLL 缺失或版本不匹配，客户端可能仍能打开，但实时预览、gallery depth 或视频帧导出可能无法正常工作。

## 游戏端导出

### 实时导出

在游戏中按修改版 ScreenshotManager/Screencap 插件的 Offline ReShade 导出热键。默认热键是：

```text
LeftCtrl + F10
```

默认实时交接目录是：

```text
UserData\cap\OfflineReShade\
  coloroutput.png
  depthoutput.rfloat
  metadata.json
```

WinUI 客户端的 Real Time 模式会监听这些文件。当游戏插件写入新的 color/depth pair 时，native ReShade runtime 会重新载入输入。自动尺寸模式下，源图分辨率改变会触发 runtime 重建；明确指定的输出尺寸保持不变。

### Gallery 导出

在 Screencap 插件中开启 archive output 后，会在普通截图文件夹保存带时间戳的静态图片 pair：

```text
UserData\cap\CharaStudio-YYYY-MM-DD-HH-MM-SS-Color.png
UserData\cap\CharaStudio-YYYY-MM-DD-HH-MM-SS-Depth.rfloat
```

Gallery 模式也支持 VideoExport 的帧命名方式：

```text
UserData\VideoExport\Frames\<timestamp>\
  0.png
  0.depth.rfloat
  1.png
  1.depth.rfloat
  metadata.json
```

Gallery 输出文件会命名为：

```text
CharaStudio-YYYY-MM-DD-HH-MM-SS-Reshade.png
0-Reshade.png
1-Reshade.png
```

输出目录与实时临时目录分开设置。

## 使用客户端

### 主窗口

- **标题栏**：图片菜单显示当前图片，包含 `Open image…`、`Listen for game output…`、`Stop listening`、`Input, depth and size…` 和 `Gallery`；预设菜单显示当前预设，包含 `Load preset…`、`Save preset`、`Save preset as…`、`Reload effects` 和 `Restore controls from renderer`。右侧依次是撤销、重做、`Export` 和 `⋯` 菜单；`⋯` 菜单包含 `Effects panel`、`Batch export…`、`Resume saved batch…`、`Batch results`、`Stop renderer`、`Keyboard shortcuts` 和 `Settings`。
- **效果栏**（左侧）：`Effects` 和 `Add-ons` 两个选项卡、`All effects` 总开关，以及效果栏自己的 `⋯` 菜单（`Panel width` 可选 `Narrow` / `Medium` / `Wide`、展开或折叠效果、编译日志、`Hide panel`）。隐藏后可用 `⋯` › `Effects panel` 重新显示。窗口较窄时面板会覆盖在画布上，而不挤占画布。效果栏宽度、显示状态和主题会保存为应用偏好。
- **画布**（中间）：图片上方有 `Fit`（`Ctrl+0`）、`100%`（`Ctrl+1`）和 `Original`（`Ctrl+B`）。`100%` 表示一个渲染像素对应一个物理显示像素，与桌面 DPI 无关；CPU 预览若降采样，会显示真实预览分辨率，此时 100% 只是近似。`Original` 只切换实时预览的原图/效果图，不修改参数、预设、历史或导出结果。滚轮缩放，拖动或方向键平移。
- **状态栏**（底部）：渲染器状态，以及已应用图片、尺寸和深度的摘要；点击摘要打开素材面板。在 Settings 打开 `Show FPS` 后，这里也会显示帧率。
- **提示条**：操作失败或被拒绝时出现在标题栏下方，按情况提供 `Retry`、`Locate files` 和 `Details`。

`⋯` › `Keyboard shortcuts` 列出全部快捷键：

| 按键 | 作用 |
| --- | --- |
| `Ctrl+O` | 打开图片 |
| `Ctrl+E` | 导出图片 |
| `Ctrl+S` | 保存预设 |
| `Ctrl+Z` / `Ctrl+Y` | 撤销 / 重做 |
| `Ctrl+F` | 搜索效果和参数 |
| `Ctrl+0` / `Ctrl+1` | 适应窗口 / 100% |
| `Ctrl+B` | 与原图对比 |
| 方向键 | 平移画布 |
| `L` | 切换对数滑条 |
| 在滑条上 `Ctrl` + 滚轮 | 调整滑条灵敏度 |

文本框保留自己的编辑快捷键。

### 素材与设置

从图片菜单的 `Open image…` 或 `Listen for game output…` 开始。图片菜单、预设菜单和状态栏始终显示已应用的图片、关联深度和预设。

图片菜单的 `Input, depth and size…`，或点击状态栏摘要，会在右侧打开 `Input and preset` 面板。面板顶部显示当前图片、深度关联和预设，下面包含：

- `Depth profile`：`Koikatsu Sunshine (KKS)` 或 `Koikatsu (KK)`；KK 另有 `Depth Downsample Filter`。
- `Color PNG`：color 输入（`Choose image`）。
- `Depth Encoding` 和 `Depth File`：depth 输入（`Associate depth`）。
- `Preset INI`：可选的 ReShade preset。
- `Render Size`：`Follow color image` 使用 color 图像尺寸；`Custom size` 可填写宽和高。
- `Apply files to preview`，以及用于游戏输出的 `Choose game export folder`、`Start listening` 和 `Stop listening`。

面板中的修改在 `Apply files to preview` 或监听成功之前都只是待应用状态。`⋯` › `Settings` 保留 `Effect Folder`、Gallery 输入/输出目录、主题、预览传输、`Show FPS` 和 MCP session ID；点击 `Back to workspace` 返回图片。

切换深度配置不会暗中更换 color 路径。KK 要求 raw depth；从 packed PNG 切换到 KK 时会清除不兼容的待应用 depth 关联并提示重新选择。应用前，原预览保持不变。

### FX、Texture 与 Add-on 相对路径

发布版中的相对路径以 `OfflineReShadeWinUI.exe` 所在目录为基准。使用默认设置时，推荐目录结构如下：

```text
OfflineReShade-win-x64-<version>\
  OfflineReShadeWinUI.exe
  Effects\
    Shader.fx
    IncludeFile.fxh
    Subfolders\...
  Textures\
    LUT.png
    Noise.png
  Addons\
    Example.addon64
```

- `Effects`：放置 `.fx`、`.fxh` 及其子文件夹。Effect 扫描是递归的，不要求所有 shader 都直接放在根目录。
- `Textures`：放置 LUT、noise、mask、blue-noise 和其他 shader 图片资源。
- `Addons`：放置 ReShade `.addon64` DLL。默认安装建议使用程序根目录的这个文件夹。扫描不递归，`.addon64` 必须直接位于实际的 AddonPath 中，不能藏在下一级文件夹。

Texture 会按以下顺序递归搜索：

1. `<Effect Folder>\Textures`
2. `<Effect Folder 的父目录>\Textures`
3. `<程序目录>\Textures`

因此也兼容常见的 `reshade-shaders\Shaders` + `reshade-shaders\Textures` 结构：把 `Effect Folder` 指向 `Shaders` 即可。

Add-on 会优先从 `<Effect Folder>\Addons` 加载；该目录不存在时，使用 `<程序目录>\Addons`。同时存在时只会启用其中一个 AddonPath，因此请以 `Add-ons` 选项卡 `Add-on diagnostics` 中显示的 `AddonPath` 为准。如果使用默认 `Effects`，建议始终把 `.addon64` 放在发布包根目录的 `Addons` 中，避免与 shader 混在一起。

新增、删除或替换 `.addon64` 后，使用 `⋯` › `Stop renderer`，再重新应用素材。预设菜单的 `Reload effects` 只重新编译 FX，不会重新载入 add-on DLL。

### 效果与预设

`Effects` 选项卡把已打开的效果按渲染顺序列在 `Active` 下，其余列在 `Available` 下；打开或关闭开关会让效果在两个列表之间移动。展开效果即可按 shader 自带的分类调整参数，每个参数都有恢复 shader 默认值的按钮。调整渲染顺序时，拖动已打开效果行首的手柄，或点击手柄选择 `Move up`、`Move down`、`Move to top`、`Move to bottom`。搜索框（`Ctrl+F`）同时匹配 FX 文件名和参数名。`All effects` 总开关会一次关闭或打开全部效果并随预设保存；只想临时对比时请用画布上的 `Original`。

第一次使用时，建议只放少量确认可用的 shader，`Preset INI` 留空打开图片，在 `Effects` 选项卡打开一个简单效果，确认预览发生变化后再换成完整的 shader 库和预设。从其他游戏或 ReShade 安装带来的预设可能让依赖深度的效果反向、倒置、过亮、过暗或全黑；遇到这种情况先留空 `Preset INI` 测试，再在 Offline ReShade 中重新调好，用预设菜单的 `Save preset`（`Ctrl+S`）或 `Save preset as…` 保存。

### 滑条精细控制

FX 参数和 WinUI Add-on 参数中的数字滑条共用两种全局精细控制：

- 把鼠标放在数字滑条上，按住 `Ctrl` 滚动鼠标滚轮，可在 `x1`、`x2`、`x4`、`x8` 之间切换。向上滚增大倍率，向下滚减小倍率。倍率越高，同样的参数变化需要拖动更长的鼠标距离，更适合细调。切换时窗口中央会短暂显示当前倍率。
- 按 `L` 可让所有数字滑条在普通线性映射和对称对数映射之间切换。对称对数模式会给接近 0 的数值分配更多滑条空间，同时支持正值和负值。启用后每个数字滑条旁都会显示 `L`，窗口中央也会显示模式提示。

倍率应在开始拖动前设置，拖动过程中不需要滚轮。对称对数模式只改变鼠标位置到滑条范围的映射，不会改变参数的真实数值；输入框、ReShade runtime、截图和 preset 仍使用原始参数值。倍率与对数模式会自动保存，并在下次启动客户端时恢复。

### Add-on 界面使用

1. 把 `.addon64` 放入 `Addons`，并按照 add-on 自带说明把配套 `.fx` 和 texture 分别放入 `Effects` 与 `Textures`。
2. 打开图片后，把左侧效果栏切换到 `Add-ons` 选项卡。
3. `Independent Add-on services` 列出声明了业务接口的 add-on，以及经过版本验证的 Marty 适配器。`Refresh services` 读取当前值；需要参数的操作通过 MCP 调用。
4. `ImGui compatibility controls` 把 add-on 窗口重建为 WinUI 按钮、checkbox、单值或多值 slider、combo、文本、颜色、选项卡和折叠区域，修改实时发送给 add-on，并在 add-on 确认后才算生效。ReLight、ReGrade+、Parallax DOF 等 add-on 只在编辑器打开时绘制控件，请在这里点击它们的 `Open editor`，用完后点击 `Close editor`。
5. 打开 ReLight 编辑器后，`Create New Light` 下方的 `Lights` 列表显示每盏灯的颜色、曝光和位置。选择一盏灯，`Light Properties` 就会编辑这盏灯（游戏里需要点击灯的标记；标记本身只显示在原生界面中）。
6. `Native compatibility controls`（默认折叠）显示 add-on 的原版 ImGui 窗口：选择对应选项卡并保持 `Show` 开启。
7. `Add-on diagnostics`（默认折叠）显示实际扫描的 `AddonPath`、ReShade 日志、`Load diagnostics`（每个 add-on 的 loaded、disabled、failed 或 skipped 状态）和 `Add-on initialization log`。遇到 custom drawing、plot、texture widget、复杂 popup、画面内选点或 WinUI 控件不能完成的交互时，使用这里的 `Open native add-on panel` 作为原生界面 fallback。

Add-on 详情还会显示它注册的事件和离线兼容性。依赖 runtime、effect、uniform、technique、screenshot、present 或 overlay 的 add-on 可以在离线宿主中工作；依赖游戏实时 draw call、pipeline resource、场景对象、motion stream 或游戏专用 hook 的 add-on 即使加载成功，也可能只能使用一部分功能。

部分 Add-on 还会安装配套 FX technique。先在 `Add-ons` 选项卡配置 Add-on，再回到 `Effects` 选项卡打开对应 technique。按照 Add-on 作者说明，在 `Active` 列表中拖动它们或使用手柄的 `Move` 命令，把 launchpad/pre-pass 放在需要消费其数据的效果之前。顺序和参数确认后，用预设菜单的 `Save preset` 保存。Add-on 私有状态不在 FX 撤销历史中。

### Real Time 模式

当游戏插件正在重复更新 `coloroutput.png` 和 `depthoutput.rfloat` 时，使用 Real Time 模式。

1. 在图片菜单选择 `Listen for game output…`，选择游戏导出目录。
2. 核对 color/depth 路径、深度编码及 `Depth profile`，点击 `Start listening`。
3. 文件尚未生成时会显示等待；在游戏中导出图片后，稳定且可读的配对才会被打开。
4. 在 `Effects` 选项卡中打开效果并调整参数。
5. 点击 `Export` 保存当前全分辨率结果。

等待新素材期间不会把上一张图导出成新素材。缺失文件显示等待；文件被占用或损坏会显示原因，文件变化后自动重试。`Stop listening` 保留上一份有效图片和调参；手动打开另一张图会取消待处理监听。来源摘要区分当前已应用素材和正在等待的目标。

### Gallery 模式

Gallery 模式用于处理已经导出的截图或帧序列。

1. 打开静态图片，或停止监听，进入文件/Gallery 工作流程。
2. 在 `⋯` › `Settings` 设置 `Gallery Input Folder` 和 `Gallery Output Folder`，然后点击 `Back to workspace`。
3. 在图片菜单选择 `Gallery`，点击 Gallery 面板中的 `Refresh`。
4. 点击一个缩略图，把对应的 color/depth pair 载入现有 runtime。
5. 调整效果和参数。
6. 对当前项目使用 `Export`，或使用 Gallery 面板（或 `⋯` 菜单）中的 `Batch export…` 预检全部或选中范围后批量导出。之后可在 `⋯` › `Batch results` 查看结果；重启后用 Gallery 面板的 `Resume saved task…` 或 `⋯` › `Resume saved batch…` 续跑。

无深度 PNG 也可作为 Gallery 素材；同一图片同时匹配 raw 与 packed depth 时，需要在素材面板明确关联，程序不会擅自选择。

### 导出图片

标题栏的 `Export`（`Ctrl+E`）会打开导出面板，显示当前素材、最终像素尺寸、目标文件及文件冲突策略。界面默认在文件名后添加编号；也可明确选择成功后覆盖，或遇到冲突就报错。完成后显示实际保存路径，并提供打开图片与定位文件夹。

存在待应用配置时，操作按钮明确显示 `Apply changes and export`。应用和导出属于同一次排他操作；应用失败不会导出旧图冒充新图。最后一次滑块和 Add-on 参数更新会先提交，附着 MCP 发起导出时也一样。

`Advanced export options` 提供 `Direct PNG` 和 `Warmup frames`。默认 ReShade 截图适用于需要截图事件的 Add-on；Direct PNG 仅保存干净的渲染结果。编译、贴图、深度及输入变化检查仍然有效；失败或取消不会破坏已有成品，合法全黑作品仍可导出并附带提示。

`Warmup frames`（导出和批处理的高级选项）控制在编译和最新修改之后实际渲染多少帧再保存。对于有 temporal history、path tracing samples 或 accumulation buffers 的效果，可以适当增大这个值。

## Depth Profiles

### KKS

KKS 使用 ScreenshotManager camera render 路径，并以最终 color 尺寸导出 depth。KKS 不需要客户端侧 depth downsampling。

当前推荐 depth 格式：

```text
depthoutput.rfloat
encoding: rfloat32_device_depth_little_endian
row order: bottom_to_top
value: Unity/D3D device depth, not linear depth
```

必要时仍可选择旧的 packed PNG depth：

```text
depthoutput.png
encoding: rgba8_unorm_32_device_depth
```

### KK

KK 使用 `OfflineDepthD3D11Bridge.dll` 从渲染路径直接读取 D3D11 device depth。KK depth 始终是 raw `.rfloat`。

KK bridge 可能输出 color 尺寸的 depth，也可能输出 2x resolution depth。检测到 2x depth 时，native runtime 会在载入或热替换时下采样一次，然后复用上传后的 `R32_FLOAT` depth texture。

可选的 KK downsample filter：

- `Max 2x2`：默认选项，对 reversed-Z depth 更能保留前景。
- `Smooth Box 2x2`：平均滤波，更平滑，但可能在边缘混合前景和背景。

## 故障排查

- 客户端能打开，但预览不更新：
  - 确认游戏插件正在写入 `coloroutput.png`、depth 和 `metadata.json`；
  - 确认素材面板的 `Depth profile`（KKS 或 KK）与游戏一致；
  - 确认 depth 文件格式与当前游戏 profile 匹配。
- KK depth 为空或质量很低：
  - 确认 `OfflineDepthD3D11Bridge.dll` 放在 `Screencap.dll` 旁边，或已在设置中填写绝对路径；
  - 如果使用 `KK Stable Path` 不生成 depth，换用 `KK Compatibility Bridge`；
  - 关闭 KK 画质中的 Anti Aliasing / MSAA 后再测试；
  - 优先使用 Studio camera/lens 视角；
  - 查看游戏日志和 `d3d11_depth_probe.log`。
- Gallery 项目缺失：
  - 确认每张 color 图都有匹配的 depth 文件；
  - 静态截图命名应为 `*-Color.png` + `*-Depth.rfloat`；
  - 视频帧命名应为 `<frame>.png` + `<frame>.depth.rfloat`。
- 效果没有出现：
  - 确认 `Effect Folder` 指向你的 shader 文件夹；
  - 发布包默认不包含 shader，这是设计如此。
- FX 能编译但提示 texture 缺失，或启用后画面变黑：
  - 把缺失资源放入 `Textures`、`<Effect Folder>\Textures`，或 Effect Folder 同级的 `Textures`；
  - 在 FX 日志中查看具体缺失的文件名。
- Add-on 没有出现：
  - 把 `.addon64` 放入程序根目录的 `Addons`，然后使用 `⋯` › `Stop renderer` 并重新应用素材；
  - 在 `Add-ons` 选项卡展开 `Add-on diagnostics`，检查 `AddonPath`、`Load diagnostics` 和 `Add-on initialization log`；
  - 安装 add-on 要求的 Microsoft Visual C++ runtime 或配套 DLL；
  - 依赖游戏实时渲染数据的 add-on 可能不兼容离线宿主。

高对比度模式使用系统主题资源；第三方 Add-on 原生界面能否跟随主题，仍由 Add-on 自身决定。

## 许可证

Offline ReShade 采用 [GNU Affero General Public License v3.0](LICENSE)（AGPL-3.0-only）授权。

本项目基于 Patrick Mours 的 ReShade。ReShade 的代码仍沿用其 [BSD 3-clause 许可证](LICENSE.md)，部分 ReShade 源文件按文件头说明同时以 MIT 授权。

AGPL 同时约束网络使用和分发：如果你修改 Offline ReShade 后通过网络向用户提供服务（例如基于 MCP 或自动化接口搭建的远程渲染服务），必须以同一许可证向这些用户提供你所用版本的完整对应源代码。
