using System.Collections.Generic;
using BlockOut.Data;

namespace BlockOut.Commands
{
    /// <summary>
    /// Maps <see cref="ItemType"/> definitions to concrete <see cref="IItemCommand"/> handlers.
    /// </summary>
    public static class ItemCommandFactory
    {
        private static readonly Dictionary<ItemType, IItemCommand> Commands = new Dictionary<ItemType, IItemCommand>
        {
            { ItemType.AddTime, new AddTimeCommand() },
            { ItemType.RemoveBlock, new RemoveOneBlockCommand() },
            { ItemType.HintMove, new HintMoveCommand() }
        };

        public static IItemCommand Create(ItemType itemType)
        {
            return Commands.TryGetValue(itemType, out IItemCommand command) ? command : null;
        }
    }
}
