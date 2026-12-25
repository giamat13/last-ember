// "Last Ember.exe" on Windows: Unity's own small player program (Editor/.../Source/WindowsPlayer/Main.cpp) plus one thing.
// Opened through a shortcut, Windows tells the program so, and on some computers Game Bar then looks the shortcut up while
// it loads and waits forever: no window ever opens. So a game opened that way starts itself again without the shortcut.
// Unity Editor update: copy D3D12SDKVersion from the new Main.cpp and run build.cmd.
#include <windows.h>

extern "C"
{
    __declspec(dllexport) DWORD NvOptimusEnablement = 0x00000001;
    __declspec(dllexport) int AmdPowerXpressRequestHighPerformance = 1;
    __declspec(dllexport) extern const UINT D3D12SDKVersion = 618;
    __declspec(dllexport) extern const char* D3D12SDKPath = ".\\D3D12\\";
    __declspec(dllimport) int UnityMain2(HINSTANCE, LPCWSTR customDataFolder, LPWSTR lpCmdLine, int nShowCmd);
}

int WINAPI wWinMain(HINSTANCE hInstance, HINSTANCE, LPWSTR lpCmdLine, int nShowCmd)
{
    STARTUPINFOW from = { sizeof(from) };
    GetStartupInfoW(&from);
    if (from.dwFlags & STARTF_TITLEISLINKNAME)
    {
        static WCHAR exe[32768];
        DWORD length = GetModuleFileNameW(nullptr, exe, ARRAYSIZE(exe));
        STARTUPINFOW clean = { sizeof(clean) };
        clean.dwFlags = STARTF_USESHOWWINDOW;
        clean.wShowWindow = (WORD)nShowCmd;
        PROCESS_INFORMATION game;
        if (length > 0 && length < ARRAYSIZE(exe) && CreateProcessW(exe, GetCommandLineW(), nullptr, nullptr, FALSE, 0, nullptr, nullptr, &clean, &game))
        {
            AllowSetForegroundWindow(game.dwProcessId);
            CloseHandle(game.hThread);
            CloseHandle(game.hProcess);
            return 0;
        }
    }
    return UnityMain2(hInstance, nullptr, lpCmdLine, nShowCmd);
}
