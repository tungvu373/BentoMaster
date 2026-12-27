using Bento.Core.Model;
using PrimeTween;
using UnityEngine;

namespace Bento.Runtime.Rendering
{
    /// <summary>
    /// Renders a single polyomino piece using procedural sub-quad bitmask meshes (Fill + Uniform Outline + Drag Shadow).
    /// Mesh is built once at rot=0; rotation updates MeshRoot's local Z angle & offset cleanly with zero UV seam break!
    /// </summary>
    public sealed class PieceView : MonoBehaviour
    {
        private const string PlacedLayer = "PlacedPieces";
        private const string DraggingLayer = "DraggingPiece";

        private Transform _meshRoot;
        private MeshFilter _fillFilter;
        private MeshRenderer _fillRenderer;
        private MeshFilter _outlineFilter;
        private MeshRenderer _outlineRenderer;
        private MeshFilter _shadowFilter;
        private MeshRenderer _shadowRenderer;

        private PolyominoMeshSet _meshSet;
        private Tween _scaleTween;
        private Tween _posTween;

        public PieceDefinition Definition { get; private set; }
        public int PieceId => Definition != null ? Definition.PieceId : -1;
        public int CurrentRotation { get; private set; }
        public bool IsDraggingVisual { get; private set; }

        public void Initialize(PieceDefinition definition, FoodSkinCatalogConfig skinCatalog)
        {
            Definition = definition;
            name = $"Piece_{definition.PieceId}_{definition.Skin}";

            EnsureChildRenderers();

            _meshSet?.Destroy();
            _meshSet = PolyominoMeshBuilder.BuildMeshSet(definition.Shape);

            _fillFilter.sharedMesh = _meshSet.FillMesh;
            _outlineFilter.sharedMesh = _meshSet.OutlineMesh;
            _shadowFilter.sharedMesh = _meshSet.OutlineMesh;

            var entry = skinCatalog != null ? skinCatalog.GetEntry(definition.Skin) : null;
            if (entry != null && entry.FillMaterial != null)
                _fillRenderer.sharedMaterial = entry.FillMaterial;
            if (skinCatalog != null && skinCatalog.OutlineMaterial != null)
                _outlineRenderer.sharedMaterial = skinCatalog.OutlineMaterial;
            if (skinCatalog != null && skinCatalog.ShadowMaterial != null)
                _shadowRenderer.sharedMaterial = skinCatalog.ShadowMaterial;

            SetRotationImmediate(definition.InitialTrayRotation);
            SetDraggingState(false, reducedMotion: true);
        }

        private void EnsureChildRenderers()
        {
            if (_meshRoot != null) return;

            var rootGo = new GameObject("MeshRoot");
            rootGo.transform.SetParent(transform, false);
            _meshRoot = rootGo.transform;

            var shadowGo = new GameObject("ShadowMesh");
            shadowGo.transform.SetParent(_meshRoot, false);
            shadowGo.transform.localPosition = new Vector3(0.08f, -0.10f, 0.04f);
            _shadowFilter = shadowGo.AddComponent<MeshFilter>();
            _shadowRenderer = shadowGo.AddComponent<MeshRenderer>();
            _shadowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _shadowRenderer.receiveShadows = false;

            var outlineGo = new GameObject("OutlineMesh");
            outlineGo.transform.SetParent(_meshRoot, false);
            outlineGo.transform.localPosition = new Vector3(0f, 0f, 0.02f);
            _outlineFilter = outlineGo.AddComponent<MeshFilter>();
            _outlineRenderer = outlineGo.AddComponent<MeshRenderer>();
            _outlineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _outlineRenderer.receiveShadows = false;

            var fillGo = new GameObject("FillMesh");
            fillGo.transform.SetParent(_meshRoot, false);
            fillGo.transform.localPosition = Vector3.zero;
            _fillFilter = fillGo.AddComponent<MeshFilter>();
            _fillRenderer = fillGo.AddComponent<MeshRenderer>();
            _fillRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _fillRenderer.receiveShadows = false;
        }

        public void SetRotationImmediate(int rotationSteps)
        {
            CurrentRotation = ((rotationSteps % 4) + 4) % 4;
            if (_meshRoot == null || Definition == null) return;

            var rot0 = Definition.Shape.BaseRotation;
            _meshRoot.localRotation = Quaternion.Euler(0f, 0f, -90f * CurrentRotation);
            _meshRoot.localPosition = PolyominoMeshBuilder.GetMeshRootOffsetForRotation(rot0.Width, rot0.Height, CurrentRotation);
        }

        public void StopTweens()
        {
            _scaleTween.Stop();
            _posTween.Stop();
        }

        public void SetDraggingState(bool dragging, bool reducedMotion)
        {
            IsDraggingVisual = dragging;
            string layer = dragging ? DraggingLayer : PlacedLayer;
            int baseOrder = dragging ? 10 : (PieceId * 4);

            if (_shadowRenderer != null)
            {
                _shadowRenderer.sortingLayerName = layer;
                _shadowRenderer.sortingOrder = baseOrder;
                _shadowRenderer.enabled = dragging;
            }
            if (_outlineRenderer != null)
            {
                _outlineRenderer.sortingLayerName = layer;
                _outlineRenderer.sortingOrder = baseOrder + 1;
            }
            if (_fillRenderer != null)
            {
                _fillRenderer.sortingLayerName = layer;
                _fillRenderer.sortingOrder = baseOrder + 2;
            }

            _scaleTween.Stop();
            float targetScale = dragging ? 1.04f : 1.0f;
            if (reducedMotion || !gameObject.activeInHierarchy)
            {
                transform.localScale = Vector3.one * targetScale;
            }
            else
            {
                _scaleTween = Tween.Scale(transform, Vector3.one * targetScale, 0.10f, Ease.OutQuad);
            }
        }

        public void PlayPlacePop(bool reducedMotion)
        {
            _scaleTween.Stop();
            transform.localScale = Vector3.one;
            if (reducedMotion || !gameObject.activeInHierarchy) return;
            _scaleTween = Tween.PunchScale(transform, new Vector3(0.05f, 0.05f, 0f), 0.14f, frequency: 6);
        }

        public void PlayBlockedShake(bool reducedMotion)
        {
            if (reducedMotion || !gameObject.activeInHierarchy) return;
            Tween.ShakeLocalPosition(transform, new Vector3(0.09f, 0.03f, 0f), 0.16f, frequency: 22);
        }

        public void MoveToLocal(Vector3 targetLocalPos, bool animate, bool reducedMotion)
        {
            _posTween.Stop();
            if (!animate || reducedMotion || !gameObject.activeInHierarchy)
            {
                transform.localPosition = targetLocalPos;
            }
            else
            {
                _posTween = Tween.LocalPosition(transform, targetLocalPos, 0.11f, Ease.OutCubic);
            }
        }

        /// <summary>
        /// Computes center of this piece's current rotated bounding box in local piece coordinates.
        /// </summary>
        public Vector3 GetLocalCenter()
        {
            if (Definition == null) return Vector3.zero;
            var r = Definition.Shape.GetRotation(CurrentRotation);
            return new Vector3(r.Width * 0.5f, r.Height * 0.5f, 0f);
        }

        private void OnDestroy()
        {
            _scaleTween.Stop();
            _posTween.Stop();
            _meshSet?.Destroy();
        }
    }
}
