using System.Collections.Generic;
using UnityEngine;

namespace EternalSpire.Presentation
{
    internal static class GameSettings
    {
        private const string MasterKey = "EternalSpire.MasterVolume";
        private const string SfxKey = "EternalSpire.SfxVolume";
        private const string VoiceKey = "EternalSpire.VoiceVolume";
        private const string ShakeKey = "EternalSpire.ShakeStrength";
        private const string ModeKey = "EternalSpire.ScreenMode";
        private const string ResolutionKey = "EternalSpire.Resolution";
        private const int DefaultMode = 1;
        private const int DefaultResolution = 2;

        private static readonly FullScreenMode[] ScreenModes =
        {
            FullScreenMode.ExclusiveFullScreen, FullScreenMode.FullScreenWindow, FullScreenMode.Windowed
        };

        public static IReadOnlyList<Vector2Int> Resolutions { get; } = new[]
        {
            new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080)
        };

        public static float MasterVolume
        {
            get => ReadVolume(MasterKey);
            set
            {
                WriteVolume(MasterKey, value);
                AudioListener.volume = MasterVolume;
            }
        }

        public static float SfxVolume { get => ReadVolume(SfxKey); set => WriteVolume(SfxKey, value); }
        public static float VoiceVolume { get => ReadVolume(VoiceKey); set => WriteVolume(VoiceKey, value); }
        public static float ShakeStrength { get => ReadVolume(ShakeKey); set => WriteVolume(ShakeKey, value); }

        public static int ScreenModeIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, DefaultMode), 0, ScreenModes.Length - 1);
            set
            {
                PlayerPrefs.SetInt(ModeKey, Mathf.Clamp(value, 0, ScreenModes.Length - 1));
                ApplyDisplay();
            }
        }

        public static int ResolutionIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(ResolutionKey, DefaultResolution), 0, Resolutions.Count - 1);
            set
            {
                PlayerPrefs.SetInt(ResolutionKey, Mathf.Clamp(value, 0, Resolutions.Count - 1));
                ApplyDisplay();
            }
        }

        public static void Apply()
        {
            AudioListener.volume = MasterVolume;
            ApplyDisplay();
        }

        public static void RestoreDefaults()
        {
            MasterVolume = SfxVolume = VoiceVolume = ShakeStrength = 1f;
            PlayerPrefs.SetInt(ModeKey, DefaultMode);
            PlayerPrefs.SetInt(ResolutionKey, DefaultResolution);
            ApplyDisplay();
            Save();
        }

        public static void Save() => PlayerPrefs.Save();

        private static float ReadVolume(string key) => Mathf.Clamp01(PlayerPrefs.GetFloat(key, 1f));
        private static void WriteVolume(string key, float value) => PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));

        private static void ApplyDisplay()
        {
            var size = Resolutions[ResolutionIndex];
            Screen.SetResolution(size.x, size.y, ScreenModes[ScreenModeIndex]);
        }
    }
}
