using System.Collections.Generic;
using UnityEngine;

namespace BlockOut.Data
{
    [CreateAssetMenu(fileName = "BlockShape_New", menuName = "BlockOut/Block Shape", order = 1)]
    public class BlockShapeSO : ScriptableObject
    {
        public string shapeName;

        public List<Vector2Int> localCells = new List<Vector2Int> { Vector2Int.zero };

        public GameObject customPrefab;
        public List<Vector2Int> GetOccupiedCells(Vector2Int anchor)
        {
            var result = new List<Vector2Int>(localCells.Count);
            for (int i = 0; i < localCells.Count; i++)
            {
                result.Add(anchor + localCells[i]);
            }
            return result;
        }
        public List<Vector2Int> GetOuterEdgeCells(Vector2Int anchor, WallDirection wall)
        {
            var occupied = GetOccupiedCells(anchor);
            var edgeCells = new List<Vector2Int>();

            Vector2Int outwardDir = wall switch
            {
                WallDirection.Top => Vector2Int.up,
                WallDirection.Bottom => Vector2Int.down,
                WallDirection.Left => Vector2Int.left,
                WallDirection.Right => Vector2Int.right,
                _ => Vector2Int.zero
            };

            var occupiedSet = new HashSet<Vector2Int>(occupied);
            foreach (var cell in occupied)
            {
                if (!occupiedSet.Contains(cell + outwardDir))
                {
                    edgeCells.Add(cell);
                }
            }

            return edgeCells;
        }

        private void OnValidate()
        {
            if (localCells == null || localCells.Count == 0)
            {
                localCells = new List<Vector2Int> { Vector2Int.zero };
                return;
            }

            var unique = new HashSet<Vector2Int>();
            for (int i = localCells.Count - 1; i >= 0; i--)
            {
                if (!unique.Add(localCells[i]))
                {
                    localCells.RemoveAt(i);
                }
            }
        }
    }
}
