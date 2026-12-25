using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreatureHunt.Game
{
    public enum Sound { Tap, Found, Beat, Party, Giggle }

    /// <summary>The game's short sounds. They are worked out once at the start, so there are no sound files.</summary>
    public sealed class GameSounds : MonoBehaviour
    {
        public const int SampleRate = 22050;
        const float Loudness = 0.35f;

        // Notes in cycles a second.
        const float C5 = 523.25f, E5 = 659.26f, G5 = 783.99f, C6 = 1046.5f;

        readonly Dictionary<Sound, AudioClip> clips = new Dictionary<Sound, AudioClip>();
        AudioSource speaker;

        readonly struct Note
        {
            public readonly float From, Seconds, Pitch, EndPitch;

            public Note(float from, float seconds, float pitch, float endPitch = 0)
            {
                From = from;
                Seconds = seconds;
                Pitch = pitch;
                EndPitch = endPitch == 0 ? pitch : endPitch;
            }
        }

        void Awake()
        {
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 0;
            foreach (Sound sound in Enum.GetValues(typeof(Sound)))
            {
                float[] samples = Samples(sound);
                AudioClip clip = AudioClip.Create(sound.ToString(), samples.Length, 1, SampleRate, false);
                clip.SetData(samples, 0);
                clips.Add(sound, clip);
            }
        }

        void OnDestroy()
        {
            foreach (AudioClip clip in clips.Values)
                Destroy(clip);
        }

        public void Play(Sound sound) => speaker.PlayOneShot(clips[sound]);

        internal static float[] Samples(Sound sound) => Mix(sound switch
        {
            Sound.Tap => new[] { new Note(0, 0.09f, G5) },
            Sound.Found => new[] { new Note(0, 0.18f, C5), new Note(0.11f, 0.18f, E5), new Note(0.22f, 0.18f, G5), new Note(0.33f, 0.5f, C6) },
            Sound.Beat => new[] { new Note(0, 0.14f, 200, 130) },
            Sound.Party => new[]
            {
                new Note(0, 0.25f, C5), new Note(0.2f, 0.25f, C5), new Note(0.4f, 0.25f, E5), new Note(0.6f, 0.4f, G5),
                new Note(1.0f, 0.25f, E5), new Note(1.2f, 0.4f, G5), new Note(1.6f, 1.2f, C5), new Note(1.6f, 1.2f, E5), new Note(1.6f, 1.2f, C6),
            },
            Sound.Giggle => new[]
            {
                new Note(0, 0.1f, 700, 950), new Note(0.12f, 0.1f, 750, 1000), new Note(0.24f, 0.1f, 700, 950), new Note(0.36f, 0.16f, 800, 1100),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(sound), sound, null),
        });

        static float[] Mix(Note[] notes)
        {
            float seconds = 0;
            foreach (Note note in notes)
                seconds = Mathf.Max(seconds, note.From + note.Seconds);
            var samples = new float[Mathf.CeilToInt(seconds * SampleRate) + 1];
            foreach (Note note in notes)
            {
                int first = Mathf.RoundToInt(note.From * SampleRate), count = Mathf.FloorToInt(note.Seconds * SampleRate);
                double turn = 0;
                for (int i = 0; i < count && first + i < samples.Length; i++)
                {
                    float part = (float)i / count;
                    samples[first + i] += Loudness * Swell(part, note.Seconds) * (float)(Math.Sin(turn) + 0.2 * Math.Sin(2 * turn)) / 1.2f;
                    turn += 2 * Math.PI * Mathf.Lerp(note.Pitch, note.EndPitch, part) / SampleRate;
                }
            }
            for (int i = 0; i < samples.Length; i++)
                samples[i] = Mathf.Clamp(samples[i], -1, 1);
            return samples;
        }

        // Up within a hundredth of a second, then slowly down to nothing, like a small bell.
        static float Swell(float part, float seconds)
        {
            const float rise = 0.01f;
            return Mathf.Min(1, part * seconds / rise) * (1 - part) * (1 - part);
        }
    }
}
