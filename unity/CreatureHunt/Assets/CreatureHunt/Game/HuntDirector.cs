using System;
using System.Collections;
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

        // By then the line before it has been said, and the grown-up is walking.
        const double SecondsUntilScanSafe = 7;

        [SerializeField] MonoBehaviour roomSource;
        [SerializeField] Canvas canvas;
        [SerializeField] Material creatureMaterial;
        [SerializeField] CreatureModel[] creatureModels;

        readonly List<CreatureView> views = new List<CreatureView>();
        readonly List<RaycastResult> overButtons = new List<RaycastResult>();
        IRoomSource source;
        VoiceQueue voice;
        GameSounds sounds;
        double scanSafeAt = double.PositiveInfinity;
        bool saidScanDone;
        CreatureFactory factory;
        Stage stage;
        ArrowView arrow;
        FootprintTrail footprints;
        TargetRing ring;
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
        internal CreatureFactory Factory => factory;
        internal IReadOnlyList<CreatureView> Views => views;
        internal ArrowView Arrow => arrow;
        internal FootprintTrail Footprints => footprints;
        internal TargetRing Ring => ring;

        public RectTransform MainButton => (RectTransform)main.transform;
        public RectTransform LevelButton => (RectTransform)level.transform;
        public RectTransform ApproveButton => (RectTransform)approve.transform;

        /// <summary>The button with this answer to the grown-up's sum.</summary>
        public RectTransform AnswerButton(int answer) => (RectTransform)answers[Game.Sum.Answers.ToList().IndexOf(answer)].transform;

        /// <summary>Starts from nothing, for a room that is not the one before.</summary>
        public void NewGame(int seed)
        {
            Game = new HuntGame(Species.InHunt, seed);
            voice?.Silence();
            caption = "";
        }

        void Awake()
        {
            source = roomSource as IRoomSource
                ?? throw new InvalidOperationException("The hunt's room source is missing or is not an IRoomSource.");
            factory = new CreatureFactory(creatureModels, creatureMaterial);
            NewGame(Environment.TickCount);
#if UNITY_IOS && !UNITY_EDITOR
            voice = new VoiceQueue(new IosVoice());
#else
            voice = new VoiceQueue(CaptionVoice.Make(canvas));
#endif
            sounds = gameObject.AddComponent<GameSounds>();
            stage = Stage.Make(source.Camera);
            arrow = new ArrowView(stage, creatureMaterial);
            footprints = new FootprintTrail(source.Space, creatureMaterial);
            ring = new TargetRing(source.Space, creatureMaterial);

            main = AddButton("Main", 0, () => Core.MainButton.Press(Game));
            scanAgain = AddButton("Scan again", 1, () => Game.StartScan());
            level = AddButton("Level", 2, () =>
            {
                Game.SetLevel((Level)(((int)Game.Level + 1) % 3));
                Tell(Game.Level switch { Level.Easy => VoiceLine.Easy, Level.Medium => VoiceLine.Medium, _ => VoiceLine.Hard }, Sound.Tap);
            });
            size = AddButton("Size", 3, () =>
            {
                Game.SetSize((RoundSize)(((int)Game.Size + 1) % 3));
                Tell(Game.Size switch { RoundSize.Short => VoiceLine.Short, RoundSize.Normal => VoiceLine.Normal, _ => VoiceLine.Long }, Sound.Tap);
            });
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

        // Not in Start: when the app opens in the test screen, this scene is closed again before its first frame.
        IEnumerator WelcomeOnce()
        {
            yield return null;
            if (Game.Phase == GamePhase.Start)
                voice.Add(VoiceLine.Welcome, "", Time.timeAsDouble);
        }

        void Start() => StartCoroutine(WelcomeOnce());

        // The iPad's voice would go on in the next scene.
        void OnDisable() => voice?.Silence();

        void OnDestroy()
        {
            arrow?.Dispose();
            footprints?.Dispose();
            ring?.Dispose();
            factory?.Dispose();
        }

        void Tell(VoiceLine line, Sound sound, string species = "")
        {
            sounds.Play(sound);
            voice.Add(line, species, Time.timeAsDouble);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
                voice?.Silence();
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
            ShowHints();
            ShowArea();
            foreach (Vector2 finger in NewTouches())
                if (!IsOverButton(finger) && CreatureAt(finger) is int id)
                    Game.Tap(id);
            PlayCues();
            TalkAboutScan();
            voice.Tick(Time.timeAsDouble);
            ShowButtons();
        }

        void TalkAboutScan()
        {
            if (Game.Phase != GamePhase.Scanning)
                return;
            if (Time.timeAsDouble >= scanSafeAt)
            {
                scanSafeAt = double.PositiveInfinity;
                voice.Add(VoiceLine.ScanSafe, "", Time.timeAsDouble);
            }
            if (Game.CanFinishScan && !saidScanDone)
            {
                saidScanDone = true;
                Tell(VoiceLine.ScanDone, Sound.Found);
            }
        }

        void BeginScan()
        {
            source.StartFreshScan();
            source.SetScanning(true);
            scanSafeAt = Time.timeAsDouble + SecondsUntilScanSafe;
            saidScanDone = false;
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
                        BeginScan();
                        Tell(VoiceLine.ScanFloor, Sound.Tap);
                        caption = "Walk slowly and look at the floor, the walls and the furniture.";
                        break;
                    case CueKind.ScanRestarted:
                        BeginScan();
                        // What was being said is about a hunt or an area that is gone.
                        voice.Silence();
                        Tell(VoiceLine.Rescan, Sound.Tap);
                        caption = "The iPad lost its place, so please scan the room again from the start.";
                        break;
                    case CueKind.ApprovalAsked:
                        source.SetScanning(false);
                        voice.Silence();
                        Tell(VoiceLine.CheckArea, Sound.Tap);
                        caption = "";
                        break;
                    case CueKind.WentToStart:
                        source.SetScanning(false);
                        voice.Silence();
                        Tell(VoiceLine.Welcome, Sound.Tap);
                        caption = "";
                        break;
                    case CueKind.HuntStarted:
                        source.SetScanning(false);
                        voice.Silence();
                        Tell(VoiceLine.HuntStart, Sound.Giggle);
                        caption = VoiceLines.Text(VoiceLine.HuntStart);
                        break;
                    case CueKind.Found:
                        if (view != null)
                            view.PlayFound();
                        Tell(VoiceLine.Found, Sound.Found, species);
                        caption = VoiceLines.Text(VoiceLine.Found, species);
                        break;
                    case CueKind.TrickAgain:
                        if (view != null)
                            view.PlayTrick();
                        sounds.Play(Sound.Giggle);
                        break;
                    case CueKind.TooFar:
                        if (view != null)
                            view.PlayTooFar();
                        Tell(VoiceLine.ComeCloser, Sound.Tap);
                        caption = VoiceLines.Text(VoiceLine.ComeCloser);
                        break;
                    case CueKind.ArrowShown:
                        voice.Add(VoiceLine.FollowArrow, "", Time.timeAsDouble);
                        break;
                    case CueKind.Beat:
                        sounds.Play(Sound.Beat);
                        break;
                    case CueKind.LookUp:
                        voice.Add(VoiceLine.LookUp, "", Time.timeAsDouble);
                        break;
                    case CueKind.Party:
                        foreach (CreatureView dancer in views)
                            dancer.PlayDance();
                        Tell(VoiceLine.Party, Sound.Party);
                        caption += " You found them all!";
                        break;
                }
            }
        }

        // While the iPad does not know its place, nothing is drawn: it would stand somewhere else in the real room. The
        // creatures of a round are made once, when it starts, and only hidden meanwhile.
        void ShowRound()
        {
            if (shown != Game.Round)
                MakeViews();
            foreach (CreatureView view in views)
                if (view.gameObject.activeSelf != Game.ShowsCreatures)
                    view.gameObject.SetActive(Game.ShowsCreatures);
        }

        void ShowHints()
        {
            foreach (CreatureView view in views)
                view.TellChildAt(source.Camera.transform.position);
            // Close by, the ring round the creature takes over, as the arrow would cover the creature. If the child looks another
            // way, the arrow still says where to turn.
            Hints hints = Game.CurrentHints;
            CreatureView target = hints.ShowArrow && hints.IsHere ? views.FirstOrDefault(view => view.CreatureId == hints.TargetId) : null;
            ring.Tick(target == null ? (Vector3?)null : target.transform.localPosition, Time.deltaTime);
            arrow.Tick(hints.ShowArrow && (target == null || !IsOnScreen(target.Bounds.center)), hints.ArrowDegrees, Time.deltaTime);
            footprints.Tick(Game.CurrentHints, Game.Look.Position, Time.deltaTime);
            stage.Show(arrow.IsVisible, hidesRoom: false);
        }

        bool IsOnScreen(Vector3 place)
        {
            const float edge = 0.08f;
            Vector3 seen = source.Camera.WorldToViewportPoint(place);
            return seen.z > 0 && seen.x > edge && seen.x < 1 - edge && seen.y > edge && seen.y < 1 - edge;
        }

        void MakeViews()
        {
            shown = Game.Round;
            foreach (CreatureView view in views)
                Destroy(view.gameObject);
            views.Clear();
            if (shown == null)
                return;
            foreach (HiddenCreature creature in shown.Creatures)
            {
                CreatureView view = CreatureView.Make(source.Space, factory);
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
