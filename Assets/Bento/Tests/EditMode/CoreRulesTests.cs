using System.Collections.Generic;
using Bento.Core.Math;
using Bento.Core.Model;
using Bento.Core.Rules;
using Bento.Core.Sessions;
using NUnit.Framework;

namespace Bento.Tests.EditMode
{
    public sealed class CoreRulesTests
    {
        [Test]
        public void BitMath_64BitBoard_NoOverflow()
        {
            Assert.AreEqual(ulong.MaxValue, BitMath.FullMask(64));
            Assert.AreEqual(64, BitMath.PopCount(BitMath.FullMask(64)));
            Assert.AreEqual(0, BitMath.TrailingZeroCount(1UL));
            Assert.AreEqual(63, BitMath.TrailingZeroCount(1UL << 63));
            Assert.AreEqual(64, BitMath.TrailingZeroCount(0UL));

            var mask8x8 = new GridMask(8, 8, ulong.MaxValue);
            Assert.AreEqual(64, mask8x8.PopCount);
            Assert.IsTrue(mask8x8.Is4Connected());
            Assert.IsTrue(mask8x8.HasBit(7, 7));
        }

        [Test]
        public void Polyomino_ChiralShapes_NoReflectionAllowed()
        {
            var s4 = new Polyomino(new[] { new Int2(0, 0), new Int2(1, 0), new Int2(1, 1), new Int2(2, 1) });
            var z4 = new Polyomino(new[] { new Int2(0, 1), new Int2(1, 1), new Int2(1, 0), new Int2(2, 0) });

            Assert.AreNotEqual(s4.CanonicalHash, z4.CanonicalHash, "S4 and Z4 must have distinct hashes because reflection is forbidden.");
            Assert.AreEqual(2, s4.DistinctRotationCount);
            Assert.AreEqual(2, z4.DistinctRotationCount);
            Assert.IsTrue(s4.Is4Connected());

            // 90 CW rotation of S4 produces vertical S4, and another 90 CW returns to base
            var s4Rot1 = new Polyomino(s4.GetRotation(1).Cells);
            Assert.AreEqual(s4.CanonicalHash, s4Rot1.CanonicalHash);
        }

        [Test]
        public void GameSession_PlaceMoveRotateUndoRedo_AndAtomicCancel()
        {
            // 3x2 board: L4 + I2
            var p1 = new PieceDefinition(1, new Polyomino(new[] { new Int2(0, 0), new Int2(1, 0), new Int2(2, 0), new Int2(0, 1) }), FoodSkinId.Rice);
            var p2 = new PieceDefinition(2, new Polyomino(new[] { new Int2(0, 0), new Int2(1, 0) }), FoodSkinId.Salmon);
            var witness = new LevelWitness(new[]
            {
                new PiecePlacement(1, new Int2(0, 0), 0, 0UL),
                new PiecePlacement(2, new Int2(1, 1), 0, 0UL)
            });
            var level = new LevelData("TEST_01", "test", 1, "Test", 3, 2, 0UL, new[] { p1, p2 }, witness);
            var session = new GameSession(level);

            bool wonFired = false;
            session.OnLevelWon += () => wonFired = true;

            // Place Piece 1 via drag transaction
            Assert.IsTrue(session.BeginDragFromTray(1));
            var prev = session.UpdateDragPreview(new Int2(0, 0));
            Assert.IsTrue(prev.HasValue && prev.Value.IsValid);
            Assert.IsTrue(session.CommitDrag());
            Assert.AreEqual(1, session.PlacedCount);
            Assert.IsTrue(session.CanUndo);

            // Start drag from board and cancel -> atomic rollback preserves exact placement & move count
            int movesBeforeCancel = session.MoveCount;
            ulong occBeforeCancel = session.OccupancyMask;
            Assert.IsTrue(session.BeginDragFromBoard(1));
            Assert.AreEqual(0, session.PlacedCount);
            session.RotateActiveDrag(1);
            session.CancelDrag();
            Assert.AreEqual(1, session.PlacedCount);
            Assert.AreEqual(occBeforeCancel, session.OccupancyMask);
            Assert.AreEqual(movesBeforeCancel, session.MoveCount);
            Assert.IsTrue(session.TryGetPlacement(1, out var restoredP1));
            Assert.AreEqual(0, restoredP1.Rotation);

            // Rotate Piece 1 on board (180 CW with wall-kick fits in 3x2!)
            Assert.IsTrue(session.TryRotatePlacedPieceOnBoard(1, allowWallKick: true));
            Assert.IsTrue(session.TryGetPlacement(1, out var rotatedP1));
            Assert.AreEqual(2, rotatedP1.Rotation);

            // Undo rotation -> restores exact original rotation 0 & origin (0,0)
            Assert.IsTrue(session.Undo());
            Assert.IsTrue(session.TryGetPlacement(1, out var undoneP1));
            Assert.AreEqual(0, undoneP1.Rotation);
            Assert.AreEqual(new Int2(0, 0), undoneP1.Origin);

            // Redo rotation -> back to rotation 2
            Assert.IsTrue(session.Redo());
            Assert.IsTrue(session.TryGetPlacement(1, out var redoneP1));
            Assert.AreEqual(2, redoneP1.Rotation);

            // Undo back to rot 0 and place Piece 2 to win!
            Assert.IsTrue(session.Undo());
            Assert.IsTrue(session.TryPlacePieceDirect(2, new Int2(1, 1), 0));
            Assert.IsTrue(session.IsWon);
            Assert.IsTrue(wonFired);
        }

        [Test]
        public void GameSession_InvalidSnapshot_IsRejectedSafely()
        {
            var p1 = new PieceDefinition(1, new Polyomino(new[] { new Int2(0, 0), new Int2(1, 0) }), FoodSkinId.Rice);
            var p2 = new PieceDefinition(2, new Polyomino(new[] { new Int2(0, 0), new Int2(1, 0) }), FoodSkinId.Salmon);
            var level = new LevelData("TEST_SNAP", "test", 1, "Snap", 2, 2, 0UL, new[] { p1, p2 }, null);
            var session = new GameSession(level);

            // Overlapping placements in corrupt snapshot must fail cleanly
            var badSnapshot = new SessionSnapshot("TEST_SNAP", new[]
            {
                new PiecePlacement(1, new Int2(0, 0), 0, 0UL),
                new PiecePlacement(2, new Int2(0, 0), 0, 0UL)
            }, 2, 0, 5f);

            Assert.IsFalse(session.TryRestoreSnapshot(badSnapshot));
            Assert.AreEqual(0, session.PlacedCount);
            Assert.AreEqual(0UL, session.OccupancyMask);
        }
    }
}
