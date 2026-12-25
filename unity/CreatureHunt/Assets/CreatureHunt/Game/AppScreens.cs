using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreatureHunt.Game
{
    /// <summary>
    /// Changes between the game and the test screen. The app opens again in the test screen if that was used last, as the test
    /// guides ask to close the app fully and open it again.
    /// </summary>
    public static class AppScreens
    {
        public const string GameScene = "Hunt";
        public const string TestScene = "BareTest";
        const string Remembered = "TestScreenWasLast";

        /// <summary>Starts AR over. Set by the AR part, which this one knows nothing about.</summary>
        public static Action BetweenScenes;

        /// <summary>Opens a scene. Tests put something else here.</summary>
        internal static Action<string> Load = LoadScene;

        public static bool TestScreenWasLast
        {
            get => PlayerPrefs.GetInt(Remembered, 0) == 1;
            internal set
            {
                PlayerPrefs.SetInt(Remembered, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static string Next(bool testScreenWasLast) => testScreenWasLast ? TestScene : GameScene;

        public static void OpenTest() => Open(testScreen: true);

        public static void OpenGame() => Open(testScreen: false);

        /// <summary>For the start of the app, which always begins in the game's scene.</summary>
        public static void OpenLast()
        {
            if (Next(TestScreenWasLast) != GameScene)
                Load(TestScene);
        }

        static void Open(bool testScreen)
        {
            TestScreenWasLast = testScreen;
            Load(Next(testScreen));
        }

        internal static void LoadScene(string name)
        {
            // The pretend room on the PC has neither scene.
            if (!Application.CanStreamedLevelBeLoaded(name))
                return;
            // Everything that uses AR has to stop before AR is taken away.
            foreach (GameObject thing in SceneManager.GetActiveScene().GetRootGameObjects())
                thing.SetActive(false);
            BetweenScenes?.Invoke();
            SceneManager.LoadScene(name);
        }
    }
}
