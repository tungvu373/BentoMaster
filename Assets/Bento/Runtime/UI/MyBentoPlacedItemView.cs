using System;
using Bento.Persistence;
using Bento.Runtime.MyBento;
using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Interactive food or garnish sticker placed inside the Home "My Bento" showcase box.
    /// Supports 1-finger drag clamping, tap selection ring, and joyful idle bounce.
    /// </summary>
    public sealed class MyBentoPlacedItemView : MonoBehaviour,
        IPointerDownHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private RectTransform _rt;
        private RectTransform _boxSpace;
        private Image _artworkImage;
        private Image _selectionRing;
        private MyBentoItemPlacement _data;
        private BentoDecorItemDef _def;
        private float _boxReferenceSize = 360f;
        private bool _interactive;
        private bool _dragging;
        private Vector2 _dragOffsetLocal;

        public MyBentoItemPlacement Data => _data;
        public BentoDecorItemDef Def => _def;
        public RectTransform RectTransform => _rt != null ? _rt : (_rt = GetComponent<RectTransform>());

        public event Action<MyBentoPlacedItemView> OnSelected;
        public event Action<MyBentoPlacedItemView> OnDragStarted;
        public event Action<MyBentoPlacedItemView> OnDragEnded;
        public event Action OnIdleBoxTapped;

        public void Initialize(
            RectTransform boxSpace,
            MyBentoItemPlacement placement,
            BentoDecorItemDef def,
            float boxReferenceSize,
            Sprite selectionSprite,
            bool interactive)
        {
            _rt = GetComponent<RectTransform>();
            _boxSpace = boxSpace;
            _data = placement;
            _def = def;
            _boxReferenceSize = Mathf.Max(100f, boxReferenceSize);
            _interactive = interactive;

            // Selection ring behind artwork (visible only when selected in Decorate Mode)
            var ringGo = new GameObject("SelectionRing", typeof(RectTransform), typeof(Image));
            ringGo.transform.SetParent(transform, false);
            var rrt = ringGo.GetComponent<RectTransform>();
            rrt.anchorMin = Vector2.zero;
            rrt.anchorMax = Vector2.one;
            rrt.offsetMin = new Vector2(-10f, -10f);
            rrt.offsetMax = new Vector2(10f, 10f);
            _selectionRing = ringGo.GetComponent<Image>();
            _selectionRing.sprite = selectionSprite;
            _selectionRing.type = selectionSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            _selectionRing.color = new Color(1f, 0.80f, 0.25f, 0.55f);
            _selectionRing.raycastTarget = false;
            _selectionRing.gameObject.SetActive(false);

            // Crisp kawaii artwork image
            var artGo = new GameObject("Art", typeof(RectTransform), typeof(Image));
            artGo.transform.SetParent(transform, false);
            var artRt = artGo.GetComponent<RectTransform>();
            artRt.anchorMin = Vector2.zero;
            artRt.anchorMax = Vector2.one;
            artRt.offsetMin = Vector2.zero;
            artRt.offsetMax = Vector2.zero;
            _artworkImage = artGo.GetComponent<Image>();
            _artworkImage.sprite = def != null ? def.Sprite : null;
            _artworkImage.preserveAspect = true;
            _artworkImage.raycastTarget = true;

            ApplyVisualTransform();
        }

        public void SetInteractive(bool interactive)
        {
            _interactive = interactive;
            if (!interactive) SetSelected(false);
        }

        public void SetSelected(bool selected)
        {
            if (_selectionRing != null)
                _selectionRing.gameObject.SetActive(selected && _interactive);
        }

        public void ApplyVisualTransform()
        {
            if (_data == null || _rt == null) return;
            float boxWidth = _boxSpace != null && _boxSpace.rect.width > 10f ? _boxSpace.rect.width : _boxReferenceSize;
            float boxHeight = _boxSpace != null && _boxSpace.rect.height > 10f ? _boxSpace.rect.height : _boxReferenceSize;
            float basePx = _def != null && _def.BaseSize > 10f ? _def.BaseSize : 104f;
            float sizeScale = boxWidth / _boxReferenceSize;
            float dim = basePx * sizeScale;

            _rt.anchorMin = new Vector2(0.5f, 0.5f);
            _rt.anchorMax = new Vector2(0.5f, 0.5f);
            _rt.pivot = new Vector2(0.5f, 0.5f);
            _rt.sizeDelta = new Vector2(dim, dim);
            _rt.anchoredPosition = new Vector2(_data.NormX * boxWidth, _data.NormY * boxHeight);
            _rt.localRotation = Quaternion.Euler(0f, 0f, _data.RotationDeg);

            float s = Mathf.Clamp(_data.Scale, MyBentoService.MinScale, MyBentoService.MaxScale);
            float lift = _dragging ? 1.08f : 1f;
            _rt.localScale = new Vector3((_data.FlipX ? -s : s) * lift, s * lift, 1f);
        }

        public void PlayBounce(float delay, bool reducedMotion)
        {
            if (reducedMotion || _rt == null) return;
            float s = Mathf.Clamp(_data != null ? _data.Scale : 1f, MyBentoService.MinScale, MyBentoService.MaxScale);
            float sx = _data != null && _data.FlipX ? -s : s;
            Vector3 normal = new Vector3(sx, s, 1f);
            Vector3 peak = new Vector3(sx * 1.14f, s * 1.14f, 1f);

            Tween.StopAll(_rt);
            Sequence.Create()
                .ChainDelay(delay)
                .Chain(Tween.Scale(_rt, peak, 0.13f, Ease.OutBack))
                .Chain(Tween.Scale(_rt, normal, 0.17f, Ease.OutQuad));
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!_interactive) return;
            OnSelected?.Invoke(this);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_dragging) return;
            if (!_interactive)
            {
                OnIdleBoxTapped?.Invoke();
                return;
            }
            OnSelected?.Invoke(this);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!_interactive || _boxSpace == null) return;
            _dragging = true;
            OnSelected?.Invoke(this);
            OnDragStarted?.Invoke(this);

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_boxSpace, eventData.position, eventData.pressEventCamera, out var localPt))
            {
                _dragOffsetLocal = _rt.anchoredPosition - localPt;
            }
            else
            {
                _dragOffsetLocal = Vector2.zero;
            }
            ApplyVisualTransform();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_interactive || !_dragging || _boxSpace == null || _data == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_boxSpace, eventData.position, eventData.pressEventCamera, out var localPt))
                return;

            float w = Mathf.Max(100f, _boxSpace.rect.width);
            float h = Mathf.Max(100f, _boxSpace.rect.height);
            Vector2 target = localPt + _dragOffsetLocal;
            float limit = (_def != null && _def.AllowRimPlacement) ? MyBentoService.RimClamp : MyBentoService.InteriorClamp;

            _data.NormX = Mathf.Clamp(target.x / w, -limit, limit);
            _data.NormY = Mathf.Clamp(target.y / h, -limit, limit);
            ApplyVisualTransform();
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            _dragging = false;
            ApplyVisualTransform();
            OnDragEnded?.Invoke(this);
        }
    }
}
