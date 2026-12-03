using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Whether the game teaches as it goes, and which guided-opening lessons are already learned.
    /// On for a fresh save. The first sector-1 clear turns it off, once, and the player can turn it back on.
    /// Turning it on from off forgets the learned lessons so the opening can play once more; a clear leaves them.
    /// </summary>
    public static class TutorialSetting
    {
        // Pinned so a rename never drops a saved setting.
        private const string Key = "tutorial.prompts";
        private const string RetiredKey = "tutorial.retired";
        public const string LearnedKey = "tutorial.learned.v1";

        public static bool On => PlayerPrefs.GetInt(Key, 1) == 1;

        public static TutorialLessons Learned => (TutorialLessons)PlayerPrefs.GetInt(LearnedKey, 0);

        public static void Set(bool on)
        {
            if (on && !On)
            {
                PlayerPrefs.DeleteKey(LearnedKey);
                PlayerPrefs.SetInt(Key, 1);
                PlayerPrefs.Save();
                return;
            }

            PlayerPrefs.SetInt(Key, on ? 1 : 0);
        }

        public static void Learn(TutorialLessons lesson)
        {
            PlayerPrefs.SetInt(LearnedKey, (int)(Learned | lesson));
            PlayerPrefs.Save();
        }

        public static void NoteFirstSectorCleared()
        {
            if (PlayerPrefs.GetInt(RetiredKey, 0) == 1) return;
            PlayerPrefs.SetInt(RetiredKey, 1);
            Set(false);
            PlayerPrefs.Save();
        }
    }
}
