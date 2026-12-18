using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using BlockOut.Core;
using BlockOut.Data;
using BlockOut.Managers;
using BlockOut.Network;

namespace BlockOut.UI
{
    public class UIManager : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private ShopManager shopManager;
        [SerializeField] private GameManager gameManager;
        [SerializeField] private SoundManager soundManager;

        [Header("Auth UI")]
        [SerializeField] private GameObject authPanel;
        [SerializeField] private TMP_InputField usernameInput;
        [SerializeField] private TMP_InputField passwordInput;
        [SerializeField] private Button loginButton;
        [SerializeField] private Button registerButton;
        [SerializeField] private Button playOfflineButton;
        [SerializeField] private Button authExitGameButton;
        [SerializeField] private TextMeshProUGUI authStatusText;

        [Header("Main Menu UI")]
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private TextMeshProUGUI userProgressText;
        [SerializeField] private TextMeshProUGUI menuCoinsLabel;
        [SerializeField] private Button playButton;
        [SerializeField] private Button shopButton;
        [SerializeField] private Button rankingButton;
        [SerializeField] private Button logoutButton;
        [SerializeField] private Button exitGameButton;

        [Header("Settings UI")]
        [SerializeField] private Button settingButton;
        [SerializeField] private GameObject settingPanel;
        [SerializeField] private Slider bgmVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private TextMeshProUGUI bgmVolumeValueText;
        [SerializeField] private TextMeshProUGUI sfxVolumeValueText;
        [SerializeField] private Button settingCloseButton;

        [Header("Shop UI")]
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private TextMeshProUGUI shopCoinsLabel;
        [SerializeField] private TextMeshProUGUI shopFeedbackText;
        [SerializeField] private Transform shopItemsContainer;
        [SerializeField] private Button shopCloseButton;

        [Header("Ranking & Matchmaking UI")]
        [SerializeField] private GameObject rankingPanel;
        [SerializeField] private TextMeshProUGUI rankingMyStatsText;
        [SerializeField] private TextMeshProUGUI rankingStatusText;
        [SerializeField] private Transform leaderboardContainer;
        [SerializeField] private Button findRankedMatchButton;
        [SerializeField] private Button rankingCloseButton;
        [SerializeField] private GameObject matchmakingPanel;
        [SerializeField] private TextMeshProUGUI matchmakingStatusText;
        [SerializeField] private Button cancelMatchmakingButton;

        [Header("Loading & Gameplay HUD")]
        [SerializeField] private GameObject loadingPanel;
        [SerializeField] private GameObject gameplayPanel;
        [SerializeField] private TextMeshProUGUI levelLabel;
        [SerializeField] private TextMeshProUGUI timerLabel;
        [SerializeField] private TextMeshProUGUI gameplayCoinsLabel;
        [SerializeField] private TextMeshProUGUI opponentProgressLabel;
        [SerializeField] private TextMeshProUGUI gameplayFeedbackText;
        [SerializeField] private Transform gameplayItemContainer;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button menuButton;

        [Header("Result Panels")]
        [SerializeField] private GameObject winPanel;
        [SerializeField] private TextMeshProUGUI winRewardLabel;
        [SerializeField] private GameObject losePanel;
        [SerializeField] private Button nextLevelButton;
        [SerializeField] private Button retryButton;

        [Header("Ranked Result Panel")]
        [SerializeField] private GameObject rankedResultPanel;
        [SerializeField] private TextMeshProUGUI rankedResultTitle;
        [SerializeField] private TextMeshProUGUI rankedResultDetails;
        [SerializeField] private Button rankedPlayAgainButton;
        [SerializeField] private Button rankedMenuButton;

        private sealed class ShopCardRefs
        {
            public ShopItemSO Item;
            public TextMeshProUGUI OwnedText;
            public Button BuyButton;
        }

        private sealed class GameplayItemRefs
        {
            public ShopItemSO Item;
            public TextMeshProUGUI LabelText;
            public Button UseButton;
        }

        private readonly List<ShopCardRefs> _shopCards = new List<ShopCardRefs>();
        private readonly List<GameplayItemRefs> _gameplayItemButtons = new List<GameplayItemRefs>();
        private readonly List<(Button button, UnityEngine.Events.UnityAction handler)> _registeredButtons = new List<(Button, UnityEngine.Events.UnityAction)>();

        private void Awake()
        {
            if (shopManager == null)
            {
                shopManager = FindFirstObjectByType<ShopManager>(FindObjectsInactive.Include);
            }

            if (gameManager == null)
            {
                gameManager = FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
            }

            if (soundManager == null)
            {
                soundManager = FindFirstObjectByType<SoundManager>(FindObjectsInactive.Include);
            }

            EnsureResponsiveCanvas();

            RegisterButton(loginButton, OnLoginButtonClicked);
            RegisterButton(registerButton, OnRegisterButtonClicked);
            RegisterButton(playOfflineButton, OnPlayOfflineButtonClicked);
            RegisterButton(authExitGameButton, OnExitGameButtonClicked);
            RegisterButton(logoutButton, OnLogoutButtonClicked);
            RegisterButton(exitGameButton, OnExitGameButtonClicked);

            RegisterButton(playButton, OnPlayButtonClicked);
            RegisterButton(settingButton, OnOpenSettingClicked);
            RegisterButton(settingCloseButton, OnCloseSettingClicked);
            RegisterButton(shopButton, OnOpenShopClicked);
            RegisterButton(shopCloseButton, OnCloseShopClicked);
            RegisterButton(rankingButton, OnOpenRankingClicked);
            RegisterButton(rankingCloseButton, OnCloseRankingClicked);
            RegisterButton(findRankedMatchButton, OnFindRankedMatchClicked);
            RegisterButton(cancelMatchmakingButton, OnCancelMatchmakingClicked);

            RegisterButton(restartButton, OnRestartButtonClicked);
            RegisterButton(nextLevelButton, OnNextLevelButtonClicked);
            RegisterButton(retryButton, OnRestartButtonClicked);
            RegisterButton(menuButton, OnMenuButtonClicked);

            RegisterButton(rankedPlayAgainButton, OnFindRankedMatchClicked);
            RegisterButton(rankedMenuButton, OnMenuButtonClicked);

            if (bgmVolumeSlider != null)
            {
                bgmVolumeSlider.onValueChanged.AddListener(OnBgmSliderChanged);
            }
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.onValueChanged.AddListener(OnSfxSliderChanged);
            }
        }

        private void Start()
        {
            RebuildDynamicItemUI();
        }

        private void EnsureResponsiveCanvas()
        {
            Canvas canvas = GetComponentInChildren<Canvas>(true);
            if (canvas == null)
            {
                canvas = FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
            }

            if (canvas == null)
            {
                return;
            }

            ResponsiveCanvasController responsive = canvas.GetComponent<ResponsiveCanvasController>();
            if (responsive == null)
            {
                responsive = canvas.gameObject.AddComponent<ResponsiveCanvasController>();
                if (gameplayPanel != null && gameplayPanel.TryGetComponent(out RectTransform gameplayRect))
                {
                    responsive.SetSafeAreaPanels(new[] { gameplayRect });
                }
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _registeredButtons.Count; i++)
            {
                var entry = _registeredButtons[i];
                if (entry.button != null)
                {
                    entry.button.onClick.RemoveListener(entry.handler);
                }
            }
            _registeredButtons.Clear();

            if (bgmVolumeSlider != null)
            {
                bgmVolumeSlider.onValueChanged.RemoveListener(OnBgmSliderChanged);
            }
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.onValueChanged.RemoveListener(OnSfxSliderChanged);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnGameStateChanged += HandleGameStateChanged;
            GameEvents.OnAuthSucceeded += HandleAuthSucceeded;
            GameEvents.OnAuthFailed += HandleAuthFailed;
            GameEvents.OnProgressSaved += HandleProgressSaved;
            GameEvents.OnCoinsChanged += HandleCoinsChanged;
            GameEvents.OnInventoryChanged += HandleInventoryChanged;
            GameEvents.OnRewardCoinsGranted += HandleRewardCoinsGranted;
            GameEvents.OnItemExecuted += HandleItemExecuted;
            GameEvents.OnItemActionFailed += HandleItemActionFailed;
            GameEvents.OnLeaderboardLoaded += HandleLeaderboardLoaded;
            GameEvents.OnRankedSearching += HandleRankedSearching;
            GameEvents.OnRankedMatchFound += HandleRankedMatchFound;
            GameEvents.OnRankedOpponentProgress += HandleRankedOpponentProgress;
            GameEvents.OnRankedMatchFinished += HandleRankedMatchFinished;
            GameEvents.OnRankedError += HandleRankedError;
            GameEvents.OnLevelLoaded += HandleLevelLoaded;
            GameEvents.OnTimeUpdated += HandleTimeUpdated;
            GameEvents.OnLevelWon += HandleLevelWon;
            GameEvents.OnLevelLost += HandleLevelLost;
        }

        private void OnDisable()
        {
            GameEvents.OnGameStateChanged -= HandleGameStateChanged;
            GameEvents.OnAuthSucceeded -= HandleAuthSucceeded;
            GameEvents.OnAuthFailed -= HandleAuthFailed;
            GameEvents.OnProgressSaved -= HandleProgressSaved;
            GameEvents.OnCoinsChanged -= HandleCoinsChanged;
            GameEvents.OnInventoryChanged -= HandleInventoryChanged;
            GameEvents.OnRewardCoinsGranted -= HandleRewardCoinsGranted;
            GameEvents.OnItemExecuted -= HandleItemExecuted;
            GameEvents.OnItemActionFailed -= HandleItemActionFailed;
            GameEvents.OnLeaderboardLoaded -= HandleLeaderboardLoaded;
            GameEvents.OnRankedSearching -= HandleRankedSearching;
            GameEvents.OnRankedMatchFound -= HandleRankedMatchFound;
            GameEvents.OnRankedOpponentProgress -= HandleRankedOpponentProgress;
            GameEvents.OnRankedMatchFinished -= HandleRankedMatchFinished;
            GameEvents.OnRankedError -= HandleRankedError;
            GameEvents.OnLevelLoaded -= HandleLevelLoaded;
            GameEvents.OnTimeUpdated -= HandleTimeUpdated;
            GameEvents.OnLevelWon -= HandleLevelWon;
            GameEvents.OnLevelLost -= HandleLevelLost;
        }

        public void OnLoginButtonClicked()
        {
            if (!TryReadCredentials(out string username, out string password))
            {
                return;
            }

            SetAuthInteractable(false, "Logging in...");
            GameEvents.RaiseLoginRequested(username, password);
        }

        public void OnRegisterButtonClicked()
        {
            if (!TryReadCredentials(out string username, out string password))
            {
                return;
            }

            SetAuthInteractable(false, "Creating account...");
            GameEvents.RaiseRegisterRequested(username, password);
        }

        public void OnPlayOfflineButtonClicked() => GameEvents.RaisePlayOfflineRequested();
        public void OnLogoutButtonClicked() => GameEvents.RaiseLogoutRequested();
        public void OnExitGameButtonClicked() => GameEvents.RaiseExitGameRequested();
        public void OnPlayButtonClicked() => GameEvents.RaisePlayRequested();
        public void OnRestartButtonClicked() => GameEvents.RaiseRestartRequested();
        public void OnNextLevelButtonClicked() => GameEvents.RaiseNextLevelRequested();
        public void OnMenuButtonClicked() => GameEvents.RaiseReturnToMenuRequested();

        public void OnOpenSettingClicked()
        {
            if (soundManager == null)
            {
                soundManager = FindFirstObjectByType<SoundManager>(FindObjectsInactive.Include);
            }

            SetActive(shopPanel, false);
            SetActive(rankingPanel, false);
            SetActive(settingPanel, true);

            float bgmVol = soundManager != null ? soundManager.BgmVolume : 0.7f;
            float sfxVol = soundManager != null ? soundManager.SfxVolume : 1f;

            if (bgmVolumeSlider != null)
            {
                bgmVolumeSlider.SetValueWithoutNotify(bgmVol);
            }
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.SetValueWithoutNotify(sfxVol);
            }

            UpdateVolumeValueLabels(bgmVol, sfxVol);
        }

        public void OnCloseSettingClicked()
        {
            SetActive(settingPanel, false);
            soundManager?.SaveVolumeSettings();
        }

        private void OnBgmSliderChanged(float value)
        {
            if (soundManager == null)
            {
                soundManager = FindFirstObjectByType<SoundManager>(FindObjectsInactive.Include);
            }
            soundManager?.SetBgmVolume(value);
            UpdateVolumeValueLabels(value, sfxVolumeSlider != null ? sfxVolumeSlider.value : (soundManager != null ? soundManager.SfxVolume : 1f));
        }

        private void OnSfxSliderChanged(float value)
        {
            if (soundManager == null)
            {
                soundManager = FindFirstObjectByType<SoundManager>(FindObjectsInactive.Include);
            }
            soundManager?.SetSfxVolume(value);
            UpdateVolumeValueLabels(bgmVolumeSlider != null ? bgmVolumeSlider.value : (soundManager != null ? soundManager.BgmVolume : 0.7f), value);
        }

        private void UpdateVolumeValueLabels(float bgmVol, float sfxVol)
        {
            if (bgmVolumeValueText != null)
            {
                bgmVolumeValueText.text = $"{Mathf.RoundToInt(Mathf.Clamp01(bgmVol) * 100f)}%";
            }
            if (sfxVolumeValueText != null)
            {
                sfxVolumeValueText.text = $"{Mathf.RoundToInt(Mathf.Clamp01(sfxVol) * 100f)}%";
            }
        }

        public void OnOpenShopClicked()
        {
            if (_shopCards.Count == 0)
            {
                RebuildDynamicItemUI();
            }

            SetActive(settingPanel, false);
            SetActive(rankingPanel, false);
            SetActive(shopPanel, true);
            SetFeedback(shopFeedbackText, string.Empty, false);
            RefreshItemCountsAndButtons();
        }

        public void OnCloseShopClicked() => SetActive(shopPanel, false);

        public void OnOpenRankingClicked()
        {
            SetActive(settingPanel, false);
            SetActive(shopPanel, false);
            SetActive(rankingPanel, true);

            BackendManager backend = FindFirstObjectByType<BackendManager>(FindObjectsInactive.Include);
            bool isOffline = backend != null && backend.IsOfflineMode;
            if (findRankedMatchButton != null)
            {
                findRankedMatchButton.interactable = !isOffline;
            }
            if (rankingMyStatsText != null && isOffline)
            {
                rankingMyStatsText.text = "Offline Mode (Guest)";
            }

            SetFeedback(rankingStatusText, "Loading leaderboard...", false);
            GameEvents.RaiseOpenRankingRequested();
        }

        public void OnCloseRankingClicked() => SetActive(rankingPanel, false);

        public void OnFindRankedMatchClicked()
        {
            SetActive(rankingPanel, false);
            SetActive(rankedResultPanel, false);
            SetActive(matchmakingPanel, true);
            if (matchmakingStatusText != null)
            {
                matchmakingStatusText.text = "Connecting to Ranked server...";
            }
            GameEvents.RaiseFindRankedMatchRequested();
        }

        public void OnCancelMatchmakingClicked()
        {
            SetActive(matchmakingPanel, false);
            GameEvents.RaiseCancelRankedMatchRequested();
        }

        private bool TryReadCredentials(out string username, out string password)
        {
            username = usernameInput != null ? usernameInput.text.Trim() : string.Empty;
            password = passwordInput != null ? passwordInput.text : string.Empty;

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                SetAuthStatus("Please enter both username and password.", isError: true);
                return false;
            }

            return true;
        }

        private void HandleAuthSucceeded(UserProgressData userData)
        {
            SetAuthInteractable(true, string.Empty);
            if (passwordInput != null)
            {
                passwordInput.text = string.Empty;
            }
            UpdateUserProgressLabel(userData);
            HandleCoinsChanged(userData != null ? userData.coins : 0);
            RefreshItemCountsAndButtons();
        }

        private void HandleAuthFailed(string errorMessage)
        {
            SetAuthInteractable(true, errorMessage, isError: true);
        }

        private void HandleProgressSaved(UserProgressData userData)
        {
            UpdateUserProgressLabel(userData);
        }

        private void HandleCoinsChanged(int totalCoins)
        {
            string text = $"Coins: {totalCoins}";
            if (menuCoinsLabel != null) menuCoinsLabel.text = text;
            if (shopCoinsLabel != null) shopCoinsLabel.text = text;
            if (gameplayCoinsLabel != null) gameplayCoinsLabel.text = text;
            RefreshItemCountsAndButtons();
        }

        private void HandleInventoryChanged()
        {
            RefreshItemCountsAndButtons();
        }

        private void HandleRewardCoinsGranted(int amount)
        {
            if (winRewardLabel != null)
            {
                winRewardLabel.text = $"+{amount} Coins!";
            }
        }

        private void HandleItemExecuted(ShopItemSO item)
        {
            if (item == null)
            {
                return;
            }

            SetFeedback(gameplayFeedbackText, $"Used {item.itemName}!", false);
            SetFeedback(shopFeedbackText, $"Purchased {item.itemName}!", false);
        }

        private void HandleItemActionFailed(string reason)
        {
            SetFeedback(shopFeedbackText, reason, true);
            SetFeedback(gameplayFeedbackText, reason, true);
        }

        private void HandleLeaderboardLoaded(LeaderboardResponse data)
        {
            SetFeedback(rankingStatusText, string.Empty, false);

            if (rankingMyStatsText != null && data?.myStats != null)
            {
                rankingMyStatsText.text = $"Your Rank: #{data.myRank}  •  {data.myStats.mmr} MMR  ({data.myStats.wins}W / {data.myStats.losses}L)";
            }

            if (leaderboardContainer == null || data?.leaderboard == null)
            {
                return;
            }

            ClearChildren(leaderboardContainer);
            for (int i = 0; i < data.leaderboard.Count; i++)
            {
                LeaderboardEntry entry = data.leaderboard[i];
                CreateLeaderboardRow(leaderboardContainer, entry);
            }
        }

        private void HandleRankedSearching(int botFallbackSeconds)
        {
            if (matchmakingStatusText != null)
            {
                matchmakingStatusText.text = $"Searching opponent for 5-map race...\n(Bot match after {botFallbackSeconds}s if solo)";
            }
        }

        private void HandleRankedMatchFound(WsMatchFoundMessage msg)
        {
            SetActive(matchmakingPanel, false);
            SetActive(rankingPanel, false);

            if (opponentProgressLabel != null && msg != null)
            {
                string tag = msg.isBot ? " [BOT]" : string.Empty;
                opponentProgressLabel.text = $"{msg.opponentName}{tag}: 0/{msg.totalMaps}";
            }
        }

        private void HandleRankedOpponentProgress(int opponentCleared, int totalMaps)
        {
            if (opponentProgressLabel != null)
            {
                string oppName = gameManager != null && !string.IsNullOrEmpty(gameManager.RankedOpponentName)
                    ? gameManager.RankedOpponentName
                    : "Opponent";
                opponentProgressLabel.text = $"{oppName}: {opponentCleared}/{totalMaps}";
            }
        }

        private void HandleRankedMatchFinished(WsMatchFinishedMessage msg)
        {
            SetActive(matchmakingPanel, false);
            if (msg == null)
            {
                return;
            }

            if (rankedResultTitle != null)
            {
                rankedResultTitle.text = msg.won ? "RANKED VICTORY!" : "RANKED DEFEAT!";
                rankedResultTitle.color = msg.won ? new Color(0.35f, 0.95f, 0.55f, 1f) : new Color(1f, 0.42f, 0.42f, 1f);
            }

            if (rankedResultDetails != null)
            {
                string deltaText = msg.mmrDelta >= 0 ? $"+{msg.mmrDelta}" : msg.mmrDelta.ToString();
                string coinText = msg.rewardCoins > 0 ? $"\nReward: +{msg.rewardCoins} Coins" : string.Empty;
                rankedResultDetails.text =
                    $"Score: You {msg.yourCleared}/5  vs  Opp {msg.opponentCleared}/5\n" +
                    $"MMR: {msg.newMmr} ({deltaText}){coinText}";
            }
        }

        private void HandleRankedError(string message)
        {
            SetActive(matchmakingPanel, false);
            SetFeedback(rankingStatusText, message, true);
        }

        private void HandleGameStateChanged(GameState newState)
        {
            SetActive(authPanel, newState == GameState.Auth);
            SetActive(mainMenuPanel, newState == GameState.MainMenu);
            SetActive(matchmakingPanel, newState == GameState.Matchmaking);
            SetActive(loadingPanel, newState == GameState.Loading);
            SetActive(gameplayPanel, newState == GameState.Playing);
            SetActive(rankedResultPanel, newState == GameState.RankedResult);

            if (newState != GameState.MainMenu)
            {
                SetActive(settingPanel, false);
                SetActive(shopPanel, false);
                SetActive(rankingPanel, false);
            }

            if (newState == GameState.Auth)
            {
                SetAuthInteractable(true, string.Empty);
            }

            if (newState == GameState.Playing)
            {
                bool isRanked = gameManager != null && gameManager.IsRankedMatch;
                if (opponentProgressLabel != null) opponentProgressLabel.gameObject.SetActive(isRanked);
                if (gameplayItemContainer != null) gameplayItemContainer.gameObject.SetActive(!isRanked);
                if (gameplayCoinsLabel != null) gameplayCoinsLabel.gameObject.SetActive(!isRanked);

                SetFeedback(gameplayFeedbackText, string.Empty, false);
                RefreshItemCountsAndButtons();
            }

            if (newState == GameState.Auth ||
                newState == GameState.MainMenu ||
                newState == GameState.Matchmaking ||
                newState == GameState.Loading ||
                newState == GameState.Playing ||
                newState == GameState.RankedResult)
            {
                SetActive(winPanel, false);
                SetActive(losePanel, false);
            }
        }

        private void HandleLevelLoaded(LevelDataSO levelData)
        {
            if (levelLabel != null && levelData != null)
            {
                if (gameManager != null && gameManager.IsRankedMatch)
                {
                    levelLabel.text = $"Ranked {gameManager.RankedStageIndex + 1}/{gameManager.RankedTotalStages}  (Map {levelData.levelNumber})";
                }
                else
                {
                    levelLabel.text = $"Level {levelData.levelNumber}";
                }
            }

            if (timerLabel != null && levelData != null)
            {
                timerLabel.gameObject.SetActive(levelData.timeLimit > 0f);
                HandleTimeUpdated(levelData.timeLimit);
            }

            if (_gameplayItemButtons.Count == 0)
            {
                RebuildDynamicItemUI();
            }
            RefreshItemCountsAndButtons();
        }

        private void HandleTimeUpdated(float remainingSeconds)
        {
            if (timerLabel == null)
            {
                return;
            }

            int totalSeconds = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds));
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            timerLabel.text = $"{minutes:00}:{seconds:00}";
        }

        private void HandleLevelWon()
        {
            SetActive(winPanel, true);
            SetActive(losePanel, false);
        }

        private void HandleLevelLost()
        {
            SetActive(winPanel, false);
            SetActive(losePanel, true);
        }

        private void RebuildDynamicItemUI()
        {
            if (shopManager == null)
            {
                shopManager = FindFirstObjectByType<ShopManager>(FindObjectsInactive.Include);
            }

            if (shopManager == null || shopManager.Catalog == null)
            {
                return;
            }

            ClearChildren(shopItemsContainer);
            _shopCards.Clear();

            ClearChildren(gameplayItemContainer);
            _gameplayItemButtons.Clear();

            IReadOnlyList<ShopItemSO> catalog = shopManager.Catalog;
            for (int i = 0; i < catalog.Count; i++)
            {
                ShopItemSO item = catalog[i];
                if (item == null)
                {
                    continue;
                }

                if (shopItemsContainer != null)
                {
                    _shopCards.Add(CreateShopCard(shopItemsContainer, item));
                }

                if (gameplayItemContainer != null)
                {
                    _gameplayItemButtons.Add(CreateGameplayItemButton(gameplayItemContainer, item));
                }
            }

            RefreshItemCountsAndButtons();
        }

        private void RefreshItemCountsAndButtons()
        {
            if (shopManager == null)
            {
                return;
            }

            for (int i = 0; i < _shopCards.Count; i++)
            {
                ShopCardRefs card = _shopCards[i];
                int owned = shopManager.GetItemCount(card.Item.itemId);
                if (card.OwnedText != null)
                {
                    card.OwnedText.text = $"Owned: {owned}";
                }
                if (card.BuyButton != null)
                {
                    card.BuyButton.interactable = shopManager.Coins >= card.Item.price;
                }
            }

            for (int i = 0; i < _gameplayItemButtons.Count; i++)
            {
                GameplayItemRefs btn = _gameplayItemButtons[i];
                int owned = shopManager.GetItemCount(btn.Item.itemId);
                if (btn.LabelText != null)
                {
                    btn.LabelText.text = $"{btn.Item.itemName}\n(x{owned})";
                }
                if (btn.UseButton != null)
                {
                    btn.UseButton.interactable = owned > 0;
                }
            }
        }

        private void CreateLeaderboardRow(Transform parent, LeaderboardEntry entry)
        {
            var rowGo = new GameObject($"RankRow_{entry.rank}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            rowGo.transform.SetParent(parent, false);
            rowGo.GetComponent<Image>().color = entry.rank <= 3
                ? new Color(0.22f, 0.25f, 0.36f, 1f)
                : new Color(0.15f, 0.17f, 0.24f, 1f);

            var layout = rowGo.GetComponent<LayoutElement>();
            layout.preferredHeight = 76f;
            layout.minHeight = 76f;

            CreateCardText(rowGo.transform, "RankName", $"#{entry.rank}  {entry.username}", 30f, FontStyles.Bold,
                new Vector2(0f, 0f), new Vector2(0.55f, 1f), new Vector2(24f, 0f), Vector2.zero, TextAlignmentOptions.MidlineLeft);

            CreateCardText(rowGo.transform, "Stats", $"{entry.mmr} MMR  ({entry.wins}W/{entry.losses}L)", 26f, FontStyles.Normal,
                new Vector2(0.55f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-24f, 0f), TextAlignmentOptions.MidlineRight);
        }

        private ShopCardRefs CreateShopCard(Transform parent, ShopItemSO item)
        {
            var cardGo = new GameObject($"ShopCard_{item.itemId}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            cardGo.transform.SetParent(parent, false);
            cardGo.GetComponent<Image>().color = new Color(0.16f, 0.19f, 0.27f, 1f);

            var layout = cardGo.GetComponent<LayoutElement>();
            layout.preferredHeight = 150f;
            layout.minHeight = 150f;

            CreateCardText(cardGo.transform, "Title", $"{item.itemName}  ({item.price} Coins)", 34f, FontStyles.Bold,
                new Vector2(0f, 0.5f), new Vector2(0.68f, 1f), new Vector2(24f, 6f), new Vector2(-10f, -12f), TextAlignmentOptions.MidlineLeft);

            CreateCardText(cardGo.transform, "Desc", item.description, 24f, FontStyles.Normal,
                new Vector2(0f, 0f), new Vector2(0.68f, 0.5f), new Vector2(24f, 12f), new Vector2(-10f, -4f), TextAlignmentOptions.MidlineLeft);

            TextMeshProUGUI ownedTmp = CreateCardText(cardGo.transform, "Owned", "Owned: 0", 24f, FontStyles.Bold,
                new Vector2(0.68f, 0.62f), new Vector2(0.98f, 0.98f), Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);

            var buyGo = new GameObject("BuyButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buyGo.transform.SetParent(cardGo.transform, false);
            var buyRect = buyGo.GetComponent<RectTransform>();
            buyRect.anchorMin = new Vector2(0.70f, 0.10f);
            buyRect.anchorMax = new Vector2(0.96f, 0.58f);
            buyRect.offsetMin = Vector2.zero;
            buyRect.offsetMax = Vector2.zero;
            buyGo.GetComponent<Image>().color = new Color(0.22f, 0.68f, 0.38f, 1f);

            CreateCardText(buyGo.transform, "Text (TMP)", "BUY", 30f, FontStyles.Bold,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);

            Button buyBtn = buyGo.GetComponent<Button>();
            ShopItemSO capturedItem = item;
            buyBtn.onClick.AddListener(() =>
            {
                GameEvents.RaiseButtonClicked();
                GameEvents.RaisePurchaseItemRequested(capturedItem);
            });

            return new ShopCardRefs
            {
                Item = item,
                OwnedText = ownedTmp,
                BuyButton = buyBtn
            };
        }

        private GameplayItemRefs CreateGameplayItemButton(Transform parent, ShopItemSO item)
        {
            var btnGo = new GameObject($"UseItem_{item.itemId}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGo.transform.SetParent(parent, false);
            btnGo.GetComponent<Image>().color = new Color(0.20f, 0.24f, 0.34f, 0.95f);

            var layout = btnGo.GetComponent<LayoutElement>();
            layout.preferredWidth = 260f;
            layout.preferredHeight = 96f;

            TextMeshProUGUI label = CreateCardText(btnGo.transform, "Text (TMP)", $"{item.itemName}\n(x0)", 24f, FontStyles.Bold,
                Vector2.zero, Vector2.one, new Vector2(8f, 4f), new Vector2(-8f, -4f), TextAlignmentOptions.Center);

            Button btn = btnGo.GetComponent<Button>();
            ShopItemSO capturedItem = item;
            btn.onClick.AddListener(() =>
            {
                GameEvents.RaiseButtonClicked();
                GameEvents.RaiseUseItemRequested(capturedItem);
            });

            return new GameplayItemRefs
            {
                Item = item,
                LabelText = label,
                UseButton = btn
            };
        }

        private static TextMeshProUGUI CreateCardText(
            Transform parent,
            string name,
            string content,
            float fontSize,
            FontStyles style,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = alignment;
            tmp.color = Color.white;
            return tmp;
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null)
            {
                return;
            }

            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Destroy(parent.GetChild(i).gameObject);
            }
        }

        private void UpdateUserProgressLabel(UserProgressData userData)
        {
            if (userProgressText != null && userData != null)
            {
                userProgressText.text = $"{userData.username}  •  Lv.{userData.current_level}  •  {userData.mmr} MMR";
            }
        }

        private void SetAuthInteractable(bool interactable, string statusMessage, bool isError = false)
        {
            if (loginButton != null) loginButton.interactable = interactable;
            if (registerButton != null) registerButton.interactable = interactable;
            if (playOfflineButton != null) playOfflineButton.interactable = interactable;
            SetAuthStatus(statusMessage, isError);
        }

        private void SetAuthStatus(string message, bool isError)
        {
            SetFeedback(authStatusText, message, isError);
        }

        private static void SetFeedback(TextMeshProUGUI label, string message, bool isError)
        {
            if (label == null)
            {
                return;
            }

            label.text = message ?? string.Empty;
            label.color = isError ? new Color(1f, 0.42f, 0.42f, 1f) : new Color(0.48f, 0.95f, 0.62f, 1f);
        }

        private void RegisterButton(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null || action == null)
            {
                return;
            }

            UnityEngine.Events.UnityAction wrapped = () =>
            {
                GameEvents.RaiseButtonClicked();
                action.Invoke();
            };
            button.onClick.AddListener(wrapped);
            _registeredButtons.Add((button, wrapped));
        }

        private static void SetActive(GameObject panel, bool active)
        {
            if (panel != null)
            {
                panel.SetActive(active);
            }
        }
    }
}
