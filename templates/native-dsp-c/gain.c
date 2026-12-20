__declspec(dllexport) int __cdecl sr_init_v1(const unsigned char *settings_utf8, int bytes) {
    (void)settings_utf8;
    (void)bytes;
    return 0;  // No latency.
}

__declspec(dllexport) int __cdecl sr_process_v1(float *stereo, int frames, long long stream) {
    (void)stream;
    for (int i = 0; i < frames * 2; ++i)
        stereo[i] *= 0.5f;
    return 0;
}
