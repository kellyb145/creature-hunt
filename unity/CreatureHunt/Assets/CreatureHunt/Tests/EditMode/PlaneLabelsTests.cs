using CreatureHunt.Ar;
using NUnit.Framework;
using UnityEngine.XR.ARSubsystems;

namespace CreatureHunt.Tests
{
    public class PlaneLabelsTests
    {
        [TestCase(PlaneClassifications.Floor, "floor")]
        [TestCase(PlaneClassifications.Table, "table")]
        [TestCase(PlaneClassifications.Seat, "seat")]
        [TestCase(PlaneClassifications.Couch, "seat")]
        [TestCase(PlaneClassifications.SeatOfAnyType, "seat")]
        [TestCase(PlaneClassifications.WallFace, "wall")]
        [TestCase(PlaneClassifications.InvisibleWallFace, "wall")]
        [TestCase(PlaneClassifications.DoorFrame, "wall")]
        [TestCase(PlaneClassifications.WindowFrame, "wall")]
        [TestCase(PlaneClassifications.WallArt, "wall")]
        [TestCase(PlaneClassifications.Ceiling, "other")]
        [TestCase(PlaneClassifications.None, "other")]
        [TestCase(PlaneClassifications.Other, "other")]
        public void Each_kind_of_plane_has_one_label(PlaneClassifications kind, string expected)
        {
            Assert.AreEqual(expected, PlaneLabels.Classify(kind));
        }

        [Test]
        public void A_plane_with_several_kinds_takes_the_first_that_matters()
        {
            Assert.AreEqual("floor", PlaneLabels.Classify(PlaneClassifications.Floor | PlaneClassifications.Other));
            Assert.AreEqual("table", PlaneLabels.Classify(PlaneClassifications.Table | PlaneClassifications.WallArt));
        }

        [Test]
        public void Tally_has_every_key_even_when_nothing_is_seen()
        {
            var counts = PlaneLabels.Tally(new PlaneClassifications[0]);

            CollectionAssert.AreEquivalent(new[] { "floor", "table", "seat", "wall", "other" }, counts.Keys);
            foreach (int count in counts.Values) Assert.AreEqual(0, count);
        }

        [Test]
        public void Tally_counts_each_plane_once()
        {
            var counts = PlaneLabels.Tally(new[]
            {
                PlaneClassifications.Floor, PlaneClassifications.Floor, PlaneClassifications.Table,
                PlaneClassifications.Couch, PlaneClassifications.WallFace, PlaneClassifications.None,
            });

            Assert.AreEqual(2, counts["floor"]);
            Assert.AreEqual(1, counts["table"]);
            Assert.AreEqual(1, counts["seat"]);
            Assert.AreEqual(1, counts["wall"]);
            Assert.AreEqual(1, counts["other"]);
        }
    }

    public class TrackingReportTests
    {
        // After a map is applied ARKit reports one of the first two until it has found the room. The rest are moments
        // of poor tracking that say nothing about the map.
        [TestCase(NotTrackingReason.Relocalizing, true)]
        [TestCase(NotTrackingReason.Initializing, true)]
        [TestCase(NotTrackingReason.ExcessiveMotion, false)]
        [TestCase(NotTrackingReason.InsufficientLight, false)]
        [TestCase(NotTrackingReason.InsufficientFeatures, false)]
        [TestCase(NotTrackingReason.None, false)]
        [TestCase(NotTrackingReason.Unsupported, false)]
        public void Only_relocalizing_or_initializing_means_ARKit_is_starting_over(NotTrackingReason reason, bool expected)
        {
            Assert.AreEqual(expected, TrackingReport.IsStartingOver(reason));
        }
    }
}
