using System;
using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>Remembers the level and the size that were chosen last, also when the app is closed. The first time: Easy and Short.</summary>
    public static class Choices
    {
        const string LevelKey = "Hunt level", SizeKey = "Hunt size";

        public static void ApplyTo(HuntGame game)
        {
            game.SetLevel((Level)Read(LevelKey, Enum.GetValues(typeof(Level)).Length));
            game.SetSize((RoundSize)Read(SizeKey, Enum.GetValues(typeof(RoundSize)).Length));
        }

        public static void Save(HuntGame game)
        {
            PlayerPrefs.SetInt(LevelKey, (int)game.Level);
            PlayerPrefs.SetInt(SizeKey, (int)game.Size);
            PlayerPrefs.Save();
        }

        public static void Forget()
        {
            PlayerPrefs.DeleteKey(LevelKey);
            PlayerPrefs.DeleteKey(SizeKey);
        }

        // Another version of the app may have saved a choice that this one does not have.
        static int Read(string key, int count)
        {
            int saved = PlayerPrefs.GetInt(key, 0);
            return saved >= 0 && saved < count ? saved : 0;
        }
    }
}
