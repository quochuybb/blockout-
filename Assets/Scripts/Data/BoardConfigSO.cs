using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlockOut.Data
{
    [Serializable]
    public struct ColorPaletteEntry
    {
        public BlockColor blockColor;
        public Color displayColor;
        public Material material; // Dùng nếu render 3D / MeshRenderer
    }

    [CreateAssetMenu(fileName = "BoardConfig_Default", menuName = "BlockOut/Board Config", order = 2)]
    public class BoardConfigSO : ScriptableObject
    {
        [Min(0.1f)] public float cellSize = 1f;
        [Min(0f)] public float cellSpacing = 0.05f;
        [Min(1f)] public float dragMoveSpeed = 35f;

        public GameObject cellTilePrefab;
        public GameObject wallPrefab;
        public GameObject exitGatePrefab;
        public GameObject obstaclePrefab;
        public GameObject bridgeCellPrefab;

        public List<ColorPaletteEntry> colorPalette = new List<ColorPaletteEntry>();

        public float StepSize => cellSize + cellSpacing;

        public Vector3 GridToWorld(Vector2Int gridPos, int rows, int cols)
        {
            float originX = -(cols - 1) * StepSize * 0.5f;
            float originY = -(rows - 1) * StepSize * 0.5f;
            return new Vector3(
                originX + gridPos.x * StepSize,
                originY + gridPos.y * StepSize,
                0f
            );
        }

        public Vector2Int WorldToGrid(Vector3 worldPos, int rows, int cols)
        {
            float originX = -(cols - 1) * StepSize * 0.5f;
            float originY = -(rows - 1) * StepSize * 0.5f;
            int col = Mathf.RoundToInt((worldPos.x - originX) / StepSize);
            int row = Mathf.RoundToInt((worldPos.y - originY) / StepSize);
            return new Vector2Int(col, row);
        }

        public Color GetColor(BlockColor targetColor)
        {
            for (int i = 0; i < colorPalette.Count; i++)
            {
                if (colorPalette[i].blockColor == targetColor)
                    return colorPalette[i].displayColor;
            }
            return Color.white;
        }
    }
}