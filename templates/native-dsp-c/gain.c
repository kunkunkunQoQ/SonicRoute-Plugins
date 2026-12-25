// Compile on an x64 or ARM64 MSVC developer prompt:
//   cl /nologo /LD /O2 /MT /utf-8 gain.c /link /out:gain.dll

__declspec(dllexport) int __cdecl sr_init_v1(const unsigned char *settings_utf8, int bytes) {
    (void)settings_utf8;
    (void)bytes;
    return 0;  // Intrinsic delay in 48 kHz frames.
}

// Optional real-time controls rendered natively on the plugin card (v2 ABI).
__declspec(dllexport) int __cdecl sr_parameters_v1(unsigned char *out, int capacity) {
    static const char schema[] =
        "[{\"key\":\"gain\",\"name\":\"Gain\",\"names\":{\"zh-CN\":\"\\u589e\\u76ca\"},"
        "\"type\":\"int\",\"min\":0,\"max\":100,\"default\":50,\"scale\":100,\"unit\":\"x\"},"
        "{\"key\":\"bypass\",\"name\":\"Bypass\",\"names\":{\"zh-CN\":\"\\u65c1\\u8def\"},"
        "\"type\":\"bool\",\"default\":false}]";
    int bytes = (int)sizeof(schema) - 1;
    if (capacity < bytes) return -1;
    for (int i = 0; i < bytes; ++i) out[i] = (unsigned char)schema[i];
    return bytes;
}

static float effective_gain(const int *values) {
    return values[1] ? 1.0f : values[0] / 100.0f;
}

// Optional normalized response curve preview (0 at bottom, 1 at top).
__declspec(dllexport) int __cdecl sr_curve_v1(const int *values, int count, float *y, int capacity) {
    if (count != 2 || capacity < 2) return 0;
    y[0] = 0.0f;
    y[1] = effective_gain(values);
    return 2;
}

__declspec(dllexport) int __cdecl sr_process_v2(float *stereo, int frames, long long stream, const int *values, int count) {
    (void)stream;
    if (count != 2 || ((unsigned long long)stereo & 63)) return -1;
    float level = effective_gain(values);
    for (int i = 0; i < frames * 2; ++i)
        stereo[i] *= level;
    return 0;
}

// Fallback entry for hosts without v2 parameter exports.
__declspec(dllexport) int __cdecl sr_process_v1(float *stereo, int frames, long long stream) {
    (void)stream;
    for (int i = 0; i < frames * 2; ++i)
        stereo[i] *= 0.5f;
    return 0;
}
