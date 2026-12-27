using Bento.Runtime.Feedback;
using UnityEngine;

namespace Bento.Runtime.Input.States
{
    public sealed class DraggingFromTrayState : IDragState
    {
        private readonly DragStateMachine _sm;
        public string StateName => "DraggingFromTray";

        public DraggingFromTrayState(DragStateMachine sm)
        {
            _sm = sm;
        }

        public void Enter()
        {
            _sm.BoardView?.HideSelectionRing();
            _sm.AudioService?.Play(BentoSfx.Pickup);
            _sm.HapticService?.PlayLight();
        }

        public void Exit() { }
        public void OnPointerDownBoard(Vector2 screenPos) { }

        public void OnPointerMove(Vector2 screenPos)
        {
            _sm.UpdateDraggedPieceVisualAndPreview(screenPos);
        }

        public void OnPointerUp(Vector2 screenPos)
        {
            _sm.UpdateDraggedPieceVisualAndPreview(screenPos);
            bool droppedOnTray = _sm.IsScreenPointOverTray(screenPos);
            bool committed = _sm.Session != null && _sm.Session.CommitDrag(dropToTray: droppedOnTray);

            if (committed)
            {
                _sm.AudioService?.Play(BentoSfx.PlacePop);
                _sm.HapticService?.PlayMedium();
            }
            else if (!droppedOnTray)
            {
                _sm.AudioService?.Play(BentoSfx.Blocked);
                _sm.HapticService?.PlayLight();
            }

            _sm.TransitionToIdle();
        }

        public void OnRotateRequested()
        {
            _sm.RotateActiveDrag();
        }

        public void OnCancel()
        {
            _sm.Session?.CancelDrag();
            _sm.TransitionToIdle();
        }
    }
}
