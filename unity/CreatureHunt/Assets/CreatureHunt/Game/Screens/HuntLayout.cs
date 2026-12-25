using System;
using System.Collections.Generic;
using CreatureHunt.Core;

namespace CreatureHunt.Game
{
    /// <summary>What is on the screen. Levels is the hunt with the three level pictures over it.</summary>
    public enum HuntScreen { Start, Scan, Approve, Hunt, Levels, Party, GrownUps }

    /// <summary>Everything that has a place on some screen. Slot1 is the first of the paws that fill during a hunt.</summary>
    public enum Piece
    {
        Play, Easy, Medium, Hard, Short, Normal, Long, Gear,
        ScanPaw, Walker, Check, Restart, House, Level,
        Slot1, Slot2, Slot3, Slot4, Slot5, Slot6, Slot7, Slot8,
        Panel, Words, Question, Answer1, Answer2, Answer3, Answer4, Answer5, Answer6, Approve, ScanAgain,
        Build, TestScreen, NewRoom, Back,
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
        const float ApprovalWidth = 0.6f;

        public static bool IsForChildren(Piece piece) => piece <= Piece.Long || piece == Piece.Check || piece == Piece.Restart || piece == Piece.House || piece == Piece.Level;

        /// <summary>True for a picture that comes over everything else for a while.</summary>
        public static bool IsNotice(Piece piece) => piece == Piece.Notice || piece == Piece.NoticeWords;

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
                case HuntScreen.Approve:
                    AddApproval(Add, width);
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
                    Add(Piece.Build, width / 2, 0.77f, 0.7f, 0.1f);
                    Add(Piece.TestScreen, width / 2, 0.62f, 0.66f, 0.12f);
                    Add(Piece.NewRoom, width / 2, 0.47f, 0.66f, 0.12f);
                    Add(Piece.Back, width / 2, 0.27f, 0.66f, 0.12f);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(screen), screen, null);
            }
            // Beside the panel, if there is one.
            Add(Piece.Notice, screen == HuntScreen.Approve ? (width - Margin - ApprovalWidth) / 2 : width / 2, 0.53f, 0.44f, 0.44f);
            Add(Piece.NoticeWords, width / 2, 0.22f, 0.9f, 0.13f);
            return places;
        }

        // On the right, so that most of the area to judge stays in sight. The button to hold comes where the answers were.
        static void AddApproval(Action<Piece, float, float, float, float> add, float width)
        {
            const float panel = ApprovalWidth, inside = 0.55f, gap = 0.015f, high = 0.1f;
            float x = width - Margin - panel / 2;
            add(Piece.Panel, x, 0.5f, panel, 1 - 2 * Margin);
            add(Piece.Words, x, 0.725f, inside, 0.46f);
            add(Piece.Question, x, 0.445f, inside, 0.07f);
            const float answer = (inside - 2 * gap) / 3;
            for (int i = 0; i < GrownUpSum.AnswerCount; i++)
                add(Piece.Answer1 + i, x + (i % 3 - 1) * (answer + gap), 0.35f - i / 3 * (high + gap), answer, high);
            add(Piece.Approve, x, 0.2925f, inside, 2 * high + gap);
            add(Piece.ScanAgain, x, 0.105f, inside, high);
        }
    }
}
