using UnityEngine;

namespace ForestEscape
{
    /// <summary>Tiny PlayerPrefs save: which level the player reached and which magic keys they own.</summary>
    public static class SaveSystem
    {
        const string KeyLevel = "FE_LevelReached";
        const string KeyKeys = "FE_Keys";
        const string KeyStarted = "FE_Started";

        /// <summary>Magic keys in the whole game: Level 1, Level 2 (the lake) and Level 3.</summary>
        public const int TotalKeys = 3;

        public static bool HasSave => PlayerPrefs.GetInt(KeyStarted, 0) == 1;
        public static int LevelReached => PlayerPrefs.GetInt(KeyLevel, 1);
        public static int KeyMask => PlayerPrefs.GetInt(KeyKeys, 0);

        public static int KeyCount
        {
            get
            {
                int m = KeyMask, c = 0;
                while (m != 0) { c += m & 1; m >>= 1; }
                return c;
            }
        }

        public static bool HasKey(int level) => (KeyMask & (1 << level)) != 0;

        public static void StartNewGame()
        {
            PlayerPrefs.SetInt(KeyStarted, 1);
            PlayerPrefs.SetInt(KeyLevel, 1);
            PlayerPrefs.SetInt(KeyKeys, 0);
            PlayerPrefs.Save();
        }

        public static void SetKey(int level)
        {
            PlayerPrefs.SetInt(KeyStarted, 1);
            PlayerPrefs.SetInt(KeyKeys, KeyMask | (1 << level));
            PlayerPrefs.Save();
        }

        public static void SetLevelReached(int level)
        {
            if (level > LevelReached) PlayerPrefs.SetInt(KeyLevel, level);
            PlayerPrefs.Save();
        }
    }
}
