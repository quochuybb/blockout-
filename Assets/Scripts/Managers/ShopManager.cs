using System;
using System.Collections.Generic;
using UnityEngine;
using BlockOut.Commands;
using BlockOut.Core;
using BlockOut.Data;
using BlockOut.Network;

namespace BlockOut.Managers
{
    /// <summary>
    /// Manages player currency (coins), item inventory, shop purchases,
    /// and executes <see cref="IItemCommand"/> effects when items are used in gameplay.
    /// </summary>
    public class ShopManager : MonoBehaviour
    {
        [Header("Shop Catalog (Data-Driven)")]
        [SerializeField] private List<ShopItemSO> catalog = new List<ShopItemSO>();

        [Header("Command Dependencies")]
        [SerializeField] private GameManager gameManager;
        [SerializeField] private BoardManager boardManager;

        private readonly Dictionary<string, int> _inventory = new Dictionary<string, int>();

        public IReadOnlyList<ShopItemSO> Catalog => catalog;
        public int Coins { get; private set; }

        private void Awake()
        {
            if (gameManager == null)
            {
                gameManager = FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
            }

            if (boardManager == null)
            {
                boardManager = FindFirstObjectByType<BoardManager>(FindObjectsInactive.Include);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnAuthSucceeded += HandleAuthSucceeded;
            GameEvents.OnLogoutRequested += HandleLogoutRequested;
            GameEvents.OnRewardCoinsGranted += HandleRewardCoinsGranted;
            GameEvents.OnRankedMatchFinished += HandleRankedMatchFinished;
            GameEvents.OnPurchaseItemRequested += HandlePurchaseItemRequested;
            GameEvents.OnUseItemRequested += HandleUseItemRequested;
        }

        private void OnDisable()
        {
            GameEvents.OnAuthSucceeded -= HandleAuthSucceeded;
            GameEvents.OnLogoutRequested -= HandleLogoutRequested;
            GameEvents.OnRewardCoinsGranted -= HandleRewardCoinsGranted;
            GameEvents.OnRankedMatchFinished -= HandleRankedMatchFinished;
            GameEvents.OnPurchaseItemRequested -= HandlePurchaseItemRequested;
            GameEvents.OnUseItemRequested -= HandleUseItemRequested;
        }

        public int GetItemCount(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) && _inventory.TryGetValue(itemId, out int count) ? count : 0;
        }

        private void HandleAuthSucceeded(UserProgressData userData)
        {
            Coins = userData != null ? Mathf.Max(0, userData.coins) : 0;
            LoadInventoryFromJson(userData != null ? userData.progress_data : string.Empty);

            GameEvents.RaiseCoinsChanged(Coins);
            GameEvents.RaiseInventoryChanged();
        }

        private void HandleLogoutRequested()
        {
            Coins = 0;
            _inventory.Clear();
            GameEvents.RaiseCoinsChanged(Coins);
            GameEvents.RaiseInventoryChanged();
        }

        private void HandleRewardCoinsGranted(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            Coins += amount;
            GameEvents.RaiseCoinsChanged(Coins);
            SaveEconomyToServer();
        }

        private void HandleRankedMatchFinished(WsMatchFinishedMessage msg)
        {
            if (msg != null && msg.newCoins >= 0)
            {
                Coins = msg.newCoins;
                GameEvents.RaiseCoinsChanged(Coins);
            }
        }

        private void HandlePurchaseItemRequested(ShopItemSO item)
        {
            if (item == null || string.IsNullOrEmpty(item.itemId))
            {
                return;
            }

            if (Coins < item.price)
            {
                GameEvents.RaiseItemActionFailed($"Not enough coins for {item.itemName} (Need {item.price}).");
                return;
            }

            Coins -= item.price;
            _inventory[item.itemId] = GetItemCount(item.itemId) + 1;

            GameEvents.RaiseCoinsChanged(Coins);
            GameEvents.RaiseInventoryChanged();
            SaveEconomyToServer();
        }

        private void HandleUseItemRequested(ShopItemSO item)
        {
            if (item == null || string.IsNullOrEmpty(item.itemId))
            {
                return;
            }

            if (GetItemCount(item.itemId) <= 0)
            {
                GameEvents.RaiseItemActionFailed($"No {item.itemName} left. Buy in Shop!");
                return;
            }

            IItemCommand command = ItemCommandFactory.Create(item.itemType);
            if (command == null)
            {
                GameEvents.RaiseItemActionFailed($"No command registered for {item.itemType}.");
                return;
            }

            var context = new ItemCommandContext(gameManager, boardManager, item);
            if (!command.CanExecute(context) || !command.Execute(context))
            {
                GameEvents.RaiseItemActionFailed($"Cannot use {item.itemName} right now.");
                return;
            }

            _inventory[item.itemId] = Mathf.Max(0, GetItemCount(item.itemId) - 1);
            GameEvents.RaiseInventoryChanged();
            GameEvents.RaiseItemExecuted(item);
            SaveEconomyToServer();

            gameManager?.CheckWinAfterCommand();
        }

        private void SaveEconomyToServer()
        {
            GameEvents.RaiseSaveProgressRequested(new SaveProgressPayload
            {
                HasCoins = true,
                Coins = Coins,
                HasProgressData = true,
                ProgressData = SerializeInventoryToJson()
            });
        }

        private void LoadInventoryFromJson(string json)
        {
            _inventory.Clear();
            if (string.IsNullOrWhiteSpace(json))
            {
                return;
            }

            try
            {
                PlayerInventorySaveData saveData = JsonUtility.FromJson<PlayerInventorySaveData>(json);
                if (saveData?.items == null)
                {
                    return;
                }

                for (int i = 0; i < saveData.items.Count; i++)
                {
                    InventoryEntry entry = saveData.items[i];
                    if (entry != null && !string.IsNullOrEmpty(entry.itemId) && entry.count > 0)
                    {
                        _inventory[entry.itemId] = entry.count;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ShopManager] Failed to parse inventory JSON: {ex.Message}");
            }
        }

        private string SerializeInventoryToJson()
        {
            var saveData = new PlayerInventorySaveData();
            foreach (KeyValuePair<string, int> kvp in _inventory)
            {
                if (kvp.Value > 0)
                {
                    saveData.items.Add(new InventoryEntry
                    {
                        itemId = kvp.Key,
                        count = kvp.Value
                    });
                }
            }
            return JsonUtility.ToJson(saveData);
        }
    }
}
