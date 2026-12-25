#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;

namespace CreatureHunt.Game
{
    /// <summary>The iPad's own voice, through Plugins/iOS/CreatureHuntVoice.m. It needs no internet.</summary>
    public sealed class IosVoice : IVoice
    {
        [DllImport("__Internal", EntryPoint = "CreatureHunt_speak")]
        static extern void Speak([MarshalAs(UnmanagedType.LPUTF8Str)] string text);

        [DllImport("__Internal", EntryPoint = "CreatureHunt_stopSpeaking")]
        static extern void StopSpeaking();

        [DllImport("__Internal", EntryPoint = "CreatureHunt_isSpeaking")]
        [return: MarshalAs(UnmanagedType.I1)]
        static extern bool GetIsSpeaking();

        public bool IsSpeaking => GetIsSpeaking();
        public void Say(string text) => Speak(text);
        public void Stop() => StopSpeaking();
    }
}
#endif
