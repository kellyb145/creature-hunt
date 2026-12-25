using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CreatureHunt.Game
{
    /// <summary>Tells when a finger goes down on a button and when it is lifted, slides off, or the button goes away.</summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        bool isHeld;

        public event Action<bool> Changed;

        public void OnPointerDown(PointerEventData finger) => Set(true);
        public void OnPointerUp(PointerEventData finger) => Set(false);
        public void OnPointerExit(PointerEventData finger) => Set(false);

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
