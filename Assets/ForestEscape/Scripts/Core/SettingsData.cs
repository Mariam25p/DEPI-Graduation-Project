using System.Collections.Generic;
using UnityEngine;

namespace ForestEscape
{
    /// <summary>Player options, persisted in PlayerPrefs and applied to the engine.</summary>
    public static class SettingsData
    {
        public static float Master = 0.9f;
        public static float Music = 0.6f;
        public static float Sfx = 0.9f;
        public static float Sensitivity = 1f;   // 0.2 .. 3
        public static int Quality = -1;          // -1 = keep project default
        public static bool Fullscreen = true;
        public static int ResolutionIndex = -1;  // -1 = current

        // Keys written by Mariam's main menu (MainMenu.cs). Her sensitivity scale is 0.5..5 with 2 as default,
        // ours is 0.2..3 with 1 as default, so hers is divided by 2.
        const string MenuVolumeKey = "MasterVolume";
        const string MenuSensitivityKey = "MouseSensitivity";
        const string MenuQualityKey = "QualityLevel";
        const float MenuSensScale = 2f;

        /// <summary>Reads the options every time a level loads, so changes made in the title screen apply.</summary>
        public static void Load()
        {
            Master = PlayerPrefs.GetFloat("FE_Master", Master);
            Music = PlayerPrefs.GetFloat("FE_Music", Music);
            Sfx = PlayerPrefs.GetFloat("FE_Sfx", Sfx);
            Sensitivity = PlayerPrefs.GetFloat("FE_Sens", Sensitivity);
            Quality = PlayerPrefs.GetInt("FE_Quality", QualitySettings.GetQualityLevel());
            Fullscreen = PlayerPrefs.GetInt("FE_Full", Screen.fullScreen ? 1 : 0) == 1;
            ResolutionIndex = PlayerPrefs.GetInt("FE_Res", -1);

            // The title screen's values win: they are the ones the player set last before starting.
            if (PlayerPrefs.HasKey(MenuVolumeKey)) Master = Mathf.Clamp01(PlayerPrefs.GetFloat(MenuVolumeKey, Master));
            if (PlayerPrefs.HasKey(MenuSensitivityKey)) Sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(MenuSensitivityKey, 2f) / MenuSensScale, 0.2f, 3f);
            if (PlayerPrefs.HasKey(MenuQualityKey)) Quality = PlayerPrefs.GetInt(MenuQualityKey, Quality);
            Fullscreen = Screen.fullScreen;
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat("FE_Master", Master);
            PlayerPrefs.SetFloat("FE_Music", Music);
            PlayerPrefs.SetFloat("FE_Sfx", Sfx);
            PlayerPrefs.SetFloat("FE_Sens", Sensitivity);
            PlayerPrefs.SetInt("FE_Quality", Quality);
            PlayerPrefs.SetInt("FE_Full", Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt("FE_Res", ResolutionIndex);
            // keep the title screen's sliders in step with what was changed in the pause menu
            PlayerPrefs.SetFloat(MenuVolumeKey, Master);
            PlayerPrefs.SetFloat(MenuSensitivityKey, Sensitivity * MenuSensScale);
            PlayerPrefs.SetInt(MenuQualityKey, Quality);
            PlayerPrefs.Save();
        }

        public static void Apply()
        {
            AudioListener.volume = Master;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            Texture.SetGlobalAnisotropicFilteringLimits(8, 16);
            AudioManager.I?.RefreshVolumes();
            if (Quality >= 0 && Quality < QualitySettings.names.Length && Quality != QualitySettings.GetQualityLevel())
            {
                if (GameManager.I != null) GameManager.I.RestoreProjectPipeline();
                QualitySettings.SetQualityLevel(Quality, true);
                if (GameManager.I != null) GameManager.I.ApplyLevelPipeline();
            }
#if !UNITY_EDITOR
            var res = Resolutions;
            if (ResolutionIndex >= 0 && ResolutionIndex < res.Count)
            {
                var r = res[ResolutionIndex];
                Screen.SetResolution(r.x, r.y, Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            }
            else
            {
                Screen.fullScreenMode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            }
#endif
        }

        static List<Vector2Int> _res;
        /// <summary>Unique screen sizes supported by the monitor (refresh rates collapsed).</summary>
        public static List<Vector2Int> Resolutions
        {
            get
            {
                if (_res != null) return _res;
                _res = new List<Vector2Int>();
                foreach (var r in Screen.resolutions)
                {
                    var v = new Vector2Int(r.width, r.height);
                    if (v.x >= 800 && !_res.Contains(v)) _res.Add(v);
                }
                if (_res.Count == 0) _res.Add(new Vector2Int(Screen.width, Screen.height));
                return _res;
            }
        }

        public static int CurrentResolutionIndex()
        {
            if (ResolutionIndex >= 0 && ResolutionIndex < Resolutions.Count) return ResolutionIndex;
            var cur = new Vector2Int(Screen.width, Screen.height);
            int i = Resolutions.IndexOf(cur);
            return i >= 0 ? i : Resolutions.Count - 1;
        }
    }
}
