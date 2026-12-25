internal static class HotkeyCodec
{
    // Matches SonicRoute HotkeyBinding.cs & PluginEvents.cs (Alt=1, Ctrl=2, Shift=4, Win=8).
    internal const string DefaultCombo = "Alt+Shift+R";

    internal static bool TryParse(string? combo, out int vk, out int modifiers, out string normalized)
    {
        vk = 0;
        modifiers = 0;
        normalized = "";
        if (string.IsNullOrWhiteSpace(combo)) return false;

        bool ctrl = false, alt = false, shift = false, win = false;
        string? keyToken = null;
        foreach (string rawPart in combo.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (rawPart.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || rawPart.Equals("Control", StringComparison.OrdinalIgnoreCase))
                ctrl = true;
            else if (rawPart.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                alt = true;
            else if (rawPart.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                shift = true;
            else if (rawPart.Equals("Win", StringComparison.OrdinalIgnoreCase) || rawPart.Equals("Windows", StringComparison.OrdinalIgnoreCase))
                win = true;
            else if (keyToken is null)
                keyToken = rawPart;
            else
                return false;
        }

        if (keyToken is null) return false;
        if (!TryNameToVk(keyToken, out vk, out string canonicalKey)) return false;

        modifiers = (alt ? 1 : 0) | (ctrl ? 2 : 0) | (shift ? 4 : 0) | (win ? 8 : 0);
        if (modifiers < 1 || modifiers > 15 || vk < 8 || vk > 254) return false;

        normalized = (ctrl ? "Ctrl+" : "") + (alt ? "Alt+" : "") + (shift ? "Shift+" : "") + (win ? "Win+" : "") + canonicalKey;
        return true;
    }

    static bool TryNameToVk(string token, out int vk, out string canonical)
    {
        vk = 0;
        canonical = "";
        if (token.Length == 1)
        {
            char c = char.ToUpperInvariant(token[0]);
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                vk = c;
                canonical = c.ToString();
                return true;
            }
        }
        if ((token.Length == 2 || token.Length == 3) && (token[0] == 'F' || token[0] == 'f') &&
            int.TryParse(token.AsSpan(1), out int fn) && fn is >= 1 and <= 24)
        {
            vk = 0x6F + fn;
            canonical = "F" + fn;
            return true;
        }
        if (token.StartsWith("NumPad", StringComparison.OrdinalIgnoreCase) && token.Length == 7 &&
            token[6] is >= '0' and <= '9')
        {
            vk = 0x60 + (token[6] - '0');
            canonical = "NumPad" + token[6];
            return true;
        }

        (int code, string name) = token.ToLowerInvariant() switch
        {
            "space" => (0x20, "Space"),
            "tab" => (0x09, "Tab"),
            "enter" or "return" => (0x0D, "Enter"),
            "up" => (0x26, "Up"),
            "down" => (0x28, "Down"),
            "left" => (0x25, "Left"),
            "right" => (0x27, "Right"),
            "insert" or "ins" => (0x2D, "Insert"),
            "delete" or "del" => (0x2E, "Delete"),
            "home" => (0x24, "Home"),
            "end" => (0x23, "End"),
            "pageup" or "pgup" => (0x21, "PageUp"),
            "pagedown" or "pgdn" => (0x22, "PageDown"),
            "back" or "backspace" => (0x08, "Back"),
            "numlock" => (0x90, "NumLock"),
            "scroll" or "scrolllock" => (0x91, "Scroll"),
            "pause" => (0x13, "Pause"),
            "capslock" => (0x14, "CapsLock"),
            "printscreen" or "prtsc" => (0x2C, "PrintScreen"),
            "oem8" => (0xDF, "Oem8"),
            "oemplus" => (0xBB, "OemPlus"),
            "oemminus" => (0xBD, "OemMinus"),
            "oemcomma" => (0xBC, "OemComma"),
            "oemperiod" => (0xBE, "OemPeriod"),
            "oemquestion" => (0xBF, "OemQuestion"),
            "oemopenbrackets" => (0xDB, "OemOpenBrackets"),
            "oemclosebrackets" => (0xDD, "OemCloseBrackets"),
            "oempipes" => (0xDC, "OemPipes"),
            "oemsemicolon" => (0xBA, "OemSemicolon"),
            "oemquotes" => (0xDE, "OemQuotes"),
            "oemtilde" => (0xC0, "OemTilde"),
            _ => (0, "")
        };
        if (code == 0) return false;
        vk = code;
        canonical = name;
        return true;
    }
}
