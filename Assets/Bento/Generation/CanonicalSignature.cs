using System.Collections.Generic;
using System.Text;
using Bento.Core.Model;

namespace Bento.Generation
{
    /// <summary>
    /// Computes rotation-only canonical signatures (90-degree CW rotations ONLY, NO reflection).
    /// </summary>
    public static class CanonicalSignature
    {
        public static ulong ComputePieceHash(Polyomino shape) => shape.CanonicalHash;

        public static string ComputeLevelMultisetSignature(int width, int height, ulong blockedMask, IReadOnlyList<PieceDefinition> pieces)
        {
            var keys = new List<string>(pieces.Count);
            for (int i = 0; i < pieces.Count; i++)
                keys.Add(pieces[i].Shape.CanonicalKey);
            keys.Sort(System.StringComparer.Ordinal);

            var sb = new StringBuilder();
            sb.Append(width).Append('x').Append(height).Append('#').Append(blockedMask.ToString("X"));
            for (int i = 0; i < keys.Count; i++)
                sb.Append('|').Append(keys[i]);
            return sb.ToString();
        }
    }
}
