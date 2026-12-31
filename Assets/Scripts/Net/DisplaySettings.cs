using UnityEngine;

namespace Anathema.Net
{
    // How the game is shown, set on the settings page. Unity itself remembers the window mode and size between launches; V-Sync it
    // takes from the quality level every time, so that one is kept here.
    public static class DisplaySettings
    {
        const string VSyncPref = "Anathema.VSync";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            // Untouched until the player has chosen. A dedicated server turns V-Sync off itself, after this.
            try { if (PlayerPrefs.HasKey(VSyncPref)) QualitySettings.vSyncCount = PlayerPrefs.GetInt(VSyncPref) != 0 ? 1 : 0; } catch { }
        }

        public static bool VSync
        {
            get => QualitySettings.vSyncCount > 0;
            set
            {
                QualitySettings.vSyncCount = value ? 1 : 0;
                try { PlayerPrefs.SetInt(VSyncPref, value ? 1 : 0); PlayerPrefs.Save(); } catch { }
            }
        }

        // Fullscreen is the whole desktop, borderless. The window is 16:9 and leaves room for its title bar and the taskbar,
        // since it can't be resized by hand.
        public static void SetFullScreen(bool full)
        {
            Resolution desktop = Screen.currentResolution;
            if (full)
            {
                Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
                return;
            }
            int height = Mathf.RoundToInt(Mathf.Min(desktop.height * 0.8f, desktop.width * 0.8f * 9f / 16f));
            Screen.SetResolution(Mathf.RoundToInt(height * 16f / 9f), height, FullScreenMode.Windowed);
        }
    }
}
