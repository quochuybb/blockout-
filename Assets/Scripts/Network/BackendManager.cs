using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using BlockOut.Core;

namespace BlockOut.Network
{
    /// <summary>
    /// Handles HTTP communication with BE_BlockOut (login, register, progress sync, leaderboard).
    /// Automatically uses localhost in Editor and 10.0.2.2 on Android Emulator unless overridden.
    /// </summary>
    public class BackendManager : MonoBehaviour
    {
        [Header("Server Configuration")]
        [SerializeField] private string editorBaseUrl = "http://localhost:3001";
        [Tooltip("10.0.2.2 points to host PC localhost from Android Studio Emulator.")]
        [SerializeField] private string androidBaseUrl = "http://10.0.2.2:3001";
        [SerializeField] private int requestTimeoutSeconds = 10;

        private string _authToken;
        private bool _isAuthRequestRunning;
        private bool _isSaving;
        private bool _hasQueuedSave;

        public UserProgressData CurrentUser { get; private set; }
        public string AuthToken => _authToken;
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
            GameEvents.OnSaveProgressRequested += HandleSaveProgressRequested;
            GameEvents.OnOpenRankingRequested += HandleOpenRankingRequested;
            GameEvents.OnLogoutRequested += HandleLogoutRequested;
        }

        private void OnDisable()
        {
            GameEvents.OnLoginRequested -= HandleLoginRequested;
            GameEvents.OnRegisterRequested -= HandleRegisterRequested;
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
            StartCoroutine(AuthRoutine("/api/auth/login", username, password));
        }

        private void HandleRegisterRequested(string username, string password)
        {
            if (_isAuthRequestRunning)
            {
                return;
            }
            StartCoroutine(AuthRoutine("/api/auth/register", username, password));
        }

        private void HandleOpenRankingRequested()
        {
            if (!IsLoggedIn)
            {
                GameEvents.RaiseRankedError("Please log in first.");
                return;
            }
            StartCoroutine(FetchLeaderboardRoutine());
        }

        private void HandleSaveProgressRequested(SaveProgressPayload payload)
        {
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
                        GameEvents.RaiseProgressSaveFailed(errorMsg);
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
                    // Fall back to UnityWebRequest error string
                }
            }

            return string.IsNullOrEmpty(request.error)
                ? "Cannot connect to server."
                : $"Network error: {request.error}";
        }
    }
}
