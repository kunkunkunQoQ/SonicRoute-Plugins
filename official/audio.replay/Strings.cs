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

        (Lang.ZhCn, "status.buffering") => "正在缓冲",
        (Lang.ZhTw, "status.buffering") => "正在緩衝",
        (Lang.EnUs, "status.buffering") => "Buffering",

        (Lang.ZhCn, "status.standby") => "待机中",
        (Lang.ZhTw, "status.standby") => "待機中",
        (Lang.EnUs, "status.standby") => "Standby",

        (Lang.ZhCn, "status.paused") => "已暂停",
        (Lang.ZhTw, "status.paused") => "已暫停",
        (Lang.EnUs, "status.paused") => "Paused",

        (Lang.ZhCn, "status.connecting") => "连接中…",
        (Lang.ZhTw, "status.connecting") => "連線中…",
        (Lang.EnUs, "status.connecting") => "Connecting...",

        (Lang.ZhCn, "status.waiting_device") => "等待播放设备",
        (Lang.ZhTw, "status.waiting_device") => "等待播放裝置",
        (Lang.EnUs, "status.waiting_device") => "No playback device",

        (Lang.ZhCn, "status.waiting_route") => "等待画布转发",
        (Lang.ZhTw, "status.waiting_route") => "等待畫布轉發",
        (Lang.EnUs, "status.waiting_route") => "Waiting for route",

        (Lang.ZhCn, "status.check") => "需要检查",
        (Lang.ZhTw, "status.check") => "需要檢查",
        (Lang.EnUs, "status.check") => "Check status",

        (Lang.ZhCn, "src.default_fmt") => "系统默认输出 · {0}",
        (Lang.ZhTw, "src.default_fmt") => "系統預設輸出 · {0}",
        (Lang.EnUs, "src.default_fmt") => "System Default · {0}",

        (Lang.ZhCn, "src.routed_fmt") => "画布独立采集 · {0}",
        (Lang.ZhTw, "src.routed_fmt") => "畫布獨立擷取 · {0}",
        (Lang.EnUs, "src.routed_fmt") => "Isolated · {0}",

        (Lang.ZhCn, "src.paused") => "缓冲已暂停（内存保留，点右侧清空可立即释放）",
        (Lang.ZhTw, "src.paused") => "緩衝已暫停（記憶體保留，點右側清空可立即釋放）",
        (Lang.EnUs, "src.paused") => "Paused (RAM kept; click Clear to wipe)",

        (Lang.ZhCn, "src.waiting_route") => "在「应用」画布转发应用或分组至「音频时光机 · 独立采集」即可缓冲",
        (Lang.ZhTw, "src.waiting_route") => "在「應用程式」畫布轉發應用或分組至「音訊時光機 · 獨立擷取」即可緩衝",
        (Lang.EnUs, "src.waiting_route") => "Forward any app/group on Apps canvas to Audio Replay · Isolated Capture",

        (Lang.ZhCn, "src.waiting_device") => "未检测到可用播放设备，恢复后将自动衔接",
        (Lang.ZhTw, "src.waiting_device") => "未偵測到可用播放裝置，恢復後將自動銜接",
        (Lang.EnUs, "src.waiting_device") => "No active playback device; resumes automatically",

        (Lang.ZhCn, "device.sys_label") => "系统默认输出",
        (Lang.ZhTw, "device.sys_label") => "系統預設輸出",
        (Lang.EnUs, "device.sys_label") => "System Default",

        (Lang.ZhCn, "btn.save_sec") => "保存最近 {0} 秒",
        (Lang.ZhTw, "btn.save_sec") => "儲存最近 {0} 秒",
        (Lang.EnUs, "btn.save_sec") => "Save last {0}s",

        (Lang.ZhCn, "btn.save_min") => "保存最近 {0} 分钟",
        (Lang.ZhTw, "btn.save_min") => "儲存最近 {0} 分鐘",
        (Lang.EnUs, "btn.save_min") => "Save last {0} min",

        (Lang.ZhCn, "btn.saving") => "正在保存…",
        (Lang.ZhTw, "btn.saving") => "正在儲存…",
        (Lang.EnUs, "btn.saving") => "Saving...",

        (Lang.ZhCn, "btn.pause") => "暂停",
        (Lang.ZhTw, "btn.pause") => "暫停",
        (Lang.EnUs, "btn.pause") => "Pause",

        (Lang.ZhCn, "btn.resume") => "继续",
        (Lang.ZhTw, "btn.resume") => "繼續",
        (Lang.EnUs, "btn.resume") => "Resume",

        (Lang.ZhCn, "tip.clear") => "清空内存缓冲",
        (Lang.ZhTw, "tip.clear") => "清空記憶體緩衝",
        (Lang.EnUs, "tip.clear") => "Clear RAM buffer",

        (Lang.ZhCn, "label.duration") => "回溯时长",
        (Lang.ZhTw, "label.duration") => "回溯時長",
        (Lang.EnUs, "label.duration") => "Length",

        (Lang.ZhCn, "label.source") => "监听来源",
        (Lang.ZhTw, "label.source") => "監聽來源",
        (Lang.EnUs, "label.source") => "Source",

        (Lang.ZhCn, "btn.routed_only") => "仅画布转发",
        (Lang.ZhTw, "btn.routed_only") => "僅畫布轉發",
        (Lang.EnUs, "btn.routed_only") => "Routed only",

        (Lang.ZhCn, "tip.routed_only") => "开启后不采集播放设备，仅缓冲画布转发进来的应用或分组",
        (Lang.ZhTw, "tip.routed_only") => "開啟後不擷取播放裝置，僅緩衝畫布轉發進來的應用或分組",
        (Lang.EnUs, "tip.routed_only") => "Ignore playback devices and buffer routed apps/groups only",

        (Lang.ZhCn, "routed.live_fmt") => "{0} · {1:F1}s",
        (Lang.ZhTw, "routed.live_fmt") => "{0} · {1:F1}s",
        (Lang.EnUs, "routed.live_fmt") => "{0} · {1:F1}s",

        (Lang.ZhCn, "routed.rescue_fmt") => "{0} · 刚关闭（保留 {1}s）",
        (Lang.ZhTw, "routed.rescue_fmt") => "{0} · 剛關閉（保留 {1}s）",
        (Lang.EnUs, "routed.rescue_fmt") => "{0} · Closed ({1}s left)",

        (Lang.ZhCn, "routed.save") => "保存",
        (Lang.ZhTw, "routed.save") => "儲存",
        (Lang.EnUs, "routed.save") => "Save",

        (Lang.ZhCn, "routed.rescue") => "抢救",
        (Lang.ZhTw, "routed.rescue") => "搶救",
        (Lang.EnUs, "routed.rescue") => "Rescue",

        (Lang.ZhCn, "multi.label") => "多应用保存",
        (Lang.ZhTw, "multi.label") => "多應用儲存",
        (Lang.EnUs, "multi.label") => "Multi-app",

        (Lang.ZhCn, "multi.mix") => "混音单文件",
        (Lang.ZhTw, "multi.mix") => "混音單檔案",
        (Lang.EnUs, "multi.mix") => "Mix one file",

        (Lang.ZhCn, "multi.separate") => "按应用分轨",
        (Lang.ZhTw, "multi.separate") => "按應用分軌",
        (Lang.EnUs, "multi.separate") => "Separate",

        (Lang.ZhCn, "label.hotkey") => "快捷键",
        (Lang.ZhTw, "label.hotkey") => "快捷鍵",
        (Lang.EnUs, "label.hotkey") => "Hotkey",

        (Lang.ZhCn, "hotkey.unbound") => "点击录制",
        (Lang.ZhTw, "hotkey.unbound") => "點擊錄製",
        (Lang.EnUs, "hotkey.unbound") => "Click to bind",

        (Lang.ZhCn, "tip.hotkey_clear") => "清除快捷键",
        (Lang.ZhTw, "tip.hotkey_clear") => "清除快捷鍵",
        (Lang.EnUs, "tip.hotkey_clear") => "Clear hotkey",

        (Lang.ZhCn, "hotkey.conflict") => "快捷键已被其他程序占用，请点击更换",
        (Lang.ZhTw, "hotkey.conflict") => "快捷鍵已被其他程式佔用，請點擊更換",
        (Lang.EnUs, "hotkey.conflict") => "Hotkey is busy in another app; click to rebind",

        (Lang.ZhCn, "hotkey.need_mod") => "全局快捷键需包含 Ctrl / Alt / Shift / Win 修饰键",
        (Lang.ZhTw, "hotkey.need_mod") => "全域快捷鍵需包含 Ctrl / Alt / Shift / Win 修飾鍵",
        (Lang.EnUs, "hotkey.need_mod") => "Hotkey must include Ctrl, Alt, Shift, or Win",

        (Lang.ZhCn, "label.folder") => "保存位置",
        (Lang.ZhTw, "label.folder") => "儲存位置",
        (Lang.EnUs, "label.folder") => "Folder",

        (Lang.ZhCn, "tip.open_folder") => "打开保存目录",
        (Lang.ZhTw, "tip.open_folder") => "開啟儲存目錄",
        (Lang.EnUs, "tip.open_folder") => "Open save folder",

        (Lang.ZhCn, "clips.title") => "最近保存",
        (Lang.ZhTw, "clips.title") => "最近儲存",
        (Lang.EnUs, "clips.title") => "Recent Clips",

        (Lang.ZhCn, "clips.open_folder") => "打开目录",
        (Lang.ZhTw, "clips.open_folder") => "開啟目錄",
        (Lang.EnUs, "clips.open_folder") => "Open folder",

        (Lang.ZhCn, "clips.empty") => "平时仅在内存循环缓冲，不写硬盘。点上方按钮或按快捷键即可保存为 WAV。",
        (Lang.ZhTw, "clips.empty") => "平時僅在記憶體循環緩衝，不寫硬碟。點上方按鈕或按快捷鍵即可儲存為 WAV。",
        (Lang.EnUs, "clips.empty") => "Buffers in RAM only with zero disk wear. Click Save or press your hotkey to export WAV.",

        (Lang.ZhCn, "clips.locate") => "定位",
        (Lang.ZhTw, "clips.locate") => "定位",
        (Lang.EnUs, "clips.locate") => "Reveal",

        (Lang.ZhCn, "clips.play_tip") => "试听",
        (Lang.ZhTw, "clips.play_tip") => "試聽",
        (Lang.EnUs, "clips.play_tip") => "Preview",

        (Lang.ZhCn, "clips.stop_tip") => "停止试听",
        (Lang.ZhTw, "clips.stop_tip") => "停止試聽",
        (Lang.EnUs, "clips.stop_tip") => "Stop",

        (Lang.ZhCn, "clips.rename_tip") => "重命名",
        (Lang.ZhTw, "clips.rename_tip") => "重新命名",
        (Lang.EnUs, "clips.rename_tip") => "Rename",

        (Lang.ZhCn, "clips.delete_tip") => "删除",
        (Lang.ZhTw, "clips.delete_tip") => "刪除",
        (Lang.EnUs, "clips.delete_tip") => "Delete",

        (Lang.ZhCn, "clips.rename_prompt") => "输入新文件名（无需输入 .wav）：",
        (Lang.ZhTw, "clips.rename_prompt") => "輸入新檔案名稱（無需輸入 .wav）：",
        (Lang.EnUs, "clips.rename_prompt") => "New file name (without .wav):",

        (Lang.ZhCn, "clips.delete_confirm") => "永久删除「{0}」？",
        (Lang.ZhTw, "clips.delete_confirm") => "永久刪除「{0}」？",
        (Lang.EnUs, "clips.delete_confirm") => "Permanently delete \"{0}\"?",

        (Lang.ZhCn, "more.title") => "更多选项",
        (Lang.ZhTw, "more.title") => "更多選項",
        (Lang.EnUs, "more.title") => "More options",

        (Lang.ZhCn, "opt.trim") => "自动裁去首尾静音（全静音不存空文件）",
        (Lang.ZhTw, "opt.trim") => "自動裁去首尾靜音（全靜音不存空檔案）",
        (Lang.EnUs, "opt.trim") => "Trim leading/trailing silence (skip silent clips)",

        (Lang.ZhCn, "opt.osd") => "保存后弹出原生轻提示 (OSD)",
        (Lang.ZhTw, "opt.osd") => "儲存後彈出原生輕提示 (OSD)",
        (Lang.EnUs, "opt.osd") => "Show native OSD toast on save",

        (Lang.ZhCn, "opt.format") => "音频格式",
        (Lang.ZhTw, "opt.format") => "音訊格式",
        (Lang.EnUs, "opt.format") => "Format",

        (Lang.ZhCn, "format.stereo") => "立体声 WAV",
        (Lang.ZhTw, "format.stereo") => "立體聲 WAV",
        (Lang.EnUs, "format.stereo") => "Stereo WAV",

        (Lang.ZhCn, "format.mono") => "单声道 (省半空间)",
        (Lang.ZhTw, "format.mono") => "單聲道 (省半空間)",
        (Lang.EnUs, "format.mono") => "Mono (half size)",

        (Lang.ZhCn, "opt.retention") => "自动清理",
        (Lang.ZhTw, "opt.retention") => "自動清理",
        (Lang.EnUs, "opt.retention") => "Retention",

        (Lang.ZhCn, "ret.off") => "不清理",
        (Lang.ZhTw, "ret.off") => "不清理",
        (Lang.EnUs, "ret.off") => "Keep all",

        (Lang.ZhCn, "ret.50") => "留 50 条",
        (Lang.ZhTw, "ret.50") => "留 50 條",
        (Lang.EnUs, "ret.50") => "Last 50",

        (Lang.ZhCn, "ret.100") => "留 100 条",
        (Lang.ZhTw, "ret.100") => "留 100 條",
        (Lang.EnUs, "ret.100") => "Last 100",

        (Lang.ZhCn, "opt.privacy") => "仅内存循环缓冲（静音 ~0 MB），不申请麦克风权限、不联网；在画布把应用转发至「音频时光机 · 独立采集」即可隔离系统提示音。",
        (Lang.ZhTw, "opt.privacy") => "僅記憶體循環緩衝（靜音 ~0 MB），不申請麥克風權限、不聯網；在畫布把應用轉發至「音訊時光機 · 獨立擷取」即可隔離系統提示音。",
        (Lang.EnUs, "opt.privacy") => "RAM-only sparse buffer (~0 MB when silent), no mic permission, offline. Forward an app on the Apps canvas to isolate it from system chimes.",

        (Lang.ZhCn, "tray.save") => "保存最近 {0}s",
        (Lang.ZhTw, "tray.save") => "儲存最近 {0}s",
        (Lang.EnUs, "tray.save") => "Save last {0}s",

        (Lang.ZhCn, "tray.pause") => "暂停缓冲",
        (Lang.ZhTw, "tray.pause") => "暫停緩衝",
        (Lang.EnUs, "tray.pause") => "Pause buffer",

        (Lang.ZhCn, "tray.resume") => "继续缓冲",
        (Lang.ZhTw, "tray.resume") => "繼續緩衝",
        (Lang.EnUs, "tray.resume") => "Resume buffer",

        (Lang.ZhCn, "tray.clear") => "清空内存",
        (Lang.ZhTw, "tray.clear") => "清空記憶體",
        (Lang.EnUs, "tray.clear") => "Clear RAM",

        (Lang.ZhCn, "tray.open") => "打开音频时光机",
        (Lang.ZhTw, "tray.open") => "開啟音訊時光機",
        (Lang.EnUs, "tray.open") => "Open Audio Replay",

        (Lang.ZhCn, "msg.saved_one") => "已保存 {0:F1}s · {1} ({2})",
        (Lang.ZhTw, "msg.saved_one") => "已儲存 {0:F1}s · {1} ({2})",
        (Lang.EnUs, "msg.saved_one") => "Saved {0:F1}s · {1} ({2})",

        (Lang.ZhCn, "msg.saved_multi") => "已分轨保存 {0} 个片段（{1}）",
        (Lang.ZhTw, "msg.saved_multi") => "已分軌儲存 {0} 個片段（{1}）",
        (Lang.EnUs, "msg.saved_multi") => "Saved {0} tracks ({1})",

        (Lang.ZhCn, "msg.empty_silence") => "最近 {0}s 内没有声音，未生成空文件",
        (Lang.ZhTw, "msg.empty_silence") => "最近 {0}s 內沒有聲音，未產生空檔案",
        (Lang.EnUs, "msg.empty_silence") => "No audio in the last {0}s — skipped empty file",

        (Lang.ZhCn, "msg.cleared") => "已清空内存缓冲",
        (Lang.ZhTw, "msg.cleared") => "已清空記憶體緩衝",
        (Lang.EnUs, "msg.cleared") => "Cleared RAM buffer",

        (Lang.ZhCn, "msg.renamed") => "已重命名为 {0}",
        (Lang.ZhTw, "msg.renamed") => "已重新命名為 {0}",
        (Lang.EnUs, "msg.renamed") => "Renamed to {0}",

        (Lang.ZhCn, "msg.deleted") => "已删除 {0}",
        (Lang.ZhTw, "msg.deleted") => "已刪除 {0}",
        (Lang.EnUs, "msg.deleted") => "Deleted {0}",

        (Lang.ZhCn, "err.checking") => "正在连接宿主…",
        (Lang.ZhTw, "err.checking") => "正在連線宿主…",
        (Lang.EnUs, "err.checking") => "Connecting to host...",

        (Lang.ZhCn, "err.unsupported") => "需要 SonicRoute 2.20+ 后台采集支持",
        (Lang.ZhTw, "err.unsupported") => "需要 SonicRoute 2.20+ 背景擷取支援",
        (Lang.EnUs, "err.unsupported") => "Requires SonicRoute 2.20+ background tap",

        (Lang.ZhCn, "err.disk_low") => "磁盘可用空间不足（需保留至少 64 MB）",
        (Lang.ZhTw, "err.disk_low") => "磁碟可用空間不足（需保留至少 64 MB）",
        (Lang.EnUs, "err.disk_low") => "Low disk space (need at least 64 MB free)",

        (Lang.ZhCn, "err.folder_unwritable") => "无法写入所选目录，请更换保存位置",
        (Lang.ZhTw, "err.folder_unwritable") => "無法寫入所選目錄，請更換儲存位置",
        (Lang.EnUs, "err.folder_unwritable") => "Save folder is not writable",

        (Lang.ZhCn, "err.io_error") => "写入文件失败",
        (Lang.ZhTw, "err.io_error") => "寫入檔案失敗",
        (Lang.EnUs, "err.io_error") => "File write failed",

        (Lang.ZhCn, "err.invalid_name") => "文件名包含非法字符",
        (Lang.ZhTw, "err.invalid_name") => "檔案名稱包含非法字元",
        (Lang.EnUs, "err.invalid_name") => "Invalid file name",

        (Lang.ZhCn, "err.name_exists") => "目标文件名已存在",
        (Lang.ZhTw, "err.name_exists") => "目標檔案名稱已存在",
        (Lang.EnUs, "err.name_exists") => "File name already exists",

        (Lang.ZhCn, "err.preview_fail") => "无法试听（播放设备忙或文件已移除）",
        (Lang.ZhTw, "err.preview_fail") => "無法試聽（播放裝置忙或檔案已移除）",
        (Lang.EnUs, "err.preview_fail") => "Preview unavailable",

        (Lang.ZhCn, "err.file_missing") => "文件已被移动或删除",
        (Lang.ZhTw, "err.file_missing") => "檔案已被移動或刪除",
        (Lang.EnUs, "err.file_missing") => "File missing",

        (Lang.ZhCn, "mix.label") => "混音{0}轨",
        (Lang.ZhTw, "mix.label") => "混音{0}軌",
        (Lang.EnUs, "mix.label") => "Mix{0}",

        _ => key
    };
}
