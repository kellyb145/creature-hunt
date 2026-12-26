using System;
using System.Collections.Generic;
using CreatureHunt.Core;

namespace CreatureHunt.Game
{
    /// <summary>
    /// What is on the screen. Levels is the hunt with the three level pictures over it. While an area is approved there are three:
    /// first all the words, then only the keys while the answer is typed, and once it is right almost nothing, to see the floor.
    /// </summary>
    public enum HuntScreen { Start, Scan, Approve, Hunt, Levels, Party, GrownUps, CallGrownUp, ApproveTyping, ApproveHold }

    /// <summary>Everything that has a place on some screen. Slot1 is the first of the paws that fill during a hunt.</summary>
    public enum Piece
    {
        Play, Easy, Medium, Hard, Short, Normal, Long, Gear,
        ScanPaw, Walker, Check, Restart, House, Level,
        Slot1, Slot2, Slot3, Slot4, Slot5, Slot6, Slot7, Slot8,
        Panel, Words, Question, Key1, Key2, Key3, Key4, Key5, Key6, Key7, Key8, Key9, Delete, Key0, Enter, Approve, ScanAgain,
        Build, TestScreen, NewRoom, Speed, Back,
        Backdrop, Call, CallWords, CallReason, BeginScan,
        KeepUp,
        Notice, NoticeWords,
    }

    /// <summary>
    /// Where everything goes, worked out from the iPad's safe area. Sizes are parts of its height, so they are the same on every
    /// iPad. The hands that hold the iPad are at the left and right edges, so nothing a child could press by accident is there.
    /// </summary>
    public static class HuntLayout
    {
        public const int MostSlots = 8;
        const float Margin = 0.025f;

        // House and level button stay this part of the width away from the sides.
        const float FromSide = 0.1f;
        const float TopButton = 0.125f;
        const float ApprovalWidth = 0.68f, HoldWidth = 0.47f;
        const float KeyHigh = 0.065f;

        public static bool IsForChildren(Piece piece) => piece <= Piece.Long || piece == Piece.Check || piece == Piece.Restart || piece == Piece.House || piece == Piece.Level;

        /// <summary>True for a picture that comes over everything else for a while.</summary>
        public static bool IsNotice(Piece piece) => piece == Piece.Notice || piece == Piece.NoticeWords;

        /// <summary>True for a key of the number pad.</summary>
        public static bool IsKey(Piece piece) => piece >= Piece.Key1 && piece <= Piece.Enter;

        /// <summary>The digit on a key, or null when it is not a key with a digit.</summary>
        public static int? DigitOf(Piece piece) =>
            piece == Piece.Key0 ? 0 : piece >= Piece.Key1 && piece <= Piece.Key9 ? piece - Piece.Key1 + 1 : (int?)null;

        /// <param name="slots">How many paws there are to fill, for the hunt.</param>
        public static IReadOnlyDictionary<Piece, PixelRect> Compute(PixelRect area, HuntScreen screen, int slots = MostSlots)
        {
            var places = new Dictionary<Piece, PixelRect>();
            float unit = area.Height, width = area.Width / unit;

            // Middle and size in parts of the height, from the bottom left.
            void Add(Piece piece, float x, float y, float wide, float high) =>
                places.Add(piece, new PixelRect(area.X + (x - wide / 2) * unit, area.Y + (y - high / 2) * unit, wide * unit, high * unit));

            void AddRow(Piece first, int count, float y, float size, float gap)
            {
                for (int i = 0; i < count; i++)
                    Add(first + i, width / 2 + (i - (count - 1) / 2f) * (size + gap), y, size, size);
            }

            float top = 1 - Margin - TopButton / 2, side = FromSide * width + TopButton / 2;
            switch (screen)
            {
                case HuntScreen.Start:
                    Add(Piece.Play, width / 2, 0.62f, 0.38f, 0.38f);
                    AddRow(Piece.Easy, 3, 0.315f, 0.18f, 0.045f);
                    AddRow(Piece.Short, 3, 0.125f, 0.14f, 0.085f);
                    Add(Piece.Gear, width - 0.07f, 0.93f, 0.08f, 0.08f);
                    break;
                case HuntScreen.Scan:
                    Add(Piece.House, side, top, TopButton, TopButton);
                    Add(Piece.ScanPaw, width / 2 + 0.12f, 0.865f, 0.22f, 0.22f);
                    Add(Piece.Walker, width / 2 - 0.12f, 0.865f, 0.22f, 0.22f);
                    Add(Piece.Check, width / 2, 0.21f, 0.3f, 0.3f);
                    Add(Piece.Restart, width / 2, 0.21f, 0.3f, 0.3f);
                    break;
                case HuntScreen.CallGrownUp:
                    Add(Piece.Backdrop, width / 2, 0.5f, width, 1);
                    Add(Piece.House, side, top, TopButton, TopButton);
                    AddCall(Add, width);
                    break;
                case HuntScreen.Approve:
                case HuntScreen.ApproveTyping:
                    Add(Piece.House, side, top, TopButton, TopButton);
                    AddApproval(Add, width, hasWords: screen == HuntScreen.Approve);
                    break;
                case HuntScreen.ApproveHold:
                    Add(Piece.House, side, top, TopButton, TopButton);
                    AddLastLook(Add, width, top);
                    break;
                case HuntScreen.Hunt:
                case HuntScreen.Levels:
                    Add(Piece.House, side, top, TopButton, TopButton);
                    Add(Piece.Level, width - side, top, TopButton, TopButton);
                    const float gap = 0.008f;
                    float room = width - 2 * (side + TopButton / 2 + 0.02f);
                    AddRow(Piece.Slot1, Math.Min(slots, MostSlots), top, Math.Min(0.11f, (room - (MostSlots - 1) * gap) / MostSlots), gap);
                    if (screen == HuntScreen.Levels)
                        AddRow(Piece.Easy, 3, 0.55f, 0.3f, 0.04f);
                    break;
                case HuntScreen.Party:
                    Add(Piece.House, side, top, TopButton, TopButton);
                    Add(Piece.Play, width / 2, 0.185f, 0.29f, 0.29f);
                    break;
                case HuntScreen.GrownUps:
                    Add(Piece.Panel, width / 2, 0.5f, 0.8f, 0.72f);
                    // First the sum, and then in the same place what is behind it.
                    Add(Piece.Question, width / 2, 0.79f, 0.66f, 0.07f);
                    AddKeys(Add, width / 2, 0.735f, 0.66f);
                    Add(Piece.Build, width / 2, 0.77f, 0.7f, 0.1f);
                    Add(Piece.TestScreen, width / 2, 0.62f, 0.66f, 0.12f);
                    Add(Piece.NewRoom, width / 2, 0.47f, 0.66f, 0.12f);
                    Add(Piece.Speed, width / 2, 0.37f, 0.7f, 0.07f);
                    Add(Piece.Back, width / 2, 0.27f, 0.66f, 0.12f);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(screen), screen, null);
            }
            // Beside the panel, if there is one.
            Add(Piece.Notice, screen == HuntScreen.Approve || screen == HuntScreen.ApproveTyping || screen == HuntScreen.ApproveHold ? (width - Margin - ApprovalWidth) / 2 : width / 2, 0.53f, 0.44f, 0.44f);
            Add(Piece.NoticeWords, width / 2, 0.22f, 0.9f, 0.13f);
            return places;
        }

        // On the right, so that most of the area to judge stays in sight. Once somebody types, the words make room for more of it.
        static void AddApproval(Action<Piece, float, float, float, float> add, float width, bool hasWords)
        {
            const float panel = ApprovalWidth, inside = 0.64f, typing = 0.455f;
            float x = width - Margin - panel / 2, high = hasWords ? 1 - Margin : typing;
            add(Piece.Panel, x, (Margin + high) / 2, panel, high - Margin);
            if (hasWords)
                add(Piece.Words, x, 0.7025f, inside, 0.516f);
            add(Piece.KeepUp, x, 0.4165f, inside, 0.051f);
            add(Piece.Question, x, 0.364f, inside, 0.051f);
            AddKeys(add, x, 0.335f, inside);
            AddScanAgain(add, width);
        }

        // One line along the upper edge, and the two choices. The button to hold is far from where every key was, so that a
        // finger still tapping on the keys does not come down on it.
        static void AddLastLook(Action<Piece, float, float, float, float> add, float width, float top)
        {
            const float line = 0.9f, inside = 0.86f;
            float x = width - Margin - line / 2;
            add(Piece.Panel, x, top, line, 0.075f);
            add(Piece.Question, x, top, inside, 0.06f);
            add(Piece.Approve, FromSide * width + HoldWidth / 2, 0.13f, HoldWidth, 0.17f);
            AddScanAgain(add, width);
        }

        // Right above the button to hold.
        static void AddScanAgain(Action<Piece, float, float, float, float> add, float width) =>
            add(Piece.ScanAgain, FromSide * width + HoldWidth / 2, 0.27f, HoldWidth, KeyHigh);

        // On the left the picture for the child and, once the sum is solved, the button to hold. On the right the sum.
        static void AddCall(Action<Piece, float, float, float, float> add, float width)
        {
            const float panel = 0.6f, inside = 0.54f;
            float x = width - Margin - panel / 2, left = (width - Margin - panel) / 2;
            add(Piece.Call, left, 0.61f, 0.44f, 0.44f);
            add(Piece.CallWords, left, 0.32f, 0.6f, 0.12f);
            add(Piece.BeginScan, left, 0.135f, 0.22f, 0.22f);
            add(Piece.CallReason, x, 0.835f, panel, 0.11f);
            add(Piece.Panel, x, 0.5f, panel, 0.48f);
            add(Piece.Question, x, 0.68f, inside, 0.07f);
            AddKeys(add, x, 0.62f, inside);
        }

        // Four rows as on a phone, down from the top.
        static void AddKeys(Action<Piece, float, float, float, float> add, float x, float top, float wide)
        {
            const float beside = 0.015f, below = 0.012f;
            float key = (wide - 2 * beside) / 3;
            for (int i = 0; i <= Piece.Enter - Piece.Key1; i++)
                add(Piece.Key1 + i, x + (i % 3 - 1) * (key + beside), top - KeyHigh / 2 - i / 3 * (KeyHigh + below), key, KeyHigh);
        }
    }
}
