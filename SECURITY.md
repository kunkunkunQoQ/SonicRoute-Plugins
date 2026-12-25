# 安全政策 · Security Policy

## 信任边界 · Trust Model

SonicRoute 2.20+ 原生插件宿主采用手动安装与显式权限确认机制，**不提供操作系统级沙箱**：

- **纯声明式插件（`declarative`）**：仅包含 JSON 界面、主题、快捷键或低频事件配置，无可执行代码或子进程。
- **进程与脚本插件（`process` / `.exe` / `.ps1` / `.py` / `.js` / `.mjs`）**：以当前 Windows 用户的系统权限运行。`permissions` 仅限制宿主协议调用，不能阻止插件访问本地文件或网络。
- **原生 DLL 与混合插件（`native_dsp` / `hybrid`）**：DLL 直接加载到 SonicRoute 宿主进程内运行，可访问宿主内存；异常、死循环或内存损坏可能导致宿主无响应或退出。
- **校验范围说明**：本仓库收录条目、离线/在线校验通过或 SHA-256 哈希一致，**仅验证发布包与登记清单一致，不代表第三方代码经过人工安全审计**。

SonicRoute 2.20+ uses manual installation and explicit permission approval without OS-level sandboxing:

- **Declarative (`declarative`)**: JSON configuration only; no executable code or child process.
- **Process & script plugins (`process`)**: Run with the current Windows user's privileges. `permissions` only gate SonicRoute host protocol calls, not OS filesystem or network access.
- **Native DSP & hybrid plugins (`native_dsp`, `hybrid`)**: Load DLLs directly inside the SonicRoute host process.
- **Verification scope**: A directory listing or passing SHA-256 check confirms archive/manifest integrity only; it is **not** a security audit of third-party code.

## 紧急恢复 · Safe Mode Recovery

如果某个插件导致 SonicRoute 无法正常启动或运行异常：

1. 先完全退出受影响版型（Full 或 Lite）的 SonicRoute。
2. 在终端运行：

```powershell
SonicRoute.exe --safe-mode --main
```

3. 安全模式不会启动任何进程/脚本、加载 DLL、调用驱动安装器或应用插件主题。请在「插件」页停用或移除可疑插件，再正常启动。

## 报告安全或恶意插件问题 · Reporting Security Issues

如发现以下情况，请及时报告：

- 某个已登记插件的 Release 资产被静默替换、下载失效或 SHA-256 与 `entry.json` 不一致；
- 社区插件存在恶意行为、未披露的联网/提权行为、伪造官方身份或权限声明与实际行为严重不符；
- 本仓库脚本或校验流程存在可绕过的安全漏洞。

请通过以下方式联系维护者：

- **可疑/恶意插件或校验绕过漏洞**：优先使用本仓库的 [GitHub Private Vulnerability Reporting](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/security/advisories/new)（若已开启），或提交标注 `[Security]` 的 [Issue](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/issues/new/choose)（切勿在公开 Issue 中粘贴凭据、令牌或恶意可执行文件）。
- **SonicRoute 宿主本身的安全问题**：请报告至 [SonicRoute 主仓](https://github.com/kunkunkunQoQ/SonicRoute/security)。
