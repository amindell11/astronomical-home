using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UI.Hangar.Displays
{
    public sealed class HangarTabHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public bool Hovered { get; private set; }
        public event Action HoveredChanged;

        public void OnPointerEnter(PointerEventData eventData)
        {
            Hovered = true;
            HoveredChanged?.Invoke();
        }

        public void OnPointerExit(PointerEventData eventData) => ClearHover();

        private void OnDisable() => ClearHover();

        private void ClearHover()
        {
            if (!Hovered) return;
            Hovered = false;
            HoveredChanged?.Invoke();
        }
    }
}
