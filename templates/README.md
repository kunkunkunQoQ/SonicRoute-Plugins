# 起步模板 · Starter templates

复制所选目录到自己的开发目录，修改 `plugin.json` 的 `id`、`name`、`names` 和 `version`。这些模板只用于开发，不在插件目录登记。脚本请在已安装相应解释器的 Windows 机器上运行。

Copy a folder, choose a unique lowercase ID and update the name, translations and version. The templates target Windows SonicRoute 2.20 Beta, API 1. Drop the prepared folder onto **Plugins**, review permissions and enable it.

| 模板 · Template | 准备与预期效果 · Setup and result |
| --- | --- |
| [declarative-theme](declarative-theme/) | 直接导入。青绿色主题，侧栏快捷页可跳转到应用或自动化。JSON only, with a theme and two shortcuts. |
| [script-python](script-python/) | Python 3.7+，双管道。Displays “Python ready” using split pipes. |
| [script-powershell](script-powershell/) | Windows PowerShell 5.1，双管道。Displays “PowerShell ready”. For PowerShell 7 set `"interpreter": "pwsh"`. |
| [script-node](script-node/) | Node.js 20+，异步双工管道。Displays “Node.js ready”. |
| [native-dsp-c](native-dsp-c/) | 编译后导入，选择 DSP 目标，信号振幅减半。Build the DLL and select a target for half gain. |
| [hybrid-template](hybrid-template/) | 混合包清单。Combine the Node.js entry and DSP DLL as described below. |

## 原生与混合包 · Native and hybrid

在匹配宿主架构的 MSVC 开发者命令行中进入复制后的 `native-dsp-c`，运行以下命令。Use an MSVC developer prompt matching the host architecture.

```powershell
cl /nologo /LD /O2 /MT gain.c /link /out:gain.dll
```

- 纯 DSP 构建目录只需 `plugin.json` 和 `gain.dll`。For DSP, put only the manifest and DLL in the package folder.
- 混合包保留 [hybrid-template/plugin.json](hybrid-template/plugin.json)，将 [main.mjs](script-node/main.mjs) 和编译出的 `gain.dll` 放在同一层。For hybrid, use the hybrid manifest with those two files. The host manages the DSP node, so the script registers an empty process node list.

## 给 AI 的起步提示

> 请按 [API 1 协议](https://github.com/kunkunkunQoQ/SonicRoute/blob/Beta/docs/PLUGIN_PROTOCOL.md) 和我选的模板实现以下需求。列出每个文件的相对路径、所需权限及理由、依赖、构建和验证步骤。能用声明式完成就只用 JSON。进程只注册一次，持续读消息，连接期间每 4 秒心跳，收到 shutdown 或断开就退出。请保留根目录 plugin.json，运行数据写到 configure.data，不要记录令牌。

[打包与登记 · Packaging and submissions](../CONTRIBUTING.md)
