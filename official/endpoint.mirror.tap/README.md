# 设备跟播 · Endpoint Mirror 1.2.3

适用 SonicRoute 2.20 Beta / Windows x64。安装时将 .srplugin 拖入「插件」页，核对权限并手动启用。已安装同版本的用户可手动重新导入，不会以新版本号提示升级。

选择原播放设备和跟播设备。通过宿主端点环回取流，用 WASAPI 共享模式输出；不改变默认设备、不录音、不联网。请勿手动接入内部采集节点或与反向跟播同时使用。透明页面和设备卡片保持不变。

## Native AOT 构建

使用 .NET 10 SDK、MSVC x64、Windows SDK 与 Python 3：

```powershell
dotnet publish Mirror.csproj -c Release -r win-x64 -o build
python pack.py
dotnet run --project fixture/Fixture.csproj -c Release -- build/EndpointMirror.exe
```

不需要额外安装 .NET 运行时。Windows 独立夹具验证了真实命名管道、实际播放端点枚举与 WASAPI 启动、静音 PCM 共享环消费、源不匹配拒绝和退出。未做双设备实际听测、延时对比或在日用 SonicRoute 中导入测试。
