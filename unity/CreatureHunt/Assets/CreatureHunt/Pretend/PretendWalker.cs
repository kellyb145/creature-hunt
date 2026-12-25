using System;
using CreatureHunt.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreatureHunt.Pretend
{
    /// <summary>
    /// Moves the pretend iPad. Hold the right mouse button to look about, W A S D to walk, the left button is a finger,
    /// 1 to 6 change the room, and the iPad does not know where it is while T is held, and its
    /// camera is off while C is held.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class PretendWalker : MonoBehaviour
    {
        const float MetersPerSecond = 1.4f;
        const float DegreesPerPixel = 0.15f;

        [SerializeField] PretendRoom room;
        [SerializeField] HuntDirector director;

        void Update()
        {
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys == null || mouse == null)
                return;

            Transform eye = room.Camera.transform;
            if (mouse.rightButton.isPressed)
            {
                Vector2 moved = mouse.delta.ReadValue() * DegreesPerPixel;
                float up = Mathf.DeltaAngle(0, eye.eulerAngles.x) - moved.y;
                eye.rotation = Quaternion.Euler(Mathf.Clamp(up, -80, 80), eye.eulerAngles.y + moved.x, 0);
            }

            var walk = new Vector3((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0), 0,
                (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0));
            eye.position += Quaternion.Euler(0, eye.eulerAngles.y, 0) * walk.normalized * (MetersPerSecond * Time.deltaTime);

            room.TrackingLost = keys.tKey.isPressed || keys.cKey.isPressed;
            room.IsCameraBlocked = keys.cKey.isPressed;
            for (int i = 0; i < PracticeRooms.All().Count; i++)
                if (keys[Key.Digit1 + i].wasPressedThisFrame)
                {
                    room.Open(PracticeRooms.All()[i]);
                    director.NewGame(Environment.TickCount);
                }
        }
    }
}
