# SonicRoute 插件目录

**简体中文** · [English](README.en.md) · [SonicRoute 主仓库](https://github.com/kunkunkunQoQ/SonicRoute)

这里集中登记 Windows 版 [SonicRoute](https://github.com/kunkunkunQoQ/SonicRoute) 的官方与社区插件。请使用带有「插件」页的版本。当前模板面向 **2.20 Beta · API 1**，Full 和 Lite 分别管理安装与授权。

## 三步安装

1. **拖入插件页**　选择下方适合宿主架构的 `.srplugin` 下载，直接拖到 SonicRoute 的「插件」页。开发时也可以拖入直接含 `plugin.json` 的文件夹。
2. **核对权限**　点击目录中的插件名查看登记信息，核对发布者、SHA-256、版本、运行时和请求的权限。同 ID 安装会覆盖旧版。
3. **启用**　首次安装默认停用。确认信任后点击「启用」。脚本需要对应解释器，DSP 还要在插件卡片选择处理目标。

> **安全提醒**　收录及哈希一致都不能保证代码安全。进程和脚本拥有当前用户权限，DLL 在宿主内运行。只安装可信来源的包。若启动异常，先退出当前版型，运行 `SonicRoute.exe --safe-mode --main`，再停用或移除可疑插件。

## 用 AI 写插件

从[六套起步模板](templates/)选一种，把需求和主仓的 [AI 插件速查页](https://github.com/kunkunkunQoQ/SonicRoute/blob/Beta/docs/AI_PLUGIN_GUIDE.md) 一起交给 AI。用[完整协议](https://github.com/kunkunkunQoQ/SonicRoute/blob/Beta/docs/PLUGIN_PROTOCOL.md)核对权限和接口。需要参考实现时可查看[官方源码目录](official/)。

[打包与登记指南](CONTRIBUTING.md) · [推荐插件或反馈问题](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/issues/new/choose)

## 插件列表

<!-- PLUGINS:START -->

### 官方插件

暂时没有已发布的官方插件。可以先从[起步模板](templates/)动手。

### 社区插件

还没有社区插件。欢迎[登记你的插件](CONTRIBUTING.md)。

<!-- PLUGINS:END -->

## 仓库许可

本仓库的脚本和模板使用 [MIT](LICENSE)。各插件的许可见登记信息和对应源码仓库。发布包存放在作者的 Releases 中。
