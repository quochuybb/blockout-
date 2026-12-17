using System;
using UnityEngine;
using BlockOut.Data;
using BlockOut.Network;

namespace BlockOut.Core
{
    public enum InteractionType
    {
        MoveToward = 0,
        Release = 1
    }

    public struct PlayerInteractionData
    {
        public InteractionType Type;
        public int BlockId;
        public Vector2Int TargetGrid;
        public Vector2Int PushDirection;
    }

    public struct MoveResult
    {
        public bool IsValid;
        public int BlockId;
        public Vector2Int NewAnchor;
        public bool IsConsumed;
        public WallDirection ExitWall;
        public bool HasMoveLimit;
        public int RemainingMoves;
    }

    public struct SaveProgressPayload
    {
        public bool HasLevel;
        public int CurrentLevel;
        public bool HasCoins;
        public int Coins;
        public bool HasProgressData;
        public string ProgressData;
    }

    public static class GameEvents
    {
        // Auth & Progress (UI / GameManager / ShopManager <-> BackendManager)
        public static event Action<string, string> OnLoginRequested;
        public static event Action<string, string> OnRegisterRequested;
        public static event Action OnLogoutRequested;
        public static event Action<UserProgressData> OnAuthSucceeded;
        public static event Action<string> OnAuthFailed;
        public static event Action<SaveProgressPayload> OnSaveProgressRequested;
        public static event Action<UserProgressData> OnProgressSaved;
        public static event Action<string> OnProgressSaveFailed;

        // Economy, Shop & Item Commands
        public static event Action<int> OnRewardCoinsGranted;
        public static event Action<int> OnCoinsChanged;
        public static event Action OnInventoryChanged;
        public static event Action<ShopItemSO> OnPurchaseItemRequested;
        public static event Action<ShopItemSO> OnUseItemRequested;
        public static event Action<ShopItemSO> OnItemExecuted;
        public static event Action<string> OnItemActionFailed;

        // Online Ranked & Leaderboard
        public static event Action OnOpenRankingRequested;
        public static event Action<LeaderboardResponse> OnLeaderboardLoaded;
        public static event Action OnFindRankedMatchRequested;
        public static event Action OnCancelRankedMatchRequested;
        public static event Action<int> OnRankedSearching;
        public static event Action<WsMatchFoundMessage> OnRankedMatchFound;
        public static event Action<int, int> OnRankedOpponentProgress;
        public static event Action<WsMatchFinishedMessage> OnRankedMatchFinished;
        public static event Action<string> OnRankedError;

        // Input / UI -> GameManager
        public static event Action OnPlayRequested;
        public static event Action OnRestartRequested;
        public static event Action OnNextLevelRequested;
        public static event Action OnReturnToMenuRequested;
        public static event Action<PlayerInteractionData> OnPlayerInteracted;

        // GameManager / Managers -> Listeners (UI, Audio, VFX)
        public static event Action<GameState> OnGameStateChanged;
        public static event Action<LevelDataSO> OnLevelLoaded;
        public static event Action<MoveResult> OnMoveExecuted;
        public static event Action OnMoveRejected;
        public static event Action<float> OnTimeUpdated;
        public static event Action OnLevelWon;
        public static event Action OnLevelLost;

        public static void RaiseLoginRequested(string username, string password) => OnLoginRequested?.Invoke(username, password);
        public static void RaiseRegisterRequested(string username, string password) => OnRegisterRequested?.Invoke(username, password);
        public static void RaiseLogoutRequested() => OnLogoutRequested?.Invoke();
        public static void RaiseAuthSucceeded(UserProgressData userData) => OnAuthSucceeded?.Invoke(userData);
        public static void RaiseAuthFailed(string message) => OnAuthFailed?.Invoke(message);
        public static void RaiseSaveProgressRequested(SaveProgressPayload payload) => OnSaveProgressRequested?.Invoke(payload);
        public static void RaiseProgressSaved(UserProgressData userData) => OnProgressSaved?.Invoke(userData);
        public static void RaiseProgressSaveFailed(string message) => OnProgressSaveFailed?.Invoke(message);

        public static void RaiseRewardCoinsGranted(int amount) => OnRewardCoinsGranted?.Invoke(amount);
        public static void RaiseCoinsChanged(int totalCoins) => OnCoinsChanged?.Invoke(totalCoins);
        public static void RaiseInventoryChanged() => OnInventoryChanged?.Invoke();
        public static void RaisePurchaseItemRequested(ShopItemSO item) => OnPurchaseItemRequested?.Invoke(item);
        public static void RaiseUseItemRequested(ShopItemSO item) => OnUseItemRequested?.Invoke(item);
        public static void RaiseItemExecuted(ShopItemSO item) => OnItemExecuted?.Invoke(item);
        public static void RaiseItemActionFailed(string reason) => OnItemActionFailed?.Invoke(reason);

        public static void RaiseOpenRankingRequested() => OnOpenRankingRequested?.Invoke();
        public static void RaiseLeaderboardLoaded(LeaderboardResponse data) => OnLeaderboardLoaded?.Invoke(data);
        public static void RaiseFindRankedMatchRequested() => OnFindRankedMatchRequested?.Invoke();
        public static void RaiseCancelRankedMatchRequested() => OnCancelRankedMatchRequested?.Invoke();
        public static void RaiseRankedSearching(int waitSeconds) => OnRankedSearching?.Invoke(waitSeconds);
        public static void RaiseRankedMatchFound(WsMatchFoundMessage msg) => OnRankedMatchFound?.Invoke(msg);
        public static void RaiseRankedOpponentProgress(int cleared, int total) => OnRankedOpponentProgress?.Invoke(cleared, total);
        public static void RaiseRankedMatchFinished(WsMatchFinishedMessage msg) => OnRankedMatchFinished?.Invoke(msg);
        public static void RaiseRankedError(string message) => OnRankedError?.Invoke(message);

        public static void RaisePlayRequested() => OnPlayRequested?.Invoke();
        public static void RaiseRestartRequested() => OnRestartRequested?.Invoke();
        public static void RaiseNextLevelRequested() => OnNextLevelRequested?.Invoke();
        public static void RaiseReturnToMenuRequested() => OnReturnToMenuRequested?.Invoke();
        public static void RaisePlayerInteracted(PlayerInteractionData data) => OnPlayerInteracted?.Invoke(data);

        public static void RaiseGameStateChanged(GameState state) => OnGameStateChanged?.Invoke(state);
        public static void RaiseLevelLoaded(LevelDataSO data) => OnLevelLoaded?.Invoke(data);
        public static void RaiseMoveExecuted(MoveResult result) => OnMoveExecuted?.Invoke(result);
        public static void RaiseMoveRejected() => OnMoveRejected?.Invoke();
        public static void RaiseTimeUpdated(float remainingSeconds) => OnTimeUpdated?.Invoke(remainingSeconds);
        public static void RaiseLevelWon() => OnLevelWon?.Invoke();
        public static void RaiseLevelLost() => OnLevelLost?.Invoke();
    }
}
