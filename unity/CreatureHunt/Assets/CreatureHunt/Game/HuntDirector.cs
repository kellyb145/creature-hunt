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
        string caption = "";
        Button main;
        Button scanAgain;
        Button level;
        Button size;
        Text status;

        public HuntGame Game { get; private set; }

        public RectTransform MainButton => (RectTransform)main.transform;
        public RectTransform LevelButton => (RectTransform)level.transform;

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

            main = AddButton("Main", 0, PressMain);
            scanAgain = AddButton("Scan again", 1, () => Game.StartScan());
            level = AddButton("Level", 2, () => Game.SetLevel((Level)(((int)Game.Level + 1) % 3)));
            size = AddButton("Size", 3, () => Game.SetSize((RoundSize)(((int)Game.Size + 1) % 3)));
            status = AddText(canvas.transform, "Status", TextAnchor.UpperLeft);
            status.gameObject.AddComponent<Outline>().effectColor = Color.black;
            Place(status.rectTransform, new Vector2(0.02f, 0.86f), new Vector2(0.98f, 0.98f));
        }

        void Update()
        {
            // Before the tick too, so that a new scan never starts with the old room's surfaces.
            PlayCues();
            Game.Tick(Time.timeAsDouble, RoomSpace.LookFrom(source.Camera.transform, source.Space, source.IsTracking), source.Surfaces);
            ShowRound();
            foreach (Vector2 finger in NewTouches())
                if (!IsOverButton(finger) && CreatureAt(finger) is int id)
                    Game.Tap(id);
            PlayCues();
            ShowButtons();
        }

        void PressMain()
        {
            switch (Game.Phase)
            {
                case GamePhase.Start when !Game.CanPlayAgain:
                    Game.StartScan();
                    break;
                case GamePhase.Start:
                case GamePhase.Party:
                    Game.PlayAgain();
                    break;
                case GamePhase.Scanning:
                    Game.FinishScan();
                    break;
                default:
                    Game.GoToStart();
                    break;
            }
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

        void ShowRound()
        {
            if (shown == Game.Round)
                return;
            shown = Game.Round;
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

        // The creature under the finger, or else the nearest one if the finger only just missed.
        int? CreatureAt(Vector2 finger)
        {
            Camera view = source.Camera;
            Ray ray = view.ScreenPointToRay(finger);
            int? touched = null;
            float nearest = float.PositiveInfinity;
            var targets = new List<ScreenTarget>();
            foreach (CreatureView creature in views)
            {
                if (creature.Bounds.IntersectRay(ray, out float distance) && distance < nearest)
                {
                    touched = creature.CreatureId;
                    nearest = distance;
                }
                Vector3 onScreen = view.WorldToScreenPoint(creature.Bounds.center);
                if (onScreen.z > 0)
                    targets.Add(new ScreenTarget(creature.CreatureId, onScreen.x, onScreen.y, onScreen.z));
            }
            return touched ?? TapPicker.Pick(finger.x, finger.y, targets, FingerMiss * view.pixelHeight);
        }

        void ShowButtons()
        {
            SetButton(main, Game.Phase switch
            {
                GamePhase.Start => Game.CanPlayAgain ? "Play again" : "Scan the room",
                GamePhase.Scanning => "Done scanning",
                GamePhase.Party => "Play again",
                _ => "Stop",
            }, Game.Phase != GamePhase.Scanning || Game.CanFinishScan);
            SetButton(scanAgain, "Scan again", Game.Phase != GamePhase.Start || Game.CanPlayAgain);
            SetButton(level, "Level: " + Game.Level, true);
            SetButton(size, "Size: " + Game.Size, true);

            string found = Game.Round == null ? "" : $"Found {Game.Round.Creatures.Count - Game.Round.Left} of {Game.Round.Creatures.Count}\n";
            string lost = source.IsTracking ? "" : "The iPad has lost its place.\n";
            status.text = lost + found + caption;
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
