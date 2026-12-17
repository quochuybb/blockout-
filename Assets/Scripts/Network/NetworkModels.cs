using System;
using System.Collections.Generic;

namespace BlockOut.Network
{
    [Serializable]
    public class AuthRequest
    {
        public string username;
        public string password;
    }

    [Serializable]
    public class InventoryEntry
    {
        public string itemId;
        public int count;
    }

    [Serializable]
    public class PlayerInventorySaveData
    {
        public List<InventoryEntry> items = new List<InventoryEntry>();
    }

    [Serializable]
    public class UserProgressData
    {
        public int id;
        public string username;
        public int current_level;
        public int highest_level;
        public int coins;
        public int mmr;
        public int wins;
        public int losses;
        public string progress_data;
    }

    [Serializable]
    public class AuthResponse
    {
        public string message;
        public string token;
        public UserProgressData user;
    }

    [Serializable]
    public class SaveProgressRequest
    {
        public int current_level;
        public int coins;
        public string progress_data;
    }

    [Serializable]
    public class SaveProgressResponse
    {
        public string message;
        public UserProgressData user;
    }

    [Serializable]
    public class ApiErrorResponse
    {
        public string message;
    }

    [Serializable]
    public class LeaderboardEntry
    {
        public int rank;
        public string username;
        public int mmr;
        public int wins;
        public int losses;
        public int highest_level;
    }

    [Serializable]
    public class LeaderboardResponse
    {
        public List<LeaderboardEntry> leaderboard = new List<LeaderboardEntry>();
        public int myRank;
        public LeaderboardEntry myStats;
    }

    // --- WebSocket Ranked Messages ---

    [Serializable]
    public class WsBaseMessage
    {
        public string type;
        public string message;
    }

    [Serializable]
    public class WsFindMatchRequest
    {
        public string type = "find_match";
        public int[] availableLevelNumbers;
    }

    [Serializable]
    public class WsSimpleTypeRequest
    {
        public string type;
        public string roomId;
    }

    [Serializable]
    public class WsLevelClearedRequest
    {
        public string type = "level_cleared";
        public string roomId;
        public int stageIndex;
    }

    [Serializable]
    public class WsSearchingMessage
    {
        public string type;
        public int waitSeconds;
    }

    [Serializable]
    public class WsMatchFoundMessage
    {
        public string type;
        public string roomId;
        public string opponentName;
        public int opponentMmr;
        public bool isBot;
        public int[] maps;
        public int totalMaps;
    }

    [Serializable]
    public class WsOpponentProgressMessage
    {
        public string type;
        public string roomId;
        public int opponentCleared;
        public int totalMaps;
    }

    [Serializable]
    public class WsMatchFinishedMessage
    {
        public string type;
        public string roomId;
        public bool won;
        public string reason;
        public int mmrDelta;
        public int newMmr;
        public int rewardCoins;
        public int newCoins;
        public int yourCleared;
        public int opponentCleared;
    }
}
