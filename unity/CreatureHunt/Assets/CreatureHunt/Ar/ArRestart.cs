using CreatureHunt.Core;
using CreatureHunt.Game;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
#if UNITY_IOS && !UNITY_EDITOR
using UnityEngine.XR.ARKit;
#endif

namespace CreatureHunt.Ar
{
    /// <summary>Ways to start AR over, and what both screens ask of it.</summary>
    static class ArRestart
    {
        /// <summary>Begins a new map with no room in mind.</summary>
        public static void NewMap(ARSession session)
        {
#if UNITY_IOS && !UNITY_EDITOR
            // An invalid map clears the one ARKit would otherwise start from again.
            if (session != null && session.subsystem is ARKitSessionSubsystem subsystem)
                subsystem.ApplyWorldMap(default);
#endif
            if (session != null)
                session.Reset();
        }

        /// <summary>True when the camera may not be used, for example because it was turned off in Settings.</summary>
        public static bool IsCameraBlocked(ARCameraManager camera)
        {
#if UNITY_IOS && !UNITY_EDITOR
            return CameraCheck.IsBlocked(IsCameraAllowed(camera), Time.realtimeSinceStartupAsDouble);
#else
            return false;
#endif
        }

        /// <summary>True once whoever holds the iPad has allowed the camera, now or an earlier time.</summary>
        public static bool IsCameraAllowed(ARCameraManager camera)
        {
#if UNITY_IOS && !UNITY_EDITOR
            return camera != null && camera.permissionGranted;
#else
            return true;
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => AppScreens.BetweenScenes = NewLoader;

        // Each screen must begin with an AR session of its own. Pausing one and going on with it can shift every place.
        static void NewLoader()
        {
            if (!LoaderUtility.Deinitialize() || !LoaderUtility.Initialize())
                Debug.LogError("AR could not be started again. Close the app fully and open it again.");
        }
    }
}
