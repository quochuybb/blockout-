using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlockOut.Data
{
    [Serializable]
    public struct ExitGateData
    {
        [Tooltip("Hướng tường đặt cổng thoát")]
        public WallDirection wall;

        [Tooltip("Tọa độ bắt đầu dọc theo cạnh (X nếu Top/Bottom, Y nếu Left/Right)")]
        [Min(0)] public int startIndex;

        [Tooltip("Độ rộng cổng (số ô)")]
        [Min(1)] public int length;

        [Tooltip("Tọa độ hàng (Y nếu Top/Bottom) hoặc cột (X nếu Left/Right) của ô bàn cờ sát cổng")]
        [Min(0)] public int wallCoord;

        [Tooltip("Màu của cổng thoát")]
        public BlockColor color;
    }

    [Serializable]
    public struct BlockPlacementData
    {
        public BlockShapeSO shape;
        public BlockColor color;

        public Vector2Int anchor;

        [Min(0)] public int unlockCount;
    }

    [CreateAssetMenu(fileName = "Level_01", menuName = "BlockOut/Level Data", order = 3)]
    public class LevelDataSO : ScriptableObject
    {
        [Min(1)] public int levelNumber = 1;
        public BoardConfigSO boardConfig;

        [Range(3, 12)] public int rows = 6;
        [Range(3, 12)] public int cols = 6;

        [Min(0f)] public float timeLimit = 60f;

        [Min(0)] public int maxMoves = 0;

        [Min(0)] public int rewardCoins = 50;

        public List<Vector2Int> voidCells = new List<Vector2Int>();

        public List<Vector2Int> blockedCells = new List<Vector2Int>();

        public List<ExitGateData> exits = new List<ExitGateData>();
        public List<BlockPlacementData> blocks = new List<BlockPlacementData>();

        public static Vector2Int GetOutwardDirection(WallDirection wall) => wall switch
        {
            WallDirection.Top => Vector2Int.up,
            WallDirection.Bottom => Vector2Int.down,
            WallDirection.Left => Vector2Int.left,
            WallDirection.Right => Vector2Int.right,
            _ => Vector2Int.zero
        };

        public static Vector2Int GetGateCell(ExitGateData exit, int offset)
        {
            bool isHorizontal = exit.wall == WallDirection.Top || exit.wall == WallDirection.Bottom;
            return isHorizontal
                ? new Vector2Int(exit.startIndex + offset, exit.wallCoord)
                : new Vector2Int(exit.wallCoord, exit.startIndex + offset);
        }

        public bool IsInsideGrid(Vector2Int cell)
        {
            return cell.x >= 0 && cell.x < cols && cell.y >= 0 && cell.y < rows;
        }

        public bool IsPlayableCell(Vector2Int cell)
        {
            return IsInsideGrid(cell) && !voidCells.Contains(cell);
        }

        public HashSet<Vector2Int> GetUnplayableCells()
        {
            var result = new HashSet<Vector2Int>(voidCells);
            result.UnionWith(blockedCells);
            return result;
        }

        public bool ValidateLevel(out string errorMessage)
        {
            var voidSet = new HashSet<Vector2Int>();
            foreach (var cell in voidCells)
            {
                if (!IsInsideGrid(cell))
                {
                    errorMessage = $"Ô khuyết {cell} nằm ngoài khung {cols}x{rows}.";
                    return false;
                }
                if (!voidSet.Add(cell))
                {
                    errorMessage = $"Ô khuyết {cell} bị nhập trùng.";
                    return false;
                }
            }

            var occupied = new HashSet<Vector2Int>(voidSet);
            var blockedSet = new HashSet<Vector2Int>();
            foreach (var cell in blockedCells)
            {
                if (!IsInsideGrid(cell))
                {
                    errorMessage = $"Ô chướng ngại vật {cell} nằm ngoài khung {cols}x{rows}.";
                    return false;
                }
                if (!occupied.Add(cell))
                {
                    errorMessage = $"Ô chướng ngại vật {cell} bị trùng hoặc đè lên voidCells.";
                    return false;
                }
                blockedSet.Add(cell);
            }

            for (int i = 0; i < blocks.Count; i++)
            {
                var block = blocks[i];
                if (block.shape == null)
                {
                    errorMessage = $"Block thứ {i} chưa gán BlockShapeSO.";
                    return false;
                }

                foreach (var cell in block.shape.GetOccupiedCells(block.anchor))
                {
                    if (!IsInsideGrid(cell))
                    {
                        errorMessage = $"Block {i} ({block.shape.name}) có ô {cell} tràn ngoài khung.";
                        return false;
                    }
                    if (!occupied.Add(cell))
                    {
                        errorMessage = $"Block {i} ({block.shape.name}) đè lên ô khuyết, vật cản hoặc block khác tại {cell}.";
                        return false;
                    }
                }
            }

            var usedGateEdges = new HashSet<(WallDirection wall, Vector2Int cell)>();
            for (int i = 0; i < exits.Count; i++)
            {
                var exit = exits[i];
                if (exit.startIndex < 0 || exit.length < 1 || exit.wallCoord < 0)
                {
                    errorMessage = $"Cổng {i} ({exit.wall}) có thông số âm hoặc độ rộng nhỏ hơn 1.";
                    return false;
                }

                Vector2Int outward = GetOutwardDirection(exit.wall);
                for (int k = 0; k < exit.length; k++)
                {
                    Vector2Int gateCell = GetGateCell(exit, k);
                    if (!IsInsideGrid(gateCell) || voidSet.Contains(gateCell) || blockedSet.Contains(gateCell))
                    {
                        errorMessage = $"Cổng {i} ({exit.wall}) tại {gateCell} không phải ô chơi hợp lệ.";
                        return false;
                    }

                    Vector2Int outsideCell = gateCell + outward;
                    if (IsInsideGrid(outsideCell) && !voidSet.Contains(outsideCell))
                    {
                        errorMessage = $"Cổng {i} ({exit.wall}) tại {gateCell} bị chặn phía trước bởi ô {outsideCell}.";
                        return false;
                    }

                    if (!usedGateEdges.Add((exit.wall, gateCell)))
                    {
                        errorMessage = $"Cổng {i} ({exit.wall}) bị chồng lên một cổng khác tại ô {gateCell}.";
                        return false;
                    }
                }
            }

            errorMessage = string.Empty;
            return true;
        }

        private void OnValidate()
        {
            if (!ValidateLevel(out string error))
            {
                Debug.LogWarning($"[LevelDataSO - {name}] Lỗi dữ liệu màn chơi: {error}", this);
            }
        }
    }
}
