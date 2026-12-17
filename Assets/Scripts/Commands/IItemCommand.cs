using BlockOut.Data;
using BlockOut.Managers;

namespace BlockOut.Commands
{
    public sealed class ItemCommandContext
    {
        public GameManager GameManager { get; }
        public BoardManager BoardManager { get; }
        public ShopItemSO Item { get; }

        public ItemCommandContext(GameManager gameManager, BoardManager boardManager, ShopItemSO item)
        {
            GameManager = gameManager;
            BoardManager = boardManager;
            Item = item;
        }
    }

    /// <summary>
    /// Command contract for executing a shop item's gameplay effect.
    /// </summary>
    public interface IItemCommand
    {
        bool CanExecute(ItemCommandContext context);
        bool Execute(ItemCommandContext context);
    }
}
