using BlockOut.Core;

namespace BlockOut.Commands
{
    /// <summary>
    /// Adds bonus seconds to the active level timer.
    /// </summary>
    public sealed class AddTimeCommand : IItemCommand
    {
        public bool CanExecute(ItemCommandContext context)
        {
            return context.GameManager != null &&
                   context.GameManager.CurrentState == GameState.Playing &&
                   context.GameManager.HasTimeLimit &&
                   context.Item != null &&
                   context.Item.effectValue > 0f;
        }

        public bool Execute(ItemCommandContext context)
        {
            if (!CanExecute(context))
            {
                return false;
            }

            context.GameManager.AddRemainingTime(context.Item.effectValue);
            return true;
        }
    }
}
