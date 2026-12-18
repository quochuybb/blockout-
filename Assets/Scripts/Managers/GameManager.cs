using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using BlockOut.Core;
using BlockOut.Data;
using BlockOut.Network;

namespace BlockOut.Managers
{
    public class GameManager : MonoBehaviour
    {
        private const float WinPanelDelaySeconds = 0.25f;

        [Header("Levels (Data-Driven)")]
        [SerializeField] private List<LevelDataSO> levels = new List<LevelDataSO>();

        [Header("Sub-Managers")]
        [SerializeField] private LoadMapManager loadMapManager;
        [SerializeField] private BoardManager boardManager;
        [SerializeField] private BackendManager backendManager;
        [SerializeField] private RankedMatchManager rankedMatchManager;
        [SerializeField] private SoundManager soundManager;

        private bool _hasTimeLimit;
        private float _remainingTime;
        private Coroutine _winDelayCoroutine;

        private int[] _rankedMaps;
        private int _rankedStageIndex;
        private bool _waitingRankedResult;

        public GameState CurrentState { get; private set; } = GameState.None;
        public int CurrentLevelIndex { get; private set; }
        public bool HasTimeLimit => _hasTimeLimit;
        public bool IsRankedMatch { get; private set; }
        public int RankedStageIndex => _rankedStageIndex;
        public int RankedTotalStages => _rankedMaps != null ? _rankedMaps.Length : 0;
        public string RankedOpponentName { get; private set; }

        private void Awake()
        {
            backendManager = EnsureManager(backendManager, "BackendManager");
            EnsureManager<ShopManager>(null, "ShopManager");
            rankedMatchManager = EnsureManager(rankedMatchManager, "RankedMatchManager");
            soundManager = EnsureManager(soundManager, "SoundManager");
        }

        private void OnEnable()
        {
            GameEvents.OnAuthSucceeded += HandleAuthSucceeded;
            GameEvents.OnLogoutRequested += HandleLogoutRequested;
            GameEvents.OnPlayRequested += HandlePlayRequested;
            GameEvents.OnRestartRequested += HandleRestartRequested;
            GameEvents.OnNextLevelRequested += HandleNextLevelRequested;
            GameEvents.OnReturnToMenuRequested += HandleReturnToMenuRequested;
            GameEvents.OnExitGameRequested += HandleExitGameRequested;
            GameEvents.OnPlayerInteracted += HandlePlayerInteracted;

            GameEvents.OnRankedSearching += HandleRankedSearching;
            GameEvents.OnCancelRankedMatchRequested += HandleCancelRankedMatch;
            GameEvents.OnRankedMatchFound += HandleRankedMatchFound;
            GameEvents.OnRankedMatchFinished += HandleRankedMatchFinished;
            GameEvents.OnRankedError += HandleRankedError;
        }

        private void OnDisable()
        {
            GameEvents.OnAuthSucceeded -= HandleAuthSucceeded;
            GameEvents.OnLogoutRequested -= HandleLogoutRequested;
            GameEvents.OnPlayRequested -= HandlePlayRequested;
            GameEvents.OnRestartRequested -= HandleRestartRequested;
            GameEvents.OnNextLevelRequested -= HandleNextLevelRequested;
            GameEvents.OnReturnToMenuRequested -= HandleReturnToMenuRequested;
            GameEvents.OnExitGameRequested -= HandleExitGameRequested;
            GameEvents.OnPlayerInteracted -= HandlePlayerInteracted;

            GameEvents.OnRankedSearching -= HandleRankedSearching;
            GameEvents.OnCancelRankedMatchRequested -= HandleCancelRankedMatch;
            GameEvents.OnRankedMatchFound -= HandleRankedMatchFound;
            GameEvents.OnRankedMatchFinished -= HandleRankedMatchFinished;
            GameEvents.OnRankedError -= HandleRankedError;
        }

        private void Start()
        {
            SetState(GameState.Auth);
        }

        private void Update()
        {
            if (CurrentState != GameState.Playing || !_hasTimeLimit || _winDelayCoroutine != null || _waitingRankedResult)
            {
                return;
            }

            _remainingTime = Mathf.Max(0f, _remainingTime - Time.deltaTime);
            GameEvents.RaiseTimeUpdated(_remainingTime);

            if (_remainingTime <= 0f)
            {
                TriggerLossOrRetryStage();
            }
        }

        public int[] GetAvailableLevelNumbers()
        {
            if (levels == null || levels.Count == 0)
            {
                return new[] { 1, 2, 3, 4, 5 };
            }

            var result = new List<int>(levels.Count);
            for (int i = 0; i < levels.Count; i++)
            {
                if (levels[i] != null)
                {
                    result.Add(levels[i].levelNumber);
                }
            }
            return result.Count > 0 ? result.ToArray() : new[] { 1 };
        }

        public void AddRemainingTime(float extraSeconds)
        {
            if (!_hasTimeLimit || extraSeconds <= 0f)
            {
                return;
            }

            _remainingTime += extraSeconds;
            GameEvents.RaiseTimeUpdated(_remainingTime);
        }

        public void CheckWinAfterCommand()
        {
            if (CurrentState != GameState.Playing || boardManager == null || _winDelayCoroutine != null)
            {
                return;
            }

            EvaluateBoardOutcome();
        }

        private void StartSoloLevel(int levelIndex)
        {
            IsRankedMatch = false;
            _waitingRankedResult = false;
            LoadLevelAtIndex(levelIndex);
        }

        private void StartRankedStage(int stageIndex)
        {
            if (_rankedMaps == null || stageIndex < 0 || stageIndex >= _rankedMaps.Length)
            {
                return;
            }

            _rankedStageIndex = stageIndex;
            _waitingRankedResult = false;
            LoadLevelAtIndex(FindLevelIndexByNumber(_rankedMaps[stageIndex]));
        }

        private void LoadLevelAtIndex(int levelIndex)
        {
            StopWinDelay();

            if (levels == null || levels.Count == 0)
            {
                Debug.LogError("[GameManager] No LevelDataSO assigned in GameManager.levels.");
                return;
            }

            int clampedIndex = Mathf.Clamp(levelIndex, 0, levels.Count - 1);
            LevelDataSO levelData = levels[clampedIndex];
            if (levelData == null)
            {
                Debug.LogError($"[GameManager] LevelDataSO at index {clampedIndex} is null.");
                return;
            }

            if (loadMapManager == null)
            {
                Debug.LogError("[GameManager] LoadMapManager reference is missing.");
                return;
            }

            CurrentLevelIndex = clampedIndex;
            SetState(GameState.Loading);

            _hasTimeLimit = levelData.timeLimit > 0f;
            _remainingTime = levelData.timeLimit;
            GameEvents.RaiseTimeUpdated(_remainingTime);

            boardManager?.InitializeBoard(levelData);
            loadMapManager.LoadLevel(levelData);

            SetState(GameState.Playing);
        }

        private void HandleAuthSucceeded(UserProgressData userData)
        {
            if (userData != null)
            {
                CurrentLevelIndex = FindLevelIndexByNumber(userData.current_level);
            }

            SetState(GameState.MainMenu);
        }

        private void HandleLogoutRequested()
        {
            StopWinDelay();
            AbortRankedIfActive();

            _waitingRankedResult = false;
            loadMapManager?.ClearCurrentMap();
            CurrentLevelIndex = 0;
            SetState(GameState.Auth);
        }

        private void HandlePlayRequested() => StartSoloLevel(CurrentLevelIndex);

        private void HandleRestartRequested()
        {
            if (IsRankedMatch)
            {
                StartRankedStage(_rankedStageIndex);
            }
            else
            {
                StartSoloLevel(CurrentLevelIndex);
            }
        }

        private void HandleNextLevelRequested()
        {
            if (IsRankedMatch || levels == null || levels.Count == 0)
            {
                return;
            }

            StartSoloLevel((CurrentLevelIndex + 1) % levels.Count);
        }

        private void HandleReturnToMenuRequested()
        {
            StopWinDelay();

            if (IsRankedMatch)
            {
                AbortRankedIfActive();
            }
            else if (CurrentState == GameState.Won && levels != null && levels.Count > 0)
            {
                CurrentLevelIndex = Mathf.Min(CurrentLevelIndex + 1, levels.Count - 1);
            }

            _waitingRankedResult = false;
            loadMapManager?.ClearCurrentMap();
            SetState(GameState.MainMenu);
        }

        private void HandleRankedSearching(int waitSeconds) => SetState(GameState.Matchmaking);

        private void HandleExitGameRequested()
        {
            StopWinDelay();
            AbortRankedIfActive();
            PlayerPrefs.Save();

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void HandleCancelRankedMatch()
        {
            if (CurrentState == GameState.Matchmaking)
            {
                SetState(GameState.MainMenu);
            }
        }

        private void HandleRankedMatchFound(WsMatchFoundMessage msg)
        {
            if (msg == null || msg.maps == null || msg.maps.Length == 0)
            {
                return;
            }

            IsRankedMatch = true;
            _rankedMaps = msg.maps;
            _rankedStageIndex = 0;
            RankedOpponentName = msg.opponentName;

            StartRankedStage(0);
        }

        private void HandleRankedMatchFinished(WsMatchFinishedMessage msg)
        {
            StopWinDelay();

            IsRankedMatch = false;
            _waitingRankedResult = false;
            loadMapManager?.ClearCurrentMap();

            if (msg != null)
            {
                backendManager?.ApplyRankedOutcomeLocally(msg.newMmr, msg.newCoins, msg.won);
            }

            SetState(GameState.RankedResult);
        }

        private void HandleRankedError(string errorMessage)
        {
            if (CurrentState == GameState.Matchmaking)
            {
                SetState(GameState.MainMenu);
            }
        }

        private void HandlePlayerInteracted(PlayerInteractionData interaction)
        {
            if (CurrentState != GameState.Playing || boardManager == null || _winDelayCoroutine != null || _waitingRankedResult)
            {
                return;
            }

            MoveResult result = boardManager.ProcessInteraction(interaction);
            if (!result.IsValid)
            {
                return;
            }

            EvaluateBoardOutcome();
        }

        private void EvaluateBoardOutcome()
        {
            if (boardManager.IsLevelWon())
            {
                _winDelayCoroutine = StartCoroutine(DelayedWinRoutine());
            }
            else if (boardManager.IsLevelLost())
            {
                TriggerLossOrRetryStage();
            }
        }

        private void TriggerLossOrRetryStage()
        {
            if (IsRankedMatch)
            {
                StartRankedStage(_rankedStageIndex);
            }
            else
            {
                SetState(GameState.Lost);
                GameEvents.RaiseLevelLost();
            }
        }

        private IEnumerator DelayedWinRoutine()
        {
            yield return new WaitForSeconds(WinPanelDelaySeconds);
            _winDelayCoroutine = null;

            if (IsRankedMatch)
            {
                rankedMatchManager?.ReportStageCleared(_rankedStageIndex);
                if (_rankedMaps != null && _rankedStageIndex + 1 < _rankedMaps.Length)
                {
                    StartRankedStage(_rankedStageIndex + 1);
                }
                else
                {
                    _waitingRankedResult = true;
                    _hasTimeLimit = false;
                }
                yield break;
            }

            GrantRewardAndSaveProgress();
            SetState(GameState.Won);
            GameEvents.RaiseLevelWon();
        }

        private void GrantRewardAndSaveProgress()
        {
            if (levels == null || levels.Count == 0)
            {
                return;
            }

            LevelDataSO currentLevel = levels[CurrentLevelIndex];
            int rewardCoins = currentLevel != null && currentLevel.rewardCoins > 0
                ? currentLevel.rewardCoins
                : 50 + (CurrentLevelIndex + 1) * 25;

            GameEvents.RaiseRewardCoinsGranted(rewardCoins);

            int nextIndex = Mathf.Min(CurrentLevelIndex + 1, levels.Count - 1);
            LevelDataSO nextLevel = levels[nextIndex];
            int nextLevelNumber = nextLevel != null ? nextLevel.levelNumber : nextIndex + 1;

            GameEvents.RaiseSaveProgressRequested(new SaveProgressPayload
            {
                HasLevel = true,
                CurrentLevel = nextLevelNumber
            });
        }

        private int FindLevelIndexByNumber(int levelNumber)
        {
            if (levels == null || levels.Count == 0)
            {
                return 0;
            }

            for (int i = 0; i < levels.Count; i++)
            {
                if (levels[i] != null && levels[i].levelNumber == levelNumber)
                {
                    return i;
                }
            }

            return Mathf.Clamp(levelNumber - 1, 0, levels.Count - 1);
        }

        private void AbortRankedIfActive()
        {
            if (!IsRankedMatch)
            {
                return;
            }

            rankedMatchManager?.ForfeitActiveMatch();
            IsRankedMatch = false;
        }

        private void StopWinDelay()
        {
            if (_winDelayCoroutine != null)
            {
                StopCoroutine(_winDelayCoroutine);
                _winDelayCoroutine = null;
            }
        }

        private void SetState(GameState newState)
        {
            if (CurrentState == newState)
            {
                return;
            }

            CurrentState = newState;
            GameEvents.RaiseGameStateChanged(newState);
        }

        private static T EnsureManager<T>(T existing, string objectName) where T : Component
        {
            if (existing != null)
            {
                return existing;
            }

            T found = FindFirstObjectByType<T>(FindObjectsInactive.Include);
            return found != null ? found : new GameObject(objectName).AddComponent<T>();
        }
    }
}
