using System;
using System.Collections.Generic;
using CreatureHunt.Core;
using CreatureHunt.Game;
using UnityEngine;
using UnityEngine.UI;

namespace CreatureHunt.UI
{
    /// <summary>Builds the screen's buttons and texts under a canvas and puts them where ScreenLayout says. No decisions are made here.</summary>
    public sealed class ScreenUi
    {
        static readonly Color ButtonColor = new Color(0.15f, 0.45f, 0.8f, 0.95f);
        const float SecondsToGoBack = 1;
        static readonly Color GreyedColor = new Color(0.3f, 0.3f, 0.3f, 0.7f);

        readonly Dictionary<ScreenButton, Button> buttons = new Dictionary<ScreenButton, Button>();
        readonly Dictionary<ScreenButton, Text> buttonTexts = new Dictionary<ScreenButton, Text>();
        readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Text message;
        Text why;
        Text status;
        Image dot;
        GameObject results;
        Text resultsText;
        Button closeResults;
        RectTransform back;
        ScrollRect resultsScroll;

        public bool ResultsOpen => results.activeSelf;

        public static ScreenUi Build(Transform canvas, Action<ScreenButton> onPressed, Action onCloseResults, Action onBackToGame)
        {
            var ui = new ScreenUi();
            foreach (ScreenButton button in Enum.GetValues(typeof(ScreenButton)))
            {
                ScreenButton pressed = button;
                ui.AddButton(canvas, button, () => onPressed(pressed));
            }
            ui.message = ui.AddText(canvas, "Message", TextAnchor.UpperLeft, Color.yellow);
            ui.why = ui.AddText(canvas, "Why greyed", TextAnchor.LowerLeft, new Color(0.85f, 0.85f, 0.85f));
            ui.status = ui.AddText(canvas, "Status", TextAnchor.LowerLeft, Color.white);

            var dotObject = new GameObject("Aim dot", typeof(RectTransform), typeof(Image));
            dotObject.transform.SetParent(canvas, false);
            ui.dot = dotObject.GetComponent<Image>();
            ui.dot.raycastTarget = false;
            RectTransform dotRect = ui.dot.rectTransform;
            dotRect.anchorMin = dotRect.anchorMax = dotRect.pivot = new Vector2(0.5f, 0.5f);
            dotRect.anchoredPosition = Vector2.zero;

            ui.AddBack(canvas, onBackToGame);
            ui.BuildResults(canvas, onCloseResults);
            return ui;
        }

        public void Apply(ScreenLayoutResult layout, float unit)
        {
            foreach (KeyValuePair<ScreenButton, Button> pair in buttons)
            {
                Place((RectTransform)pair.Value.transform, layout.Buttons[(int)pair.Key]);
                buttonTexts[pair.Key].fontSize = Mathf.RoundToInt(layout.ButtonFontSize);
            }
            Place(message.rectTransform, layout.Message);
            message.fontSize = Mathf.RoundToInt(layout.MessageFontSize);
            Place(why.rectTransform, layout.Why);
            why.fontSize = Mathf.RoundToInt(layout.SmallFontSize);
            Place(status.rectTransform, layout.Status);
            status.fontSize = Mathf.RoundToInt(layout.SmallFontSize);
            Place(back, layout.Back);
            back.GetComponentInChildren<Text>().fontSize = Mathf.RoundToInt(layout.SmallFontSize);
            dot.rectTransform.sizeDelta = Vector2.one * Mathf.Max(14f, 0.014f * unit);
            resultsText.fontSize = Mathf.RoundToInt(layout.SmallFontSize * 1.2f);
            closeResults.GetComponentInChildren<Text>().fontSize = Mathf.RoundToInt(layout.ButtonFontSize);
            Place((RectTransform)closeResults.transform, layout.Buttons[(int)ScreenButton.Results]);
        }

        public void SetButton(ScreenButton button, bool enabled)
        {
            buttons[button].interactable = enabled;
            buttons[button].targetGraphic.color = enabled ? ButtonColor : GreyedColor;
            buttonTexts[button].color = enabled ? Color.white : new Color(1f, 1f, 1f, 0.55f);
        }

        public void SetTexts(string messageText, string whyText, string statusText)
        {
            message.text = messageText;
            why.text = whyText;
            status.text = statusText;
        }

        public void SetAiming(bool onSurface) => dot.color = onSurface ? Color.green : Color.red;

        public void ShowResults(string text)
        {
            results.SetActive(true);
            resultsText.text = text;
        }

        public void UpdateResults(string text)
        {
            if (resultsText.text != text)
                resultsText.text = text;
        }

        public void HideResults() => results.SetActive(false);

        static void Place(RectTransform rect, PixelRect pixels)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(pixels.X, pixels.Y);
            rect.sizeDelta = new Vector2(pixels.Width, pixels.Height);
        }

        void AddButton(Transform canvas, ScreenButton which, Action onClick)
        {
            var buttonObject = new GameObject(ButtonRules.Name(which), typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(canvas, false);
            Image image = buttonObject.GetComponent<Image>();
            image.color = ButtonColor;
            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.disabledColor = Color.white;
            button.colors = colors;
            button.onClick.AddListener(() => onClick());

            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(buttonObject.transform, false);
            Text label = labelObject.GetComponent<Text>();
            label.text = ButtonRules.Name(which);
            label.font = font;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            Stretch(label.rectTransform);

            buttons[which] = button;
            buttonTexts[which] = label;
        }

        // Held and not tapped, because leaving this screen in the middle of a test spoils the test.
        void AddBack(Transform canvas, Action onBackToGame)
        {
            var backObject = new GameObject("Back to game", typeof(RectTransform), typeof(Image), typeof(HoldButton));
            backObject.transform.SetParent(canvas, false);
            backObject.GetComponent<Image>().color = GreyedColor;
            backObject.GetComponent<HoldButton>().WaitFor(SecondsToGoBack, onBackToGame);
            back = (RectTransform)backObject.transform;
            Text label = AddText(back, "Label", TextAnchor.MiddleCenter, Color.white);
            label.text = "Back to game\n(hold)";
            Stretch(label.rectTransform);
        }

        Text AddText(Transform canvas, string name, TextAnchor alignment, Color color)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            textObject.transform.SetParent(canvas, false);
            Text text = textObject.GetComponent<Text>();
            text.font = font;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            textObject.GetComponent<Outline>().effectColor = Color.black;
            return text;
        }

        void BuildResults(Transform canvas, Action onClose)
        {
            results = new GameObject("Results", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            results.transform.SetParent(canvas, false);
            results.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.92f);
            Stretch((RectTransform)results.transform);
            resultsScroll = results.GetComponent<ScrollRect>();
            resultsScroll.horizontal = false;

            var contentObject = new GameObject("Content", typeof(RectTransform), typeof(Text), typeof(ContentSizeFitter));
            contentObject.transform.SetParent(results.transform, false);
            resultsText = contentObject.GetComponent<Text>();
            resultsText.font = font;
            resultsText.color = Color.white;
            resultsText.alignment = TextAnchor.UpperLeft;
            resultsText.horizontalOverflow = HorizontalWrapMode.Wrap;
            resultsText.verticalOverflow = VerticalWrapMode.Overflow;
            contentObject.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            RectTransform content = resultsText.rectTransform;
            content.anchorMin = new Vector2(0.02f, 1f);
            content.anchorMax = new Vector2(0.98f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = new Vector2(0f, -20f);
            resultsScroll.content = content;
            resultsScroll.viewport = (RectTransform)results.transform;

            var closeObject = new GameObject("Close", typeof(RectTransform), typeof(Image), typeof(Button));
            closeObject.transform.SetParent(results.transform, false);
            closeObject.GetComponent<Image>().color = ButtonColor;
            closeResults = closeObject.GetComponent<Button>();
            closeResults.targetGraphic = closeObject.GetComponent<Image>();
            closeResults.onClick.AddListener(() => onClose());
            var closeLabel = new GameObject("Label", typeof(RectTransform), typeof(Text));
            closeLabel.transform.SetParent(closeObject.transform, false);
            Text label = closeLabel.GetComponent<Text>();
            label.text = "Close";
            label.font = font;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            Stretch(label.rectTransform);

            results.SetActive(false);
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
