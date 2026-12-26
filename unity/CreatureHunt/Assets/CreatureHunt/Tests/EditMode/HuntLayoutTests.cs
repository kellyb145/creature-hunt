using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Game;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class HuntLayoutTests
    {
        // The whole screen of the 10.2-inch and the 11-inch iPad, less an edge that iPadOS may keep for itself.
        static readonly (float width, float height)[] IPads = { (2160, 1620), (2360, 1640) };
        const float SafeEdge = 40;

        static PixelRect Safe((float width, float height) ipad) =>
            new PixelRect(SafeEdge, SafeEdge, ipad.width - 2 * SafeEdge, ipad.height - 2 * SafeEdge);

        static IEnumerable<(PixelRect safe, HuntScreen screen, IReadOnlyDictionary<Piece, PixelRect> places)> All()
        {
            foreach ((float, float) ipad in IPads)
                foreach (HuntScreen screen in Enum.GetValues(typeof(HuntScreen)))
                    foreach (int slots in new[] { 4, 6, 8 })
                        yield return (Safe(ipad), screen, HuntLayout.Compute(Safe(ipad), screen, slots));
        }

        [Test]
        public void Every_button_fits_and_none_overlap_on_both_iPads()
        {
            foreach ((PixelRect safe, HuntScreen screen, IReadOnlyDictionary<Piece, PixelRect> places) in All())
            {
                foreach (KeyValuePair<Piece, PixelRect> place in places)
                    Assert.IsTrue(place.Value.IsInside(safe), $"{screen} {place.Key} {place.Value}");
                // The panel and the backdrop lie under what is on them. The button to scan again comes only in place of the
                // check, what is behind the sum only in place of its keys, and a notice lies over everything on purpose.
                Piece[] apart = places.Keys.Where(piece => piece != Piece.Panel && piece != Piece.Backdrop && piece != Piece.Restart && !HuntLayout.IsNotice(piece)
                    && !IsBehindSum(piece)).ToArray();
                foreach (Piece a in apart)
                    foreach (Piece b in apart.Where(b => b > a))
                        Assert.IsFalse(places[a].Overlaps(places[b]), $"{screen}: {a} {places[a]} and {b} {places[b]}");
                Piece[] behind = places.Keys.Where(IsBehindSum).Append(Piece.Back).Where(places.ContainsKey).ToArray();
                foreach (Piece a in behind)
                    foreach (Piece b in behind.Where(b => b > a))
                        Assert.IsFalse(places[a].Overlaps(places[b]), $"{screen}: {a} and {b}");
            }
        }

        static bool IsBehindSum(Piece piece) => piece == Piece.Build || piece == Piece.TestScreen || piece == Piece.NewRoom || piece == Piece.Speed;

        [Test]
        public void The_button_to_hold_is_far_from_every_key()
        {
            foreach ((PixelRect safe, HuntScreen screen, IReadOnlyDictionary<Piece, PixelRect> places) in All()
                .Where(one => one.screen == HuntScreen.Approve || one.screen == HuntScreen.ApproveTyping || one.screen == HuntScreen.CallGrownUp))
            {
                PixelRect held = screen == HuntScreen.CallGrownUp ? places[Piece.BeginScan] : HuntLayout.Compute(safe, HuntScreen.ApproveHold)[Piece.Approve];
                Piece[] keys = places.Keys.Where(HuntLayout.IsKey).ToArray();
                Assert.AreEqual(12, keys.Length);
                CollectionAssert.AreEquivalent(Enumerable.Range(0, 10), keys.Select(HuntLayout.DigitOf).Where(digit => digit != null));
                foreach (Piece key in keys)
                    Assert.Greater(places[key].X - held.Right, safe.Height * 0.04f, $"{screen} {key}");
            }
        }

        // How much of the screen is under something, as nothing overlaps but the panel and what is on it.
        static float Covered(HuntScreen screen, PixelRect safe)
        {
            IReadOnlyDictionary<Piece, PixelRect> places = HuntLayout.Compute(safe, screen);
            PixelRect panel = places[Piece.Panel];
            return places.Where(place => !HuntLayout.IsNotice(place.Key) && (place.Key == Piece.Panel || !place.Value.IsInside(panel)))
                .Sum(place => place.Value.Width * place.Value.Height) / (safe.Width * safe.Height);
        }

        [Test]
        public void The_floor_to_approve_can_be_seen_better_while_typing_and_almost_all_of_it_before_the_hold()
        {
            foreach ((float, float) ipad in IPads)
            {
                PixelRect safe = Safe(ipad);
                Assert.Less(Covered(HuntScreen.ApproveTyping, safe), 0.3f);
                Assert.Less(Covered(HuntScreen.ApproveHold, safe), 0.16f);
                // A finger that types fast finds the second key where it was.
                IReadOnlyDictionary<Piece, PixelRect> before = HuntLayout.Compute(safe, HuntScreen.Approve), typing = HuntLayout.Compute(safe, HuntScreen.ApproveTyping);
                foreach (Piece piece in typing.Keys.Where(piece => piece != Piece.Panel))
                    Assert.AreEqual(before[piece].ToString(), typing[piece].ToString(), piece.ToString());
            }
        }

        [Test]
        public void Child_buttons_are_at_least_a_tenth_of_the_screen_height()
        {
            // Of each plate 88 parts in 100 can be seen. The rest is its shadow.
            const float seen = 0.88f;
            foreach ((PixelRect safe, HuntScreen screen, IReadOnlyDictionary<Piece, PixelRect> places) in All())
                foreach (Piece piece in places.Keys.Where(HuntLayout.IsForChildren))
                    Assert.GreaterOrEqual(Math.Min(places[piece].Width, places[piece].Height) * seen, safe.Height * 0.1f, $"{screen} {piece}");
        }

        [Test]
        public void Nothing_a_child_can_press_is_where_the_holding_hands_are()
        {
            foreach ((PixelRect safe, HuntScreen screen, IReadOnlyDictionary<Piece, PixelRect> places) in All())
                foreach (Piece piece in places.Keys.Where(HuntLayout.IsForChildren))
                {
                    Assert.GreaterOrEqual(places[piece].X - safe.X, safe.Width * 0.099f, $"{screen} {piece}");
                    Assert.GreaterOrEqual(safe.Right - places[piece].Right, safe.Width * 0.099f, $"{screen} {piece}");
                }
        }

        [Test]
        public void One_thing_on_each_screen_is_the_largest()
        {
            foreach ((HuntScreen screen, Piece next) in new[] { (HuntScreen.Start, Piece.Play), (HuntScreen.Scan, Piece.Check), (HuntScreen.Party, Piece.Play) })
            {
                IReadOnlyDictionary<Piece, PixelRect> places = HuntLayout.Compute(Safe(IPads[0]), screen);
                foreach (Piece other in places.Keys.Where(piece => piece != next && piece != Piece.Restart && !HuntLayout.IsNotice(piece)))
                    Assert.Greater(places[next].Width, places[other].Width * 1.3f, $"{screen} {other}");
            }
        }

        [Test]
        public void There_is_one_paw_for_each_creature([Values(1, 4, 6, 8)] int slots)
        {
            IReadOnlyDictionary<Piece, PixelRect> places = HuntLayout.Compute(Safe(IPads[0]), HuntScreen.Hunt, slots);
            Assert.AreEqual(slots, places.Keys.Count(piece => piece >= Piece.Slot1 && piece <= Piece.Slot8));
        }
    }
}
