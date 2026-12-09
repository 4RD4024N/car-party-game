// Loads Steam's overlay renderer before Unity creates its graphics device.
//
// The overlay hooks the device as it is made. Steam injects it when it launches a game, but a game started from its
// exe (or the editor) only gets it in SteamAPI_Init, which C# reaches after the device exists: no Shift+Tab, no
// invite dialog. Unity loads this plugin at startup ("Load on startup"), ahead of the device, and it does what
// Steam's launch would have done: set the app id and load gameoverlayrenderer64.dll from the Steam install.
//
// Build: Tools/SteamEarlyOverlay/build.sh  ->  Assets/_Game/Plugins/Windows/x86_64/SteamEarlyOverlay.dll

#include <windows.h>
#include <stdio.h>
#include <wchar.h>

static void Log(const char *fmt, const char *detail)
{
    char path[MAX_PATH];
    DWORD n = GetTempPathA(MAX_PATH, path);
    if (n == 0 || n > MAX_PATH - 32) return;
    strcat(path, "steam_early_overlay.log");
    FILE *f = fopen(path, "a");
    if (!f) return;
    SYSTEMTIME t;
    GetLocalTime(&t);
    fprintf(f, "%02d:%02d:%02d.%03d pid %lu  ", t.wHour, t.wMinute, t.wSecond, t.wMilliseconds, GetCurrentProcessId());
    fprintf(f, fmt, detail ? detail : "");
    fprintf(f, "  (d3d11 %s)\n", GetModuleHandleW(L"d3d11.dll") ? "already loaded" : "not loaded yet");
    fclose(f);
}

// App id from steam_appid.txt in the working folder (where Steamworks reads it too), else Spacewar.
static void AppId(wchar_t *out, int size)
{
    wcscpy(out, L"480");
    FILE *f = _wfopen(L"steam_appid.txt", L"r");
    if (!f) return;
    char line[32] = {0};
    if (fgets(line, sizeof line, f))
    {
        int id = atoi(line);
        if (id > 0) _snwprintf(out, size, L"%d", id);
    }
    fclose(f);
}

static void LoadOverlay(void)
{
    if (GetModuleHandleW(L"gameoverlayrenderer64.dll"))
    {
        Log("overlay already in the process (launched by Steam)%s", NULL);
        return;
    }

    wchar_t steam[MAX_PATH];
    DWORD size = sizeof steam;
    if (RegGetValueW(HKEY_CURRENT_USER, L"Software\\Valve\\Steam", L"SteamPath", RRF_RT_REG_SZ, NULL, steam, &size) != ERROR_SUCCESS)
    {
        Log("Steam not installed%s", NULL);
        return;
    }
    DWORD pid = 0;
    size = sizeof pid;
    RegGetValueW(HKEY_CURRENT_USER, L"Software\\Valve\\Steam\\ActiveProcess", L"pid", RRF_RT_REG_DWORD, NULL, &pid, &size);
    if (pid == 0)
    {
        Log("Steam not running%s", NULL);
        return;
    }

    wchar_t id[16];
    AppId(id, 16);
    if (GetEnvironmentVariableW(L"SteamAppId", NULL, 0) == 0) SetEnvironmentVariableW(L"SteamAppId", id);
    if (GetEnvironmentVariableW(L"SteamGameId", NULL, 0) == 0) SetEnvironmentVariableW(L"SteamGameId", id);

    wchar_t dll[MAX_PATH];
    _snwprintf(dll, MAX_PATH, L"%ls\\gameoverlayrenderer64.dll", steam);
    for (wchar_t *c = dll; *c; c++) if (*c == L'/') *c = L'\\';
    if (LoadLibraryW(dll))
        Log("overlay loaded%s", NULL);
    else
    {
        char err[32];
        snprintf(err, sizeof err, " (error %lu)", GetLastError());
        Log("overlay failed to load%s", err);
    }
}

// Unity calls these for a native plugin; with "Load on startup" that is before the graphics device.
__declspec(dllexport) void __stdcall UnityPluginLoad(void *unityInterfaces)
{
    (void)unityInterfaces;
    LoadOverlay();
}

__declspec(dllexport) void __stdcall UnityPluginUnload(void) {}

// lets C# ask whether the plugin ran (and so whether it was found at all)
__declspec(dllexport) int __stdcall SteamEarlyOverlay_Present(void) { return 1; }
