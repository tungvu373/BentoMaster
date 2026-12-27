using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Bento.Runtime.Input
{
    /// <summary>
    /// Routes pointer gestures on a Tray piece card cleanly:
    /// - Quick tap -> rotates the piece 90 deg in the tray.
    /// - Dragging when tray doesn't need scrolling -> immediately pulls piece onto board in ANY direction.
    /// - Dragging when tray is scrollable -> upward drag (>= 25 deg) pulls piece; horizontal swipe scrolls tray.
    /// Once DragController takes over, DragController tracks Pointer.current directly so card fade/layout changes never drop the drag.
    /// </summary>
    public sealed class TrayDragRouter : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        [SerializeField] private float dragDecisionPixels = 10f;
        [SerializeField] private float verticalIntentAngleDeg = 25f;

        private ScrollRect _parentScroll;
        private DragController _dragController;
        private int _pieceId;
        private Vector2 _downPos;
        private bool _decided;
        private bool _routedToPieceDrag;
        private bool _routedToScroll;
        private bool _movedEnoughToCancelTap;

        public Action<int> OnTrayCardTapped;

        public void Bind(int pieceId, ScrollRect parentScroll, DragController dragController, Action<int> onTap)
        {
            _pieceId = pieceId;
            _parentScroll = parentScroll;
            _dragController = dragController;
            OnTrayCardTapped = onTap;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _downPos = eventData.position;
            _decided = false;
            _routedToPieceDrag = false;
            _routedToScroll = false;
            _movedEnoughToCancelTap = false;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            DecideRouting(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_decided)
            {
                DecideRouting(eventData);
            }

            if (_routedToScroll && _parentScroll != null)
            {
                _parentScroll.OnDrag(eventData);
            }
            // Note: When _routedToPieceDrag is true, DragController.Update tracks the live pointer directly!
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_routedToPieceDrag)
            {
                _dragController?.NotifyTrayDragEnd(eventData.position);
            }
            else if (_routedToScroll && _parentScroll != null)
            {
                _parentScroll.OnEndDrag(eventData);
            }

            _decided = false;
            _routedToPieceDrag = false;
            _routedToScroll = false;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_movedEnoughToCancelTap || _routedToPieceDrag || _routedToScroll) return;
            OnTrayCardTapped?.Invoke(_pieceId);
        }

        private bool NeedsHorizontalScroll()
        {
            if (_parentScroll == null || _parentScroll.content == null || _parentScroll.viewport == null)
                return false;
            return _parentScroll.content.rect.width > _parentScroll.viewport.rect.width + 6f;
        }

        private void DecideRouting(PointerEventData eventData)
        {
            Vector2 delta = eventData.position - _downPos;
            if (delta.magnitude < dragDecisionPixels) return;

            _movedEnoughToCancelTap = true;
            _decided = true;

            bool needsScroll = NeedsHorizontalScroll();
            float absX = Mathf.Abs(delta.x);
            float absY = Mathf.Abs(delta.y);
            float angleDeg = Mathf.Atan2(absY, Mathf.Max(0.0001f, absX)) * Mathf.Rad2Deg;

            bool shouldPullPiece = !needsScroll || (delta.y > 0f && angleDeg >= verticalIntentAngleDeg);

            if (shouldPullPiece && _dragController != null)
            {
                _routedToPieceDrag = true;
                bool isTouch = eventData.pointerId >= 0;
                _dragController.BeginExternalTrayDrag(_pieceId, eventData.position, isTouch);
            }
            else if (_parentScroll != null)
            {
                _routedToScroll = true;
                _parentScroll.OnBeginDrag(eventData);
            }
        }
    }
}
