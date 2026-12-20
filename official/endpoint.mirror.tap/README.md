# 设备跟播 · Endpoint Mirror

这是 [1.2.2 正式版](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/tag/endpoint.mirror.tap-v1.2.2) 的插件源码。目标为 Windows x64 与 SonicRoute 2.20 Beta（API 1）。安装时请下载 Release 中的 .srplugin，拖入「插件」页，核对权限并手动启用。

选择原播放设备和另一台跟播设备后，插件通过宿主的端点环回采集及 WASAPI 共享模式送出声音。不改默认设备或应用路由，不录音、不联网、不自动启动。不要手动把应用或设备路由到插件内部采集节点，也不要同时运行旧版跟播或反向跟播。

1.2.2 会核对宿主提供的音源标识；刷新发现任一已选端点断开时停止，不擅自改选设备。请求权限：ui.page、audio_sink、audio.analysis、audio.background。已在 Beta e57dd73 上核对协议，通过构建、离线协议、环形缓冲及布局回归；维护者已确认完成测试（未涵盖全量真机与端到端延迟基准）。

## 1.2.3 界面测试版

[下载透明背景测试版](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/tag/endpoint.mirror.tap-v1.2.3)。取消页面底色，设备卡片改为半透明，文字、按钮和音频逻辑不变。适用 SonicRoute 2.20 Beta、Windows x64。离线布局和协议回归通过；Windows 实际合成效果未验收。正式下载仍为 [1.2.2](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/releases/tag/endpoint.mirror.tap-v1.2.2)。

## 构建

在此目录使用 .NET 10 SDK 和 Python 3：

```sh
dotnet publish Mirror.csproj -r win-x64 --self-contained -c Release -p:PublishSingleFile=true -o build
python pack.py
```

当前源码构建输出 `EndpointMirror-1.2.3-win-x64.srplugin`。重新构建结果可能因 SDK 或 ZIP 元数据而异。第三方依赖声明见 `licenses/`。
