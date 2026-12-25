using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>Goes between the game's plain numbers and Unity's.</summary>
    public static class RoomSpace
    {
        public static Vector3 ToUnity(Vec3 p) => new Vector3(p.X, p.Y, p.Z);

        public static Vec3 ToCore(Vector3 p) => new Vec3(p.x, p.y, p.z);

        /// <summary>Where a camera is and looks, measured in the room's space.</summary>
        public static SeekerLook LookFrom(Transform eye, Transform space, bool tracking) => new SeekerLook(
            ToCore(space.InverseTransformPoint(eye.position)), ToCore(space.InverseTransformDirection(eye.forward)), tracking);

        /// <summary>Puts something that hangs under the room's space at a pose.</summary>
        public static void Place(Transform thing, PoseData pose) => thing.SetLocalPositionAndRotation(
            ToUnity(pose.Position), new Quaternion(pose.Qx, pose.Qy, pose.Qz, pose.Qw));
    }
}
