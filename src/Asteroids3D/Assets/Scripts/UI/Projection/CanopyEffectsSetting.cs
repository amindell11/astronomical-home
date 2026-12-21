using UnityEngine;

namespace UI.Projection
{
    public static class CanopyEffectsSetting
    {
        // Pinned so a rename never drops a saved setting.
        private const string Key = "canopy.effects";
        private static bool? enabled;

        public static bool Enabled
        {
            get => enabled ??= PlayerPrefs.GetInt(Key, 0) == 1;
            set
            {
                enabled = value;
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        internal static void ClearCache() => enabled = null;
    }
}
