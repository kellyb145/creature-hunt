using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreatureHunt.Game
{
    /// <summary>
    /// Changes between the game and the test screen. The app always opens in the game, at its start screen: a child who opens it
    /// could not get out of the test screen.
    /// </summary>
    public static class AppScreens
    {
        public const string GameScene = "Hunt";
        public const string TestScene = "BareTest";

        /// <summary>Starts AR over. Set by the AR part, which this one knows nothing about.</summary>
        public static Action BetweenScenes;

        /// <summary>Opens a scene. Tests put something else here.</summary>
        internal static Action<string> Load = LoadScene;

        public static void OpenTest() => Load(TestScene);

        public static void OpenGame() => Load(GameScene);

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
