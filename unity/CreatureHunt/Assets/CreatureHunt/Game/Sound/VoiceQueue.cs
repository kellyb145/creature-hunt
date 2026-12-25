using System;
using System.Collections.Generic;
using CreatureHunt.Core;

namespace CreatureHunt.Game
{
    /// <summary>
    /// Lets one line be said after the other. A find is said at once, safety lines go before all that wait, and a line that had
    /// to wait too long is left out, as it is about something that is over. A warning is always heard to its end: it comes in place
    /// of anything but another warning, waits for that as long as it must, and is said again whenever it is needed again.
    /// </summary>
    public sealed class VoiceQueue
    {
        const double LongestWait = 4;
        const double SecondsToRepeat = 8;

        // Longer than any line takes. A voice that says nothing about its end must not silence the game for good.
        const double LongestLine = 12;

        // A voice may need a moment before it reports that it speaks.
        const double SecondsToBegin = 0.2;

        readonly struct Waiting
        {
            public readonly VoiceLine Line;
            public readonly string Text;
            public readonly double Since;

            public Waiting(VoiceLine line, string text, double since)
            {
                Line = line;
                Text = text;
                Since = since;
            }
        }

        static readonly Predicate<VoiceLine> IsNoWarning = line => !VoiceLines.IsWarning(line), IsInvitation = VoiceLines.IsInvitation;

        readonly IVoice voice;
        readonly List<Waiting> waiting = new List<Waiting>();
        readonly Dictionary<VoiceLine, double> saidAt = new Dictionary<VoiceLine, double>();
        VoiceLine current;
        double currentSince = double.NegativeInfinity;

        public VoiceQueue(IVoice voice) => this.voice = voice;

        public void Add(VoiceLine line, string species, double now)
        {
            if (VoiceLines.IsWarning(line))
            {
                Warn(line, now);
                return;
            }
            if (line != VoiceLine.Found && (waiting.Exists(other => other.Line == line)
                || saidAt.TryGetValue(line, out double before) && now - before < SecondsToRepeat))
                return;
            var next = new Waiting(line, VoiceLines.Text(line, species), now);
            if (VoiceLines.IsSafety(line))
            {
                int place = waiting.FindIndex(other => !VoiceLines.IsSafety(other.Line));
                waiting.Insert(place < 0 ? waiting.Count : place, next);
                return;
            }
            if (line == VoiceLine.Found)
            {
                // What was to be said before the find is about a creature or a moment that is past.
                waiting.RemoveAll(other => !VoiceLines.IsSafety(other.Line) && other.Line != VoiceLine.Found);
                if (IsSpeaking(now) && !VoiceLines.IsSafety(current) && waiting.Count == 0)
                {
                    Say(next, now);
                    return;
                }
            }
            waiting.Add(next);
        }

        void Warn(VoiceLine line, double now)
        {
            waiting.RemoveAll(other => !VoiceLines.IsWarning(other.Line));
            bool isWarned = IsSpeaking(now) && VoiceLines.IsWarning(current);
            if (isWarned && current == line || waiting.Exists(other => other.Line == line))
                return;
            var next = new Waiting(line, VoiceLines.Text(line), now);
            if (isWarned)
                waiting.Add(next);
            else
                Say(next, now);
        }

        /// <summary>
        /// Says what a button means at once, each time it is pressed, in place of what was being said. Only a line about safety is
        /// said to its end first.
        /// </summary>
        public void Answer(VoiceLine line, double now)
        {
            waiting.RemoveAll(other => !VoiceLines.IsSafety(other.Line));
            var next = new Waiting(line, VoiceLines.Text(line), now);
            if (waiting.Count > 0 || IsSpeaking(now) && VoiceLines.IsSafety(current))
                waiting.Add(next);
            else
                Say(next, now);
        }

        public void Tick(double now)
        {
            // Asked in every frame, so without a lambda, which would leave some memory behind each time.
            for (int i = waiting.Count - 1; i >= 0; i--)
                if (now - waiting[i].Since > LongestWait && !VoiceLines.IsWarning(waiting[i].Line))
                    waiting.RemoveAt(i);
            if (waiting.Count == 0 || IsSpeaking(now))
                return;
            Waiting next = waiting[0];
            waiting.RemoveAt(0);
            Say(next, now);
        }

        /// <summary>What was being talked about is over. Only warnings are still said, and said to their end.</summary>
        public void EndTalk(double now) => End(IsNoWarning, now);

        /// <summary>There is nothing to walk to now, so nothing may make a child walk.</summary>
        public void EndInvitations(double now) => End(IsInvitation, now);

        void End(Predicate<VoiceLine> isOver, double now)
        {
            for (int i = waiting.Count - 1; i >= 0; i--)
                if (isOver(waiting[i].Line))
                    waiting.RemoveAt(i);
            if (!IsSpeaking(now) || !isOver(current))
                return;
            currentSince = double.NegativeInfinity;
            voice.Stop();
        }

        /// <summary>Ends whatever is being said, a warning too, and forgets those that wait. Only for when the game itself goes away.</summary>
        public void Silence()
        {
            waiting.Clear();
            currentSince = double.NegativeInfinity;
            voice.Stop();
        }

        bool IsSpeaking(double now) => now - currentSince < SecondsToBegin || voice.IsSpeaking && now - currentSince < LongestLine;

        void Say(Waiting line, double now)
        {
            current = line.Line;
            currentSince = now;
            saidAt[line.Line] = now;
            voice.Say(line.Text);
        }
    }
}
