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
                // The panel lies under what is on it, and the button to hold comes in place of the answers. The
                // one to scan again comes only in place of the check, and a notice lies over everything on purpose.
                Piece[] apart = places.Keys.Where(piece => piece != Piece.Panel && piece != Piece.Approve && piece != Piece.Restart && !HuntLayout.IsNotice(piece)).ToArray();
                foreach (Piece a in apart)
                    foreach (Piece b in apart.Where(b => b > a))
                        Assert.IsFalse(places[a].Overlaps(places[b]), $"{screen}: {a} {places[a]} and {b} {places[b]}");
                if (places.ContainsKey(Piece.Approve))
                    foreach (Piece other in new[] { Piece.Words, Piece.Question, Piece.ScanAgain })
                        Assert.IsFalse(places[Piece.Approve].Overlaps(places[other]), other.ToString());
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
