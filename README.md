<!-- Auto-updated plugin list via scripts/render-readme.mjs -->
# 🧩 音跃插件仓库 SonicRoute-Plugins

**简体中文** | [English](README.en.md)

[![兼容版本：SonicRoute 2.20+](https://img.shields.io/static/v1?label=%E5%85%BC%E5%AE%B9%E7%89%88%E6%9C%AC&message=SonicRoute+2.20%2B&color=34A853&logo=github&logoColor=white)](https://github.com/kunkunkunQoQ/SonicRoute) [![许可证：MIT](https://img.shields.io/static/v1?label=%E8%AE%B8%E5%8F%AF%E8%AF%81&message=MIT&color=blue)](LICENSE) [![系统：Windows 10 | 11](https://img.shields.io/static/v1?label=%E7%B3%BB%E7%BB%9F&message=Windows+10+%7C+11&color=blue)](https://github.com/kunkunkunQoQ/SonicRoute) [![架构：x64 | ARM64](https://img.shields.io/static/v1?label=%E6%9E%B6%E6%9E%84&message=x64+%7C+ARM64&color=orange)](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases) [![在爱发电赞助](https://img.shields.io/static/v1?label=&message=%E5%9C%A8%E7%88%B1%E5%8F%91%E7%94%B5%E8%B5%9E%E5%8A%A9&color=946CE6&logo=afdian&logoColor=white)](https://afdian.com/a/koukou021)

**为音跃 SonicRoute 打造的原生插件目录与官方参考实现。**

本仓库提供 Windows 版 SonicRoute 的官方插件源码、社区插件索引与安全安装方式，附带起步模板和零依赖校验脚本。Full 与 Lite 分别管理插件安装与权限授权。

📥 [下载插件](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases) · [推荐插件](#featured-plugins) · [官方插件](#official-plugins) · [插件分类](#plugin-categories) · [快速安装](#quick-start) · [提交插件](#submit-plugin) · [SonicRoute 主仓](https://github.com/kunkunkunQoQ/SonicRoute) · [支持 SonicRoute](https://afdian.com/a/koukou021)

SonicRoute 2.20+ · 纯原生架构（无 WebView） · 官方源码开源 · 手动安装与权限确认

<!-- PLUGINS:START -->

<a name="featured-plugins"></a>

## 🌟 推荐插件

暂无推荐插件。推荐列表由仓库维护者在 [`featured.json`](featured.json) 中统一管理。

<a name="official-plugins"></a>

## ⭐ 官方插件（含参考源码）

| 插件与源码 | 简介 | 分类 | 最低版本 | 能力标签 | 下载 |
| --- | --- | --- | --- | --- | --- |
| **[音频时光机](plugins/audio.replay/entry.json)** · [源码](official/audio.replay/) | 轻量原生“音频版 ShadowPlay”：默认无感内存循环缓冲当前播放设备，也支持通过路由画布纯净隔离应用或分组（含 90 秒离线抢救窗口），一键、快捷键、托盘或自动化规则即可保存标准 WAV，支持试听与定位（适用于 SonicRoute 2.20+，Windows x64 / ARM64）。 | [🛠️ 实用工具](#cat-utilities) | Full / Lite ≥ 2.20 | `process/exe` `ui.page` `ui.modify_existing` `osd.show` `audio_sink` +3 | v1.0.0 · [x64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/audio.replay-v1.0.0/AudioReplay-1.0.0-win-x64.srplugin) · [arm64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/audio.replay-v1.0.0/AudioReplay-1.0.0-win-arm64.srplugin) |
| **[设备跟播](plugins/endpoint.mirror.tap/entry.json)** · [源码](official/endpoint.mirror.tap/) | 把一台播放设备的声音通过宿主端点环回与 WASAPI 共享模式实时同步给一台或多台耳机/音箱，支持每台独立音量、静音、实时频谱、热增删设备与缓冲档位，不改默认设备或应用路由（适用于 SonicRoute 2.20+，Windows x64 / ARM64）。 | [🤖 路由与自动化](#cat-routing-automation) | Full / Lite ≥ 2.20 | `process/exe` `ui.page` `audio_sink` `audio.analysis` `audio.background` | v1.2.3 · [x64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/endpoint.mirror.tap-v1.2.3/EndpointMirror-1.2.3-win-x64.srplugin) · [arm64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/endpoint.mirror.tap-v1.2.3/EndpointMirror-1.2.3-win-arm64.srplugin) |

<a name="plugin-categories"></a>

## 📂 插件分类

🎛️ 音频与 DSP (0) · 🤖 [路由与自动化](#cat-routing-automation) (1) · 📊 界面与监控 (0) · 🎮 直播与游戏 (0) · 🔗 外部联动 (0) · 🛠️ [实用工具](#cat-utilities) (1)

<a name="cat-routing-automation"></a>

### 🤖 路由与自动化

| 插件 | 简介 | 作者 | 兼容性 | 下载 |
| --- | --- | --- | --- | --- |
| **[设备跟播](plugins/endpoint.mirror.tap/entry.json)** · ⭐ 官方 | 把一台播放设备的声音通过宿主端点环回与 WASAPI 共享模式实时同步给一台或多台耳机/音箱，支持每台独立音量、静音、实时频谱、热增删设备与缓冲档位，不改默认设备或应用路由（适用于 SonicRoute 2.20+，Windows x64 / ARM64）。 | kunkunkunQoQ | Full / Lite ≥ 2.20 | v1.2.3 · [x64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/endpoint.mirror.tap-v1.2.3/EndpointMirror-1.2.3-win-x64.srplugin) · [arm64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/endpoint.mirror.tap-v1.2.3/EndpointMirror-1.2.3-win-arm64.srplugin) |

<a name="cat-utilities"></a>

### 🛠️ 实用工具

| 插件 | 简介 | 作者 | 兼容性 | 下载 |
| --- | --- | --- | --- | --- |
| **[音频时光机](plugins/audio.replay/entry.json)** · ⭐ 官方 | 轻量原生“音频版 ShadowPlay”：默认无感内存循环缓冲当前播放设备，也支持通过路由画布纯净隔离应用或分组（含 90 秒离线抢救窗口），一键、快捷键、托盘或自动化规则即可保存标准 WAV，支持试听与定位（适用于 SonicRoute 2.20+，Windows x64 / ARM64）。 | kunkunkunQoQ | Full / Lite ≥ 2.20 | v1.0.0 · [x64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/audio.replay-v1.0.0/AudioReplay-1.0.0-win-x64.srplugin) · [arm64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/audio.replay-v1.0.0/AudioReplay-1.0.0-win-arm64.srplugin) |

<!-- PLUGINS:END -->

<a name="install"></a>

## 🚀 安装与安全说明

所有插件包均通过对应仓库的 GitHub Releases 分发，可按宿主架构选择 `any`、`x64` 或 `arm64` 的 `.srplugin` 文件。

> [!NOTE]
> 本仓库不内置在线商店，SonicRoute 也不会联网拉取本插件目录或自动下载更新。所有插件均需手动下载、导入并确认授权。

> [!WARNING]
> 社区插件由第三方维护。被本仓库收录或校验 SHA-256 一致，均不代表代码经过安全审计。进程与脚本拥有当前用户权限，DLL 在 SonicRoute 宿主进程内运行。安装 `.srplugin` 前请在 SonicRoute 中核对发布者、权限与 SHA-256，只安装可信来源的包。若启动异常，先退出当前版型，运行 `SonicRoute.exe --safe-mode --main`，再停用或移除可疑插件。

<a name="quick-start"></a>

### 🏁 快速上手

1. **下载安装包。** 从上方列表中选择适合当前宿主架构（`any`、`x64` 或 `arm64`）的 `.srplugin` 下载，拖入 SonicRoute 的「插件」页（支持多选与混合拖放最多 64 项）。开发时也可以直接拖入根目录包含 `plugin.json` 的文件夹，并在详情页按需开启「目录热重载」。
2. **核对权限与哈希。** 点击条目名称查看 `entry.json`，确认发布者、SHA-256、版本、运行时及请求的权限。导入相同 ID 的包会覆盖已安装版本（权限扩大或切换运行时须重新授权）。
3. **手动启用。** 首次安装的插件默认停用。确认信任后点击「启用」。脚本插件需要本机已安装对应解释器，DSP 插件还需在插件卡片上选择处理目标。通过 `.srconfig` 备份配置时，可单独勾选导出插件设置、DSP 参数与持久视图状态（不含包体、私有数据与授权）。

<a name="submit-plugin"></a>

## 🛠️ 开发与提交插件

你可以从[六套起步模板](templates/)开始，配合 [`plugin.schema.json`](schema/plugin.schema.json) 与本地预检 `node scripts/verify-plugin.mjs <目录或包>` 开发；也可以把需求与主仓的 [AI 插件速查页](https://github.com/kunkunkunQoQ/SonicRoute/blob/master/docs/AI_PLUGIN_GUIDE.md) 一起交给 AI 辅助编写，并用[完整协议](https://github.com/kunkunkunQoQ/SonicRoute/blob/master/docs/PLUGIN_PROTOCOL.md)核对权限和接口。需要参考实现时可查看[官方源码目录](official/)。

提交社区插件前，请先将打包好的 `.srplugin` 发布到自己仓库的 GitHub Releases（Tag 为 `<id>-v<version>`），再按[打包与登记指南](CONTRIBUTING.md)提交 `plugins/<id>/entry.json` PR。`featured.json` 由仓库维护者手动管理，社区 PR 不得自荐。

<details>
<summary>目录约定与 <code>entry.json</code> 字段速查</summary>

- `plugins/<id>/entry.json`：每个插件唯一一条登记记录，只含 `entry.json`，禁止向 Git 提交 `.srplugin`、`.dll`、`.exe` 或其他二进制产物。
- `official/<id>/`：仅用于官方插件参考源码；社区条目保持 `official: false` 且省略 `sourceDir`。
- `featured.json`：根目录推荐列表，由仓库维护者手动维护；每项支持 `id` 和可选的 `reason`（`zh-CN` / `en-US`）。
- 必填字段：`id`、`official`、`name`、`summary`、`author`、`repo`、`license`、`category`、`runtime`、`entryKind`、`editions`、`minHostVersion`、`permissions`、`releases`。
- 固定分类（`category`）：`audio-dsp`（音频与 DSP）、`routing-automation`（路由与自动化）、`ui-monitoring`（界面与监控）、`streaming-gaming`（直播与游戏）、`integration`（外部联动）、`utilities`（实用工具）。
- 校验命令：`node scripts/verify-plugin.mjs <目录或.srplugin>`、`node --test scripts/tests.mjs`、`node scripts/validate.mjs`、`node scripts/render-readme.mjs --check`（发布 Release 后加 `--online`）。

</details>

<a name="faq"></a>

## ❓ 常见问题

**SonicRoute 会自动下载或更新这里的插件吗？**

不会。SonicRoute 不内置在线商店，也不会联网拉取本目录。请从对应仓库的 Releases 手动下载 `.srplugin`，拖入「插件」页并在确认权限后启用。

**Full 版和 Lite 版的插件是通用的吗？**

安装和授权按版型独立管理。若插件的 `editions` 同时列出 `Full` 和 `Lite`，可在两边分别导入和授权；仅支持单个版型的插件请在对应版型中使用。

**脚本插件和原生 DLL 插件有什么区别？**

声明式插件只包含 JSON 配置；脚本或进程插件作为独立进程运行，拥有当前用户权限并需要对应解释器（如 Python、PowerShell、Node.js）；原生 DSP 或混合插件中的 DLL 会直接加载到 SonicRoute 宿主进程内运行，必须与宿主架构匹配（`x64` 或 `arm64`）。

**插件导致 SonicRoute 无法正常启动怎么办？**

先退出当前版型的 SonicRoute，在终端运行 `SonicRoute.exe --safe-mode --main` 进入安全模式，然后停用或移除可疑插件。

**如何让自己的插件进入「推荐插件」？**

[`featured.json`](featured.json) 由仓库维护者根据实用性、代码透明度与维护状态手动管理，社区 PR 不得在 `entry.json` 或 `featured.json` 中自荐。可以先按[打包与登记指南](CONTRIBUTING.md)完成登记，或通过 [Issue](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/issues/new/choose) 推荐插件。

<a name="docs"></a>

## 📚 相关文档与链接

| 想了解什么 | 文档 |
| --- | --- |
| 打包、登记与 PR 流程 | [打包与登记指南](CONTRIBUTING.md) · [`entry.schema.json`](schema/entry.schema.json) · [`plugin.schema.json`](schema/plugin.schema.json) |
| 起步模板与官方源码 | [起步模板](templates/) · [官方源码目录](official/) |
| 宿主协议与 AI 开发指引 | [API 1 协议](https://github.com/kunkunkunQoQ/SonicRoute/blob/master/docs/PLUGIN_PROTOCOL.md) · [AI 插件速查页](https://github.com/kunkunkunQoQ/SonicRoute/blob/master/docs/AI_PLUGIN_GUIDE.md) |
| 安全边界与问题反馈 | [安全政策](SECURITY.md) · [提交 Issue](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/issues/new/choose) · [SonicRoute 主仓](https://github.com/kunkunkunQoQ/SonicRoute) |

<a name="license"></a>

## 📜 许可证

本仓库的脚本、Schema 与模板采用 [MIT](LICENSE) 许可证。各插件的许可证以对应 `entry.json` 及源码仓库为准；安装包存放在各作者仓库的 GitHub Releases 中。
