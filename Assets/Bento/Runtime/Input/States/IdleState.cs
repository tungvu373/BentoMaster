using UnityEngine;

namespace Bento.Runtime.Input.States
{
    public sealed class IdleState : IDragState
    {
        private readonly DragStateMachine _sm;
        public string StateName => "Idle";

        public IdleState(DragStateMachine sm)
        {
            _sm = sm;
        }

        public void Enter()
        {
            _sm.SelectedPieceId = -1;
            _sm.BoardView?.HideSelectionRing();
        }

        public void Exit() { }

        public void OnPointerDownBoard(Vector2 screenPos)
        {
            if (_sm.Session == null || _sm.Session.IsWon || _sm.BoardView == null) return;
            Vector3 world = _sm.ScreenToWorld(screenPos);
            if (_sm.BoardView.TryHitTestPlacedPiece(world, out int pieceId))
            {
                _sm.PointerDownScreenPos = screenPos;
                _sm.TransitionToSelected(pieceId);
            }
        }

        public void OnPointerMove(Vector2 screenPos) { }
        public void OnPointerUp(Vector2 screenPos) { }
        public void OnRotateRequested() { }
        public void OnCancel() { }
    }
}
