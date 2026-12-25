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

        (Lang.ZhCn, "state.recording") => "● 正在记录",
        (Lang.ZhTw, "state.recording") => "● 正在記錄",
        (Lang.EnUs, "state.recording") => "● Ready",

        (Lang.ZhCn, "state.standby") => "● 已开启",
        (Lang.ZhTw, "state.standby") => "● 已開啟",
        (Lang.EnUs, "state.standby") => "● Armed",

        (Lang.ZhCn, "state.paused") => "已暂停",
        (Lang.ZhTw, "state.paused") => "已暫停",
        (Lang.EnUs, "state.paused") => "Paused",

        (Lang.ZhCn, "state.connecting") => "连接中…",
        (Lang.ZhTw, "state.connecting") => "連線中…",
        (Lang.EnUs, "state.connecting") => "Connecting...",

        (Lang.ZhCn, "state.no_device") => "未接播放设备",
        (Lang.ZhTw, "state.no_device") => "未接播放裝置",
        (Lang.EnUs, "state.no_device") => "No output device",

        (Lang.ZhCn, "state.wait_app") => "等待连接软件",
        (Lang.ZhTw, "state.wait_app") => "等待連接軟體",
        (Lang.EnUs, "state.wait_app") => "No app wired",

        (Lang.ZhCn, "state.check") => "版本过低",
        (Lang.ZhTw, "state.check") => "版本過低",
        (Lang.EnUs, "state.check") => "Update host",

        (Lang.ZhCn, "who.default_fmt") => "整机声音 · {0}",
        (Lang.ZhTw, "who.default_fmt") => "整機聲音 · {0}",
        (Lang.EnUs, "who.default_fmt") => "PC audio · {0}",

        (Lang.ZhCn, "who.routed_fmt") => "只录软件 · {0}",
        (Lang.ZhTw, "who.routed_fmt") => "只錄軟體 · {0}",
        (Lang.EnUs, "who.routed_fmt") => "App only · {0}",

        (Lang.ZhCn, "who.paused") => "已暂停记录（刚才听到的仍可保存）",
        (Lang.ZhTw, "who.paused") => "已暫停記錄（剛才聽到的仍可儲存）",
        (Lang.EnUs, "who.paused") => "Paused (previous audio can still be saved)",

        (Lang.ZhCn, "who.wait_app") => "请去「应用」页连接想录的软件",
        (Lang.ZhTw, "who.wait_app") => "請去「應用程式」頁連接想錄的軟體",
        (Lang.EnUs, "who.wait_app") => "Wire an app on the Apps page to start",

        (Lang.ZhCn, "who.no_device") => "插上耳机或扬声器后会自动继续",
        (Lang.ZhTw, "who.no_device") => "插上耳機或喇叭後會自動繼續",
        (Lang.EnUs, "who.no_device") => "Resumes automatically once speakers/headset connect",

        (Lang.ZhCn, "recorded.fmt") => "已记下 {0:F0} 秒",
        (Lang.ZhTw, "recorded.fmt") => "已記下 {0:F0} 秒",
        (Lang.EnUs, "recorded.fmt") => "{0:F0}s ready",

        (Lang.ZhCn, "recorded.none") => "暂无声音",
        (Lang.ZhTw, "recorded.none") => "暫無聲音",
        (Lang.EnUs, "recorded.none") => "Silent",

        (Lang.ZhCn, "device.sys_label") => "当前默认设备",
        (Lang.ZhTw, "device.sys_label") => "目前預設裝置",
        (Lang.EnUs, "device.sys_label") => "Default output",

        (Lang.ZhCn, "btn.save_sec") => "存下刚才 {0} 秒",
        (Lang.ZhTw, "btn.save_sec") => "存下剛才 {0} 秒",
        (Lang.EnUs, "btn.save_sec") => "Save last {0}s",

        (Lang.ZhCn, "btn.save_min") => "存下刚才 {0} 分钟",
        (Lang.ZhTw, "btn.save_min") => "存下剛才 {0} 分鐘",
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

        (Lang.ZhCn, "label.duration") => "保存多久",
        (Lang.ZhTw, "label.duration") => "儲存多久",
        (Lang.EnUs, "label.duration") => "Length",

        (Lang.ZhCn, "dur.15") => "15秒",
        (Lang.ZhTw, "dur.15") => "15秒",
        (Lang.EnUs, "dur.15") => "15s",

        (Lang.ZhCn, "dur.30") => "30秒",
        (Lang.ZhTw, "dur.30") => "30秒",
        (Lang.EnUs, "dur.30") => "30s",

        (Lang.ZhCn, "dur.60") => "1分钟",
        (Lang.ZhTw, "dur.60") => "1分鐘",
        (Lang.EnUs, "dur.60") => "1 min",

        (Lang.ZhCn, "dur.120") => "2分钟",
        (Lang.ZhTw, "dur.120") => "2分鐘",
        (Lang.EnUs, "dur.120") => "2 min",

        (Lang.ZhCn, "dur.300") => "5分钟",
        (Lang.ZhTw, "dur.300") => "5分鐘",
        (Lang.EnUs, "dur.300") => "5 min",

        (Lang.ZhCn, "label.mode") => "录哪里",
        (Lang.ZhTw, "label.mode") => "錄哪裡",
        (Lang.EnUs, "label.mode") => "Capture",

        (Lang.ZhCn, "mode.pc") => "整机声音（推荐）",
        (Lang.ZhTw, "mode.pc") => "整機聲音（推薦）",
        (Lang.EnUs, "mode.pc") => "All PC audio",

        (Lang.ZhCn, "mode.apps") => "只录指定软件",
        (Lang.ZhTw, "mode.apps") => "只錄指定軟體",
        (Lang.EnUs, "mode.apps") => "Selected apps only",

        (Lang.ZhCn, "label.device") => "播放设备",
        (Lang.ZhTw, "label.device") => "播放裝置",
        (Lang.EnUs, "label.device") => "Device",

        (Lang.ZhCn, "guide.apps") => "在「应用」页把网课、音乐或语音软件连到「音频时光机」，就不会录进微信和系统提示音。",
        (Lang.ZhTw, "guide.apps") => "在「應用程式」頁把課程、音樂或語音軟體連到「音訊時光機」，就不會錄進系統提示音。",
        (Lang.EnUs, "guide.apps") => "Forward any app on the Apps page to Audio Replay to exclude system notifications.",

        (Lang.ZhCn, "btn.goto_apps") => "去「应用」页连接 ↗",
        (Lang.ZhTw, "btn.goto_apps") => "去「應用程式」頁連接 ↗",
        (Lang.EnUs, "btn.goto_apps") => "Open Apps page ↗",

        (Lang.ZhCn, "routed.live_fmt") => "{0} · 已记下 {1:F0} 秒",
        (Lang.ZhTw, "routed.live_fmt") => "{0} · 已記下 {1:F0} 秒",
        (Lang.EnUs, "routed.live_fmt") => "{0} · {1:F0}s ready",

        (Lang.ZhCn, "routed.rescue_fmt") => "{0} · 刚关掉（{1}秒内可抢救）",
        (Lang.ZhTw, "routed.rescue_fmt") => "{0} · 剛關掉（{1}秒內可搶救）",
        (Lang.EnUs, "routed.rescue_fmt") => "{0} · Just closed ({1}s left)",

        (Lang.ZhCn, "routed.save") => "单独存",
        (Lang.ZhTw, "routed.save") => "單獨存",
        (Lang.EnUs, "routed.save") => "Save",

        (Lang.ZhCn, "routed.rescue") => "抢救保存",
        (Lang.ZhTw, "routed.rescue") => "搶救儲存",
        (Lang.EnUs, "routed.rescue") => "Rescue",

        (Lang.ZhCn, "multi.label") => "多个软件",
        (Lang.ZhTw, "multi.label") => "多個軟體",
        (Lang.EnUs, "multi.label") => "Multi-app",

        (Lang.ZhCn, "multi.mix") => "合为一个文件",
        (Lang.ZhTw, "multi.mix") => "合為一個檔案",
        (Lang.EnUs, "multi.mix") => "Mix into one",

        (Lang.ZhCn, "multi.separate") => "分开各自保存",
        (Lang.ZhTw, "multi.separate") => "分開各自儲存",
        (Lang.EnUs, "multi.separate") => "Separate files",

        (Lang.ZhCn, "clips.title") => "最近保存",
        (Lang.ZhTw, "clips.title") => "最近儲存",
        (Lang.EnUs, "clips.title") => "Recent Clips",

        (Lang.ZhCn, "clips.open_folder") => "打开文件夹",
        (Lang.ZhTw, "clips.open_folder") => "開啟資料夾",
        (Lang.EnUs, "clips.open_folder") => "Open folder",

        (Lang.ZhCn, "clips.empty_hk") => "平时只暂存在内存不写硬盘。点上方按钮，或随时按 {0} 即可存下刚才的声音。",
        (Lang.ZhTw, "clips.empty_hk") => "平時只暫存在記憶體不寫硬碟。點上方按鈕，或隨時按 {0} 即可存下剛才的聲音。",
        (Lang.EnUs, "clips.empty_hk") => "Kept in RAM only until you save. Click above or press {0} anytime.",

        (Lang.ZhCn, "clips.empty_nohk") => "平时只暂存在内存不写硬盘。听到想留的声音，点上方按钮即可存成 WAV。",
        (Lang.ZhTw, "clips.empty_nohk") => "平時只暫存在記憶體不寫硬碟。聽到想留的聲音，點上方按鈕即可存成 WAV。",
        (Lang.EnUs, "clips.empty_nohk") => "Kept in RAM only until you save. Click the button above anytime to save a WAV.",

        (Lang.ZhCn, "clips.locate") => "找到文件",
        (Lang.ZhTw, "clips.locate") => "找到檔案",
        (Lang.EnUs, "clips.locate") => "Show file",

        (Lang.ZhCn, "clips.play_tip") => "试听",
        (Lang.ZhTw, "clips.play_tip") => "試聽",
        (Lang.EnUs, "clips.play_tip") => "Play",

        (Lang.ZhCn, "clips.stop_tip") => "停止",
        (Lang.ZhTw, "clips.stop_tip") => "停止",
        (Lang.EnUs, "clips.stop_tip") => "Stop",

        (Lang.ZhCn, "clips.rename_tip") => "改名",
        (Lang.ZhTw, "clips.rename_tip") => "改名",
        (Lang.EnUs, "clips.rename_tip") => "Rename",

        (Lang.ZhCn, "clips.delete_tip") => "删除",
        (Lang.ZhTw, "clips.delete_tip") => "刪除",
        (Lang.EnUs, "clips.delete_tip") => "Delete",

        (Lang.ZhCn, "clips.rename_prompt") => "给这段声音起个新名字（不用写 .wav）：",
        (Lang.ZhTw, "clips.rename_prompt") => "給這段聲音起個新名字（不用寫 .wav）：",
        (Lang.EnUs, "clips.rename_prompt") => "New clip name (without .wav):",

        (Lang.ZhCn, "clips.delete_confirm") => "确定删除「{0}」？",
        (Lang.ZhTw, "clips.delete_confirm") => "確定刪除「{0}」？",
        (Lang.EnUs, "clips.delete_confirm") => "Delete \"{0}\"?",

        (Lang.ZhCn, "clips.mono_tag") => "语音省空间",
        (Lang.ZhTw, "clips.mono_tag") => "語音省空間",
        (Lang.EnUs, "clips.mono_tag") => "Mono",

        (Lang.ZhCn, "settings.header_fmt") => "快捷键与设置 · {0} · {1}",
        (Lang.ZhTw, "settings.header_fmt") => "快捷鍵與設定 · {0} · {1}",
        (Lang.EnUs, "settings.header_fmt") => "Hotkey & Settings · {0} · {1}",

        (Lang.ZhCn, "settings.no_hk") => "未设快捷键",
        (Lang.ZhTw, "settings.no_hk") => "未設快捷鍵",
        (Lang.EnUs, "settings.no_hk") => "No hotkey",

        (Lang.ZhCn, "label.hotkey") => "快捷保存",
        (Lang.ZhTw, "label.hotkey") => "快捷儲存",
        (Lang.EnUs, "label.hotkey") => "Hotkey",

        (Lang.ZhCn, "hotkey.unbound") => "点击按下组合键",
        (Lang.ZhTw, "hotkey.unbound") => "點擊按下組合鍵",
        (Lang.EnUs, "hotkey.unbound") => "Click to set",

        (Lang.ZhCn, "tip.hotkey_clear") => "取消快捷键",
        (Lang.ZhTw, "tip.hotkey_clear") => "取消快捷鍵",
        (Lang.EnUs, "tip.hotkey_clear") => "Clear hotkey",

        (Lang.ZhCn, "hotkey.conflict") => "这个快捷键已被其他软件占用，点上面换一个组合键即可",
        (Lang.ZhTw, "hotkey.conflict") => "這個快捷鍵已被其他軟體佔用，點上面換一個組合鍵即可",
        (Lang.EnUs, "hotkey.conflict") => "Already used by another app; click above to pick another",

        (Lang.ZhCn, "hotkey.need_mod") => "请搭配 Ctrl / Alt / Shift / Win 使用（例如 Alt+Shift+R）",
        (Lang.ZhTw, "hotkey.need_mod") => "請搭配 Ctrl / Alt / Shift / Win 使用（例如 Alt+Shift+R）",
        (Lang.EnUs, "hotkey.need_mod") => "Include Ctrl, Alt, Shift, or Win (e.g. Alt+Shift+R)",

        (Lang.ZhCn, "label.folder") => "存到哪里",
        (Lang.ZhTw, "label.folder") => "存到哪裡",
        (Lang.EnUs, "label.folder") => "Save to",

        (Lang.ZhCn, "btn.reset_folder") => "恢复默认",
        (Lang.ZhTw, "btn.reset_folder") => "恢復預設",
        (Lang.EnUs, "btn.reset_folder") => "Default",

        (Lang.ZhCn, "opt.trim") => "自动去掉开头和结尾的空白静音",
        (Lang.ZhTw, "opt.trim") => "自動去掉開頭和結尾的空白靜音",
        (Lang.EnUs, "opt.trim") => "Trim silent start and end automatically",

        (Lang.ZhCn, "opt.osd") => "保存后在屏幕角落弹出提醒",
        (Lang.ZhTw, "opt.osd") => "儲存後在螢幕角落彈出提醒",
        (Lang.EnUs, "opt.osd") => "Show corner toast after saving",

        (Lang.ZhCn, "opt.format") => "音质体积",
        (Lang.ZhTw, "opt.format") => "音質體積",
        (Lang.EnUs, "opt.format") => "Quality",

        (Lang.ZhCn, "format.stereo") => "高清原声（立体声）",
        (Lang.ZhTw, "format.stereo") => "高音質原聲（立體聲）",
        (Lang.EnUs, "format.stereo") => "Full stereo",

        (Lang.ZhCn, "format.mono") => "语音省空间（小一半）",
        (Lang.ZhTw, "format.mono") => "語音省空間（小一半）",
        (Lang.EnUs, "format.mono") => "Compact mono",

        (Lang.ZhCn, "opt.retention") => "自动清理",
        (Lang.ZhTw, "opt.retention") => "自動清理",
        (Lang.EnUs, "opt.retention") => "Auto-clean",

        (Lang.ZhCn, "ret.off") => "全部保留",
        (Lang.ZhTw, "ret.off") => "全部保留",
        (Lang.EnUs, "ret.off") => "Keep all",

        (Lang.ZhCn, "ret.50") => "留最近 50 个",
        (Lang.ZhTw, "ret.50") => "留最近 50 個",
        (Lang.EnUs, "ret.50") => "Last 50",

        (Lang.ZhCn, "ret.100") => "留最近 100 个",
        (Lang.ZhTw, "ret.100") => "留最近 100 個",
        (Lang.EnUs, "ret.100") => "Last 100",

        (Lang.ZhCn, "privacy.fmt") => "仅暂存内存（当前 {0}），不写硬盘、不碰麦克风、不联网",
        (Lang.ZhTw, "privacy.fmt") => "僅暫存記憶體（目前 {0}），不寫硬碟、不碰麥克風、不聯網",
        (Lang.EnUs, "privacy.fmt") => "RAM only ({0}), never touches mic or network",

        (Lang.ZhCn, "btn.clear_ram") => "清空暂存",
        (Lang.ZhTw, "btn.clear_ram") => "清空暫存",
        (Lang.EnUs, "btn.clear_ram") => "Clear RAM",

        (Lang.ZhCn, "tray.save_sec") => "存下刚才 {0} 秒",
        (Lang.ZhTw, "tray.save_sec") => "存下剛才 {0} 秒",
        (Lang.EnUs, "tray.save_sec") => "Save last {0}s",

        (Lang.ZhCn, "tray.save_min") => "存下刚才 {0} 分钟",
        (Lang.ZhTw, "tray.save_min") => "存下剛才 {0} 分鐘",
        (Lang.EnUs, "tray.save_min") => "Save last {0} min",

        (Lang.ZhCn, "tray.pause") => "暂停记录",
        (Lang.ZhTw, "tray.pause") => "暫停記錄",
        (Lang.EnUs, "tray.pause") => "Pause",

        (Lang.ZhCn, "tray.resume") => "继续记录",
        (Lang.ZhTw, "tray.resume") => "繼續記錄",
        (Lang.EnUs, "tray.resume") => "Resume",

        (Lang.ZhCn, "tray.open") => "打开音频时光机",
        (Lang.ZhTw, "tray.open") => "開啟音訊時光機",
        (Lang.EnUs, "tray.open") => "Open Audio Replay",

        (Lang.ZhCn, "msg.saved_one") => "已存好 {0:F1} 秒 · {1}（{2}）",
        (Lang.ZhTw, "msg.saved_one") => "已存好 {0:F1} 秒 · {1}（{2}）",
        (Lang.EnUs, "msg.saved_one") => "Saved {0:F1}s · {1} ({2})",

        (Lang.ZhCn, "msg.saved_multi") => "已分开存好 {0} 个文件（共 {1}）",
        (Lang.ZhTw, "msg.saved_multi") => "已分開存好 {0} 個檔案（共 {1}）",
        (Lang.EnUs, "msg.saved_multi") => "Saved {0} files ({1})",

        (Lang.ZhCn, "msg.empty_silence") => "刚才 {0} 秒内没有声音，不用保存空文件",
        (Lang.ZhTw, "msg.empty_silence") => "剛才 {0} 秒內沒有聲音，不用儲存空檔案",
        (Lang.EnUs, "msg.empty_silence") => "No sound in the last {0}s — skipped empty file",

        (Lang.ZhCn, "msg.cleared") => "已清空内存里暂存的声音",
        (Lang.ZhTw, "msg.cleared") => "已清空記憶體裡暫存的聲音",
        (Lang.EnUs, "msg.cleared") => "Cleared buffered audio from RAM",

        (Lang.ZhCn, "msg.renamed") => "已改名为 {0}",
        (Lang.ZhTw, "msg.renamed") => "已改名為 {0}",
        (Lang.EnUs, "msg.renamed") => "Renamed to {0}",

        (Lang.ZhCn, "msg.deleted") => "已删除 {0}",
        (Lang.ZhTw, "msg.deleted") => "已刪除 {0}",
        (Lang.EnUs, "msg.deleted") => "Deleted {0}",

        (Lang.ZhCn, "err.checking") => "正在连接…",
        (Lang.ZhTw, "err.checking") => "正在連線…",
        (Lang.EnUs, "err.checking") => "Connecting...",

        (Lang.ZhCn, "err.unsupported") => "请升级至 SonicRoute 2.20 或更新版本",
        (Lang.ZhTw, "err.unsupported") => "請升級至 SonicRoute 2.20 或更新版本",
        (Lang.EnUs, "err.unsupported") => "Requires SonicRoute 2.20 or later",

        (Lang.ZhCn, "err.disk_low") => "硬盘空间不足（需要至少 64 MB 剩余空间）",
        (Lang.ZhTw, "err.disk_low") => "硬碟空間不足（需要至少 64 MB 剩餘空間）",
        (Lang.EnUs, "err.disk_low") => "Disk space low (at least 64 MB free required)",

        (Lang.ZhCn, "err.folder_unwritable") => "这个文件夹无法写入，请在下方换一个保存位置",
        (Lang.ZhTw, "err.folder_unwritable") => "這個資料夾無法寫入，請在下方換一個儲存位置",
        (Lang.EnUs, "err.folder_unwritable") => "Cannot write to this folder; pick another below",

        (Lang.ZhCn, "err.io_error") => "保存文件时出错，请重试",
        (Lang.ZhTw, "err.io_error") => "儲存檔案時出錯，請重試",
        (Lang.EnUs, "err.io_error") => "Could not save file; please retry",

        (Lang.ZhCn, "err.invalid_name") => "名字里有不能用的符号，未修改",
        (Lang.ZhTw, "err.invalid_name") => "名字裡有不能用的符號，未修改",
        (Lang.EnUs, "err.invalid_name") => "Invalid characters in name",

        (Lang.ZhCn, "err.name_exists") => "已经有同名文件了，换个名字吧",
        (Lang.ZhTw, "err.name_exists") => "已經有同名檔案了，換個名字吧",
        (Lang.EnUs, "err.name_exists") => "A clip with that name already exists",

        (Lang.ZhCn, "err.preview_fail") => "暂时无法试听（播放设备被占用或文件已移除）",
        (Lang.ZhTw, "err.preview_fail") => "暫時無法試聽（播放裝置被佔用或檔案已移除）",
        (Lang.EnUs, "err.preview_fail") => "Cannot play preview right now",

        (Lang.ZhCn, "err.file_missing") => "文件已被移走或删除",
        (Lang.ZhTw, "err.file_missing") => "檔案已被移走或刪除",
        (Lang.EnUs, "err.file_missing") => "File was moved or deleted",

        (Lang.ZhCn, "mix.label") => "合并{0}个软件",
        (Lang.ZhTw, "mix.label") => "合併{0}個軟體",
        (Lang.EnUs, "mix.label") => "Mix_{0}_Apps",

        _ => key
    };
}
