using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using BlockOut.Core;
using BlockOut.Managers;

namespace BlockOut.Network
{
    /// <summary>
    /// Thread-safe WebSocket client for 1v1 5-map ranked races on BE_BlockOut (/ws).
    /// Receives packets on background tasks and dispatches them safely on Unity's main thread.
    /// </summary>
    public class RankedMatchManager : MonoBehaviour
    {
        [SerializeField] private BackendManager backendManager;
        [SerializeField] private GameManager gameManager;

        private readonly ConcurrentQueue<string> _incomingMessages = new ConcurrentQueue<string>();
        private readonly ConcurrentQueue<string> _incomingErrors = new ConcurrentQueue<string>();

        private ClientWebSocket _socket;
        private CancellationTokenSource _cts;
        private string _activeRoomId;
        private bool _isConnecting;

        private void Awake()
        {
            if (backendManager == null)
            {
                backendManager = FindFirstObjectByType<BackendManager>(FindObjectsInactive.Include);
            }

            if (gameManager == null)
            {
                gameManager = FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnFindRankedMatchRequested += HandleFindMatchRequested;
            GameEvents.OnCancelRankedMatchRequested += HandleCancelMatchRequested;
            GameEvents.OnLogoutRequested += CloseSocket;
        }

        private void OnDisable()
        {
            GameEvents.OnFindRankedMatchRequested -= HandleFindMatchRequested;
            GameEvents.OnCancelRankedMatchRequested -= HandleCancelMatchRequested;
            GameEvents.OnLogoutRequested -= CloseSocket;
        }

        private void OnDestroy()
        {
            CloseSocket();
        }

        private void Update()
        {
            while (_incomingMessages.TryDequeue(out string rawJson))
            {
                ProcessServerMessage(rawJson);
            }

            while (_incomingErrors.TryDequeue(out string errorMsg))
            {
                GameEvents.RaiseRankedError(errorMsg);
            }
        }

        public void ReportStageCleared(int stageIndex)
        {
            if (string.IsNullOrEmpty(_activeRoomId))
            {
                return;
            }

            string payload = JsonUtility.ToJson(new WsLevelClearedRequest
            {
                roomId = _activeRoomId,
                stageIndex = stageIndex
            });
            _ = SendJsonAsync(payload);
        }

        public void ForfeitActiveMatch()
        {
            if (string.IsNullOrEmpty(_activeRoomId))
            {
                return;
            }

            string payload = JsonUtility.ToJson(new WsSimpleTypeRequest
            {
                type = "forfeit",
                roomId = _activeRoomId
            });
            _ = SendJsonAsync(payload);
            _activeRoomId = null;
        }

        private void HandleFindMatchRequested()
        {
            if (_isConnecting)
            {
                return;
            }

            if (backendManager == null || !backendManager.IsLoggedIn)
            {
                GameEvents.RaiseRankedError("Please log in to play Ranked.");
                return;
            }

            _ = ConnectAndFindMatchAsync();
        }

        private void HandleCancelMatchRequested()
        {
            if (_socket != null && _socket.State == WebSocketState.Open)
            {
                string payload = JsonUtility.ToJson(new WsSimpleTypeRequest { type = "cancel_match" });
                _ = SendJsonAsync(payload);
            }
            CloseSocket();
        }

        private async Task ConnectAndFindMatchAsync()
        {
            _isConnecting = true;
            try
            {
                if (_socket == null || _socket.State != WebSocketState.Open)
                {
                    CloseSocket();
                    _cts = new CancellationTokenSource();
                    _socket = new ClientWebSocket();

                    string url = $"{backendManager.WebSocketUrl}?token={Uri.EscapeDataString(backendManager.AuthToken)}";
                    await _socket.ConnectAsync(new Uri(url), _cts.Token);
                    _ = Task.Run(() => ReceiveLoopAsync(_socket, _cts.Token));
                }

                int[] levelNumbers = gameManager != null ? gameManager.GetAvailableLevelNumbers() : new[] { 1, 2, 3, 4, 5 };
                string requestJson = JsonUtility.ToJson(new WsFindMatchRequest
                {
                    availableLevelNumbers = levelNumbers
                });
                await SendJsonAsync(requestJson);
            }
            catch (Exception ex)
            {
                _incomingErrors.Enqueue($"Ranked connection failed: {ex.Message}");
                CloseSocket();
            }
            finally
            {
                _isConnecting = false;
            }
        }

        private async Task SendJsonAsync(string json)
        {
            if (_socket == null || _socket.State != WebSocketState.Open || _cts == null)
            {
                return;
            }

            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                await _socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts.Token);
            }
            catch (Exception ex)
            {
                _incomingErrors.Enqueue($"Send error: {ex.Message}");
            }
        }

        private async Task ReceiveLoopAsync(ClientWebSocket socket, CancellationToken token)
        {
            var buffer = new byte[4096];

            try
            {
                while (socket.State == WebSocketState.Open && !token.IsCancellationRequested)
                {
                    using (var ms = new MemoryStream())
                    {
                        WebSocketReceiveResult result;
                        do
                        {
                            result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                            if (result.MessageType == WebSocketMessageType.Close)
                            {
                                return;
                            }
                            ms.Write(buffer, 0, result.Count);
                        }
                        while (!result.EndOfMessage);

                        string message = Encoding.UTF8.GetString(ms.ToArray());
                        _incomingMessages.Enqueue(message);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Normal shutdown
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    _incomingErrors.Enqueue($"Disconnected from ranked server: {ex.Message}");
                }
            }
        }

        private void ProcessServerMessage(string rawJson)
        {
            WsBaseMessage baseMsg = JsonUtility.FromJson<WsBaseMessage>(rawJson);
            if (baseMsg == null || string.IsNullOrEmpty(baseMsg.type))
            {
                return;
            }

            switch (baseMsg.type)
            {
                case "searching":
                    WsSearchingMessage searching = JsonUtility.FromJson<WsSearchingMessage>(rawJson);
                    GameEvents.RaiseRankedSearching(searching != null ? searching.waitSeconds : 10);
                    break;

                case "match_found":
                    WsMatchFoundMessage found = JsonUtility.FromJson<WsMatchFoundMessage>(rawJson);
                    if (found != null)
                    {
                        _activeRoomId = found.roomId;
                        GameEvents.RaiseRankedMatchFound(found);
                    }
                    break;

                case "opponent_progress":
                    WsOpponentProgressMessage opp = JsonUtility.FromJson<WsOpponentProgressMessage>(rawJson);
                    if (opp != null)
                    {
                        GameEvents.RaiseRankedOpponentProgress(opp.opponentCleared, opp.totalMaps);
                    }
                    break;

                case "match_finished":
                    WsMatchFinishedMessage finished = JsonUtility.FromJson<WsMatchFinishedMessage>(rawJson);
                    _activeRoomId = null;
                    if (finished != null)
                    {
                        GameEvents.RaiseRankedMatchFinished(finished);
                    }
                    break;

                case "error":
                    GameEvents.RaiseRankedError(string.IsNullOrEmpty(baseMsg.message) ? "Ranked server error." : baseMsg.message);
                    break;
            }
        }

        private void CloseSocket()
        {
            _activeRoomId = null;

            if (_cts != null)
            {
                try { _cts.Cancel(); } catch { }
                _cts.Dispose();
                _cts = null;
            }

            if (_socket != null)
            {
                try { _socket.Dispose(); } catch { }
                _socket = null;
            }
        }
    }
}
