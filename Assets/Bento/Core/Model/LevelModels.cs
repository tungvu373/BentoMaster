using System;
using System.Collections.Generic;
using Bento.Core.Math;

namespace Bento.Core.Model
{
    public enum FoodSkinId
    {
        Rice = 0,
        Salmon = 1,
        Tamago = 2,
        Cucumber = 3,
        Edamame = 4,
        Carrot = 5,
        Mochi = 6,
        Seaweed = 7
    }

    public sealed class PieceDefinition
    {
        public int PieceId { get; }
        public Polyomino Shape { get; }
        public FoodSkinId Skin { get; }
        public int InitialTrayRotation { get; }
        public bool IsLocked { get; }

        public PieceDefinition(int pieceId, Polyomino shape, FoodSkinId skin, int initialTrayRotation = 0, bool isLocked = false)
        {
            PieceId = pieceId;
            Shape = shape ?? throw new ArgumentNullException(nameof(shape));
            Skin = skin;
            InitialTrayRotation = ((initialTrayRotation % 4) + 4) % 4;
            IsLocked = isLocked;
        }
    }

    public readonly struct PiecePlacement : IEquatable<PiecePlacement>
    {
        public readonly int PieceId;
        public readonly Int2 Origin;
        public readonly int Rotation;
        public readonly ulong BoardMask;

        public PiecePlacement(int pieceId, Int2 origin, int rotation, ulong boardMask)
        {
            PieceId = pieceId;
            Origin = origin;
            Rotation = ((rotation % 4) + 4) % 4;
            BoardMask = boardMask;
        }

        public bool Equals(PiecePlacement other)
        {
            return PieceId == other.PieceId
                   && Origin == other.Origin
                   && Rotation == other.Rotation
                   && BoardMask == other.BoardMask;
        }

        public override bool Equals(object obj) => obj is PiecePlacement other && Equals(other);
        public override int GetHashCode() => unchecked((((PieceId * 397 ^ Origin.GetHashCode()) * 397 ^ Rotation) * 397) ^ BoardMask.GetHashCode());
        public static bool operator ==(PiecePlacement a, PiecePlacement b) => a.Equals(b);
        public static bool operator !=(PiecePlacement a, PiecePlacement b) => !a.Equals(b);
    }

    public sealed class LevelWitness
    {
        public IReadOnlyList<PiecePlacement> Placements { get; }

        public LevelWitness(IReadOnlyList<PiecePlacement> placements)
        {
            Placements = placements ?? Array.Empty<PiecePlacement>();
        }
    }

    public sealed class LevelData
    {
        public string LevelId { get; }
        public string ChapterId { get; }
        public int OrderInChapter { get; }
        public string Title { get; }
        public int Width { get; }
        public int Height { get; }
        public ulong BlockedMask { get; }
        public ulong UsableMask { get; }
        public int UsableCellCount { get; }
        public IReadOnlyList<PieceDefinition> Pieces { get; }
        public LevelWitness Witness { get; }
        public ulong Seed { get; }
        public bool IsTutorial { get; }
        public string TutorialHintText { get; }
        public int DifficultyScore { get; }
        public int SolutionCountCapped { get; }

        private readonly Dictionary<int, PieceDefinition> _pieceById;

        public LevelData(
            string levelId,
            string chapterId,
            int orderInChapter,
            string title,
            int width,
            int height,
            ulong blockedMask,
            IReadOnlyList<PieceDefinition> pieces,
            LevelWitness witness,
            ulong seed = 0UL,
            bool isTutorial = false,
            string tutorialHintText = "",
            int difficultyScore = 0,
            int solutionCountCapped = 1)
        {
            if (!GridMask.IsValidBoardSize(width, height))
                throw new ArgumentOutOfRangeException($"Invalid board dimensions {width}x{height}.");

            LevelId = levelId ?? throw new ArgumentNullException(nameof(levelId));
            ChapterId = chapterId ?? "ch1_hinoki";
            OrderInChapter = orderInChapter;
            Title = string.IsNullOrEmpty(title) ? levelId : title;
            Width = width;
            Height = height;
            ulong full = BitMath.FullMask(width * height);
            BlockedMask = blockedMask & full;
            UsableMask = full & ~BlockedMask;
            UsableCellCount = BitMath.PopCount(UsableMask);
            Pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
            Witness = witness;
            Seed = seed;
            IsTutorial = isTutorial;
            TutorialHintText = tutorialHintText ?? "";
            DifficultyScore = difficultyScore;
            SolutionCountCapped = solutionCountCapped;

            _pieceById = new Dictionary<int, PieceDefinition>(Pieces.Count);
            for (int i = 0; i < Pieces.Count; i++)
                _pieceById[Pieces[i].PieceId] = Pieces[i];
        }

        public bool TryGetPiece(int pieceId, out PieceDefinition piece) => _pieceById.TryGetValue(pieceId, out piece);

        public PieceDefinition GetPiece(int pieceId)
        {
            if (!_pieceById.TryGetValue(pieceId, out var p))
                throw new KeyNotFoundException($"Piece {pieceId} not found in level {LevelId}.");
            return p;
        }
    }

    public enum DragSource
    {
        Tray = 0,
        Board = 1
    }

    public enum PlacementInvalidReason
    {
        None = 0,
        OutOfBounds = 1,
        HitsBlockedCell = 2,
        OverlapsPiece = 3,
        PieceNotFound = 4
    }

    public readonly struct PlacementPreview
    {
        public readonly int PieceId;
        public readonly Int2 Origin;
        public readonly int Rotation;
        public readonly ulong BoardMask;
        public readonly bool IsValid;
        public readonly PlacementInvalidReason InvalidReason;

        public PlacementPreview(int pieceId, Int2 origin, int rotation, ulong boardMask, bool isValid, PlacementInvalidReason reason)
        {
            PieceId = pieceId;
            Origin = origin;
            Rotation = ((rotation % 4) + 4) % 4;
            BoardMask = boardMask;
            IsValid = isValid;
            InvalidReason = reason;
        }
    }

    public sealed class DragTransaction
    {
        public int PieceId { get; }
        public DragSource Source { get; }
        public PiecePlacement? OriginalBoardPlacement { get; }
        public int OriginalTrayRotation { get; }
        public int CurrentRotation { get; set; }
        public PlacementPreview? LastPreview { get; set; }

        public DragTransaction(int pieceId, DragSource source, PiecePlacement? originalBoardPlacement, int originalTrayRotation, int startRotation)
        {
            PieceId = pieceId;
            Source = source;
            OriginalBoardPlacement = originalBoardPlacement;
            OriginalTrayRotation = ((originalTrayRotation % 4) + 4) % 4;
            CurrentRotation = ((startRotation % 4) + 4) % 4;
        }
    }

    public sealed class SessionSnapshot
    {
        public string LevelId { get; }
        public IReadOnlyList<PiecePlacement> Placements { get; }
        public int MoveCount { get; }
        public int HintUsedCount { get; }
        public float ElapsedSeconds { get; }
        public int UndoCount { get; }

        public SessionSnapshot(string levelId, IReadOnlyList<PiecePlacement> placements, int moveCount, int hintUsedCount, float elapsedSeconds, int undoCount = 0)
        {
            LevelId = levelId;
            Placements = placements ?? Array.Empty<PiecePlacement>();
            MoveCount = moveCount;
            HintUsedCount = hintUsedCount;
            ElapsedSeconds = elapsedSeconds;
            UndoCount = undoCount;
        }
    }
}
