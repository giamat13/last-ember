using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>
    /// Every start opens a borderless full-screen window at the desktop resolution. Unity remembers the last window mode,
    /// size and position in PlayerPrefs; an old windowed or off-screen value made the game start small or look like it did not open.
    /// </summary>
    public static class StartupScreen
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            if (Application.isEditor) return;
            if (Application.isMobilePlatform) { Screen.fullScreen = true; return; } // a phone has no windows, only its status bar to hide
            var display = Screen.mainWindowDisplayInfo;
            Screen.SetResolution(display.width, display.height, FullScreenMode.FullScreenWindow);
        }
    }
}
