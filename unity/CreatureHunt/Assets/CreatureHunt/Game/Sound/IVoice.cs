namespace CreatureHunt.Game
{
    /// <summary>Says one line at a time. VoiceQueue decides which.</summary>
    public interface IVoice
    {
        bool IsSpeaking { get; }

        /// <summary>Says this now. A line still being said ends.</summary>
        void Say(string text);

        void Stop();
    }
}
