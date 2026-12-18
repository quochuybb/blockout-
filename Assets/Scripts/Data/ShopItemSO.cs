using UnityEngine;

namespace BlockOut.Data
{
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
