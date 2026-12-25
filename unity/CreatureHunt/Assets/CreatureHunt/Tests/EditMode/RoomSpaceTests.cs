using CreatureHunt.Core;
using CreatureHunt.Game;
using NUnit.Framework;
using UnityEngine;

namespace CreatureHunt.Tests
{
    public class RoomSpaceTests
    {
        [Test]
        public void A_look_is_given_in_the_rooms_own_space()
        {
            // The room is turned a quarter to the right and moved, as the AR session's space may be.
            var space = new GameObject("space").transform;
            var eye = new GameObject("eye").transform;
            space.SetPositionAndRotation(new Vector3(10, 0, 0), Quaternion.Euler(0, 90, 0));
            eye.SetPositionAndRotation(new Vector3(12, 1.4f, 0), Quaternion.Euler(0, 90, 0));

            SeekerLook look = RoomSpace.LookFrom(eye, space, true);

            Assert.AreEqual(0f, look.Position.X, 0.001f);
            Assert.AreEqual(1.4f, look.Position.Y, 0.001f);
            Assert.AreEqual(2f, look.Position.Z, 0.001f);
            Assert.AreEqual(1f, look.Forward.Z, 0.001f);
            Assert.IsTrue(look.Tracking);
            Object.DestroyImmediate(space.gameObject);
            Object.DestroyImmediate(eye.gameObject);
        }

        [Test]
        public void A_creature_is_put_where_its_pose_says_in_that_space()
        {
            var space = new GameObject("space").transform;
            var creature = new GameObject("creature").transform;
            creature.SetParent(space, false);
            space.position = new Vector3(5, 1, 0);

            RoomSpace.Place(creature, new PoseData(new Vec3(1, 0, 2), 0, 1, 0, 0));

            Assert.AreEqual(0f, Vector3.Distance(new Vector3(6, 1, 2), creature.position), 0.001f);
            Assert.AreEqual(-1f, creature.forward.z, 0.001f);
            Object.DestroyImmediate(space.gameObject);
        }
    }
}
