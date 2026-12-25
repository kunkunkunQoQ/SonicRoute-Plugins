internal static class Strings
{
    internal enum Lang { ZhCn, ZhTw, EnUs }

    internal static Lang Parse(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return Lang.ZhCn;
        if (code.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) ||
            code.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase) ||
            code.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase)) return Lang.ZhTw;
        if (code.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return Lang.ZhCn;
        return Lang.EnUs;
    }

    internal static string T(Lang lang, string key) => (lang, key) switch
    {
        (Lang.ZhCn, "title") => "音频时光机",
        (Lang.ZhTw, "title") => "音訊時光機",
        (Lang.EnUs, "title") => "Audio Replay",

        (Lang.ZhCn, "badge.paused") => "已暂停",
        (Lang.ZhTw, "badge.paused") => "已暫停",
        (Lang.EnUs, "badge.paused") => "Paused",

        (Lang.ZhCn, "badge.buffering") => "正在缓冲",
        (Lang.ZhTw, "badge.buffering") => "正在緩衝",
        (Lang.EnUs, "badge.buffering") => "Buffering",

        (Lang.ZhCn, "badge.standby") => "待机 · 等待声音",
        (Lang.ZhTw, "badge.standby") => "待機 · 等待聲音",
        (Lang.EnUs, "badge.standby") => "Armed · Silent",

        (Lang.ZhCn, "badge.connecting") => "正在连接",
        (Lang.ZhTw, "badge.connecting") => "正在連線",
        (Lang.EnUs, "badge.connecting") => "Connecting",

        (Lang.ZhCn, "badge.waiting_device") => "等待播放设备",
        (Lang.ZhTw, "badge.waiting_device") => "等待播放裝置",
        (Lang.EnUs, "badge.waiting_device") => "Waiting device",

        (Lang.ZhCn, "badge.waiting_route") => "等待画布转发",
        (Lang.ZhTw, "badge.waiting_route") => "等待畫布轉發",
        (Lang.EnUs, "badge.waiting_route") => "Waiting route",

        (Lang.ZhCn, "badge.check") => "需要检查",
        (Lang.ZhTw, "badge.check") => "需要檢查",
        (Lang.EnUs, "badge.check") => "Check status",

        (Lang.ZhCn, "src.active_device") => "当前来源：播放设备 · {0}",
        (Lang.ZhTw, "src.active_device") => "目前來源：播放裝置 · {0}",
        (Lang.EnUs, "src.active_device") => "Active source: Playback · {0}",

        (Lang.ZhCn, "src.active_default") => "当前来源：系统默认输出（{0}）",
        (Lang.ZhTw, "src.active_default") => "目前來源：系統預設輸出（{0}）",
        (Lang.EnUs, "src.active_default") => "Active source: System Default ({0})",

        (Lang.ZhCn, "src.active_routed") => "当前来源：独立采集 · {0}",
        (Lang.ZhTw, "src.active_routed") => "目前來源：獨立擷取 · {0}",
        (Lang.EnUs, "src.active_routed") => "Active source: Isolated · {0}",

        (Lang.ZhCn, "src.paused_hint") => "缓冲已暂停 · 已有内容保留在内存中，点「清空」可立即释放",
        (Lang.ZhTw, "src.paused_hint") => "緩衝已暫停 · 已有內容保留在記憶體中，點「清空」可立即釋放",
        (Lang.EnUs, "src.paused_hint") => "Buffering paused · Existing audio kept in RAM; click Clear to wipe",

        (Lang.ZhCn, "src.waiting_route_hint") => "仅转发模式 · 在「应用」画布将应用或分组转发到「音频时光机 · 独立采集」即可开始",
        (Lang.ZhTw, "src.waiting_route_hint") => "僅轉發模式 · 在「應用程式」畫布將應用或分組轉發到「音訊時光機 · 獨立擷取」即可開始",
        (Lang.EnUs, "src.waiting_route_hint") => "Routed-only mode · Forward an app or group on the canvas to Audio Replay · Isolated Capture",

        (Lang.ZhCn, "src.waiting_device_hint") => "当前没有可用的播放设备，恢复后将自动衔接缓冲",
        (Lang.ZhTw, "src.waiting_device_hint") => "目前沒有可用的播放裝置，恢復後將自動銜接緩衝",
        (Lang.EnUs, "src.waiting_device_hint") => "No active playback device available; will resume automatically once restored",

        (Lang.ZhCn, "telemetry.fmt") => "有效声音 {0:F1}s / {1}s · 内存 {2} · 仅内存循环，不写硬盘",
        (Lang.ZhTw, "telemetry.fmt") => "有效聲音 {0:F1}s / {1}s · 記憶體 {2} · 僅記憶體循環，不寫硬碟",
        (Lang.EnUs, "telemetry.fmt") => "Audio {0:F1}s / {1}s · RAM {2} · In-memory only, zero disk wear",

        (Lang.ZhCn, "btn.save_sec") => "保存最近 {0} 秒",
        (Lang.ZhTw, "btn.save_sec") => "儲存最近 {0} 秒",
        (Lang.EnUs, "btn.save_sec") => "Save last {0}s",

        (Lang.ZhCn, "btn.save_all") => "保存全部缓冲 ({0}s)",
        (Lang.ZhTw, "btn.save_all") => "儲存全部緩衝 ({0}s)",
        (Lang.EnUs, "btn.save_all") => "Save full buffer ({0}s)",

        (Lang.ZhCn, "btn.saving") => "正在保存…",
        (Lang.ZhTw, "btn.saving") => "正在儲存…",
        (Lang.EnUs, "btn.saving") => "Saving...",

        (Lang.ZhCn, "btn.pause") => "暂停",
        (Lang.ZhTw, "btn.pause") => "暫停",
        (Lang.EnUs, "btn.pause") => "Pause",

        (Lang.ZhCn, "btn.resume") => "继续",
        (Lang.ZhTw, "btn.resume") => "繼續",
        (Lang.EnUs, "btn.resume") => "Resume",

        (Lang.ZhCn, "btn.clear") => "清空",
        (Lang.ZhTw, "btn.clear") => "清空",
        (Lang.EnUs, "btn.clear") => "Clear",

        (Lang.ZhCn, "quick.label") => "快速截取",
        (Lang.ZhTw, "quick.label") => "快速擷取",
        (Lang.EnUs, "quick.label") => "Quick save",

        (Lang.ZhCn, "quick.all") => "全部",
        (Lang.ZhTw, "quick.all") => "全部",
        (Lang.EnUs, "quick.all") => "All",

        (Lang.ZhCn, "card.source") => "回溯来源",
        (Lang.ZhTw, "card.source") => "回溯來源",
        (Lang.EnUs, "card.source") => "Audio Source",

        (Lang.ZhCn, "mode.auto") => "自动优先",
        (Lang.ZhTw, "mode.auto") => "自動優先",
        (Lang.EnUs, "mode.auto") => "Auto",

        (Lang.ZhCn, "mode.device") => "播放设备",
        (Lang.ZhTw, "mode.device") => "播放裝置",
        (Lang.EnUs, "mode.device") => "Device",

        (Lang.ZhCn, "mode.routed") => "仅转发应用",
        (Lang.ZhTw, "mode.routed") => "僅轉發應用",
        (Lang.EnUs, "mode.routed") => "Routed Only",

        (Lang.ZhCn, "device.follow_hint") => "跟随系统默认输出 · 拔出耳机或切换默认设备时无缝衔接，不丢历史缓冲",
        (Lang.ZhTw, "device.follow_hint") => "跟隨系統預設輸出 · 拔出耳機或切換預設裝置時無縫銜接，不丟歷史緩衝",
        (Lang.EnUs, "device.follow_hint") => "Follows System Default · Seamless handoff on headset unplug or device switch",

        (Lang.ZhCn, "device.pinned_hint") => "已锁定指定播放设备 · 设备断开时保留缓冲，重连后自动恢复",
        (Lang.ZhTw, "device.pinned_hint") => "已鎖定指定播放裝置 · 裝置中斷時保留緩衝，重連後自動恢復",
        (Lang.EnUs, "device.pinned_hint") => "Pinned playback device · Keeps buffer on disconnect and resumes on reconnect",

        (Lang.ZhCn, "device.pick") => "系统默认输出",
        (Lang.ZhTw, "device.pick") => "系統預設輸出",
        (Lang.EnUs, "device.pick") => "System Default Output",

        (Lang.ZhCn, "device.sys_label") => "系统默认输出",
        (Lang.ZhTw, "device.sys_label") => "系統預設輸出",
        (Lang.EnUs, "device.sys_label") => "System Default",

        (Lang.ZhCn, "routed.title") => "独立采集轨道",
        (Lang.ZhTw, "routed.title") => "獨立擷取軌道",
        (Lang.EnUs, "routed.title") => "Isolated Routed Tracks",

        (Lang.ZhCn, "routed.empty_hint") => "提示：在「应用」画布把任意应用或分组附加转发到「音频时光机 · 独立采集」，即可纯净隔离系统提示音。",
        (Lang.ZhTw, "routed.empty_hint") => "提示：在「應用程式」畫布把任意應用或分組附加轉發到「音訊時光機 · 獨立擷取」，即可純淨隔離系統提示音。",
        (Lang.EnUs, "routed.empty_hint") => "Tip: Forward any app or group on the Apps canvas to Audio Replay · Isolated Capture to exclude system chimes.",

        (Lang.ZhCn, "routed.live_fmt") => "{0} · 有效 {1:F1}s",
        (Lang.ZhTw, "routed.live_fmt") => "{0} · 有效 {1:F1}s",
        (Lang.EnUs, "routed.live_fmt") => "{0} · {1:F1}s audio",

        (Lang.ZhCn, "routed.rescue_fmt") => "{0} · 已关闭（抢救保留 {1}s）",
        (Lang.ZhTw, "routed.rescue_fmt") => "{0} · 已關閉（搶救保留 {1}s）",
        (Lang.EnUs, "routed.rescue_fmt") => "{0} · Closed (rescue {1}s)",

        (Lang.ZhCn, "routed.save_one") => "保存此轨",
        (Lang.ZhTw, "routed.save_one") => "儲存此軌",
        (Lang.EnUs, "routed.save_one") => "Save track",

        (Lang.ZhCn, "routed.rescue_one") => "抢救保存",
        (Lang.ZhTw, "routed.rescue_one") => "搶救儲存",
        (Lang.EnUs, "routed.rescue_one") => "Rescue",

        (Lang.ZhCn, "multi.label") => "多轨保存",
        (Lang.ZhTw, "multi.label") => "多軌儲存",
        (Lang.EnUs, "multi.label") => "Multi-track",

        (Lang.ZhCn, "multi.mix") => "混音为单文件",
        (Lang.ZhTw, "multi.mix") => "混音為單檔案",
        (Lang.EnUs, "multi.mix") => "Mix into one",

        (Lang.ZhCn, "multi.separate") => "按应用分轨保存",
        (Lang.ZhTw, "multi.separate") => "按應用分軌儲存",
        (Lang.EnUs, "multi.separate") => "Separate files",

        (Lang.ZhCn, "clips.title") => "最近保存",
        (Lang.ZhTw, "clips.title") => "最近儲存",
        (Lang.EnUs, "clips.title") => "Recent Clips",

        (Lang.ZhCn, "clips.open_folder") => "打开目录",
        (Lang.ZhTw, "clips.open_folder") => "開啟目錄",
        (Lang.EnUs, "clips.open_folder") => "Open folder",

        (Lang.ZhCn, "clips.empty") => "暂无已保存片段 · 点上方按钮或按全局快捷键即可将最近声音存为标准 WAV。",
        (Lang.ZhTw, "clips.empty") => "暫無已儲存片段 · 點上方按鈕或按全域快捷鍵即可將最近聲音存為標準 WAV。",
        (Lang.EnUs, "clips.empty") => "No clips yet · Click Save above or press your global hotkey to export a standard WAV.",

        (Lang.ZhCn, "clips.locate") => "定位",
        (Lang.ZhTw, "clips.locate") => "定位",
        (Lang.EnUs, "clips.locate") => "Reveal",

        (Lang.ZhCn, "clips.play_tip") => "试听",
        (Lang.ZhTw, "clips.play_tip") => "試聽",
        (Lang.EnUs, "clips.play_tip") => "Preview",

        (Lang.ZhCn, "clips.stop_tip") => "停止试听",
        (Lang.ZhTw, "clips.stop_tip") => "停止試聽",
        (Lang.EnUs, "clips.stop_tip") => "Stop preview",

        (Lang.ZhCn, "clips.rename_tip") => "重命名",
        (Lang.ZhTw, "clips.rename_tip") => "重新命名",
        (Lang.EnUs, "clips.rename_tip") => "Rename",

        (Lang.ZhCn, "clips.delete_tip") => "删除文件",
        (Lang.ZhTw, "clips.delete_tip") => "刪除檔案",
        (Lang.EnUs, "clips.delete_tip") => "Delete",

        (Lang.ZhCn, "clips.rename_prompt") => "请输入新的文件名（无需输入 .wav 后缀）：",
        (Lang.ZhTw, "clips.rename_prompt") => "請輸入新的檔案名稱（無需輸入 .wav 副檔名）：",
        (Lang.EnUs, "clips.rename_prompt") => "Enter a new file name (without .wav):",

        (Lang.ZhCn, "clips.delete_confirm") => "确定永久删除片段「{0}」？",
        (Lang.ZhTw, "clips.delete_confirm") => "確定永久刪除片段「{0}」？",
        (Lang.EnUs, "clips.delete_confirm") => "Permanently delete clip \"{0}\"?",

        (Lang.ZhCn, "settings.title") => "缓冲、快捷键与保存设置",
        (Lang.ZhTw, "settings.title") => "緩衝、快捷鍵與儲存設定",
        (Lang.EnUs, "settings.title") => "Buffer, Hotkey & Output Settings",

        (Lang.ZhCn, "settings.window") => "最大缓冲时长",
        (Lang.ZhTw, "settings.window") => "最大緩衝時長",
        (Lang.EnUs, "settings.window") => "Buffer length",

        (Lang.ZhCn, "settings.window_ram") => "持续有声峰值约 {0}，静音时段几乎零内存占用",
        (Lang.ZhTw, "settings.window_ram") => "持續有聲峰值約 {0}，靜音時段幾乎零記憶體佔用",
        (Lang.EnUs, "settings.window_ram") => "Active ceiling ~{0}; silent spans allocate ~0 B",

        (Lang.ZhCn, "settings.default_save") => "快捷保存时长",
        (Lang.ZhTw, "settings.default_save") => "快捷儲存時長",
        (Lang.EnUs, "settings.default_save") => "Default save",

        (Lang.ZhCn, "settings.hotkey") => "全局快捷键",
        (Lang.ZhTw, "settings.hotkey") => "全域快捷鍵",
        (Lang.EnUs, "settings.hotkey") => "Global hotkey",

        (Lang.ZhCn, "settings.hotkey_unbound") => "点击录制组合键",
        (Lang.ZhTw, "settings.hotkey_unbound") => "點擊錄製組合鍵",
        (Lang.EnUs, "settings.hotkey_unbound") => "Click to bind",

        (Lang.ZhCn, "settings.hotkey_clear") => "清除",
        (Lang.ZhTw, "settings.hotkey_clear") => "清除",
        (Lang.EnUs, "settings.hotkey_clear") => "Clear",

        (Lang.ZhCn, "settings.hotkey_ok") => "全局生效（全屏游戏/视频中亦可直接盲操保存）",
        (Lang.ZhTw, "settings.hotkey_ok") => "全域生效（全螢幕遊戲/影片中亦可直接盲操儲存）",
        (Lang.EnUs, "settings.hotkey_ok") => "Active globally (works in fullscreen games and videos)",

        (Lang.ZhCn, "settings.hotkey_conflict") => "该组合键已被其他程序占用，请点击左侧更换",
        (Lang.ZhTw, "settings.hotkey_conflict") => "該組合鍵已被其他程式佔用，請點擊左側更換",
        (Lang.EnUs, "settings.hotkey_conflict") => "Hotkey is busy in another app; click left to rebind",

        (Lang.ZhCn, "settings.hotkey_need_mod") => "全局快捷键需包含至少一个修饰键（Ctrl / Alt / Shift / Win）",
        (Lang.ZhTw, "settings.hotkey_need_mod") => "全域快捷鍵需包含至少一個修飾鍵（Ctrl / Alt / Shift / Win）",
        (Lang.EnUs, "settings.hotkey_need_mod") => "Global hotkey must include Ctrl, Alt, Shift, or Win",

        (Lang.ZhCn, "settings.folder") => "保存目录",
        (Lang.ZhTw, "settings.folder") => "儲存目錄",
        (Lang.EnUs, "settings.folder") => "Save folder",

        (Lang.ZhCn, "settings.folder_reset") => "默认",
        (Lang.ZhTw, "settings.folder_reset") => "預設",
        (Lang.EnUs, "settings.folder_reset") => "Default",

        (Lang.ZhCn, "settings.format") => "音频格式",
        (Lang.ZhTw, "settings.format") => "音訊格式",
        (Lang.EnUs, "settings.format") => "WAV format",

        (Lang.ZhCn, "format.stereo") => "立体声 16-bit",
        (Lang.ZhTw, "format.stereo") => "立體聲 16-bit",
        (Lang.EnUs, "format.stereo") => "Stereo 16-bit",

        (Lang.ZhCn, "format.mono") => "单声道 (省半空间)",
        (Lang.ZhTw, "format.mono") => "單聲道 (省半空間)",
        (Lang.EnUs, "format.mono") => "Mono (half size)",

        (Lang.ZhCn, "settings.trim") => "自动裁剪首尾静音",
        (Lang.ZhTw, "settings.trim") => "自動裁剪首尾靜音",
        (Lang.EnUs, "settings.trim") => "Trim leading & trailing silence",

        (Lang.ZhCn, "settings.trim_hint") => "保留约 0.3s 呼吸余量并做防爆音淡入淡出；全静音时不写空文件",
        (Lang.ZhTw, "settings.trim_hint") => "保留約 0.3s 呼吸餘量並做防爆音淡入淡出；全靜音時不寫空檔案",
        (Lang.EnUs, "settings.trim_hint") => "Keeps ~0.3s padding with click-free fades; skips empty silent clips",

        (Lang.ZhCn, "settings.osd") => "保存后弹出原生轻提示 (OSD)",
        (Lang.ZhTw, "settings.osd") => "儲存後彈出原生輕提示 (OSD)",
        (Lang.EnUs, "settings.osd") => "Show native OSD toast on save",

        (Lang.ZhCn, "settings.osd_hint") => "快捷键盲操保存后在屏幕角落给出简短确认，不抢焦点",
        (Lang.ZhTw, "settings.osd_hint") => "快捷鍵盲操儲存後在螢幕角落給出簡短確認，不搶焦點",
        (Lang.EnUs, "settings.osd_hint") => "Non-intrusive corner confirmation without stealing focus",

        (Lang.ZhCn, "settings.retention") => "磁盘保留上限",
        (Lang.ZhTw, "settings.retention") => "磁碟保留上限",
        (Lang.EnUs, "settings.retention") => "Clip retention",

        (Lang.ZhCn, "ret.off") => "不自动清理",
        (Lang.ZhTw, "ret.off") => "不自動清理",
        (Lang.EnUs, "ret.off") => "Keep all",

        (Lang.ZhCn, "ret.50") => "留最近 50 条",
        (Lang.ZhTw, "ret.50") => "留最近 50 條",
        (Lang.EnUs, "ret.50") => "Keep last 50",

        (Lang.ZhCn, "ret.100") => "留最近 100 条",
        (Lang.ZhTw, "ret.100") => "留最近 100 條",
        (Lang.EnUs, "ret.100") => "Keep last 100",

        (Lang.ZhCn, "footer.refresh") => "刷新状态",
        (Lang.ZhTw, "footer.refresh") => "重新整理",
        (Lang.EnUs, "footer.refresh") => "Refresh",

        (Lang.ZhCn, "footer.help_show") => "使用说明与隐私",
        (Lang.ZhTw, "footer.help_show") => "使用說明與隱私",
        (Lang.EnUs, "footer.help_show") => "Guide & privacy",

        (Lang.ZhCn, "footer.help_hide") => "收起说明",
        (Lang.ZhTw, "footer.help_hide") => "收合說明",
        (Lang.EnUs, "footer.help_hide") => "Hide guide",

        (Lang.ZhCn, "help.body") => "音频时光机平时仅在内存中进行稀疏环形缓冲，静音时不占用 PCM 内存，未点击保存或触发快捷键前绝不写入硬盘。不申请麦克风权限、不修改播放路由或音量、不联网；停用插件、退出 SonicRoute 或点击「清空」会立即清零内存中的全部声音。需要纯净隔离某应用或音频分组时，请在「应用」画布为目标附加转发至「音频时光机 · 独立采集」（保留原播放设备即可）；应用刚关闭后仍保留 90 秒抢救窗口。也可以在「自动化」规则中调用「保存回溯片段」动作。",
        (Lang.ZhTw, "help.body") => "音訊時光機平時僅在記憶體中進行稀疏環形緩衝，靜音時不佔用 PCM 記憶體，未點擊儲存或觸發快捷鍵前絕不寫入硬碟。不申請麥克風權限、不修改播放路由或音量、不聯網；停用外掛、結束 SonicRoute 或點擊「清空」會立即清零記憶體中的全部聲音。需要純淨隔離某應用或音訊分組時，請在「應用程式」畫布為目標附加轉發至「音訊時光機 · 獨立擷取」（保留原播放裝置即可）；應用剛關閉後仍保留 90 秒搶救視窗。也可以在「自動化」規則中呼叫「儲存回溯片段」動作。",
        (Lang.EnUs, "help.body") => "Audio Replay keeps a sparse rolling buffer strictly in RAM (silent spans take ~0 B) and never writes to disk until you explicitly click Save, press your hotkey, or run an automation rule. It never accesses your microphone, alters routes/volumes, or connects to the internet; clicking Clear, disabling the plugin, or exiting SonicRoute wipes all buffered audio immediately. To capture an app or group without system chimes, add a forward route on the Apps canvas to Audio Replay · Isolated Capture (keeping your speakers/headphones). Closed routed apps stay available for 90s in a rescue window.",

        (Lang.ZhCn, "tray.save") => "立即保存最近 {0}s",
        (Lang.ZhTw, "tray.save") => "立即儲存最近 {0}s",
        (Lang.EnUs, "tray.save") => "Save last {0}s now",

        (Lang.ZhCn, "tray.save_all") => "立即保存全部缓冲",
        (Lang.ZhTw, "tray.save_all") => "立即儲存全部緩衝",
        (Lang.EnUs, "tray.save_all") => "Save full buffer now",

        (Lang.ZhCn, "tray.pause") => "暂停音频时光机",
        (Lang.ZhTw, "tray.pause") => "暫停音訊時光機",
        (Lang.EnUs, "tray.pause") => "Pause Audio Replay",

        (Lang.ZhCn, "tray.resume") => "继续音频时光机",
        (Lang.ZhTw, "tray.resume") => "繼續音訊時光機",
        (Lang.EnUs, "tray.resume") => "Resume Audio Replay",

        (Lang.ZhCn, "tray.clear") => "清空内存缓冲",
        (Lang.ZhTw, "tray.clear") => "清空記憶體緩衝",
        (Lang.EnUs, "tray.clear") => "Clear RAM buffer",

        (Lang.ZhCn, "tray.open") => "打开音频时光机",
        (Lang.ZhTw, "tray.open") => "開啟音訊時光機",
        (Lang.EnUs, "tray.open") => "Open Audio Replay",

        (Lang.ZhCn, "msg.saved_one") => "已保存 {0:F1}s · {1} ({2})",
        (Lang.ZhTw, "msg.saved_one") => "已儲存 {0:F1}s · {1} ({2})",
        (Lang.EnUs, "msg.saved_one") => "Saved {0:F1}s · {1} ({2})",

        (Lang.ZhCn, "msg.saved_multi") => "已分轨保存 {0} 个片段（共 {1}）",
        (Lang.ZhTw, "msg.saved_multi") => "已分軌儲存 {0} 個片段（共 {1}）",
        (Lang.EnUs, "msg.saved_multi") => "Saved {0} separate tracks ({1} total)",

        (Lang.ZhCn, "msg.empty_silence") => "最近 {0}s 内没有检测到声音，未生成空文件",
        (Lang.ZhTw, "msg.empty_silence") => "最近 {0}s 內沒有偵測到聲音，未產生空檔案",
        (Lang.EnUs, "msg.empty_silence") => "No audio detected in the last {0}s — skipped empty file",

        (Lang.ZhCn, "msg.cleared") => "已清空并覆零全部内存缓冲",
        (Lang.ZhTw, "msg.cleared") => "已清空並歸零全部記憶體緩衝",
        (Lang.EnUs, "msg.cleared") => "Cleared and zeroed all RAM audio buffers",

        (Lang.ZhCn, "msg.renamed") => "已重命名为 {0}",
        (Lang.ZhTw, "msg.renamed") => "已重新命名為 {0}",
        (Lang.EnUs, "msg.renamed") => "Renamed to {0}",

        (Lang.ZhCn, "msg.deleted") => "已删除 {0}",
        (Lang.ZhTw, "msg.deleted") => "已刪除 {0}",
        (Lang.EnUs, "msg.deleted") => "Deleted {0}",

        (Lang.ZhCn, "err.checking") => "正在核对宿主能力…",
        (Lang.ZhTw, "err.checking") => "正在核對宿主能力…",
        (Lang.EnUs, "err.checking") => "Checking host capabilities...",

        (Lang.ZhCn, "err.unsupported") => "当前宿主不支持后台端点采集，请升级至 SonicRoute 2.20+",
        (Lang.ZhTw, "err.unsupported") => "目前宿主不支援背景端點擷取，請升級至 SonicRoute 2.20+",
        (Lang.EnUs, "err.unsupported") => "Host does not support background endpoint tap (requires SonicRoute 2.20+)",

        (Lang.ZhCn, "err.disk_low") => "保存失败：目标磁盘可用空间不足（需保留至少 64 MB）",
        (Lang.ZhTw, "err.disk_low") => "儲存失敗：目標磁碟可用空間不足（需保留至少 64 MB）",
        (Lang.EnUs, "err.disk_low") => "Save failed: low disk space (at least 64 MB free required)",

        (Lang.ZhCn, "err.folder_unwritable") => "保存失败：无法写入所选目录，请检查权限或更换保存目录",
        (Lang.ZhTw, "err.folder_unwritable") => "儲存失敗：無法寫入所選目錄，請檢查權限或更換儲存目錄",
        (Lang.EnUs, "err.folder_unwritable") => "Save failed: save folder is not writable",

        (Lang.ZhCn, "err.io_error") => "保存失败：写入 WAV 文件时发生 I/O 错误",
        (Lang.ZhTw, "err.io_error") => "儲存失敗：寫入 WAV 檔案時發生 I/O 錯誤",
        (Lang.EnUs, "err.io_error") => "Save failed: file I/O error while writing WAV",

        (Lang.ZhCn, "err.invalid_name") => "文件名无效或包含非法字符，未重命名",
        (Lang.ZhTw, "err.invalid_name") => "檔案名稱無效或包含非法字元，未重新命名",
        (Lang.EnUs, "err.invalid_name") => "Invalid filename; rename canceled",

        (Lang.ZhCn, "err.name_exists") => "目标文件名已存在，请换一个名称",
        (Lang.ZhTw, "err.name_exists") => "目標檔案名稱已存在，請換一個名稱",
        (Lang.EnUs, "err.name_exists") => "A clip with that name already exists",

        (Lang.ZhCn, "err.preview_fail") => "无法试听该片段（默认播放设备不可用或文件已移动）",
        (Lang.ZhTw, "err.preview_fail") => "無法試聽該片段（預設播放裝置不可用或檔案已移動）",
        (Lang.EnUs, "err.preview_fail") => "Preview unavailable (default playback device busy or file missing)",

        (Lang.ZhCn, "err.no_source") => "当前没有可保存的音频来源",
        (Lang.ZhTw, "err.no_source") => "目前沒有可儲存的音訊來源",
        (Lang.EnUs, "err.no_source") => "No audio source available to save",

        (Lang.ZhCn, "err.file_missing") => "文件已被移动或删除",
        (Lang.ZhTw, "err.file_missing") => "檔案已被移動或刪除",
        (Lang.EnUs, "err.file_missing") => "File was moved or deleted",

        (Lang.ZhCn, "mix.label") => "混音{0}轨",
        (Lang.ZhTw, "mix.label") => "混音{0}軌",
        (Lang.EnUs, "mix.label") => "Mix{0}",

        _ => key
    };
}
