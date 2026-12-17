using UnityEngine;

namespace BlockOut.Data
{
    /// <summary>
    /// Data-driven definition of a purchasable & usable shop item.
    /// Each item maps to an <see cref="Commands.IItemCommand"/> via <see cref="itemType"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "Item_New", menuName = "BlockOut/Shop Item", order = 4)]
    public class ShopItemSO : ScriptableObject
    {
        [Header("Identity")]
        public string itemId = "item_id";
        public string itemName = "New Item";
        [TextArea(1, 3)] public string description = "Item effect description.";
        public Sprite icon;

        [Header("Shop & Command")]
        [Min(0)] public int price = 50;
        public ItemType itemType = ItemType.AddTime;
        [Tooltip("Effect parameter (e.g. seconds to add for AddTime, count for RemoveBlock).")]
        public float effectValue = 15f;
    }
}
