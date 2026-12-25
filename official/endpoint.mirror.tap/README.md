# 设备跟播 · Endpoint Mirror 1.2.3

适用 SonicRoute 2.20+（Windows x64 / ARM64，Full 与 Lite）。安装时将对应架构的 `.srplugin` 拖入 SonicRoute「插件」页，核对权限并手动启用。

## 功能特性

- **原生零依赖 Native AOT**：无第三方音频库依赖、无需单独安装 .NET 运行时，通过纯 Win32 CoreAudio COM 与零分配 `float32` 环形缓冲以 WASAPI 共享模式输出。
- **不改路由且隐藏内部节点**：使用 SonicRoute 2.20 的 `internal: true` 内部采集节点（不在路由画布和输出选择器中出现），不修改系统默认设备或应用路由，不录音、不联网。
- **独立音量、静音与缓冲档位**：支持 0%–200% 平滑无爆音增益调节、一键静音、原生峰值音量条、一键交换来源/目标设备，以及低延迟 / 平衡 / 稳定三档缓冲模式。
- **原生体验与低闲时开销**：保留透明页面背景与半透明设备卡片，使用原生 `device_picker` 自动对齐宿主设备别名与隐藏项；支持简体中文、繁體中文与 English 随宿主语言实时切换；页面挂起时停止遥测刷新，通过 `ui.patch_nav` 在侧栏显示 `LIVE` 状态徽标。

所需权限：`ui.page`、`audio_sink`、`audio.analysis`、`audio.background`。请勿同时开启双向反向跟播以避免回声环路。

## 构建与验证

使用 .NET 10 SDK、MSVC（x64 / ARM64）、Windows SDK 与 Node.js 20+：

```powershell
# 在已配置对应架构 MSVC 环境的 PowerShell 中执行
./build.ps1 -Arch x64 -RunFixture
./build.ps1 -Arch arm64
```

也可以手动发布并用 `pack.py` 打包：

```powershell
dotnet publish Mirror.csproj -c Release -r win-x64 -o build
python pack.py x64
dotnet run --project fixture/Fixture.csproj -c Release -- build/EndpointMirror.exe
```

第三方许可证说明见 `licenses/`。
