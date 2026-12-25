using System;
using System.Collections.Generic;
using CreatureHunt.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CreatureHunt.Game
{
    /// <summary>
    /// Tells when a button begins to be held, by one finger and not by a whole hand, and when that ends: the finger is lifted or
    /// slides off, others come down, or the button goes away. After WaitFor it also tells when it was held long enough.
    /// </summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        // A moment in which the app stood still does not count as holding.
        const float LongestFrame = 0.25f;

        // The finger that holds, and the thumb of the hand around the iPad.
        const int MostFingers = 2;

        readonly HashSet<int> fingers = new HashSet<int>();
        bool isHeld, wasLifted;
        HoldTimer timer;
        float seconds, held;
        Action onHeld;

        /// <summary>How many fingers are anywhere on the screen. Tests put something else here.</summary>
        internal static Func<int> FingersDown = CountFingers;

        public event Action<bool> Changed;

        /// <summary>How much of the waiting is done, from 0 to 1.</summary>
        public float Part => seconds == 0 ? 0 : Mathf.Clamp01(held / seconds);

        public void WaitFor(float seconds, Action onHeld)
        {
            timer = new HoldTimer(seconds);
            this.seconds = seconds;
            this.onHeld = onHeld;
        }

        public void OnPointerDown(PointerEventData finger)
        {
            fingers.Add(finger.pointerId);
            Look();
        }

        public void OnPointerUp(PointerEventData finger) => Lift(finger);
        public void OnPointerExit(PointerEventData finger) => Lift(finger);

        void Lift(PointerEventData finger)
        {
            fingers.Remove(finger.pointerId);
            wasLifted = true;
            Look();
        }

        void Update() => Tick(Time.deltaTime);

        internal void Tick(float passed)
        {
            Look();
            if (timer == null)
                return;
            passed = Mathf.Min(passed, LongestFrame);
            held = isHeld ? held + passed : 0;
            if (timer.Tick(isHeld, passed))
                onHeld();
        }

        void OnDisable()
        {
            fingers.Clear();
            wasLifted = false;
            held = 0;
            timer?.Tick(false, 0);
            Set(false);
        }

        // Of several fingers one may be left over. That one was not put down to hold the button.
        void Look()
        {
            if (fingers.Count == 0)
                wasLifted = false;
            Set(fingers.Count == 1 && !wasLifted && FingersDown() <= MostFingers);
        }

        void Set(bool isDown)
        {
            if (isDown == isHeld)
                return;
            isHeld = isDown;
            Changed?.Invoke(isDown);
        }

        static int CountFingers()
        {
            int count = 0;
            if (Touchscreen.current != null)
                foreach (TouchControl touch in Touchscreen.current.touches)
                    if (touch.press.isPressed)
                        count++;
            return count;
        }
    }
}
