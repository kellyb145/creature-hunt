using UnityEngine;
using UnityEngine.UI;

namespace CreatureHunt.Game
{
    /// <summary>On the PC the lines are shown and not spoken, for about as long as it would take to say them.</summary>
    public sealed class CaptionVoice : MonoBehaviour, IVoice
    {
        const float SecondsPerLetter = 0.07f;
        const float LeastSeconds = 0.8f;

        Text words;
        double endsAt;

        public bool IsSpeaking => Time.timeAsDouble < endsAt;

        /// <summary>The line being shown, or nothing.</summary>
        public string Shown => IsSpeaking ? words.text : "";

        public static CaptionVoice Make(Canvas canvas)
        {
            // Along the lower edge, where no button is, and never in the way of a finger.
            var strip = new GameObject("Spoken line", typeof(RectTransform), typeof(Image), typeof(CaptionVoice));
            strip.transform.SetParent(canvas.transform, false);
            strip.GetComponent<Image>().color = new Color(0, 0, 0, 0.6f);
            strip.GetComponent<Image>().raycastTarget = false;
            Fill((RectTransform)strip.transform, new Vector2(0.2f, 0), new Vector2(0.8f, 0.035f));

            var holder = new GameObject("Words", typeof(RectTransform), typeof(Text));
            holder.transform.SetParent(strip.transform, false);
            Fill((RectTransform)holder.transform, Vector2.zero, Vector2.one);
            CaptionVoice voice = strip.GetComponent<CaptionVoice>();
            voice.words = holder.GetComponent<Text>();
            voice.words.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            voice.words.fontSize = Mathf.RoundToInt(Screen.height * 0.024f);
            voice.words.alignment = TextAnchor.MiddleCenter;
            voice.words.color = Color.yellow;
            voice.words.raycastTarget = false;
            strip.SetActive(false);
            return voice;
        }

        public void Say(string text)
        {
            words.text = text;
            endsAt = Time.timeAsDouble + Mathf.Max(LeastSeconds, text.Length * SecondsPerLetter);
            gameObject.SetActive(true);
        }

        public void Stop()
        {
            endsAt = 0;
            // When the program closes, this may be gone before the game that uses it.
            if (this != null)
                gameObject.SetActive(false);
        }

        void Update()
        {
            if (!IsSpeaking)
                gameObject.SetActive(false);
        }

        static void Fill(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
