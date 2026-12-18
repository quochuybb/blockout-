using BlockOut.Core;
using BlockOut.Gameplay;

namespace BlockOut.Commands
{
    public sealed class HintMoveCommand : IItemCommand
    {
        public bool CanExecute(ItemCommandContext context)
        {
            return context.GameManager != null &&
                   context.GameManager.CurrentState == GameState.Playing &&
                   context.BoardManager != null &&
                   context.BoardManager.HasActiveBlocks();
        }

        public bool Execute(ItemCommandContext context)
        {
            if (!CanExecute(context))
            {
                return false;
            }

            return context.BoardManager.TryExecuteHintMove();
        }
    }
}
