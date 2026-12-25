[中文说明](README.zh-CN.md) | English

# Offline ReShade

**0.10.0** brings shader reload and image analysis to MCP. An agent can adjust a preset, inspect the render, edit a local FX copy with its coding tools and recompile it without restarting the session. Compare exports or measure a region to guide the next change.

[Download the Windows x64 release](https://github.com/tomTom1010-IEE/Offline_Reshade/releases/latest) · [Explore Rainline and the MCP workflow](https://tomtom1010-iee.github.io/Offline_Reshade/?lang=en#mcp) · [Connect an agent](docs/MCP.md)

Version 0.9.0 redesigns the window: commands in the title bar, a status bar, and one
effects list with a switch on each row. Opening, exporting, presets, undo history and
batch jobs are shared between the app and MCP. Add-on edits are confirmed, verified Marty
add-ons get private controls, and any ReLight light can be chosen for editing. MCP agents
can read technique annotations, defaults and effect source, and keep verified notes per effect.
See [CHANGELOG](CHANGELOG.md), [MCP setup and tools](docs/MCP.md), [Add-on interfaces](docs/ADDON_SERVICES.md),
[maintenance and upgrades](docs/MAINTENANCE.md), and the [stability plan](docs/STABILITY_PLAN.md).

The portable release includes both .NET and Windows App SDK runtime dependencies.
User settings are saved in `%LOCALAPPDATA%\OfflineReShade\settings.json`; existing
`OfflineReShadeWinUI.settings.json` files beside the executable are imported when
the new settings file does not exist.

<p align="center">
  <img src="offlineReshadelogo.png" alt="Offline ReShade logo" width="480">
</p>

Offline ReShade is a Windows tool for applying ReShade FX effects to still
images or exported frame sequences. It is designed for Koikatu (KK) and
Koikatsu Sunshine (KKS) offline capture workflows:

- the game-side plugins export color and depth files;
- `OfflineReShadeWinUI.exe` provides the editing UI;
- `OfflineReShadePrototype.exe` hosts a full-resolution D3D11 ReShade runtime;
- preview is scaled in the UI, while screenshots and batch output use the
  full-resolution runtime.

This repository is based on ReShade, but the release package intentionally does
not include third-party shaders or add-ons. The package provides empty
`Effects`, `Textures`, and `Addons` folders so users can install their own
resources without changing the default paths.

## Quick Start For Users

This section is for normal users who downloaded the compiled release packages.
You do not need to build this repository.

Follow the steps in order. Most setup problems come from starting the client
before the game-side color/depth export has been verified.

1. Install the matching compiled game-side Offline ReShade plugin package.
2. Start the game once and use the plugin hotkey/export command to generate a
   test capture.
3. Confirm that the game has written both color and depth files:
   - Real Time output folder:
     `UserData\cap\OfflineReShade\`
   - Required files:
     `coloroutput.png`, `depthoutput.rfloat`, and `metadata.json`
4. Extract the Offline ReShade client release package anywhere outside the game
   folder.
5. Install your ReShade resources into the client package:
   - `.fx` / `.fxh` files: `Effects`
   - effect images, LUTs, noise maps, and other textures: `Textures`
   - `.addon64` files: `Addons`
   You may instead select an external shader folder later in `⋯` › `Settings`.
6. Run `OfflineReShadeWinUI.exe`.
7. Open the image menu at the top of the window (it reads `No image` at first)
   and choose `Open image…` (`Ctrl+O`). Pick a color PNG. An unambiguous
   matching depth file is associated automatically; a color-only image is also
   supported.
8. To check the `KKS`/`KK` depth profile, associate depth by hand, pick a
   preset or change the output size, choose `Input, depth and size…` in the same
   menu, or click the image summary in the status bar at the bottom. Apply file
   changes with `Apply files to preview`.
9. For ongoing game exports, choose `Listen for game output…` in the image menu,
   choose the game's export folder, check the expected paths and encoding, and
   click `Start listening`. You may start before the files exist; the client
   waits for a readable pair.
10. Use `⋯` › `Settings` for an external `Effect Folder`, the Gallery folders,
    the theme and the preview transport. The package `Effects`, `Textures` and
    `Addons` directories work without this step when your resources are
    installed there.
11. In the `Effects` tab on the left, switch effects on and expand them to adjust
    their parameters.
12. Click `Export` (`Ctrl+E`) in the title bar, review the destination and
    conflict policy, then export.

The clean release package should include the application binaries and runtime
DLLs, but should not include:

- `.fx` / `.fxh` shader files;
- third-party `.addon64` DLLs;
- paid or private ReShade presets;
- local user settings;
- ReShade logs;
- PDB/import-library developer files.

If you have these, it means you are using a redistributed version from some unreliable source, delete it and re-download it from github.

## Required Game Plugins

Offline ReShade does not capture the game by itself. The game must export
matching color and depth files first.

Install BepInEx 5 and the normal BepisPlugins dependencies for your game, then
install the matching Offline ReShade plugin DLLs into `BepInEx\plugins`.

For the complete still-image and VideoExport workflow, check that the companion
plugin package provides these three DLL roles:

1. Screencap/ScreenshotManager:
   - KK: `Screencap.dll`
   - KKS: `KKS_Screencap.dll`
   - KK has two Screencap package variants:
     - `KK Stable Path`: lighter D3D11 bridge path. Try this first.
     - `KK Compatibility Bridge`: rehooks and repairs D3D11 context hooks across
       captures. Use this if the stable package opens normally but does not
       generate `depthoutput.rfloat`, only captures depth for the first image, or
       intermittently misses VideoExport depth frames.
   - Do not mix the KK stable `Screencap.dll` with the compatibility bridge DLL,
     or the compatibility `Screencap.dll` with the stable bridge DLL. Install the
     matched pair from the same release package.
2. KK native depth bridge:
   - `OfflineDepthD3D11Bridge.dll`
   - Required for KK high-quality D3D11 device depth.
   - Put it next to `Screencap.dll`, or set its absolute path in
     `Offline ReShade Export > D3D11 bridge DLL path`.
   - KKS does not use this bridge.
3. VideoExport integration:
   - KK: `VideoExport.dll` from the KK build.
   - KKS: `VideoExport.dll` from the KKS build.

If one of these DLLs is missing or mismatched, the client may still open, but
real-time capture, gallery depth, or video frame export will not work correctly.

## Game-Side Export

### Real Time Export

In-game, press the Offline ReShade export hotkey from the modified
ScreenshotManager/Screencap plugin. The default hotkey is:

```text
LeftCtrl + F10
```

The default real-time handoff folder is:

```text
UserData\cap\OfflineReShade\
  coloroutput.png
  depthoutput.rfloat
  metadata.json
```

The WinUI client watches these files in Real Time mode. When the plugin writes a
new color/depth pair, the native ReShade runtime reloads the input. If source
dimensions change in automatic-size mode, the client rebuilds the runtime at the
new dimensions; explicitly configured output dimensions remain fixed.

### Gallery Export

Enable archive output in the Screencap plugin to save timestamped still-image
pairs in the normal screenshot folder:

```text
UserData\cap\CharaStudio-YYYY-MM-DD-HH-MM-SS-Color.png
UserData\cap\CharaStudio-YYYY-MM-DD-HH-MM-SS-Depth.rfloat
```

Gallery mode also supports the VideoExport frame naming convention:

```text
UserData\VideoExport\Frames\<timestamp>\
  0.png
  0.depth.rfloat
  1.png
  1.depth.rfloat
  metadata.json
```

Gallery output files are named:

```text
CharaStudio-YYYY-MM-DD-HH-MM-SS-Reshade.png
0-Reshade.png
1-Reshade.png
```

The output folder is configured separately from the real-time temporary folder.

## Using the Client

### The Window

- **Title bar.** The image menu shows the current image and holds
  `Open image…`, `Listen for game output…`, `Stop listening`,
  `Input, depth and size…` and `Gallery`. The preset menu shows the current
  preset and holds `Load preset…`, `Save preset`, `Save preset as…`,
  `Reload effects` and `Restore controls from renderer`. Undo, redo, `Export`
  and the `⋯` menu sit on the right. The `⋯` menu holds `Effects panel`,
  `Batch export…`, `Resume saved batch…`, `Batch results`, `Stop renderer`,
  `Keyboard shortcuts` and `Settings`.
- **Effects panel** on the left, with the `Effects` and `Add-ons` tabs, the
  `All effects` switch and its own `⋯` menu for `Panel width` (`Narrow`,
  `Medium`, `Wide`), expanding or collapsing effects, the compile log and
  `Hide panel`. `⋯` › `Effects panel` shows it again. In narrow windows the
  panels overlay the canvas instead of shrinking it. The panel width, its
  visibility and the theme are saved as app preferences.
- **Canvas** in the middle. `Fit` (`Ctrl+0`), `100%` (`Ctrl+1`) and `Original`
  (`Ctrl+B`) sit above the image. `100%` shows one rendered pixel per physical
  display pixel, even at high DPI; a downsampled CPU preview shows its actual
  resolution and is only an approximation at 100%. `Original` is a preview-only
  before/after; it never changes parameters, presets or exports. The mouse
  wheel zooms, and dragging or the arrow keys pan.
- **Status bar** at the bottom: the renderer status and a summary of the
  applied image, size and depth. Click the summary to open the input panel. FPS
  appears there when `Show FPS` is on in Settings.
- **Notices** about failed or refused operations appear under the title bar,
  with `Retry`, `Locate files` and `Details` where they apply.

`⋯` › `Keyboard shortcuts` lists every shortcut:

| Keys | Action |
| --- | --- |
| `Ctrl+O` | Open image |
| `Ctrl+E` | Export image |
| `Ctrl+S` | Save preset |
| `Ctrl+Z` / `Ctrl+Y` | Undo / redo |
| `Ctrl+F` | Search effects and parameters |
| `Ctrl+0` / `Ctrl+1` | Fit / 100% |
| `Ctrl+B` | Compare with the original image |
| Arrow keys | Pan the canvas |
| `L` | Toggle logarithmic sliders |
| `Ctrl` + wheel on a slider | Change slider sensitivity |

Text fields keep their normal editing shortcuts.

### Before Opening The Client

Offline ReShade is not a screen capture tool by itself. The game-side plugin
must export matching color and depth files first.

Before configuring the client, check these files exist:

```text
<GameFolder>\UserData\cap\OfflineReShade\
  coloroutput.png
  depthoutput.rfloat
  metadata.json
```

Open `coloroutput.png` in an image viewer to confirm it is the image you want to
process. Do not worry if `depthoutput.rfloat` cannot be opened by an image
viewer; it is raw depth data for the client.

If these files are missing, the client can wait with `Start listening`. If the
game never produces them, check the game plugin installation and export paths.

### First Client Setup

Start with `Open image…` or `Listen for game output…` in the image menu. The
image and preset menus and the status bar always show the applied image, its
depth and the preset.

`Input, depth and size…` in the image menu, or a click on the status-bar
summary, opens the `Input and preset` panel on the right. It shows the current
image, depth association and preset, and contains:

- `Depth profile`: `Koikatsu Sunshine (KKS)` or `Koikatsu (KK)`. KK also offers
  the `Depth Downsample Filter`.
- `Color PNG`: for example `UserData\cap\OfflineReShade\coloroutput.png`
  (`Choose image`).
- `Depth Encoding` and `Depth File`: for example
  `UserData\cap\OfflineReShade\depthoutput.rfloat` (`Associate depth`).
- `Preset INI`: optional. Leave it empty for the first successful test.
- `Render Size`: `Follow color image`, or `Custom size` with a width and height
  when you intentionally want a different final render size.
- `Apply files to preview`, plus `Choose game export folder`,
  `Start listening` and `Stop listening` for game output.

Edits in this panel stay pending until `Apply files to preview` or a listener
succeeds. `⋯` › `Settings` holds the effect folder, the Gallery input and
output folders, the theme, the preview transport, `Show FPS` and the MCP session
ID; `Back to workspace` returns to the image.

The release package uses paths relative to `OfflineReShadeWinUI.exe`. With the
default settings, use this layout:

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

`Effect Folder` defaults to `Effects`, and effect scanning is recursive. Files
may therefore be placed directly in `Effects` or organized in subfolders.

Texture search is also recursive and checks these locations in order:

1. `<Effect Folder>\Textures`
2. `<Effect Folder parent>\Textures`
3. `<application folder>\Textures`

This supports the usual ReShade layout where `Effect Folder` is
`reshade-shaders\Shaders` and textures are in the sibling
`reshade-shaders\Textures` folder.

Add-on loading checks `<Effect Folder>\Addons` first, then the application
folder's `Addons` directory. For the default setup, placing `.addon64` files in
the package-level `Addons` folder is recommended. Add-on scanning is not
recursive: `.addon64` files must be directly inside the selected AddonPath, not
inside another subfolder. Only one AddonPath is active, so when both locations
exist, check the path shown under `Add-on diagnostics` in the `Add-ons` tab.
Add-on DLLs are read when the renderer starts. After adding, removing, or
replacing an add-on, use `⋯` › `Stop renderer`, then apply the input again.

Switching the depth profile keeps the current color path. KK requires raw depth;
switching from packed PNG depth clears that incompatible draft association and
asks you to select raw depth. The applied preview remains unchanged until apply.

### Effects And Presets

For the safest first run:

1. Put only a small known-good shader set in `Effects`.
2. Open an image with `Preset INI` left empty.
3. In the `Effects` tab, switch on one simple effect.
4. Confirm the preview changes.

After this works, you can use your own full shader library and preset.

The `Effects` tab lists the effects that are on under `Active`, in render
order, and the rest under `Available`. Switching an effect on or off moves it
between the two lists. Expand an effect to edit its parameters, grouped by the
shader's categories; each parameter has a button that resets it to the shader
default. To change the render order, drag an active effect by its grip, or click
the grip for `Move up`, `Move down`, `Move to top` and `Move to bottom`. The
search box (`Ctrl+F`) matches effect file names and parameter names. The
`All effects` switch turns every effect off or on and is saved with the preset;
use `Original` on the canvas for a preview-only comparison instead.

Using an existing preset from another game or ReShade installation can carry
over old settings. That may cause depth-dependent effects to look inverted,
upside down, too bright, too dark, or completely black. If that happens, first
test with `Preset INI` empty, then rebuild the preset inside Offline ReShade and
choose `Save preset` (`Ctrl+S`) or `Save preset as…` in the preset menu.

### Fine Slider Control

FX and WinUI add-on numeric sliders support two global precision controls:

- Hover a numeric slider and use `Ctrl + mouse wheel` to select `x1`, `x2`,
  `x4`, or `x8`. Scrolling up increases the factor and scrolling down reduces
  it. A higher factor requires more mouse travel for the same parameter change,
  which makes fine adjustment easier. The current factor briefly appears in
  the center of the window.
- Press `L` to switch all numeric sliders between linear and symmetric
  logarithmic mapping. SymLog gives more slider space to values near zero while
  still supporting negative and positive ranges. When it is enabled, an `L`
  marker appears next to every numeric slider and a center overlay confirms the
  mode change.

The precision factor is selected before dragging; the mouse wheel does not need
to be used during a drag. SymLog changes only how the slider maps pointer
movement to its range. Text boxes, the ReShade runtime, screenshots, and presets
continue to use the real parameter value. Both choices are saved automatically
and restored the next time the client starts.

### Using Add-ons

Add-on support is available after opening an image creates the native runtime.

1. Put the add-on's `.addon64` file in the package `Addons` folder. Install any
   shader and texture files supplied with it in `Effects` and `Textures` as
   described above.
2. Open an image, then switch the left panel to the `Add-ons` tab.
3. `Independent Add-on services` lists add-ons that declare a business
   interface, plus the version-verified Marty adapters. `Refresh services`
   reads their current values; actions that need arguments are available
   through MCP.
4. `ImGui compatibility controls` mirrors add-on windows as WinUI buttons,
   checkboxes, scalar or vector sliders, combo boxes, text fields, colors, tabs
   and collapsing sections. Changes go to the live add-on and count only once
   the add-on confirms them. Some add-ons, such as ReLight, ReGrade+ and
   Parallax DOF, draw their controls only while their editor is open; use
   their `Open editor` button here, and `Close editor` when you are done.
5. With the ReLight editor open, the `Lights` list under `Create New Light`
   shows every light with its color, exposure and position. Choosing a light
   makes `Light Properties` edit that light. In a game you would click the
   light's marker instead; the markers themselves appear only in the native
   overlay.
6. `Native compatibility controls` (collapsed) shows an add-on's original
   ImGui window: pick its tab and keep `Show` on.
7. `Add-on diagnostics` (collapsed) shows the scanned `AddonPath`, the ReShade
   log, `Load diagnostics` (every discovered add-on as loaded, disabled,
   failed, or skipped) and the `Add-on initialization log`. It also has
   `Open native add-on panel` for custom drawing, plots, texture widgets,
   popups, on-screen selection, or another interaction that the WinUI controls
   cannot reproduce.

The add-on details also report registered events and offline compatibility. Runtime, effect, uniform, technique, screenshot, present, and
overlay-oriented add-ons can work in the offline host. Add-ons that require a
live game's draw calls, pipeline resources, object data, motion stream, or
game-specific hooks may load successfully but still cannot provide their full
functionality.

Some add-ons also install companion FX techniques. Configure the add-on in the
`Add-ons` tab, then return to the `Effects` tab to switch those techniques on.
In the `Active` list, drag them or use their grip's `Move` commands so that
launchpad/pre-pass techniques run before the effects that consume their data,
following the add-on author's instructions. Choose `Save preset` in the preset
menu when the final order and parameters are correct. Private add-on state is
not part of FX undo.

If an add-on is copied while the renderer is running, use `⋯` › `Stop renderer`,
then apply the input again. `Reload effects` in the preset menu recompiles
effects but does not reload add-on DLLs.

### Real Time Mode

Use Real Time mode when the game plugin repeatedly updates the fixed handoff
files:

```text
UserData\cap\OfflineReShade\coloroutput.png
UserData\cap\OfflineReShade\depthoutput.rfloat
```

Recommended workflow:

1. Choose `Listen for game output…` in the image menu.
2. Choose the game's export folder in the input panel.
3. Confirm the expected `coloroutput.png`, depth path, encoding and depth
   profile.
4. Click `Start listening`. If the files do not yet exist, export a frame in game.
5. Switch effects on and adjust their parameters in the `Effects` tab.
6. Export another frame in game when you want to edit a new shot.
7. The preview updates without restarting the ReShade runtime.
8. Click `Export` and review the destination and final pixel dimensions.

Waiting for a new pair blocks editing/exporting the previous image as that pair.
Missing files remain in a waiting state; unreadable or damaged files show their
reason. A changed pair is retried automatically. `Stop listening` retains the
last applied image and adjustments; opening a different image cancels the pending
listener. The source summary distinguishes pending input from the applied image.

### Export Image

FX editing supports shared undo and redo (the title-bar arrows, `Ctrl+Z` /
`Ctrl+Y`), per-parameter reset, and unsaved markers. A slider drag is one undo
entry; MCP edits join the same history. Input and resolution changes preserve
current FX values. In the preset menu, `Save preset` (`Ctrl+S`) writes the
source INI (or asks for a destination if none exists), and `Save preset as…`
writes and binds a new source. Exporting an image does not save the preset.
Loading a preset or closing offers Save / Discard / Cancel. Add-on private state
and shader-managed read-only values have separate capabilities. Correct a
rejected numeric value, reset its parameter, or use the preset menu's
`Restore controls from renderer` before exporting.

`Export` in the title bar (`Ctrl+E`) opens a panel with the image to export,
the final dimensions, the destination PNG and what to do if the file exists. The UI defaults to a numbered filename when
the destination exists; you can explicitly replace it after a successful export
or stop on conflict. The completed result shows its actual path and provides
`Open exported image` and `Show in folder`.

Pending configuration changes change the action to `Apply changes and export`.
Applying and exporting hold the same session operation; failure to apply cannot
export the previous image as the requested result. Deferred slider/add-on edits
are submitted first, including when an attached MCP client starts the export.

ReShade screenshot is the default capture method and triggers screenshot add-on
events. `Advanced export options` offer `Direct PNG` (without those events) and
`Warmup frames`; increase the frames for effects that accumulate samples over
time.
Both methods exclude the interface and retain compilation, texture, depth and
input-generation validation. A failure never switches methods automatically;
failed or cancelled output does not replace an existing result. Black output
remains allowed with a warning.

### Gallery Mode

Use Gallery mode to edit archived still images or VideoExport frame sequences.

Supported still-image naming:

```text
CharaStudio-YYYY-MM-DD-HH-MM-SS-Color.png
CharaStudio-YYYY-MM-DD-HH-MM-SS-Depth.rfloat
```

Supported video-frame naming:

```text
0.png
0.depth.rfloat
1.png
1.depth.rfloat
```

Recommended workflow:

1. Open `⋯` › `Settings`.
2. Set `Gallery Input Folder` to the folder containing the color/depth pairs.
3. Set `Gallery Output Folder` to a separate folder for final renders, then
   click `Back to workspace`.
4. Open a still image (or stop listening) to use the file/Gallery workflow.
5. Choose `Gallery` in the image menu and click `Refresh` in the Gallery panel.
6. Click a thumbnail to load that item into the existing runtime.
7. Adjust effects and parameters.
8. Click `Export` to save only the selected item.

Gallery output names are generated automatically:

```text
CharaStudio-YYYY-MM-DD-HH-MM-SS-Reshade.png
0.reshade.png
1.reshade.png
```

Color-only PNGs are valid Gallery inputs. If both raw and packed depth match a
color file, choose the association in the input panel; it is not silently guessed.

### Batch export

Open the Gallery from the image menu and refresh its input folder. Preview a
representative image, adjust the FX, then choose **Batch export…** in the
Gallery panel or the `⋯` menu. For temporal accumulation, denoising or other
history-dependent effects, increase **Warmup frames** in the advanced options
before starting the reviewed task.

**Batch export…** reviews the range (all or selected images), the output
directory, an optional filename suffix, what to do with existing files, and
the validation counts. Advanced options contain ReShade screenshot
compatibility and **Warmup frames** (actual completed render frames). WinUI
defaults to choosing an unused output filename.

Tasks freeze presets and output settings in `.OfflineReShade.jobs/<id>/job.json`
and adjacent preset copies. Results distinguish fresh exports, hash-verified reuse,
explicit unverified skips, failures and cancellation. One failed item does not
stop later items. `⋯` › `Batch results` locates outputs and retries failed
entries; after restarting, use **Resume saved task…** in the Gallery panel or
`⋯` › `Resume saved batch…`. Keep the task directory and preset files together. Effect resource
changes require a new task. Completion and cancellation restore the original
input, unsaved FX/history, pending configuration and preview comparison. Opaque
third-party Add-on state is not covered and prevents reuse across attempts.
Zero width/height preserves each source size; explicit dimensions use one output size.

The Add-ons tab shows common WinUI controls first. Native compatibility controls,
Add-on diagnostics and ImGui capture diagnostics remain available in collapsed sections.

The FX list uses virtualization and only creates parameter controls when an
effect is expanded. Search matches effect filenames and parameter names.

## Depth Profiles

### KKS

KKS uses the ScreenshotManager camera render path and exports depth at the final
color size. KKS does not use client-side depth downsampling.

Current preferred depth format:

```text
depthoutput.rfloat
encoding: rfloat32_device_depth_little_endian
row order: bottom_to_top
value: Unity/D3D device depth, not linear depth
```

Legacy packed PNG depth can still be selected when needed:

```text
depthoutput.png
encoding: rgba8_unorm_32_device_depth
```

### KK

KK uses `OfflineDepthD3D11Bridge.dll` to read D3D11 device depth directly from
the render path. KK depth is always raw `.rfloat`.

The KK bridge may output depth at the color size or at 2x resolution. When 2x
depth is detected, the native runtime downsamples it once when the file is
loaded or hot-swapped, then reuses the uploaded `R32_FLOAT` depth texture every
frame.

Available KK downsample filters:

- `Max 2x2`: default, preserves foreground for reversed-Z depth.
- `Smooth Box 2x2`: average filter, smoother but can mix foreground/background
  at edges.

## Architecture

```text
Game plugin
  -> color/depth/metadata files
  -> OfflineReShadeWinUI.exe
  -> OfflineReShadePrototype.exe
  -> ReShade64.dll full-resolution D3D11 runtime
  -> GPU shared texture preview + full-resolution screenshot/output
```

Main components:

- `OfflineReShadeWinUI`: WinUI 3 UI, settings, gallery, batch export, and
  effect and add-on controls.
- `OfflineReShadePrototype`: native D3D11 host process that owns the ReShade
  runtime, input textures, screenshot output, and frame loop.
- Named pipe JSON-RPC: real-time control channel from WinUI to native runtime.
  Techniques, uniforms, preset saving, screenshots, and input hot-swaps are
  applied directly to the live runtime rather than by editing a preset and
  reloading.
- `OfflineReShadePreviewBridge.dll`: GPU preview bridge used to show the
  full-resolution runtime in the WinUI panel without CPU readback.
- `ReShade64.dll`: modified ReShade runtime used by the native host.

The preview panel may be zoomed and panned, but it does not change the ReShade
runtime size. `BUFFER_WIDTH` and `BUFFER_HEIGHT` stay at the selected render
resolution, so screenshots and batch output are full resolution.

## ReShade Effects and Presets

Effects are user supplied. Set `Effect Folder` to a folder containing ReShade
`.fx` and `.fxh` files. The default package layout uses `Effects` for shaders,
`Textures` for image resources, and `Addons` for `.addon64` DLLs.

The clean release package intentionally does not ship shader packs. This avoids
redistributing paid/private shaders and keeps licensing separate from the
application.

Preset changes made through the UI are applied live. Use the preset menu's
`Save preset` (`Ctrl+S`) when you want to persist the current technique and
uniform state.

## Building

Requirements:

- Windows
- Visual Studio 2022
- Windows App SDK dependencies restored by NuGet
- x64 build target

Build the main release targets with Visual Studio MSBuild:

For a complete portable distribution, use `tools/build_offline_release.ps1`.
Add `-RunIntegrationTests` for control-layer and actual native/MCP image tests;
Python with Pillow is required. The generated ZIP includes a source/version/file
hash manifest. `-BaselineArchive <previous.zip>` also produces an incremental ZIP.
The dedicated `Offline ReShade client` workflow builds actual client branches
and verifies the resulting package.

```powershell
& "C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\amd64\MSBuild.exe" OfflineReShadePrototype.vcxproj /p:Configuration=Release /p:Platform=x64 /m
& "C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\amd64\MSBuild.exe" OfflineReShadeWinUI\OfflineReShadeWinUI.csproj /p:Configuration=Release /p:Platform=x64 /m
```

Runtime output is written to:

```text
bin\x64\Release\
```

For distribution, copy the release output but exclude local settings, logs,
debug symbols, import libraries, and any `.fx` / `.fxh` shader resources.

## Troubleshooting

- Client opens but preview does not update:
  - confirm the game plugin is writing `coloroutput.png`, depth, and
    `metadata.json`;
  - confirm the input panel's `Depth profile` (KKS or KK) matches the game;
  - confirm the depth file format matches the selected game.
- KK depth is empty or low quality:
  - confirm `OfflineDepthD3D11Bridge.dll` is installed next to
    `Screencap.dll`, or configured by absolute path;
  - check the game log for bridge diagnostics.
- Gallery items are missing:
  - confirm each color image has a matching depth file;
  - supported still naming is `*-Color.png` + `*-Depth.rfloat`;
  - supported video naming is `<frame>.png` + `<frame>.depth.rfloat`.
- Effects do not appear:
  - confirm `Effect Folder` points to your shader folder;
  - the release package does not include shaders by design.
- Effects compile but textures are missing or the preview turns black:
  - place the required files in `Textures`, `<Effect Folder>\Textures`, or the
    sibling `Textures` folder next to the selected Effect Folder;
  - inspect the FX log for the exact missing filename.
- Add-ons do not appear:
  - put `.addon64` files in the package `Addons` folder, then use
    `⋯` › `Stop renderer` and apply the input again;
  - in the `Add-ons` tab, expand `Add-on diagnostics` and check `AddonPath` and
    `Load diagnostics`;
  - install any Microsoft Visual C++ runtime or companion DLLs required by the
    add-on;
  - remember that add-ons requiring live game render data may not be compatible
    with the offline host.

## License

Offline ReShade is licensed under the
[GNU Affero General Public License v3.0](LICENSE) (AGPL-3.0-only).

It is based on ReShade by Patrick Mours. ReShade's code keeps its
[BSD 3-clause license](LICENSE.md), and some ReShade source files are
dual-licensed under MIT where stated in their file headers.

The AGPL covers network use as well as distribution. If you run a modified
version of Offline ReShade for users who interact with it over a network, for
example a remote rendering service built on the MCP or automation interfaces,
you must offer those users the complete corresponding source of your version
under the same license.
