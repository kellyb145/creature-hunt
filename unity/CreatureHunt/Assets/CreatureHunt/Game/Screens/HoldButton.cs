using System;
using CreatureHunt.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CreatureHunt.Game
{
    /// <summary>
    /// Tells when a finger goes down on a button and when it is lifted, slides off, or the button goes away. After WaitFor it
    /// also tells when the button was held long enough.
    /// </summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        // A moment in which the app stood still does not count as holding.
        const float LongestFrame = 0.25f;

        bool isHeld;
        HoldTimer timer;
        Action onHeld;

        public event Action<bool> Changed;

        public void WaitFor(float seconds, Action onHeld)
        {
            timer = new HoldTimer(seconds);
            this.onHeld = onHeld;
        }

        public void OnPointerDown(PointerEventData finger) => Set(true);
        public void OnPointerUp(PointerEventData finger) => Set(false);
        public void OnPointerExit(PointerEventData finger) => Set(false);

        void Update()
        {
            if (timer != null && timer.Tick(isHeld, Mathf.Min(Time.deltaTime, LongestFrame)))
                onHeld();
        }

        void OnDisable() => Set(false);

        void Set(bool held)
        {
            if (held == isHeld)
                return;
            isHeld = held;
            Changed?.Invoke(held);
        }
    }
}
