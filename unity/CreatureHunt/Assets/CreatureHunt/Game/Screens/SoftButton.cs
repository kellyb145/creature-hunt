using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CreatureHunt.Game
{
    /// <summary>A button that gives way under the finger, and can grow and shrink gently to say: press me.</summary>
    public sealed class SoftButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
    {
        const float Pressed = 0.9f, SecondsToGiveWay = 0.08f;
        const float PulseSize = 0.06f, PulsesPerSecond = 0.9f;

        bool isDown;
        float size = 1, speed, time;

        public event Action Clicked;

        /// <summary>False while pressing it does nothing.</summary>
        public bool IsOn { get; set; } = true;

        public bool Pulses { get; set; }

        public void OnPointerDown(PointerEventData finger) => isDown = IsOn;
        public void OnPointerUp(PointerEventData finger) => isDown = false;
        public void OnPointerExit(PointerEventData finger) => isDown = false;

        public void OnPointerClick(PointerEventData finger) => Click();

        internal void Click()
        {
            if (IsOn)
                Clicked?.Invoke();
        }

        void OnDisable()
        {
            isDown = false;
            size = 1;
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            time += Time.deltaTime;
            float pulse = Pulses ? 1 + PulseSize * Mathf.Max(0, Mathf.Sin(time * PulsesPerSecond * 2 * Mathf.PI)) : 1;
            size = Mathf.SmoothDamp(size, isDown ? Pressed : pulse, ref speed, SecondsToGiveWay);
            transform.localScale = Vector3.one * size;
        }
    }
}
