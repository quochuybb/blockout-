using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using BlockOut.Core;

namespace BlockOut.Network
{
    public class BackendManager : MonoBehaviour
    {
        [Header("Server Configuration")]
        [SerializeField] private string editorBaseUrl = "https://be-blockout.onrender.com";
        [Tooltip("10.0.2.2 points to host PC localhost from Android Studio Emulator.")]
        [SerializeField] private string androidBaseUrl = "https://be-blockout.onrender.com";
        [SerializeField] private int requestTimeoutSeconds = 60;

        private string _authToken;
        private bool _isAuthRequestRunning;
        private bool _isSaving;
        private bool _hasQueuedSave;

        private const string OfflineLevelKey = "BlockOut_Offline_Level";
        private const string OfflineCoinsKey = "BlockOut_Offline_Coins";
        private const string OfflineInventoryKey = "BlockOut_Offline_Inventory";

        public UserProgressData CurrentUser { get; private set; }
        public string AuthToken => _authToken;
        public bool IsOfflineMode { get; private set; }
        public bool IsLoggedIn => !string.IsNullOrEmpty(_authToken) && CurrentUser != null;

        public string HttpBaseUrl
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return androidBaseUrl.TrimEnd('/');
#else
                return editorBaseUrl.TrimEnd('/');
#endif
            }
        }

        public string WebSocketUrl
        {
            get
            {
                string http = HttpBaseUrl;
                if (http.StartsWith("https://"))
                {
                    return "wss://" + http.Substring("https://".Length) + "/ws";
                }
                if (http.StartsWith("http://"))
                {
                    return "ws://" + http.Substring("http://".Length) + "/ws";
                }
                return $"ws://{http}/ws";
            }
        }

        private void OnEnable()
        {
            GameEvents.OnLoginRequested += HandleLoginRequested;
            GameEvents.OnRegisterRequested += HandleRegisterRequested;
            GameEvents.OnPlayOfflineRequested += HandlePlayOfflineRequested;
            GameEvents.OnSaveProgressRequested += HandleSaveProgressRequested;
            GameEvents.OnOpenRankingRequested += HandleOpenRankingRequested;
            GameEvents.OnLogoutRequested += HandleLogoutRequested;
        }

        private void OnDisable()
        {
            GameEvents.OnLoginRequested -= HandleLoginRequested;
            GameEvents.OnRegisterRequested -= HandleRegisterRequested;
            GameEvents.OnPlayOfflineRequested -= HandlePlayOfflineRequested;
            GameEvents.OnSaveProgressRequested -= HandleSaveProgressRequested;
            GameEvents.OnOpenRankingRequested -= HandleOpenRankingRequested;
            GameEvents.OnLogoutRequested -= HandleLogoutRequested;
        }

        public void ApplyRankedOutcomeLocally(int newMmr, int newCoins, bool won)
        {
            if (CurrentUser == null)
            {
                return;
            }

            CurrentUser.mmr = Mathf.Max(0, newMmr);
            CurrentUser.coins = Mathf.Max(0, newCoins);
            if (won)
            {
                CurrentUser.wins++;
            }
            else
            {
                CurrentUser.losses++;
            }
            GameEvents.RaiseProgressSaved(CurrentUser);
        }

        private void HandleLoginRequested(string username, string password)
        {
            if (_isAuthRequestRunning)
            {
                return;
            }
            IsOfflineMode = false;
            StartCoroutine(AuthRoutine("/api/auth/login", username, password));
        }

        private void HandleRegisterRequested(string username, string password)
        {
            if (_isAuthRequestRunning)
            {
                return;
            }
            IsOfflineMode = false;
            StartCoroutine(AuthRoutine("/api/auth/register", username, password));
        }

        private void HandlePlayOfflineRequested()
        {
            IsOfflineMode = true;
            _authToken = null;
            _hasQueuedSave = false;

            CurrentUser = new UserProgressData
            {
                id = 0,
                username = "Guest (Offline)",
                current_level = Mathf.Max(1, PlayerPrefs.GetInt(OfflineLevelKey, 1)),
                highest_level = Mathf.Max(1, PlayerPrefs.GetInt(OfflineLevelKey, 1)),
                coins = Mathf.Max(0, PlayerPrefs.GetInt(OfflineCoinsKey, 100)),
                mmr = 1000,
                wins = 0,
                losses = 0,
                progress_data = PlayerPrefs.GetString(OfflineInventoryKey, string.Empty)
            };

            GameEvents.RaiseAuthSucceeded(CurrentUser);
        }

        private void HandleOpenRankingRequested()
        {
            if (IsOfflineMode)
            {
                GameEvents.RaiseRankedError("Offline Mode: Logout and login online to view Ranking & play 1v1.");
                return;
            }

            if (!IsLoggedIn)
            {
                GameEvents.RaiseRankedError("Please log in first.");
                return;
            }
            StartCoroutine(FetchLeaderboardRoutine());
        }

        private void HandleSaveProgressRequested(SaveProgressPayload payload)
        {
            if (IsOfflineMode && CurrentUser != null)
            {
                if (payload.HasLevel)
                {
                    CurrentUser.current_level = Mathf.Max(1, payload.CurrentLevel);
                    CurrentUser.highest_level = Mathf.Max(CurrentUser.highest_level, CurrentUser.current_level);
                    PlayerPrefs.SetInt(OfflineLevelKey, CurrentUser.current_level);
                }

                if (payload.HasCoins)
                {
                    CurrentUser.coins = Mathf.Max(0, payload.Coins);
                    PlayerPrefs.SetInt(OfflineCoinsKey, CurrentUser.coins);
                }

                if (payload.HasProgressData)
                {
                    CurrentUser.progress_data = payload.ProgressData ?? string.Empty;
                    PlayerPrefs.SetString(OfflineInventoryKey, CurrentUser.progress_data);
                }

                PlayerPrefs.Save();
                GameEvents.RaiseProgressSaved(CurrentUser);
                return;
            }

            if (!IsLoggedIn)
            {
                Debug.LogWarning("[BackendManager] Cannot save progress: user is not logged in.");
                return;
            }

            if (payload.HasLevel)
            {
                CurrentUser.current_level = Mathf.Max(1, payload.CurrentLevel);
            }

            if (payload.HasCoins)
            {
                CurrentUser.coins = Mathf.Max(0, payload.Coins);
            }

            if (payload.HasProgressData)
            {
                CurrentUser.progress_data = payload.ProgressData ?? string.Empty;
            }

            if (_isSaving)
            {
                _hasQueuedSave = true;
                return;
            }

            StartCoroutine(SaveProgressLoop());
        }

        private void HandleLogoutRequested()
        {
            IsOfflineMode = false;
            _authToken = null;
            CurrentUser = null;
            _hasQueuedSave = false;
        }

        private IEnumerator AuthRoutine(string endpoint, string username, string password)
        {
            _isAuthRequestRunning = true;

            string jsonBody = JsonUtility.ToJson(new AuthRequest
            {
                username = username,
                password = password
            });

            using (UnityWebRequest request = CreateJsonRequest($"{HttpBaseUrl}{endpoint}", "POST", jsonBody))
            {
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    string errorMsg = ParseErrorMessage(request);
                    _isAuthRequestRunning = false;
                    GameEvents.RaiseAuthFailed(errorMsg);
                    yield break;
                }

                AuthResponse response = JsonUtility.FromJson<AuthResponse>(request.downloadHandler.text);
                if (response == null || string.IsNullOrEmpty(response.token) || response.user == null)
                {
                    _isAuthRequestRunning = false;
                    GameEvents.RaiseAuthFailed("Invalid server response.");
                    yield break;
                }

                _authToken = response.token;
                CurrentUser = response.user;
            }

            using (UnityWebRequest meRequest = UnityWebRequest.Get($"{HttpBaseUrl}/api/player/me"))
            {
                meRequest.timeout = requestTimeoutSeconds;
                meRequest.SetRequestHeader("Authorization", $"Bearer {_authToken}");
                yield return meRequest.SendWebRequest();

                if (meRequest.result == UnityWebRequest.Result.Success)
                {
                    UserProgressData freshUser = JsonUtility.FromJson<UserProgressData>(meRequest.downloadHandler.text);
                    if (freshUser != null && !string.IsNullOrEmpty(freshUser.username))
                    {
                        CurrentUser = freshUser;
                    }
                }
            }

            _isAuthRequestRunning = false;
            GameEvents.RaiseAuthSucceeded(CurrentUser);
        }

        private IEnumerator FetchLeaderboardRoutine()
        {
            using (UnityWebRequest request = UnityWebRequest.Get($"{HttpBaseUrl}/api/ranking/leaderboard?limit=20"))
            {
                request.timeout = requestTimeoutSeconds;
                request.SetRequestHeader("Authorization", $"Bearer {_authToken}");
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    GameEvents.RaiseRankedError(ParseErrorMessage(request));
                    yield break;
                }

                LeaderboardResponse response = JsonUtility.FromJson<LeaderboardResponse>(request.downloadHandler.text);
                if (response != null)
                {
                    GameEvents.RaiseLeaderboardLoaded(response);
                }
            }
        }

        private IEnumerator SaveProgressLoop()
        {
            _isSaving = true;

            do
            {
                _hasQueuedSave = false;
                if (!IsLoggedIn)
                {
                    break;
                }

                string jsonBody = JsonUtility.ToJson(new SaveProgressRequest
                {
                    current_level = Mathf.Max(1, CurrentUser.current_level),
                    coins = Mathf.Max(0, CurrentUser.coins),
                    progress_data = CurrentUser.progress_data ?? string.Empty
                });

                using (UnityWebRequest request = CreateJsonRequest($"{HttpBaseUrl}/api/player/save", "POST", jsonBody))
                {
                    request.SetRequestHeader("Authorization", $"Bearer {_authToken}");
                    yield return request.SendWebRequest();

                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        string errorMsg = ParseErrorMessage(request);
                        Debug.LogWarning($"[BackendManager] Save progress failed: {errorMsg}");
                    }
                    else
                    {
                        SaveProgressResponse response = JsonUtility.FromJson<SaveProgressResponse>(request.downloadHandler.text);
                        if (response != null && response.user != null)
                        {
                            if (!_hasQueuedSave)
                            {
                                CurrentUser = response.user;
                            }
                            GameEvents.RaiseProgressSaved(CurrentUser);
                        }
                    }
                }
            }
            while (_hasQueuedSave);

            _isSaving = false;
        }

        private UnityWebRequest CreateJsonRequest(string url, string method, string jsonBody)
        {
            var request = new UnityWebRequest(url, method);
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = requestTimeoutSeconds;
            return request;
        }

        private static string ParseErrorMessage(UnityWebRequest request)
        {
            string body = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
            if (!string.IsNullOrEmpty(body))
            {
                try
                {
                    ApiErrorResponse err = JsonUtility.FromJson<ApiErrorResponse>(body);
                    if (err != null && !string.IsNullOrEmpty(err.message))
                    {
                        return err.message;
                    }
                }
                catch
                {
                }
            }

            return string.IsNullOrEmpty(request.error)
                ? "Cannot connect to server."
                : $"Network error: {request.error}";
        }
    }
}
