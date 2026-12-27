using Bento.Runtime.Feedback;
using UnityEngine;

namespace Bento.Runtime.Input.States
{
    /// <summary>
    /// A placed piece on the board has been pressed or tapped:
    /// - Quick tap without moving > threshold -> rotates the piece in-place (+90 CW with wall-kick!)
    /// - Drag > threshold -> lifts the piece into DraggingFromBoardState.
    /// </summary>
    public sealed class SelectedState : IDragState
    {
        private readonly DragStateMachine _sm;
        private bool _pointerHeld;
        private bool _wasAlreadySelectedBeforeDown;
        public string StateName => "Selected";

        public SelectedState(DragStateMachine sm)
        {
            _sm = sm;
        }

        public void Enter()
        {
            _pointerHeld = true;
            _wasAlreadySelectedBeforeDown = false;
            _sm.BoardView?.ShowSelectionRing(_sm.SelectedPieceId);
        }

        public void Exit()
        {
            _pointerHeld = false;
        }

        public void OnPointerDownBoard(Vector2 screenPos)
        {
            if (_sm.Session == null || _sm.Session.IsWon || _sm.BoardView == null) return;
            Vector3 world = _sm.ScreenToWorld(screenPos);
            if (_sm.BoardView.TryHitTestPlacedPiece(world, out int pieceId))
            {
                _sm.PointerDownScreenPos = screenPos;
                if (pieceId == _sm.SelectedPieceId)
                {
                    _pointerHeld = true;
                    _wasAlreadySelectedBeforeDown = true;
                }
                else
                {
                    _sm.TransitionToSelected(pieceId);
                }
            }
            else
            {
                _sm.TransitionToIdle();
            }
        }

        public void OnPointerMove(Vector2 screenPos)
        {
            if (!_pointerHeld || _sm.SelectedPieceId < 0) return;
            float dist = Vector2.Distance(screenPos, _sm.PointerDownScreenPos);
            if (dist >= _sm.DragStartThresholdPx)
            {
                _pointerHeld = false;
                _sm.StartDragFromBoard(_sm.SelectedPieceId, screenPos);
            }
        }

        public void OnPointerUp(Vector2 screenPos)
        {
            if (!_pointerHeld) return;
            _pointerHeld = false;

            // Tap on a placed piece rotates it cleanly in-place!
            if (_sm.SelectedPieceId >= 0)
            {
                TryRotateSelected();
                if (!_wasAlreadySelectedBeforeDown)
                {
                    _sm.BoardView?.ShowSelectionRing(_sm.SelectedPieceId);
                }
            }
        }

        public void OnRotateRequested()
        {
            TryRotateSelected();
        }

        private void TryRotateSelected()
        {
            if (_sm.Session == null || _sm.SelectedPieceId < 0) return;
            if (_sm.Session.TryRotatePlacedPieceOnBoard(_sm.SelectedPieceId, allowWallKick: true))
            {
                _sm.AudioService?.Play(BentoSfx.Rotate);
                _sm.HapticService?.PlayLight();
                _sm.BoardView?.ShowSelectionRing(_sm.SelectedPieceId);
            }
            else
            {
                _sm.AudioService?.Play(BentoSfx.Blocked);
                _sm.HapticService?.PlayLight();
                if (_sm.BoardView != null && _sm.BoardView.TryGetPieceView(_sm.SelectedPieceId, out var pv))
                    pv.PlayBlockedShake(_sm.ReducedMotion);
            }
        }

        public void OnCancel()
        {
            _sm.TransitionToIdle();
        }
    }
}
