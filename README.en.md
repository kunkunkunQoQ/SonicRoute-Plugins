<!-- Auto-updated plugin list via scripts/render-readme.mjs -->
# 🧩 SonicRoute Plugins

[简体中文](README.md) | **English**

[![Compatibility: SonicRoute 2.20+](https://img.shields.io/static/v1?label=Compatibility&message=SonicRoute+2.20%2B&color=34A853&logo=github&logoColor=white)](https://github.com/kunkunkunQoQ/SonicRoute) [![License: MIT](https://img.shields.io/static/v1?label=License&message=MIT&color=blue)](LICENSE) [![Platform: Windows 10 | 11](https://img.shields.io/static/v1?label=Platform&message=Windows+10+%7C+11&color=blue)](https://github.com/kunkunkunQoQ/SonicRoute) [![Architecture: x64 | ARM64](https://img.shields.io/static/v1?label=Architecture&message=x64+%7C+ARM64&color=orange)](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases) [![Support on Afdian](https://img.shields.io/static/v1?label=&message=Support+on+Afdian&color=946CE6&logo=afdian&logoColor=white)](https://afdian.com/a/koukou021)

**Native plugin directory and official reference implementations for SonicRoute.**

This repository provides official plugin sources, a community plugin index, and manual installation instructions for SonicRoute on Windows, along with starter templates and zero-dependency validation scripts. Full and Lite manage plugin installations and permissions separately.

📥 [Download plugins](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases) · [Featured](#featured-plugins) · [Official](#official-plugins) · [Categories](#plugin-categories) · [Quick start](#quick-start) · [Submit a plugin](#submit-plugin) · [SonicRoute](https://github.com/kunkunkunQoQ/SonicRoute) · [Support SonicRoute](https://afdian.com/a/koukou021)

SonicRoute 2.20+ · Pure native architecture (no WebView) · Open-source official code · Manual install & permission review

<!-- PLUGINS:START -->

<a name="featured-plugins"></a>

## 🌟 Featured Plugins

No featured plugins yet. The featured list is curated by repository maintainers in [`featured.json`](featured.json).

<a name="official-plugins"></a>

## ⭐ Official Plugins (Reference Source Included)

| Plugin & source | Summary | Category | Min version | Capabilities | Download |
| --- | --- | --- | --- | --- | --- |
| **[Audio Replay](plugins/audio.replay/entry.json)** · [Source](official/audio.replay/) | Lightweight audio ShadowPlay: zero-config in-memory rolling buffer for your default playback device plus pure per-app/group isolation via the routing canvas, saving standard WAV clips by button, hotkey, tray menu, or automation (SonicRoute 2.20+, Windows x64 / ARM64). | [🛠️ Utilities](#cat-utilities) | Full / Lite ≥ 2.20 | `process/exe` `ui.page` `ui.modify_existing` `osd.show` `audio_sink` +3 | v1.0.0 · [x64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/audio.replay-v1.0.0/AudioReplay-1.0.0-win-x64.srplugin) · [arm64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/audio.replay-v1.0.0/AudioReplay-1.0.0-win-arm64.srplugin) |
| **[Endpoint Mirror](plugins/endpoint.mirror.tap/entry.json)** · [Source](official/endpoint.mirror.tap/) | Mirror audio from one playback device to one or more headsets/speakers simultaneously via host endpoint loopback and WASAPI shared output with independent per-device volume, mute, live spectrum, and latency presets (SonicRoute 2.20+, Windows x64 / ARM64). | [🤖 Routing & Automation](#cat-routing-automation) | Full / Lite ≥ 2.20 | `process/exe` `ui.page` `audio_sink` `audio.analysis` `audio.background` | v1.2.3 · [x64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/endpoint.mirror.tap-v1.2.3/EndpointMirror-1.2.3-win-x64.srplugin) · [arm64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/endpoint.mirror.tap-v1.2.3/EndpointMirror-1.2.3-win-arm64.srplugin) |

<a name="plugin-categories"></a>

## 📂 Browse by Category

🎛️ Audio & DSP (0) · 🤖 [Routing & Automation](#cat-routing-automation) (1) · 📊 UI & Monitoring (0) · 🎮 Streaming & Gaming (0) · 🔗 Integrations (0) · 🛠️ [Utilities](#cat-utilities) (1)

<a name="cat-routing-automation"></a>

### 🤖 Routing & Automation

| Plugin | Summary | Author | Compatibility | Download |
| --- | --- | --- | --- | --- |
| **[Endpoint Mirror](plugins/endpoint.mirror.tap/entry.json)** · ⭐ Official | Mirror audio from one playback device to one or more headsets/speakers simultaneously via host endpoint loopback and WASAPI shared output with independent per-device volume, mute, live spectrum, and latency presets (SonicRoute 2.20+, Windows x64 / ARM64). | kunkunkunQoQ | Full / Lite ≥ 2.20 | v1.2.3 · [x64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/endpoint.mirror.tap-v1.2.3/EndpointMirror-1.2.3-win-x64.srplugin) · [arm64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/endpoint.mirror.tap-v1.2.3/EndpointMirror-1.2.3-win-arm64.srplugin) |

<a name="cat-utilities"></a>

### 🛠️ Utilities

| Plugin | Summary | Author | Compatibility | Download |
| --- | --- | --- | --- | --- |
| **[Audio Replay](plugins/audio.replay/entry.json)** · ⭐ Official | Lightweight audio ShadowPlay: zero-config in-memory rolling buffer for your default playback device plus pure per-app/group isolation via the routing canvas, saving standard WAV clips by button, hotkey, tray menu, or automation (SonicRoute 2.20+, Windows x64 / ARM64). | kunkunkunQoQ | Full / Lite ≥ 2.20 | v1.0.0 · [x64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/audio.replay-v1.0.0/AudioReplay-1.0.0-win-x64.srplugin) · [arm64](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/download/audio.replay-v1.0.0/AudioReplay-1.0.0-win-arm64.srplugin) |

<!-- PLUGINS:END -->

<a name="install"></a>

## 🚀 Installation & Safety

Plugin packages are distributed from their own GitHub Releases. Download the `.srplugin` archive matching your host architecture (`any`, `x64`, or `arm64`).

> [!NOTE]
> This repository does not host an online store, and SonicRoute does not fetch this directory or auto-update plugins over the network. Download, import, and approve plugins manually.

> [!WARNING]
> Community plugins are maintained by third parties. A listing or matching SHA-256 does not mean the code has been security-audited. Processes and scripts run with your user privileges, and DLLs run inside the SonicRoute process. Check the publisher, requested permissions, and SHA-256 in SonicRoute before installing any `.srplugin`, and only install packages from sources you trust. If startup fails, exit the affected edition, run `SonicRoute.exe --safe-mode --main`, and disable or remove the suspect plugin.

<a name="quick-start"></a>

### 🏁 Quick start

1. **Download the package.** Pick the `.srplugin` matching your host architecture (`any`, `x64`, or `arm64`) from the lists above and drag it onto SonicRoute's **Plugins** page (supports multi-select and mixed drag-and-drop up to 64 items). During development, you can also drop a folder with `plugin.json` at its root and opt in to **directory hot reload** in plugin details.
2. **Review permissions and SHA-256.** Click the plugin name to inspect `entry.json`, verifying the publisher, SHA-256, version, runtime, and requested permissions. Importing the same ID replaces the installed copy (expanded permissions or runtime changes require re-approval).
3. **Enable manually.** Newly installed plugins start disabled. Click **Enable** once you trust the package. Script plugins require the matching interpreter, and DSP plugins need a processing target selected on the plugin card. When backing up via `.srconfig`, you can opt in to export plugin settings, DSP parameters, and persisted view state (packages, private data, and approvals are not exported).

<a name="submit-plugin"></a>

## 🛠️ Develop & Submit a Plugin

Start from one of the [six starter templates](templates/) with [`plugin.schema.json`](schema/plugin.schema.json) and the local pre-flight check `node scripts/verify-plugin.mjs <folder-or-.srplugin>`, give your AI assistant the [AI plugin guide](https://github.com/kunkunkunQoQ/SonicRoute/blob/master/docs/AI_PLUGIN_GUIDE.md) alongside your requirements, and check permissions and interfaces against the [plugin protocol](https://github.com/kunkunkunQoQ/SonicRoute/blob/master/docs/PLUGIN_PROTOCOL.md). Browse the [official source directory](official/) for reference implementations.

Before submitting a community plugin, publish the packed `.srplugin` to your own repository's GitHub Releases (tag `<id>-v<version>`), then open a PR adding `plugins/<id>/entry.json` following the [packaging and submission guide](CONTRIBUTING.md). `featured.json` is maintained exclusively by repository maintainers; community PRs must not self-nominate.

<details>
<summary>Directory conventions and <code>entry.json</code> quick reference</summary>

- `plugins/<id>/entry.json`: One registry entry per plugin, containing only `entry.json`. Never commit `.srplugin`, `.dll`, `.exe`, or other binary artifacts to Git.
- `official/<id>/`: Official reference sources only. Community entries keep `official: false` and omit `sourceDir`.
- `featured.json`: Root-level featured list curated by maintainers. Each item accepts `id` and optional `reason` (`zh-CN` / `en-US`).
- Required fields: `id`, `official`, `name`, `summary`, `author`, `repo`, `license`, `category`, `runtime`, `entryKind`, `editions`, `minHostVersion`, `permissions`, `releases`.
- Fixed categories (`category`): `audio-dsp` (Audio & DSP), `routing-automation` (Routing & Automation), `ui-monitoring` (UI & Monitoring), `streaming-gaming` (Streaming & Gaming), `integration` (Integrations), `utilities` (Utilities).
- Validation commands: `node scripts/verify-plugin.mjs <folder-or-.srplugin>`, `node --test scripts/tests.mjs`, `node scripts/validate.mjs`, and `node scripts/render-readme.mjs --check` (add `--online` after publishing the Release).

</details>

<a name="faq"></a>

## ❓ Common Questions

**Does SonicRoute automatically download or update plugins from this repository?**

No. SonicRoute does not include an online plugin store and does not fetch this directory over the network. Download `.srplugin` files manually from the corresponding GitHub Releases, drop them onto **Plugins**, and enable them after reviewing permissions.

**Are plugins shared between Full and Lite editions?**

Installations and permissions are isolated per edition. If a plugin lists both `Full` and `Lite` in `editions`, import and approve it in each edition separately. Plugins that list only one edition should be used in that edition.

**What is the difference between script plugins and native DLL plugins?**

Declarative plugins contain JSON configuration only. Script and process plugins run as separate processes with your user privileges and require the corresponding interpreter (such as Python, PowerShell, or Node.js). DLLs in native DSP or hybrid plugins load directly inside the SonicRoute process and must match the host architecture (`x64` or `arm64`).

**What should I do if a plugin prevents SonicRoute from starting?**

Exit the affected SonicRoute edition, run `SonicRoute.exe --safe-mode --main` from a terminal to enter safe mode, and then disable or remove the suspect plugin.

**How can a plugin be added to Featured Plugins?**

[`featured.json`](featured.json) is curated manually by repository maintainers based on usefulness, code transparency, and maintenance status. Community PRs must not self-nominate in `entry.json` or `featured.json`. List the plugin first using the [submission guide](CONTRIBUTING.md), or open an [Issue](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/issues/new/choose) to suggest it.

<a name="docs"></a>

## 📚 Documentation & Links

| Topic | Links |
| --- | --- |
| Packaging, registration, and PR workflow | [Packaging and submissions](CONTRIBUTING.md) · [`entry.schema.json`](schema/entry.schema.json) · [`plugin.schema.json`](schema/plugin.schema.json) |
| Starter templates and official source | [Starter templates](templates/) · [Official source directory](official/) |
| Host protocol and AI development guide | [API 1 protocol](https://github.com/kunkunkunQoQ/SonicRoute/blob/master/docs/PLUGIN_PROTOCOL.md) · [AI plugin guide](https://github.com/kunkunkunQoQ/SonicRoute/blob/master/docs/AI_PLUGIN_GUIDE.md) |
| Security policy and issue reporting | [Security Policy](SECURITY.md) · [Open an Issue](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/issues/new/choose) · [SonicRoute](https://github.com/kunkunkunQoQ/SonicRoute) |

<a name="license"></a>

## 📜 License

The scripts, schema, and templates in this repository use the [MIT License](LICENSE). Each plugin uses the license listed in its `entry.json` and source repository; packages are hosted on each author's GitHub Releases.
