using Bento.Core.Sessions;
using Bento.Runtime.Feedback;
using Bento.Runtime.Rendering;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Bento.Runtime.Input
{
    /// <summary>
    /// Bridges Unity Input System Pointer/Touch/Keyboard events into DragStateMachine.
    /// Tracks hardware Pointer.current directly for BOTH board drags and tray-started drags
    /// so UI card state changes can NEVER drop pointer move or release events!
    /// </summary>
    public sealed class DragController : MonoBehaviour
    {
        private DragStateMachine _stateMachine;
        private bool _boardPointerActive;
        private bool _externalTrayDragActive;
        private bool _inputLocked;

        public DragStateMachine StateMachine => _stateMachine;

        public void Initialize(
            GameSession session,
            BoardView boardView,
            Camera worldCamera,
            RectTransform trayDropZone,
            AudioService audio,
            HapticService haptics,
            bool reducedMotion)
        {
            _stateMachine ??= new DragStateMachine();
            _stateMachine.Bind(session, boardView, worldCamera, trayDropZone, audio, haptics, reducedMotion);
            _boardPointerActive = false;
            _externalTrayDragActive = false;
            _inputLocked = false;
        }

        public void SetInputLocked(bool locked)
        {
            _inputLocked = locked;
            if (locked) CancelAll();
        }

        public void SetReducedMotion(bool reducedMotion)
        {
            if (_stateMachine != null)
                _stateMachine.ReducedMotion = reducedMotion;
        }

        public void BeginExternalTrayDrag(int pieceId, Vector2 screenPos, bool isTouch)
        {
            if (_inputLocked || _stateMachine == null || _boardPointerActive || _externalTrayDragActive) return;
            _stateMachine.IsTouchPointer = isTouch;
            if (_stateMachine.StartDragFromTray(pieceId, screenPos))
            {
                _externalTrayDragActive = true;
            }
        }

        public void NotifyTrayDragMove(Vector2 screenPos)
        {
            if (!_externalTrayDragActive || _stateMachine == null) return;
            _stateMachine.OnPointerMove(screenPos);
        }

        public void NotifyTrayDragEnd(Vector2 screenPos)
        {
            if (!_externalTrayDragActive || _stateMachine == null) return;
            _externalTrayDragActive = false;
            _stateMachine.OnPointerUp(screenPos);
        }

        public void RequestRotate()
        {
            if (_inputLocked || _stateMachine == null) return;
            _stateMachine.OnRotateRequested();
        }

        public void CancelAll()
        {
            _boardPointerActive = false;
            _externalTrayDragActive = false;
            _stateMachine?.Cancel();
        }

        private void Update()
        {
            if (_inputLocked || _stateMachine == null) return;

            // Keyboard shortcut R / Space for fast rotate
            if (Keyboard.current != null && (Keyboard.current.rKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame))
            {
                _stateMachine.OnRotateRequested();
            }

            // Right-click quick rotate during drag or selection
            if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
            {
                _stateMachine.OnRotateRequested();
            }

            var pointer = Pointer.current;
            if (pointer == null) return;

            Vector2 pos = pointer.position.ReadValue();
            bool isTouch = pointer is Touchscreen;

            // Active tray-started drag is driven directly by hardware pointer until release!
            if (_externalTrayDragActive)
            {
                if (pointer.press.isPressed)
                {
                    _stateMachine.OnPointerMove(pos);
                }
                else
                {
                    _externalTrayDragActive = false;
                    _stateMachine.OnPointerUp(pos);
                }
                return;
            }

            if (pointer.press.wasPressedThisFrame)
            {
                if (IsPointerOverBlockingUi(pointer)) return;
                _stateMachine.IsTouchPointer = isTouch;
                _boardPointerActive = true;
                _stateMachine.OnPointerDownBoard(pos);
            }
            else if (_boardPointerActive && pointer.press.isPressed)
            {
                _stateMachine.OnPointerMove(pos);
            }
            else if (_boardPointerActive && !pointer.press.isPressed)
            {
                _boardPointerActive = false;
                _stateMachine.OnPointerUp(pos);
            }
        }

        private static bool IsPointerOverBlockingUi(Pointer pointer)
        {
            if (EventSystem.current == null) return false;
            if (pointer is Touchscreen && Touchscreen.current.primaryTouch.press.isPressed)
            {
                int touchId = Touchscreen.current.primaryTouch.touchId.ReadValue();
                if (EventSystem.current.IsPointerOverGameObject(touchId)) return true;
            }
            return EventSystem.current.IsPointerOverGameObject();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus) CancelAll();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) CancelAll();
        }
    }
}
