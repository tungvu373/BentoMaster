using System.Collections.Generic;
using Bento.Core.Model;
using UnityEngine;

namespace Bento.Runtime.Rendering
{
    public sealed class PolyominoMeshSet
    {
        public Mesh FillMesh;
        public Mesh OutlineMesh;

        public void Destroy()
        {
            if (FillMesh != null) Object.Destroy(FillMesh);
            if (OutlineMesh != null) Object.Destroy(OutlineMesh);
        }
    }

    /// <summary>
    /// Procedural Sub-quad Bitmask Polyomino Mesh Builder:
    /// - Outer convex corners: smooth concentric rounded arcs
    /// - Inner concave bends (L, T, Z, U): C1-continuous concentric fillets
    /// - Uniform outline border thickness all around every piece
    /// - Built once at rot=0 with seamless local-grid UVs; PieceView rotates Transform on 90-deg steps.
    /// </summary>
    public static class PolyominoMeshBuilder
    {
        private const int ArcSegments = 6;

        public static PolyominoMeshSet BuildMeshSet(
            Polyomino shape,
            float fillInset = 0.068f,
            float outlineExpand = 0.044f,
            float cornerRadius = 0.21f,
            float uvScale = 0.72f)
        {
            var rot0 = shape.BaseRotation;
            var fillMesh = BuildLayerMesh(rot0, fillInset, cornerRadius, uvScale, "PolyFill");
            float outInset = Mathf.Max(0.01f, fillInset - outlineExpand);
            float outRadius = cornerRadius + (fillInset - outInset);
            var outlineMesh = BuildLayerMesh(rot0, outInset, outRadius, uvScale, "PolyOutline");

            return new PolyominoMeshSet
            {
                FillMesh = fillMesh,
                OutlineMesh = outlineMesh
            };
        }

        public static Mesh BuildLayerMesh(PolyominoRotation rot0, float inset, float cornerRadius, float uvScale, string meshName)
        {
            var verts = new List<Vector3>(rot0.Cells.Count * 48);
            var uvs = new List<Vector2>(rot0.Cells.Count * 48);
            var tris = new List<int>(rot0.Cells.Count * 72);

            float r = Mathf.Clamp(cornerRadius, 0.02f, 0.48f - inset);

            for (int i = 0; i < rot0.Cells.Count; i++)
            {
                int cx = rot0.Cells[i].X;
                int cy = rot0.Cells[i].Y;
                Vector2 center = new Vector2(cx + 0.5f, cy + 0.5f);

                // 4 quadrants: TR (+1,+1), TL (-1,+1), BL (-1,-1), BR (+1,-1)
                AddQuadrant(rot0, cx, cy, center, +1, +1, inset, r, uvScale, verts, uvs, tris);
                AddQuadrant(rot0, cx, cy, center, -1, +1, inset, r, uvScale, verts, uvs, tris);
                AddQuadrant(rot0, cx, cy, center, -1, -1, inset, r, uvScale, verts, uvs, tris);
                AddQuadrant(rot0, cx, cy, center, +1, -1, inset, r, uvScale, verts, uvs, tris);
            }

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            return mesh;
        }

        private static void AddQuadrant(
            PolyominoRotation rot0,
            int cx,
            int cy,
            Vector2 center,
            int sx,
            int sy,
            float inset,
            float cornerR,
            float uvScale,
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris)
        {
            bool hasH = rot0.HasCell(cx + sx, cy);
            bool hasV = rot0.HasCell(cx, cy + sy);
            bool hasD = rot0.HasCell(cx + sx, cy + sy);

            float hx = hasH ? 0.5f : (0.5f - inset);
            float hy = hasV ? 0.5f : (0.5f - inset);

            var poly = new List<Vector2>(ArcSegments + 5);

            if (!hasH && !hasV)
            {
                // Case 1: Outer convex rounded corner
                float r = Mathf.Min(cornerR, Mathf.Min(hx, hy) - 0.005f);
                Vector2 arcCenter = new Vector2(center.x + sx * (hx - r), center.y + sy * (hy - r));

                poly.Add(new Vector2(center.x + sx * hx, center.y));
                for (int s = 0; s <= ArcSegments; s++)
                {
                    float t = s / (float)ArcSegments;
                    float ang = t * (Mathf.PI * 0.5f);
                    float px = arcCenter.x + sx * (Mathf.Cos(ang) * r);
                    float py = arcCenter.y + sy * (Mathf.Sin(ang) * r);
                    poly.Add(new Vector2(px, py));
                }
                poly.Add(new Vector2(center.x, center.y + sy * hy));
            }
            else if (hasH && hasV && !hasD)
            {
                // Case 4: Inner concave corner with C1-continuous fillet centered at cell corner (cx+0.5+sx*0.5, cy+0.5+sy*0.5)
                Vector2 holeCorner = new Vector2(center.x + sx * 0.5f, center.y + sy * 0.5f);
                float fr = inset;

                poly.Add(new Vector2(center.x + sx * 0.5f, center.y));
                // Arc from (0.5, 0.5 - fr) around holeCorner to (0.5 - fr, 0.5)
                for (int s = 0; s <= ArcSegments; s++)
                {
                    float t = s / (float)ArcSegments;
                    float ang = t * (Mathf.PI * 0.5f);
                    // When t=0: (0, -fr); when t=1: (-fr, 0) in quadrant-relative coords
                    float dx = -sx * (Mathf.Sin(ang) * fr);
                    float dy = -sy * (Mathf.Cos(ang) * fr);
                    poly.Add(new Vector2(holeCorner.x + dx, holeCorner.y + dy));
                }
                poly.Add(new Vector2(center.x, center.y + sy * 0.5f));
            }
            else
            {
                // Case 2 (Straight edge) & Case 3 (Solid interior): exact seamless rectangle
                poly.Add(new Vector2(center.x + sx * hx, center.y));
                poly.Add(new Vector2(center.x + sx * hx, center.y + sy * hy));
                poly.Add(new Vector2(center.x, center.y + sy * hy));
            }

            AddFanFromCenter(center, poly, sx * sy < 0, uvScale, verts, uvs, tris);
        }

        private static void AddFanFromCenter(
            Vector2 center,
            List<Vector2> ring,
            bool flipWinding,
            float uvScale,
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris)
        {
            int centerIdx = verts.Count;
            verts.Add(new Vector3(center.x, center.y, 0f));
            uvs.Add(center * uvScale);

            int firstRingIdx = verts.Count;
            for (int i = 0; i < ring.Count; i++)
            {
                verts.Add(new Vector3(ring[i].x, ring[i].y, 0f));
                uvs.Add(ring[i] * uvScale);
            }

            // Ensure front-facing (+Z camera looks toward -Z or camera at -10 looking +Z => CCW in XY is front-facing!)
            for (int i = 0; i < ring.Count - 1; i++)
            {
                int a = firstRingIdx + i;
                int b = firstRingIdx + i + 1;
                if (!flipWinding)
                {
                    tris.Add(centerIdx);
                    tris.Add(b);
                    tris.Add(a);
                }
                else
                {
                    tris.Add(centerIdx);
                    tris.Add(a);
                    tris.Add(b);
                }
            }
        }

        /// <summary>
        /// Computes local position offset for MeshRoot rotated by Z = -90 * rotSteps
        /// so the rotated mesh's bounding box min corner sits cleanly at (0,0), matching Core Polyomino.GetRotation(rot).
        /// </summary>
        public static Vector3 GetMeshRootOffsetForRotation(int baseWidth, int baseHeight, int rotSteps)
        {
            int r = ((rotSteps % 4) + 4) % 4;
            switch (r)
            {
                case 0: return Vector3.zero;
                case 1: return new Vector3(0f, baseWidth, 0f);
                case 2: return new Vector3(baseWidth, baseHeight, 0f);
                case 3: return new Vector3(baseHeight, 0f, 0f);
                default: return Vector3.zero;
            }
        }
    }
}
