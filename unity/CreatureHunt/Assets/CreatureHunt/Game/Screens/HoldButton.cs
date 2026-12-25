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
    /// Tells when a finger goes down on a button and when it is lifted, slides off, or the button goes away. After WaitFor it
    /// also tells when the button was held long enough, by one finger and not by a whole hand.
    /// </summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        // A moment in which the app stood still does not count as holding.
        const float LongestFrame = 0.25f;

        // The finger that holds, and the thumb of the hand around the iPad.
        const int MostFingers = 2;

        readonly HashSet<int> fingers = new HashSet<int>();
        bool isHeld;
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
            Set(true);
        }

        public void OnPointerUp(PointerEventData finger) => Lift(finger);
        public void OnPointerExit(PointerEventData finger) => Lift(finger);

        void Lift(PointerEventData finger)
        {
            fingers.Remove(finger.pointerId);
            Set(false);
        }

        void Update() => Tick(Time.deltaTime);

        internal void Tick(float passed)
        {
            if (timer == null)
                return;
            passed = Mathf.Min(passed, LongestFrame);
            bool counts = isHeld && fingers.Count == 1 && FingersDown() <= MostFingers;
            held = counts ? held + passed : 0;
            if (timer.Tick(counts, passed))
                onHeld();
        }

        void OnDisable()
        {
            fingers.Clear();
            held = 0;
            timer?.Tick(false, 0);
            Set(false);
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
