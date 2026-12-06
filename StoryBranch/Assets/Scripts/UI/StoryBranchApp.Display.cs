using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StoryBranch
{
    public partial class StoryBranchApp
    {
        const string DisplayModeKey = "storybranch.display.fullscreen";
        const string DisplayWidthKey = "storybranch.display.windowWidth";
        const string LargestWindowKey = "storybranch.display.largestWindow";
        const string DisplayHeightKey = "storybranch.display.windowHeight";

        bool fullscreen;
        int windowWidth = 1280;
        int windowHeight = 720;
        bool largestWindow;
        Action displayBack;
        bool persistDisplay = true;

        void RestoreDisplaySettings()
        {
            fullscreen = PlayerPrefs.GetInt(DisplayModeKey, Screen.fullScreen ? 1 : 0) != 0;
            windowWidth = PlayerPrefs.GetInt(DisplayWidthKey, 1280);
            windowHeight = PlayerPrefs.GetInt(DisplayHeightKey, 720);
            largestWindow = PlayerPrefs.GetInt(LargestWindowKey, 0) != 0;
            if (PlayerPrefs.HasKey(DisplayModeKey)) ApplyDisplaySettings();
        }

        void ShowDisplay(Action back)
        {
            displayBack = back;
            DrawDisplay();
        }

        void DrawDisplay()
        {
            var buttons = new List<(string, Action)>
            {
                (fullscreen ? "Switch to windowed mode" : "Switch to full screen", ToggleFullscreen),
                ("Window · 960 × 540", () => SetWindowSize(960, 540)),
                ("Window · 1280 × 720", () => SetWindowSize(1280, 720)),
                ("Window · 1600 × 900", () => SetWindowSize(1600, 900)),
                ("Largest window for this display", UseLargestWindow),
                ("Back", CloseDisplay)
            };
            string current = fullscreen ? "Full screen" : "Windowed";
            Render("Display", $"<b>{current}</b>\n\nChoose a window size or use full screen. You can also resize the window from its edges.\n\n<color={Muted}>F11 toggles full screen.</color>",
                buttons, CloseDisplay);
        }

        void CloseDisplay()
        {
            Action back = displayBack;
            displayBack = null;
            back?.Invoke();
        }

        void ToggleFullscreen()
        {
            if (!fullscreen && Screen.fullScreenMode == FullScreenMode.Windowed)
            {
                windowWidth = Screen.width;
                windowHeight = Screen.height;
            }

            fullscreen = !fullscreen;
            SaveDisplaySettings();
        }

        void SetWindowSize(int width, int height)
        {
            fullscreen = false;
            largestWindow = false;
            windowWidth = width;
            windowHeight = height;
            SaveDisplaySettings();
        }

        void UseLargestWindow()
        {
            ChooseLargestWindow();
        }

        void ChooseLargestWindow()
        {
            var display = Screen.currentResolution;
            fullscreen = false;
            largestWindow = true;
            windowWidth = Mathf.Max(1, display.width - 48);
            windowHeight = Mathf.Max(1, display.height - 100);
            SaveDisplaySettings();
        }

        void SaveDisplaySettings()
        {
            ApplyDisplaySettings();
            if (persistDisplay)
            {
                PlayerPrefs.SetInt(DisplayModeKey, fullscreen ? 1 : 0);
                PlayerPrefs.SetInt(DisplayWidthKey, windowWidth);
                PlayerPrefs.SetInt(DisplayHeightKey, windowHeight);
                PlayerPrefs.SetInt(LargestWindowKey, largestWindow ? 1 : 0);
                PlayerPrefs.Save();
            }
            RefreshOptionDisplay();
            if (displayBack == null) return;
            int selected = SelectedButtonIndex();
            DrawDisplay();
            SelectButton(selected);
        }

        void ApplyDisplaySettings()
        {
            var display = Screen.currentResolution;
            if (fullscreen)
                Screen.SetResolution(display.width, display.height, FullScreenMode.FullScreenWindow);
            else
            {
                float scale = Mathf.Min(1f, (display.width - 32f) / windowWidth, (display.height - 88f) / windowHeight);
                Screen.SetResolution(Mathf.Max(1, Mathf.RoundToInt(windowWidth * scale)),
                    Mathf.Max(1, Mathf.RoundToInt(windowHeight * scale)), FullScreenMode.Windowed);
            }
        }

        static bool FullscreenShortcutPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current?.f11Key.wasPressedThisFrame ?? false;
#else
            return Input.GetKeyDown(KeyCode.F11);
#endif
        }
    }
}
