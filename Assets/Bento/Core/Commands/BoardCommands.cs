using System;
using Bento.Core.Model;

namespace Bento.Core.Commands
{
    public interface IBoardMutator
    {
        void InternalApplyPlacement(PiecePlacement placement);
        void InternalRemovePlacement(int pieceId, int restoreTrayRotation);
    }

    public sealed class PlacePieceCommand : ICommand
    {
        private readonly IBoardMutator _mutator;
        private readonly PiecePlacement _newPlacement;
        private readonly int _previousTrayRotation;

        public PlacePieceCommand(IBoardMutator mutator, PiecePlacement newPlacement, int previousTrayRotation)
        {
            _mutator = mutator ?? throw new ArgumentNullException(nameof(mutator));
            _newPlacement = newPlacement;
            _previousTrayRotation = ((previousTrayRotation % 4) + 4) % 4;
        }

        public void Execute() => _mutator.InternalApplyPlacement(_newPlacement);
        public void Undo() => _mutator.InternalRemovePlacement(_newPlacement.PieceId, _previousTrayRotation);
    }

    public sealed class MovePieceCommand : ICommand
    {
        private readonly IBoardMutator _mutator;
        private readonly PiecePlacement _previousPlacement;
        private readonly PiecePlacement _newPlacement;

        public MovePieceCommand(IBoardMutator mutator, PiecePlacement previousPlacement, PiecePlacement newPlacement)
        {
            _mutator = mutator ?? throw new ArgumentNullException(nameof(mutator));
            _previousPlacement = previousPlacement;
            _newPlacement = newPlacement;
        }

        public void Execute() => _mutator.InternalApplyPlacement(_newPlacement);
        public void Undo() => _mutator.InternalApplyPlacement(_previousPlacement);
    }

    public sealed class RotatePieceCommand : ICommand
    {
        private readonly IBoardMutator _mutator;
        private readonly PiecePlacement _previousPlacement;
        private readonly PiecePlacement _newPlacement;

        public RotatePieceCommand(IBoardMutator mutator, PiecePlacement previousPlacement, PiecePlacement newPlacement)
        {
            _mutator = mutator ?? throw new ArgumentNullException(nameof(mutator));
            _previousPlacement = previousPlacement;
            _newPlacement = newPlacement;
        }

        public void Execute() => _mutator.InternalApplyPlacement(_newPlacement);
        public void Undo() => _mutator.InternalApplyPlacement(_previousPlacement);
    }

    public sealed class RemovePieceCommand : ICommand
    {
        private readonly IBoardMutator _mutator;
        private readonly PiecePlacement _previousPlacement;
        private readonly int _newTrayRotation;

        public RemovePieceCommand(IBoardMutator mutator, PiecePlacement previousPlacement, int newTrayRotation)
        {
            _mutator = mutator ?? throw new ArgumentNullException(nameof(mutator));
            _previousPlacement = previousPlacement;
            _newTrayRotation = ((newTrayRotation % 4) + 4) % 4;
        }

        public void Execute() => _mutator.InternalRemovePlacement(_previousPlacement.PieceId, _newTrayRotation);
        public void Undo() => _mutator.InternalApplyPlacement(_previousPlacement);
    }
}
