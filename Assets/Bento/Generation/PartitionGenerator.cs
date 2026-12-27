using System;
using System.Collections.Generic;
using Bento.Core.Math;
using Bento.Core.Model;
using Bento.Core.Rules;

namespace Bento.Generation
{
    public sealed class PartitionGenerator
    {
        public bool TryGenerate(GenerationConfig config, ulong seed, out LevelData level)
        {
            level = null;
            if (config == null || !GridMask.IsValidBoardSize(config.Width, config.Height))
                return false;

            int w = config.Width;
            int h = config.Height;
            ulong full = BitMath.FullMask(w * h);
            ulong blocked = config.BlockedMask & full;
            ulong usable = full & ~blocked;
            int usableCount = BitMath.PopCount(usable);

            if (usableCount < config.MinPieceSize)
                return false;

            ulong notLeft = BitMath.BuildNotLeftColMask(w, h);
            ulong notRight = BitMath.BuildNotRightColMask(w, h);
            var rng = new DeterministicRng(seed);

            int maxAttempts = System.Math.Max(1, config.MaxAttempts);
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                if (TryPartitionBoard(w, h, usable, notLeft, notRight, full, config, rng, out var rawPieceMasks))
                {
                    if (TryBuildLevel(config, seed, blocked, rawPieceMasks, rng, out level))
                    {
                        var validation = LevelValidator.Validate(level, requireWitness: true);
                        if (validation.IsValid)
                            return true;
                    }
                }
            }

            level = null;
            return false;
        }

        private static bool TryPartitionBoard(
            int width,
            int height,
            ulong usableMask,
            ulong notLeft,
            ulong notRight,
            ulong full,
            GenerationConfig config,
            DeterministicRng rng,
            out List<ulong> pieceMasks)
        {
            pieceMasks = new List<ulong>();
            ulong remaining = usableMask;
            int minSize = System.Math.Max(1, config.MinPieceSize);
            int maxSize = System.Math.Max(minSize, config.MaxPieceSize);

            int safety = 64;
            while (remaining != 0UL && safety-- > 0)
            {
                int remCount = BitMath.PopCount(remaining);
                if (remCount < minSize) return false;

                // Pick least-freedom seed bit to prevent corner dead-ends
                int seedBit = PickLeastFreedomBit(remaining, width, height, notLeft, notRight, full, rng);
                if (seedBit < 0) return false;

                // Choose target size that won't leave an impossible remainder
                int targetSize = ChooseTargetSize(remCount, minSize, maxSize, rng);

                ulong piece = 1UL << seedBit;
                int currentSize = 1;

                while (currentSize < targetSize)
                {
                    ulong frontier = BitboardFloodFill.ExpandCardinal(piece, width, height, notLeft, notRight, full)
                                     & remaining & ~piece;
                    if (frontier == 0UL) break;

                    // Filter candidates that don't create unpartitionable islands when finishing
                    int chosenBit = PickGrowthBit(piece, frontier, remaining, width, height, notLeft, notRight, full, minSize, rng);
                    if (chosenBit < 0) break;

                    piece |= 1UL << chosenBit;
                    currentSize++;
                }

                if (currentSize < minSize)
                    return false;

                ulong after = remaining & ~piece;
                if (after != 0UL && BitboardFloodFill.HasUnpartitionableIsland(after, width, height, minSize))
                {
                    // Try absorbing a small adjacent island if within maxSize
                    bool absorbed = false;
                    var comps = BitboardFloodFill.GetConnectedComponents(after, width, height);
                    for (int i = 0; i < comps.Count; i++)
                    {
                        int cSize = BitMath.PopCount(comps[i]);
                        if (cSize < minSize && currentSize + cSize <= maxSize)
                        {
                            ulong adj = BitboardFloodFill.ExpandCardinal(piece, width, height, notLeft, notRight, full) & comps[i];
                            if (adj != 0UL)
                            {
                                piece |= comps[i];
                                currentSize += cSize;
                                after = remaining & ~piece;
                                if (!BitboardFloodFill.HasUnpartitionableIsland(after, width, height, minSize))
                                {
                                    absorbed = true;
                                    break;
                                }
                            }
                        }
                    }

                    if (!absorbed) return false;
                }

                pieceMasks.Add(piece);
                remaining = after;
            }

            return remaining == 0UL && pieceMasks.Count > 0;
        }

        private static int PickLeastFreedomBit(ulong remaining, int w, int h, ulong notLeft, ulong notRight, ulong full, DeterministicRng rng)
        {
            int bestDeg = int.MaxValue;
            var candidates = new List<int>(8);
            ulong scan = remaining;

            while (scan != 0UL)
            {
                int idx = BitMath.TrailingZeroCount(scan);
                scan &= scan - 1UL;

                int deg = BitboardFloodFill.CountNeighborsInMask(idx, remaining, w, h, notLeft, notRight, full);
                if (deg < bestDeg)
                {
                    bestDeg = deg;
                    candidates.Clear();
                    candidates.Add(idx);
                }
                else if (deg == bestDeg)
                {
                    candidates.Add(idx);
                }
            }

            if (candidates.Count == 0) return -1;
            return candidates[rng.NextInt(candidates.Count)];
        }

        private static int ChooseTargetSize(int remCount, int minSize, int maxSize, DeterministicRng rng)
        {
            if (remCount <= maxSize) return remCount;

            var validSizes = new List<int>(maxSize - minSize + 1);
            for (int s = minSize; s <= maxSize; s++)
            {
                int left = remCount - s;
                if (left == 0 || left >= minSize)
                    validSizes.Add(s);
            }

            if (validSizes.Count == 0) return minSize;
            return validSizes[rng.NextInt(validSizes.Count)];
        }

        private static int PickGrowthBit(
            ulong currentPiece,
            ulong frontier,
            ulong remaining,
            int w,
            int h,
            ulong notLeft,
            ulong notRight,
            ulong full,
            int minSize,
            DeterministicRng rng)
        {
            var safeChoices = new List<int>(8);
            var fallbackChoices = new List<int>(8);

            ulong scan = frontier;
            while (scan != 0UL)
            {
                int idx = BitMath.TrailingZeroCount(scan);
                scan &= scan - 1UL;

                ulong nextPiece = currentPiece | (1UL << idx);
                ulong nextRem = remaining & ~nextPiece;

                fallbackChoices.Add(idx);
                if (!BitboardFloodFill.HasUnpartitionableIsland(nextRem, w, h, minSize))
                {
                    // Prefer expanding into lower-degree cells to keep remaining board compact
                    int deg = BitboardFloodFill.CountNeighborsInMask(idx, nextRem, w, h, notLeft, notRight, full);
                    safeChoices.Add(idx);
                    if (deg <= 1) safeChoices.Add(idx); // slight bias for filling dead-end alcoves
                }
            }

            if (safeChoices.Count > 0)
                return safeChoices[rng.NextInt(safeChoices.Count)];

            return fallbackChoices.Count > 0 ? fallbackChoices[rng.NextInt(fallbackChoices.Count)] : -1;
        }

        private static bool TryBuildLevel(
            GenerationConfig config,
            ulong seed,
            ulong blockedMask,
            List<ulong> rawPieceMasks,
            DeterministicRng rng,
            out LevelData level)
        {
            level = null;
            int w = config.Width;
            int h = config.Height;

            var shapeCounts = new Dictionary<ulong, int>();
            var pieces = new List<PieceDefinition>(rawPieceMasks.Count);
            var witnessPlacements = new List<PiecePlacement>(rawPieceMasks.Count);

            // Prepare distinct shuffled food skins
            var skins = new List<FoodSkinId>
            {
                FoodSkinId.Rice, FoodSkinId.Salmon, FoodSkinId.Tamago, FoodSkinId.Cucumber,
                FoodSkinId.Edamame, FoodSkinId.Carrot, FoodSkinId.Mochi, FoodSkinId.Seaweed
            };
            rng.Shuffle(skins);

            for (int i = 0; i < rawPieceMasks.Count; i++)
            {
                ulong mask = rawPieceMasks[i];
                var worldCells = new List<Int2>();
                int minX = int.MaxValue, minY = int.MaxValue;
                ulong scan = mask;
                while (scan != 0UL)
                {
                    int idx = BitMath.TrailingZeroCount(scan);
                    scan &= scan - 1UL;
                    var p = BitMath.IndexToInt2(idx, w);
                    worldCells.Add(p);
                    if (p.X < minX) minX = p.X;
                    if (p.Y < minY) minY = p.Y;
                }

                var rawShape = new Polyomino(worldCells);

                // Enforce MaxIdenticalShapes diversity cap
                shapeCounts.TryGetValue(rawShape.CanonicalHash, out int existingCount);
                if (config.MaxIdenticalShapes > 0 && existingCount >= config.MaxIdenticalShapes)
                    return false;
                shapeCounts[rawShape.CanonicalHash] = existingCount + 1;

                // Optionally store the piece's base shape rotated by baseRot so witness requires rotation
                int baseRot = config.RandomizeBaseOrientations ? rng.NextInt(4) : 0;
                int witnessRot = (4 - baseRot) % 4;
                Polyomino storedShape = baseRot == 0
                    ? rawShape
                    : new Polyomino(rawShape.GetRotation(baseRot).Cells);

                int trayRot = config.RandomizeTrayRotations ? rng.NextInt(4) : 0;
                int pieceId = i + 1;
                var skin = skins[i % skins.Count];

                pieces.Add(new PieceDefinition(pieceId, storedShape, skin, trayRot, isLocked: false));

                // Verify exact witness placement matches mask
                var origin = new Int2(minX, minY);
                if (!storedShape.TryBuildBoardMask(witnessRot, origin, w, h, out ulong verifyMask) || verifyMask != mask)
                    return false;

                witnessPlacements.Add(new PiecePlacement(pieceId, origin, witnessRot, verifyMask));
            }

            level = new LevelData(
                config.LevelId,
                config.ChapterId,
                config.OrderInChapter,
                config.Title,
                w,
                h,
                blockedMask,
                pieces,
                new LevelWitness(witnessPlacements),
                seed: seed,
                isTutorial: false);

            return true;
        }
    }
}
