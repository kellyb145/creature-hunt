using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace CreatureHunt.Game
{
    /// <summary>
    /// Joins HuntGame to the screen: passes in where the iPad is and what was touched, and shows what HuntGame holds.
    /// It decides nothing about the hunt. The plain buttons are temporary.
    /// </summary>
    public sealed class HuntDirector : MonoBehaviour
    {
        // A finger may miss by a tenth of the screen's height.
        const float FingerMiss = 0.1f;

        [SerializeField] MonoBehaviour roomSource;
        [SerializeField] Canvas canvas;
        [SerializeField] Material creatureMaterial;

        readonly List<CreatureView> views = new List<CreatureView>();
        readonly List<RaycastResult> overButtons = new List<RaycastResult>();
        IRoomSource source;
        HuntRound shown;
        RoomModel areaShown;
        AreaView area;
        bool isAway;
        string caption = "";
        string approvalWords = "";
        Button main;
        Button scanAgain;
        Button level;
        Button size;
        Button approve;
        readonly List<Button> answers = new List<Button>();
        Text status;
        Text words;

        public HuntGame Game { get; private set; }

        public RectTransform MainButton => (RectTransform)main.transform;
        public RectTransform LevelButton => (RectTransform)level.transform;
        public RectTransform ApproveButton => (RectTransform)approve.transform;

        /// <summary>The button with this answer to the grown-up's sum.</summary>
        public RectTransform AnswerButton(int answer) => (RectTransform)answers[Game.Sum.Answers.ToList().IndexOf(answer)].transform;

        /// <summary>Starts from nothing, for a room that is not the one before.</summary>
        public void NewGame(int seed)
        {
            Game = new HuntGame(Species.All, seed);
            caption = "";
        }

        void Awake()
        {
            source = roomSource as IRoomSource
                ?? throw new InvalidOperationException("The hunt's room source is missing or is not an IRoomSource.");
            NewGame(Environment.TickCount);

            main = AddButton("Main", 0, () => Core.MainButton.Press(Game));
            scanAgain = AddButton("Scan again", 1, () => Game.StartScan());
            level = AddButton("Level", 2, () => Game.SetLevel((Level)(((int)Game.Level + 1) % 3)));
            size = AddButton("Size", 3, () => Game.SetSize((RoundSize)(((int)Game.Size + 1) % 3)));
            status = AddText(canvas.transform, "Status", TextAnchor.UpperLeft);
            status.gameObject.AddComponent<Outline>().effectColor = Color.black;
            Place(status.rectTransform, new Vector2(0.02f, 0.86f), new Vector2(0.98f, 0.98f));
            AddApproval();
        }

        // The grown-up's words, answers and button, above the row of other buttons so that the finger that pressed Done is not on it.
        void AddApproval()
        {
            approve = AddButton("Approve", 0, () => { });
            Place((RectTransform)approve.transform, new Vector2(0.25f, 0.13f), new Vector2(0.75f, 0.23f));
            approve.gameObject.AddComponent<HoldButton>().Changed += held => Game.HoldApprove(held);
            for (int i = 0; i < GrownUpSum.AnswerCount; i++)
            {
                int place = i;
                Button answer = AddButton("Answer " + (i + 1), 0, () =>
                {
                    if (Game.Sum != null)
                        Game.AnswerSum(Game.Sum.Answers[place]);
                });
                Place((RectTransform)answer.transform, new Vector2(0.02f + i * 0.162f, 0.26f), new Vector2(0.17f + i * 0.162f, 0.36f));
                answers.Add(answer);
            }
            var panel = new GameObject("Approval words", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvas.transform, false);
            panel.GetComponent<Image>().color = new Color(0, 0, 0, 0.75f);
            Place((RectTransform)panel.transform, new Vector2(0.02f, 0.66f), new Vector2(0.98f, 0.98f));
            words = AddText(panel.transform, "Words", TextAnchor.MiddleLeft);
            Place(words.rectTransform, new Vector2(0.02f, 0.03f), new Vector2(0.98f, 0.97f));
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused && isAway)
                Game.WasAway();
            isAway = paused;
        }

        void Update()
        {
            // Before the tick too, so that a new scan never starts with the old room's surfaces.
            PlayCues();
            Game.Tick(Time.timeAsDouble, RoomSpace.LookFrom(source.Camera.transform, source.Space, source.IsTracking), source.Surfaces,
                source.RoomNumber);
            ShowRound();
            ShowArea();
            foreach (Vector2 finger in NewTouches())
                if (!IsOverButton(finger) && CreatureAt(finger) is int id)
                    Game.Tap(id);
            PlayCues();
            ShowButtons();
        }

        void PlayCues()
        {
            while (Game.TryTakeCue(out Cue cue))
            {
                CreatureView view = views.FirstOrDefault(v => v.CreatureId == cue.CreatureId);
                string species = Game.Round?.Creatures.FirstOrDefault(c => c.Id == cue.CreatureId)?.Species;
                switch (cue.Kind)
                {
                    case CueKind.ScanStarted:
                        source.StartFreshScan();
                        source.SetScanning(true);
                        caption = "Walk slowly and look at the floor, the walls and the furniture.";
                        break;
                    case CueKind.ScanRestarted:
                        source.StartFreshScan();
                        source.SetScanning(true);
                        caption = "The iPad lost its place, so please scan the room again from the start.";
                        break;
                    case CueKind.ApprovalAsked:
                        source.SetScanning(false);
                        caption = "";
                        break;
                    case CueKind.WentToStart:
                        source.SetScanning(false);
                        caption = "";
                        break;
                    case CueKind.HuntStarted:
                        source.SetScanning(false);
                        caption = "The creatures are hiding. Go find them!";
                        break;
                    case CueKind.Found:
                        if (view != null)
                            view.Hop();
                        caption = $"You found the {species}!";
                        break;
                    case CueKind.TrickAgain:
                        if (view != null)
                            view.Hop();
                        break;
                    case CueKind.TooFar:
                        caption = "You see it! Go a little closer.";
                        break;
                    case CueKind.Party:
                        caption += " You found them all!";
                        break;
                }
            }
        }

        // While the iPad does not know its place, nothing is drawn: it would stand somewhere else in the real room.
        void ShowRound()
        {
            HuntRound round = Game.ShowsCreatures ? Game.Round : null;
            if (shown == round)
                return;
            shown = round;
            foreach (CreatureView view in views)
                Destroy(view.gameObject);
            views.Clear();
            if (shown == null)
                return;
            foreach (HiddenCreature creature in shown.Creatures)
            {
                CreatureView view = CreatureView.Make(source.Space, creatureMaterial);
                view.Show(creature);
                views.Add(view);
            }
        }

        void ShowArea()
        {
            if (area != null)
                area.gameObject.SetActive(Game.Look.Tracking);
            if (areaShown == Game.Proposed)
                return;
            areaShown = Game.Proposed;
            if (area != null)
                Destroy(area.gameObject);
            area = areaShown == null ? null : AreaView.Make(source.Space, creatureMaterial, areaShown);
            if (areaShown != null)
                approvalWords = ApprovalWords.For(areaShown, Game.Look.Position);
        }

        static IEnumerable<Vector2> NewTouches()
        {
            if (Touchscreen.current != null)
                foreach (TouchControl touch in Touchscreen.current.touches)
                    if (touch.press.wasPressedThisFrame)
                        yield return touch.position.ReadValue();
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                yield return Mouse.current.position.ReadValue();
        }

        bool IsOverButton(Vector2 finger)
        {
            overButtons.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = finger }, overButtons);
            return overButtons.Count > 0;
        }

        // The creature under the finger, or else the nearest one if the finger only just missed. One that is still to be found
        // goes before one that was found.
        int? CreatureAt(Vector2 finger)
        {
            Camera view = source.Camera;
            Ray ray = view.ScreenPointToRay(finger);
            int? touched = null;
            bool touchedIsFound = true;
            float nearest = float.PositiveInfinity;
            var targets = new List<ScreenTarget>();
            foreach (CreatureView creature in views)
            {
                bool isFound = shown.Creatures.First(c => c.Id == creature.CreatureId).IsFound;
                if (creature.Bounds.IntersectRay(ray, out float distance)
                    && (isFound == touchedIsFound ? distance < nearest : touchedIsFound))
                {
                    touchedIsFound = isFound;
                    touched = creature.CreatureId;
                    nearest = distance;
                }
                Vector3 onScreen = view.WorldToScreenPoint(creature.Bounds.center);
                if (onScreen.z > 0)
                    targets.Add(new ScreenTarget(creature.CreatureId, onScreen.x, onScreen.y, onScreen.z, isFound));
            }
            return touched ?? TapPicker.Pick(finger.x, finger.y, targets, FingerMiss * view.pixelHeight);
        }

        void ShowButtons()
        {
            SetButton(main, Game.Phase switch
            {
                GamePhase.Start => Game.CanPlayAgain ? "Play again" : "Scan the room",
                GamePhase.Scanning => "Done scanning",
                GamePhase.Party => Game.CanPlayAgain ? "Play again" : "Scan the room",
                _ => "Stop",
            }, Game.Phase != GamePhase.Scanning || Game.CanFinishScan);
            SetButton(scanAgain, "Scan again", Game.Phase != GamePhase.Start || Game.CanPlayAgain);
            SetButton(level, "Level: " + Game.Level, true);
            SetButton(size, "Size: " + Game.Size, true);

            bool isApproving = Game.Phase == GamePhase.Approving;
            words.transform.parent.gameObject.SetActive(isApproving);
            approve.gameObject.SetActive(isApproving && Game.IsSumRight);
            for (int i = 0; i < answers.Count; i++)
            {
                answers[i].gameObject.SetActive(isApproving && !Game.IsSumRight);
                SetButton(answers[i], Game.Sum == null ? "" : Game.Sum.Answers[i].ToString(), Game.CanAnswerSum);
            }
            if (isApproving)
                words.text = approvalWords + (Game.IsSumRight ? "" : $"\nGrown-up: how much is {Game.Sum.Question}?"
                    + (Game.CanAnswerSum || !source.IsTracking ? "" : " Please wait a moment."));
            SetButton(approve, Game.Approved > 0 ? $"Keep holding... {Mathf.FloorToInt(Game.Approved * 100)}%"
                : "This area is safe: hold for 2 seconds", source.IsTracking);

            string found = Game.Total == 0 ? "" : $"Found {Game.Found} of {Game.Total}\n";
            string doubt = !Game.IsFloorInDoubt ? "" : "I cannot tell which is the floor. Scan again, away from stairs, beds and tables.\n";
            string lost = source.IsTracking ? "" : "The iPad has lost its place.\n";
            // The grown-up's words are in the same place.
            status.text = isApproving ? "" : lost + found + doubt + caption;
        }

        Button AddButton(string name, int column, Action onClick)
        {
            var holder = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            holder.transform.SetParent(canvas.transform, false);
            holder.GetComponent<Image>().color = new Color(0.15f, 0.45f, 0.8f, 0.95f);
            Place((RectTransform)holder.transform, new Vector2(0.02f + column * 0.245f, 0.02f), new Vector2(0.245f + column * 0.245f, 0.10f));
            Button button = holder.GetComponent<Button>();
            // Otherwise the space bar and W, A, S and D would press and move between buttons.
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => onClick());
            Text label = AddText(holder.transform, "Label", TextAnchor.MiddleCenter);
            Place(label.rectTransform, Vector2.zero, Vector2.one);
            return button;
        }

        static Text AddText(Transform parent, string name, TextAnchor alignment)
        {
            var holder = new GameObject(name, typeof(RectTransform), typeof(Text));
            holder.transform.SetParent(parent, false);
            Text text = holder.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = Mathf.RoundToInt(Screen.height * 0.028f);
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        static void SetButton(Button button, string label, bool enabled)
        {
            button.interactable = enabled;
            button.GetComponentInChildren<Text>().text = label;
        }

        static void Place(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
