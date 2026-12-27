using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Bento.Runtime.UI
{
    public sealed class SliderReleaseRelay : MonoBehaviour, IPointerUpHandler, IEndDragHandler
    {
        public event Action OnReleased;
        public void OnPointerUp(PointerEventData eventData) => OnReleased?.Invoke();
        public void OnEndDrag(PointerEventData eventData) => OnReleased?.Invoke();
    }
}
