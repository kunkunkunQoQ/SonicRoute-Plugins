# 起步模板 · Starter templates

复制所选目录到自己的开发目录，修改 `plugin.json` 的 `id`、`name`、`names`、`description` 和 `version`（目标为 Windows SonicRoute 2.20+，API 1）。这些模板只用于开发，不在插件目录登记。脚本请在已安装相应解释器的 Windows 机器上运行。

Copy a folder, choose a unique lowercase ID, and update the name, descriptions, and version. All templates target Windows SonicRoute 2.20+ (API 1) and include the 2.20 compatibility metadata (`minHostVersion`, `editions`, `arch`). Drop the prepared folder onto **Plugins**, review permissions, and enable it.

| 模板 · Template | 准备与预期效果 · Setup and result |
| --- | --- |
| [declarative-theme](declarative-theme/) | 直接导入。青绿色主题，侧栏快捷页可跳转到应用或自动化。JSON only, with a theme and two shortcuts. |
| [script-python](script-python/) | Python 3.7+，双管道 + 线程锁心跳。Displays “Python ready” using split pipes. |
| [script-powershell](script-powershell/) | Windows PowerShell 5.1，双管道。Displays “PowerShell ready”. For PowerShell 7 set `"interpreter": "pwsh"`. |
| [script-node](script-node/) | Node.js 20+，异步双工管道。Displays “Node.js ready”. |
| [native-dsp-c](native-dsp-c/) | 编译后导入，选择 DSP 目标，支持实时增益滑块、旁路与曲线预览（含 v1 回退）。Build the DLL for real-time gain/bypass controls and curve preview. |
| [hybrid-template](hybrid-template/) | 混合包（含 Node.js 侧栏界面 `main.mjs` + `dsp.get`/`dsp.set` 桥接），放入编译出的 `gain.dll` 即可运行。Combine with the compiled `gain.dll` for a native sidebar UI synced to the paired DSP. |

## 原生与混合包 · Native and hybrid

在匹配宿主架构（x64 或 ARM64）的 MSVC 开发者命令行中进入复制后的 `native-dsp-c`，运行以下命令（为 ARM64 构建时请同步把 `plugin.json` 的 `"arch"` 改为 `"arm64"`）。Use an MSVC developer prompt matching the host architecture (`x64` or `arm64`, updating `"arch"` in `plugin.json` accordingly):

```powershell
cl /nologo /LD /O2 /MT /utf-8 gain.c /link /out:gain.dll
```

- 纯 DSP 构建目录只需 `plugin.json` 和 `gain.dll`。For pure DSP, put only the manifest and DLL in the package folder.
- 混合包保留 [hybrid-template/plugin.json](hybrid-template/plugin.json) 与 [hybrid-template/main.mjs](hybrid-template/main.mjs)，把编译出的 `gain.dll` 放到同一目录。The host manages the paired `audio_dsp` node, so `main.mjs` registers an empty process node list and controls parameters via `dsp.get` / `dsp.set`.

## 编辑器补全与本地预检 · Editor Schema & Pre-flight Check

- **JSON Schema**：仓库提供 [`schema/plugin.schema.json`](../schema/plugin.schema.json) 供 IDE 补全。**请勿**在 `plugin.json` 内添加 `"$schema"` 字段（SonicRoute 宿主严格拒绝未知字段），改为在编辑器的 `json.schemas` 设置中关联该文件。
- **本地预检**：导入或打包前可运行离线校验（检查 UTF-8 无 BOM、严格字段、权限、节点、声明式 UI 和路径安全）：

```powershell
node scripts/verify-plugin.mjs path/to/your-plugin-folder
```

## 给 AI 的起步提示

> 请按 [API 1 协议](https://github.com/kunkunkunQoQ/SonicRoute/blob/master/docs/PLUGIN_PROTOCOL.md) 与 [AI 插件速查页](https://github.com/kunkunkunQoQ/SonicRoute/blob/master/docs/AI_PLUGIN_GUIDE.md) 以及我选的模板实现以下需求。列出每个文件的相对路径、所需权限及理由、依赖、构建和验证步骤。能用声明式完成就只用 JSON。`plugin.json` 必须使用无 BOM UTF-8 且不含未知字段（不要写 `$schema`），补齐 `minHostVersion`、`editions` 与 `arch`。进程只注册一次，持续读消息，连接期间每 4 秒心跳，收到 `shutdown` 或断开就退出，运行数据写到 `configure.data`，不要记录令牌。

[打包与登记 · Packaging and submissions](../CONTRIBUTING.md)
