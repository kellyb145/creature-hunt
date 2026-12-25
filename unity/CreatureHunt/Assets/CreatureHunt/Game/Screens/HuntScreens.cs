using System;
using System.Collections.Generic;
using CreatureHunt.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CreatureHunt.Game
{
    /// <summary>
    /// All the buttons and pictures. It shows what HuntGame holds and tells what was pressed, and decides nothing. A child who
    /// plays cannot read, so there are words only on the two screens for grown-ups, and when the camera is off.
    /// </summary>
    public sealed class HuntScreens : MonoBehaviour
    {
        /// <summary>How long the house is held to leave.</summary>
        public const float SecondsToLeave = 2;

        /// <summary>How long the gear is held to get to the grown-ups' screen.</summary>
        public const float SecondsForGear = 3;

        // A press just after the screen changed was meant for what was there before.
        const float SecondsToSettle = 0.4f;

        // The level pictures close by themselves, so that they are not in the way of a child who opened them by accident.
        const float SecondsForLevels = 6;
        const float StepsPerSecond = 2.5f;
        const float NoticeInside = 0.62f;
        static readonly Piece[] HeldPieces = { Piece.House, Piece.Gear };
        static readonly Color SlateColor = new Color32(70, 84, 102, 255), PanelColor = new Color32(28, 32, 39, 250),
            Dim = new Color32(46, 52, 61, 255), Held = new Color32(40, 140, 70, 255), Calm = new Color32(36, 104, 56, 255);

        // What one place on the screen is made of. Most have only some of it.
        sealed class Widget
        {
            public RectTransform Place;
            public Image Plate, Picture, Fill;
            public Text Words;
            public SoftButton Button;
            public HoldButton Hold;
        }

        readonly Dictionary<Piece, Widget> widgets = new Dictionary<Piece, Widget>();
        Canvas canvas;
        Icons icons;
        string buildSha;
        PixelRect laidOutFor;
        int slots;
        bool isLevelsOpen, isGrownUps, isAlone;
        float sinceChange = float.PositiveInfinity, sinceLevels, time;

        /// <summary>Something was tapped, or held long enough if it has to be held.</summary>
        public event Action<Piece> Pressed;

        /// <summary>The finger goes down on the button that approves the area, or leaves it.</summary>
        public event Action<bool> ApproveHeld;

        public HuntScreen Screen { get; private set; }

        /// <summary>What the grown-up reads before approving.</summary>
        public string ApprovalWords { get; set; } = "";

        public static HuntScreens Make(Canvas canvas, Icons icons, string buildSha)
        {
            var holder = new GameObject("Screens", typeof(RectTransform));
            holder.transform.SetParent(canvas.transform, false);
            Fill((RectTransform)holder.transform, 0);
            HuntScreens screens = holder.AddComponent<HuntScreens>();
            screens.canvas = canvas;
            screens.icons = icons;
            screens.buildSha = buildSha;
            screens.MakeAll();
            return screens;
        }

        public RectTransform Find(Piece piece) => widgets[piece].Place;

        public bool IsShown(Piece piece) => widgets[piece].Place.gameObject.activeSelf;

        /// <summary>True when a press on it now does something.</summary>
        internal bool CanPress(Piece piece) => IsShown(piece) && widgets[piece].Button is SoftButton button && button.IsOn;

        internal void Press(Piece piece) => widgets[piece].Button.Click();

        internal HoldButton Hold(Piece piece) => widgets[piece].Hold;

        /// <summary>Goes back to the start screen from the grown-ups' one, or closes the level pictures.</summary>
        public void CloseExtras() => isLevelsOpen = isGrownUps = false;

        void MakeAll()
        {
            MakePlain(Piece.Panel, PanelColor).Plate.raycastTarget = true;

            MakeButton(Piece.Play, Icons.Green, true, Icon.Play, 0.6f);
            MakeButton(Piece.Check, Icons.Green, true, Icon.Check, 0.66f);
            for (int i = 0; i < 3; i++)
            {
                MakeButton(Piece.Easy + i, Icons.Sky, false, Icon.Easy + i, 0.76f);
                MakeButton(Piece.Short + i, Icons.Pale, false, Icon.Short + i, 0.76f);
            }
            MakeButton(Piece.Level, Icons.Sky, false, Icon.Easy, 0.76f);
            MakeHeld(Piece.House, Icons.Blue, Icon.House, 0.62f, SecondsToLeave);
            MakeHeld(Piece.Gear, Icons.Pale, Icon.Gear, 0.66f, SecondsForGear);

            MakePlated(Piece.Walker, Icons.Sky, true, Icon.Walk1, 0.72f);
            MakeFilling(Piece.ScanPaw);
            for (int i = 0; i < HuntLayout.MostSlots; i++)
                MakePlated(Piece.Slot1 + i, Icons.Dark, true, Icon.Paw, 0.6f);

            MakeWords(Piece.Words, TextAnchor.UpperLeft);
            MakeWords(Piece.Question, TextAnchor.MiddleLeft);
            MakeWords(Piece.Build, TextAnchor.MiddleCenter);
            for (Piece answer = Piece.Answer1; answer <= Piece.Answer6; answer++)
                MakePlainButton(answer, "", SlateColor);
            MakeApprove();
            MakePlainButton(Piece.ScanAgain, "Scan again", SlateColor);
            MakePlainButton(Piece.TestScreen, "Test screen", SlateColor);
            MakePlainButton(Piece.NewRoom, "Scan the room again", SlateColor);
            MakePlainButton(Piece.Back, "Back", SlateColor);
            MakeButton(Piece.Restart, Icons.Green, true, Icon.Again, 0.7f);
            // Last, so that they are in front of everything else.
            MakePlated(Piece.Notice, Icons.Sky, true, Icon.Tablet, NoticeInside);
            MakePlain(Piece.NoticeWords, PanelColor);
            widgets[Piece.NoticeWords].Words = AddWords(widgets[Piece.NoticeWords].Place, TextAnchor.MiddleCenter);
            widgets[Piece.NoticeWords].Words.text = ScreenMessages.For(Problem.CameraDenied);
            widgets[Piece.Build].Words.text = "For grown-ups" + (string.IsNullOrEmpty(buildSha) ? "" : "\nBuild " + buildSha);

            foreach (Widget widget in widgets.Values)
                widget.Place.gameObject.SetActive(false);
        }

        /// <summary>Shows the game as it is now.</summary>
        public void Tick(HuntGame game, float seconds)
        {
            time += seconds;
            sinceChange += seconds;
            sinceLevels += seconds;
            if (game.Phase != GamePhase.Start)
                isGrownUps = false;
            if (game.Phase != GamePhase.Hunting || sinceLevels > SecondsForLevels)
                isLevelsOpen = false;
            Show(ScreenFor(game), Mathf.Min(game.Total, HuntLayout.MostSlots));

            switch (Screen)
            {
                case HuntScreen.Start:
                    ShowLevels(game);
                    for (int i = 0; i < 3; i++)
                        ShowChosen(Piece.Short + i, (int)game.Size == i, Icons.Pale);
                    widgets[Piece.Play].Button.Pulses = true;
                    break;
                case HuntScreen.Scan:
                    ShowScan(game);
                    break;
                case HuntScreen.Approve:
                    ShowApproval(game);
                    break;
                case HuntScreen.Hunt:
                case HuntScreen.Levels:
                    widgets[Piece.Level].Picture.sprite = icons[Icon.Easy + (int)game.Level];
                    ShowSlots(game);
                    if (Screen == HuntScreen.Levels)
                        ShowLevels(game);
                    break;
                case HuntScreen.Party:
                    widgets[Piece.Play].Button.Pulses = true;
                    break;
            }
            ShowNotice(game.Notice);
            foreach (Piece held in HeldPieces)
                widgets[held].Fill.fillAmount = widgets[held].Hold.Part;
        }

        // The last find is seen in the room before the party begins, so until then the hunt stays on the screen.
        HuntScreen ScreenFor(HuntGame game) => game.Phase switch
        {
            GamePhase.Start => isGrownUps ? HuntScreen.GrownUps : HuntScreen.Start,
            GamePhase.Scanning => HuntScreen.Scan,
            GamePhase.Approving => HuntScreen.Approve,
            GamePhase.Party => game.IsDancing ? HuntScreen.Party : HuntScreen.Hunt,
            _ => isLevelsOpen ? HuntScreen.Levels : HuntScreen.Hunt,
        };

        void Show(HuntScreen screen, int slotsNeeded)
        {
            Rect safe = UnityEngine.Screen.safeArea;
            var area = new PixelRect(safe.x, safe.y, safe.width, safe.height);
            bool isSamePlace = area.X == laidOutFor.X && area.Y == laidOutFor.Y && area.Width == laidOutFor.Width && area.Height == laidOutFor.Height;
            if (screen == Screen && isSamePlace && slotsNeeded == slots && !isAlone)
                return;
            if (screen != Screen)
                sinceChange = 0;
            Screen = screen;
            laidOutFor = area;
            slots = slotsNeeded;
            IReadOnlyDictionary<Piece, PixelRect> places = HuntLayout.Compute(area, screen, slots);
            foreach (KeyValuePair<Piece, Widget> widget in widgets)
            {
                bool isThere = places.TryGetValue(widget.Key, out PixelRect place);
                widget.Value.Place.gameObject.SetActive(isThere);
                if (!isThere)
                    continue;
                widget.Value.Place.anchoredPosition = new Vector2(place.X + place.Width / 2, place.Y + place.Height / 2) / canvas.scaleFactor;
                widget.Value.Place.sizeDelta = new Vector2(place.Width, place.Height) / canvas.scaleFactor;
                if (widget.Value.Words != null)
                    SetSize(widget.Value.Words, widget.Key, area.Height / canvas.scaleFactor);
            }
        }

        static void SetSize(Text words, Piece piece, float unit)
        {
            words.resizeTextForBestFit = true;
            words.resizeTextMinSize = Mathf.RoundToInt(unit * 0.012f);
            words.resizeTextMaxSize = Mathf.RoundToInt(unit * (piece == Piece.Words ? 0.033f : piece == Piece.Question ? 0.036f : 0.032f));
        }

        void ShowLevels(HuntGame game)
        {
            for (int i = 0; i < 3; i++)
                ShowChosen(Piece.Easy + i, (int)game.Level == i, Icons.Sky);
        }

        // The chosen one is yellow and larger.
        void ShowChosen(Piece piece, bool isChosen, Color32 otherwise)
        {
            Widget widget = widgets[piece];
            widget.Plate.sprite = icons.Plate(isChosen ? Icons.Yellow : otherwise, isRound: false);
            widget.Plate.rectTransform.localScale = Vector3.one * (isChosen ? 1.12f : 0.95f);
        }

        void ShowScan(HuntGame game)
        {
            Image fill = widgets[Piece.ScanPaw].Fill;
            fill.fillAmount = Mathf.MoveTowards(fill.fillAmount, game.ScanFill, 0.02f);
            if (game.ScanFill == 0)
                fill.fillAmount = 0;
            widgets[Piece.Walker].Picture.sprite = Walking();
            Widget check = widgets[Piece.Check];
            check.Place.gameObject.SetActive(game.CanFinishScan);
            check.Button.Pulses = game.IsScanGood;
            // Only a new scan helps when the game cannot tell which surface is the floor.
            Widget restart = widgets[Piece.Restart];
            restart.Place.gameObject.SetActive(game.Notice == Notice.FloorInDoubt);
            restart.Button.Pulses = true;
        }

        Sprite Walking() => icons[(int)(time * StepsPerSecond) % 2 == 0 ? Icon.Walk1 : Icon.Walk2];

        // One big picture that moves: an iPad that looks around, somebody who walks on, a scan that begins anew, or a camera that
        // is off. Only for that last one there are words too, as a grown-up has to turn it on again.
        void ShowNotice(Notice notice)
        {
            Widget widget = widgets[Piece.Notice];
            bool isShown = Screen != HuntScreen.GrownUps && notice != Notice.None && notice != Notice.FloorInDoubt;
            // Where nothing can be done before that, only the way out stays beside it.
            isAlone = isShown && (notice == Notice.CameraOff || Screen == HuntScreen.Start || Screen == HuntScreen.Party);
            if (isAlone)
                foreach (KeyValuePair<Piece, Widget> other in widgets)
                    if (other.Key != Piece.House && other.Key != Piece.Gear)
                        other.Value.Place.gameObject.SetActive(false);
            widget.Place.gameObject.SetActive(isShown);
            widgets[Piece.NoticeWords].Place.gameObject.SetActive(isShown && notice == Notice.CameraOff);
            if (!isShown)
                return;
            widget.Plate.sprite = icons.Plate(notice == Notice.ScanAgain ? Icons.Orange : Icons.Sky, isRound: true);
            widget.Picture.sprite = notice switch
            {
                Notice.LookAround => icons[Icon.Tablet],
                Notice.ScanAgain => icons[Icon.Again],
                Notice.CameraOff => icons[Icon.NoCamera],
                _ => Walking(),
            };
            float swing = notice == Notice.LookAround ? Mathf.Sin(time * 2.2f) : 0;
            RectTransform picture = widget.Picture.rectTransform;
            picture.anchoredPosition = new Vector2(swing * 0.075f * widget.Place.sizeDelta.x, 0);
            picture.localRotation = Quaternion.Euler(0, 0, notice == Notice.ScanAgain ? -time * 120 : swing * -10);
        }

        void ShowSlots(HuntGame game)
        {
            for (int i = 0; i < slots; i++)
            {
                bool isFilled = i < game.FoundSpecies.Count;
                Widget slot = widgets[Piece.Slot1 + i];
                slot.Plate.sprite = icons.Plate(isFilled ? Icons.Yellow : Icons.Dark, isRound: true);
                slot.Picture.sprite = isFilled ? icons.Face(game.FoundSpecies[i]) : icons[Icon.Paw];
                slot.Picture.color = isFilled ? Color.white : new Color(0.75f, 0.8f, 0.9f, 0.75f);
                SetInside(slot.Picture, isFilled ? 0.8f : 0.6f);
            }
        }

        void ShowApproval(HuntGame game)
        {
            widgets[Piece.Words].Words.text = ApprovalWords;
            bool isRight = game.IsSumRight;
            widgets[Piece.Question].Words.text = isRight ? "Look at the green squares once more." : !game.Look.Tracking ? "The iPad has lost its place."
                : $"How much is {game.Sum?.Question}?" + (game.CanAnswerSum ? "" : "  Please wait.");
            for (int i = 0; i < GrownUpSum.AnswerCount; i++)
            {
                Widget answer = widgets[Piece.Answer1 + i];
                answer.Place.gameObject.SetActive(!isRight);
                answer.Words.text = game.Sum == null ? "" : game.Sum.Answers[i].ToString();
                answer.Button.IsOn = game.CanAnswerSum;
                answer.Plate.color = game.CanAnswerSum ? SlateColor : Dim;
                answer.Words.color = new Color(1, 1, 1, game.CanAnswerSum ? 1 : 0.4f);
            }
            Widget approve = widgets[Piece.Approve];
            approve.Place.gameObject.SetActive(isRight);
            approve.Plate.color = game.Look.Tracking ? Calm : Dim;
            approve.Fill.gameObject.SetActive(game.Approved > 0);
            approve.Fill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.05f, game.Approved), 1);
            approve.Words.text = !game.Look.Tracking ? "Please wait" : game.Approved > 0 ? "Keep holding..." : "This area is safe:\nhold for 2 seconds";
        }

        void Tell(Piece piece)
        {
            if (sinceChange < SecondsToSettle)
                return;
            switch (piece)
            {
                case Piece.Level:
                    isLevelsOpen = !isLevelsOpen;
                    sinceLevels = 0;
                    break;
                case Piece.Easy:
                case Piece.Medium:
                case Piece.Hard:
                case Piece.Back:
                case Piece.TestScreen:
                case Piece.NewRoom:
                    CloseExtras();
                    break;
                case Piece.Gear:
                    isGrownUps = true;
                    break;
            }
            Pressed?.Invoke(piece);
        }

        // Making them, one of each.

        Widget Make(Piece piece)
        {
            var holder = new GameObject(piece.ToString(), typeof(RectTransform));
            var place = (RectTransform)holder.transform;
            place.SetParent(transform, false);
            place.anchorMin = place.anchorMax = Vector2.zero;
            place.pivot = new Vector2(0.5f, 0.5f);
            var widget = new Widget { Place = place };
            widgets.Add(piece, widget);
            return widget;
        }

        Widget MakePlated(Piece piece, Color32 color, bool isRound, Icon icon, float inside)
        {
            Widget widget = Make(piece);
            widget.Plate = AddImage(widget.Place, "Plate", icons.Plate(color, isRound));
            widget.Picture = AddImage(widget.Plate.transform, "Picture", icons[icon]);
            SetInside(widget.Picture, inside);
            return widget;
        }

        Widget MakeButton(Piece piece, Color32 color, bool isRound, Icon icon, float inside)
        {
            Widget widget = MakePlated(piece, color, isRound, icon, inside);
            widget.Plate.raycastTarget = true;
            AddButton(widget, piece);
            return widget;
        }

        void AddButton(Widget widget, Piece piece)
        {
            widget.Button = widget.Place.gameObject.AddComponent<SoftButton>();
            widget.Button.Clicked += () => Tell(piece);
        }

        void MakeHeld(Piece piece, Color32 color, Icon icon, float inside, float seconds)
        {
            Widget widget = MakePlated(piece, color, true, icon, inside);
            widget.Plate.raycastTarget = true;
            widget.Fill = AddImage(widget.Place, "Ring", icons.Ring);
            widget.Fill.color = Icons.Yellow;
            widget.Fill.type = Image.Type.Filled;
            widget.Fill.fillMethod = Image.FillMethod.Radial360;
            widget.Fill.fillOrigin = (int)Image.Origin360.Top;
            widget.Fill.fillAmount = 0;
            SetInside(widget.Fill, 1.12f);
            widget.Hold = widget.Place.gameObject.AddComponent<HoldButton>();
            widget.Hold.WaitFor(seconds, () => Tell(piece));
        }

        // An empty paw with a full one over it, that shows from the bottom up.
        void MakeFilling(Piece piece)
        {
            Widget widget = MakePlated(piece, Icons.Dark, true, Icon.Paw, 0.72f);
            widget.Picture.color = new Color(0.75f, 0.8f, 0.9f, 0.55f);
            widget.Fill = AddImage(widget.Plate.transform, "Full", icons[Icon.Paw]);
            SetInside(widget.Fill, 0.72f);
            widget.Fill.type = Image.Type.Filled;
            widget.Fill.fillMethod = Image.FillMethod.Vertical;
            widget.Fill.fillOrigin = (int)Image.OriginVertical.Bottom;
            widget.Fill.fillAmount = 0;
        }

        Widget MakePlain(Piece piece, Color color)
        {
            Widget widget = Make(piece);
            widget.Plate = AddImage(widget.Place, "Plate", icons.Slate);
            widget.Plate.type = Image.Type.Sliced;
            widget.Plate.color = color;
            return widget;
        }

        Widget MakePlainButton(Piece piece, string label, Color color)
        {
            Widget widget = MakePlain(piece, color);
            widget.Plate.raycastTarget = true;
            widget.Words = AddWords(widget.Place, TextAnchor.MiddleCenter);
            widget.Words.text = label;
            AddButton(widget, piece);
            return widget;
        }

        void MakeApprove()
        {
            Widget widget = MakePlain(Piece.Approve, Calm);
            widget.Plate.raycastTarget = true;
            widget.Fill = AddImage(widget.Place, "Held", icons.Slate);
            widget.Fill.color = Held;
            widget.Fill.type = Image.Type.Sliced;
            widget.Words = AddWords(widget.Place, TextAnchor.MiddleCenter);
            widget.Hold = widget.Place.gameObject.AddComponent<HoldButton>();
            widget.Hold.Changed += held => ApproveHeld?.Invoke(held);
        }

        void MakeWords(Piece piece, TextAnchor alignment) => Make(piece).Words = AddWords(widgets[piece].Place, alignment);

        static Image AddImage(Transform parent, string name, Sprite sprite)
        {
            var holder = new GameObject(name, typeof(RectTransform), typeof(Image));
            holder.transform.SetParent(parent, false);
            Fill((RectTransform)holder.transform, 0);
            Image image = holder.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        static Text AddWords(Transform parent, TextAnchor alignment)
        {
            var holder = new GameObject("Words", typeof(RectTransform), typeof(Text));
            holder.transform.SetParent(parent, false);
            Fill((RectTransform)holder.transform, 0.02f);
            Text text = holder.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        static void SetInside(Image image, float part) => Fill(image.rectTransform, (1 - part) / 2);

        static void Fill(RectTransform rect, float margin)
        {
            rect.anchorMin = new Vector2(margin, margin);
            rect.anchorMax = new Vector2(1 - margin, 1 - margin);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
