# 设备跟播 · Endpoint Mirror 1.2.3

适用 SonicRoute 2.20+（Windows x64 / ARM64，Full 与 Lite）。安装时将对应架构的 `.srplugin` 拖入 SonicRoute「插件」页，核对权限并手动启用。

## 功能特性

- **开箱即用、一步配好**：
  - 默认「听哪台」直接跟随当前系统默认播放设备（也可指定任意具体播放设备），只需在「传给谁」里选第二台耳机或音箱、点一下「开始跟播」即可两台同时出声。
  - 通过原生 CoreAudio `IMMNotificationClient` 事件驱动监听设备热插拔与默认输出切换（零周期轮询）：耳机拔插自动感知、默认播放设备切换时自动无缝跟播，若默认设备切到目标设备会自动停止防止回声环路。
- **SonicRoute 原生视觉与全交互动效**：
  - 采用与 SonicRoute 设置页/快捷键页一致的原生排版（大标题 + 一句话说明 + 状态徽章、原生 `section_header` 分区标题、`card` 与折叠 `collapsible` 面板），并内置 **32 段实时对数频谱条**（共享宿主现有 `audio.tap` 采集流，零额外采集线程，停止或隐藏页面零闲时 CPU）。
  - 所有操作（换设备、对调、拖动 0%–200% 音量滑块、静音、还原 100%、切换「低延迟 / 平衡（推荐）/ 更稳防卡」180ms 滑动分段标签 `tabs`）均走 `ui.patch_state` 就地增量更新，不重建视图、不丢动效也不打断音量滑块拖拽。
- **原生零依赖 Native AOT 与低闲时开销**：
  - 无第三方音频库或运行时依赖，纯 Win32 CoreAudio COM + 零分配 `float32` 环形缓冲以 WASAPI 共享模式输出，5 ms 无爆音增益平滑渐变；独立后台管道读通道防零缓冲管道死锁。
  - 使用 SonicRoute 2.20 的 `internal: true` 内部采集节点（不在路由画布和输出选择器中出现），不修改系统默认设备或应用路由，不录音、不联网；支持简体中文、繁體中文与 English 随宿主语言实时切换；页面挂起时停止遥测刷新，通过 `ui.patch_nav` 在侧栏显示 `LIVE` 状态徽标。

所需权限：`ui.page`、`audio_sink`、`audio.analysis`、`audio.background`。请勿同时开启双向反向跟播以避免回声环路。

## 构建与验证

使用 .NET 10 SDK、MSVC（x64 / ARM64）、Windows SDK 与 Node.js 20+：

```powershell
# 构建 x64 并运行隔离协议、动效与 WASAPI 校验夹具
./build.ps1 -Arch x64 -RunFixture

# 交叉构建 arm64（自动识别本机 MSVC ARM64 工具链缓存，也可传 -ToolCache）
./build.ps1 -Arch arm64
```

第三方许可证说明见 `licenses/`。
