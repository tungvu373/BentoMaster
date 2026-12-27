using Bento.Core.Math;
using Bento.Core.Sessions;
using Bento.Runtime.Feedback;
using Bento.Runtime.Input.States;
using Bento.Runtime.Rendering;
using UnityEngine;

namespace Bento.Runtime.Input
{
    public sealed class DragStateMachine
    {
        public GameSession Session { get; private set; }
        public BoardView BoardView { get; private set; }
        public Camera WorldCamera { get; private set; }
        public RectTransform TrayDropZone { get; private set; }
        public AudioService AudioService { get; private set; }
        public HapticService HapticService { get; private set; }

        public bool ReducedMotion { get; set; }
        public float DragStartThresholdPx { get; set; } = 14f;
        public float TouchFingerLiftWorldY { get; set; } = 0.65f;
        public bool IsTouchPointer { get; set; }

        public int SelectedPieceId { get; set; } = -1;
        public Vector2 PointerDownScreenPos { get; set; }
        public Vector2 LastScreenPos { get; private set; }

        private readonly IdleState _idle;
        private readonly SelectedState _selected;
        private readonly DraggingFromTrayState _dragTray;
        private readonly DraggingFromBoardState _dragBoard;
        private IDragState _current;

        public IDragState CurrentState => _current;
        public bool IsDragging => _current == _dragTray || _current == _dragBoard;

        public DragStateMachine()
        {
            _idle = new IdleState(this);
            _selected = new SelectedState(this);
            _dragTray = new DraggingFromTrayState(this);
            _dragBoard = new DraggingFromBoardState(this);
            _current = _idle;
        }

        public void Bind(
            GameSession session,
            BoardView boardView,
            Camera worldCamera,
            RectTransform trayDropZone,
            AudioService audio,
            HapticService haptics,
            bool reducedMotion)
        {
            Cancel();
            Session = session;
            BoardView = boardView;
            WorldCamera = worldCamera;
            TrayDropZone = trayDropZone;
            AudioService = audio;
            HapticService = haptics;
            ReducedMotion = reducedMotion;
            TransitionToIdle();
        }

        public void TransitionToIdle() => SwitchState(_idle);

        public void TransitionToSelected(int pieceId)
        {
            SelectedPieceId = pieceId;
            SwitchState(_selected);
        }

        public bool StartDragFromTray(int pieceId, Vector2 screenPos)
        {
            if (Session == null || Session.IsWon || BoardView == null) return false;
            if (!Session.BeginDragFromTray(pieceId)) return false;

            LastScreenPos = screenPos;
            if (BoardView.TryGetPieceView(pieceId, out var pv))
            {
                pv.StopTweens();
                pv.gameObject.SetActive(true);
                pv.SetRotationImmediate(Session.ActiveDrag.CurrentRotation);
                pv.SetDraggingState(true, ReducedMotion);
            }

            SwitchState(_dragTray);
            UpdateDraggedPieceVisualAndPreview(screenPos);
            return true;
        }

        public bool StartDragFromBoard(int pieceId, Vector2 screenPos)
        {
            if (Session == null || Session.IsWon || BoardView == null) return false;
            if (!Session.BeginDragFromBoard(pieceId)) return false;

            LastScreenPos = screenPos;
            if (BoardView.TryGetPieceView(pieceId, out var pv))
            {
                pv.StopTweens();
                pv.gameObject.SetActive(true);
                pv.SetRotationImmediate(Session.ActiveDrag.CurrentRotation);
                pv.SetDraggingState(true, ReducedMotion);
            }

            SwitchState(_dragBoard);
            UpdateDraggedPieceVisualAndPreview(screenPos);
            return true;
        }

        public void OnPointerDownBoard(Vector2 screenPos)
        {
            LastScreenPos = screenPos;
            _current.OnPointerDownBoard(screenPos);
        }

        public void OnPointerMove(Vector2 screenPos)
        {
            LastScreenPos = screenPos;
            _current.OnPointerMove(screenPos);
        }

        public void OnPointerUp(Vector2 screenPos)
        {
            LastScreenPos = screenPos;
            _current.OnPointerUp(screenPos);
        }

        public void OnRotateRequested() => _current.OnRotateRequested();

        public void Cancel() => _current?.OnCancel();

        public void RotateActiveDrag()
        {
            if (Session == null || !Session.IsDragging) return;
            if (Session.RotateActiveDrag(1))
            {
                AudioService?.Play(BentoSfx.Rotate);
                HapticService?.PlayLight();
                if (BoardView != null && BoardView.TryGetPieceView(Session.ActiveDrag.PieceId, out var pv))
                    pv.SetRotationImmediate(Session.ActiveDrag.CurrentRotation);
                UpdateDraggedPieceVisualAndPreview(LastScreenPos);
            }
        }

        public void UpdateDraggedPieceVisualAndPreview(Vector2 screenPos)
        {
            if (Session == null || !Session.IsDragging || BoardView == null) return;
            var tx = Session.ActiveDrag;
            if (!Session.Level.TryGetPiece(tx.PieceId, out var def)) return;

            Vector3 world = ScreenToWorld(screenPos);
            if (IsTouchPointer)
                world.y += TouchFingerLiftWorldY;

            if (BoardView.TryGetPieceView(tx.PieceId, out var pv))
            {
                pv.SetRotationImmediate(tx.CurrentRotation);
                Vector3 localCenter = BoardView.transform.InverseTransformPoint(world);
                pv.transform.localPosition = localCenter - pv.GetLocalCenter();
            }

            if (IsScreenPointOverTray(screenPos) || !BoardView.IsWorldPointNearBoard(world, marginCells: 1.65f))
            {
                Session.UpdateDragPreview(null);
            }
            else
            {
                // Snap origin with edge-forgiving clamping when pointer is near the wooden box rim
                Int2 rawOrigin = BoardView.WorldCenterToSnapOrigin(world, def, tx.CurrentRotation);
                var rot = def.Shape.GetRotation(tx.CurrentRotation);
                int maxOriginX = Mathf.Max(0, Session.Level.Width - rot.Width);
                int maxOriginY = Mathf.Max(0, Session.Level.Height - rot.Height);
                int clampedX = Mathf.Clamp(rawOrigin.X, 0, maxOriginX);
                int clampedY = Mathf.Clamp(rawOrigin.Y, 0, maxOriginY);

                // Only clamp when within 1 cell of the box edge so wildly off-board drags still show invalid
                Int2 targetOrigin = (Mathf.Abs(rawOrigin.X - clampedX) <= 1 && Mathf.Abs(rawOrigin.Y - clampedY) <= 1)
                    ? new Int2(clampedX, clampedY)
                    : rawOrigin;

                Session.UpdateDragPreview(targetOrigin);
            }
        }

        public Vector3 ScreenToWorld(Vector2 screenPos)
        {
            if (WorldCamera == null) return Vector3.zero;
            float zDist = Mathf.Abs(BoardView != null
                ? (BoardView.transform.position.z - WorldCamera.transform.position.z)
                : WorldCamera.transform.position.z);
            Vector3 p = WorldCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, zDist));
            p.z = 0f;
            return p;
        }

        public bool IsScreenPointOverTray(Vector2 screenPos)
        {
            if (TrayDropZone == null) return false;
            var canvas = TrayDropZone.GetComponentInParent<Canvas>();
            Camera uiCam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(TrayDropZone, screenPos, uiCam);
        }

        private void SwitchState(IDragState next)
        {
            if (_current == next) return;
            _current?.Exit();
            _current = next;
            _current?.Enter();
        }
    }
}
