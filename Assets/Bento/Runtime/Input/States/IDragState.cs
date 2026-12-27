using UnityEngine;

namespace Bento.Runtime.Input.States
{
    public interface IDragState
    {
        string StateName { get; }
        void Enter();
        void Exit();
        void OnPointerDownBoard(Vector2 screenPos);
        void OnPointerMove(Vector2 screenPos);
        void OnPointerUp(Vector2 screenPos);
        void OnRotateRequested();
        void OnCancel();
    }
}
