namespace Bento.Core.Commands
{
    public interface ICommand
    {
        void Execute();
        void Undo();
    }
}
