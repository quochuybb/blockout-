using BlockOut.Core;

namespace BlockOut.Commands
{
    /// <summary>
    /// Immediately clears one active block from the board.
    /// </summary>
    public sealed class RemoveOneBlockCommand : IItemCommand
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

            return context.BoardManager.ForceConsumeOneBlock();
        }
    }
}
