using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using BlockOut.Data;
using BlockOut.Gameplay;

namespace BlockOut.EditorTools
{
    [CustomEditor(typeof(LevelDataSO))]
    public class LevelDataSOEditor : Editor
    {
        private enum PaintTool
        {
            VoidCell,
            BlockedCell,
            ExitGate,
            PlaceBlock,
            LockBlock,
            MoveOrErase
        }

        private PaintTool _activeTool = PaintTool.VoidCell;
        private BlockColor _selectedColor = BlockColor.Red;
        private int _gateLength = 1;
        private int _blockUnlockCount = 0;
        private int _toolLockCount = 1;
        private BlockShapeSO _selectedShape;

        private readonly List<BlockShapeSO> _availableShapes = new List<BlockShapeSO>();
        private bool _isPaintingDrag;
        private bool _paintEraseMode;
        private Vector2Int _lastPaintedCell = new Vector2Int(-999, -999);

        private int _draggingBlockIndex = -1;
        private Vector2Int _dragGrabOffset;
        private Vector2Int _dragStartAnchor;
        private bool _didMoveDraggedBlock;

        private SolveResult _lastSolveResult;
        private bool _showRawLists;

        private void OnEnable()
        {
            RefreshAvailableShapes();
        }

        private void RefreshAvailableShapes()
        {
            _availableShapes.Clear();
            string[] guids = AssetDatabase.FindAssets("t:BlockShapeSO");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                BlockShapeSO shape = AssetDatabase.LoadAssetAtPath<BlockShapeSO>(path);
                if (shape != null)
                {
                    _availableShapes.Add(shape);
                }
            }
            _availableShapes.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            if (_selectedShape == null && _availableShapes.Count > 0)
            {
                _selectedShape = _availableShapes[0];
            }
        }

        public override void OnInspectorGUI()
        {
            LevelDataSO level = (LevelDataSO)target;
            serializedObject.Update();

            DrawHeaderSettings(level);
            EditorGUILayout.Space(8f);
            DrawToolPalette(level);
            EditorGUILayout.Space(6f);
            DrawInteractiveBoard(level);
            EditorGUILayout.Space(6f);
            DrawQuickActionsAndValidation(level);
            EditorGUILayout.Space(6f);
            DrawBlocksSummary(level);
            EditorGUILayout.Space(4f);
            DrawRawDataFoldout();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawHeaderSettings(LevelDataSO level)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Level Settings", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            int nextLevelNum = EditorGUILayout.IntField("Level Number", level.levelNumber);
            BoardConfigSO nextBoardConfig = (BoardConfigSO)EditorGUILayout.ObjectField("Board Config", level.boardConfig, typeof(BoardConfigSO), false);

            EditorGUILayout.BeginHorizontal();
            int nextCols = EditorGUILayout.IntSlider("Width (Cols)", level.cols, 3, 12);
            int nextRows = EditorGUILayout.IntSlider("Height (Rows)", level.rows, 3, 12);
            EditorGUILayout.EndHorizontal();

            float nextTimeLimit = EditorGUILayout.FloatField("Time Limit (s)", level.timeLimit);
            int nextMaxMoves = EditorGUILayout.IntField("Max Moves (0 = Unlimited)", level.maxMoves);
            int nextRewardCoins = EditorGUILayout.IntField("Reward Coins", level.rewardCoins);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(level, "Modify Level Settings");
                level.levelNumber = Mathf.Max(1, nextLevelNum);
                level.boardConfig = nextBoardConfig;
                bool sizeChanged = level.cols != nextCols || level.rows != nextRows;
                level.cols = Mathf.Clamp(nextCols, 3, 12);
                level.rows = Mathf.Clamp(nextRows, 3, 12);
                level.timeLimit = Mathf.Max(0f, nextTimeLimit);
                level.maxMoves = Mathf.Max(0, nextMaxMoves);
                level.rewardCoins = Mathf.Max(0, nextRewardCoins);

                if (sizeChanged)
                {
                    SanitizeOutOfBounds(level);
                }

                EditorUtility.SetDirty(level);
                _lastSolveResult = null;
            }

            if (level.boardConfig == null)
            {
                if (GUILayout.Button("Auto-Assign Default BoardConfigSO"))
                {
                    string[] guids = AssetDatabase.FindAssets("t:BoardConfigSO");
                    if (guids.Length > 0)
                    {
                        Undo.RecordObject(level, "Assign BoardConfigSO");
                        level.boardConfig = AssetDatabase.LoadAssetAtPath<BoardConfigSO>(AssetDatabase.GUIDToAssetPath(guids[0]));
                        EditorUtility.SetDirty(level);
                    }
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawToolPalette(LevelDataSO level)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Visual Map Editor", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            DrawToolTab(PaintTool.VoidCell, "Shape (Void)");
            DrawToolTab(PaintTool.BlockedCell, "Obstacle");
            DrawToolTab(PaintTool.ExitGate, "Exit Gate");
            DrawToolTab(PaintTool.PlaceBlock, "Place Block");
            DrawToolTab(PaintTool.LockBlock, "Lock (X)");
            DrawToolTab(PaintTool.MoveOrErase, "Move / Erase");
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4f);

            switch (_activeTool)
            {
                case PaintTool.VoidCell:
                    EditorGUILayout.HelpBox("Left-Click or Drag cells to cut out (Void) or restore playable board cells. Right-Click restores/clears.", MessageType.None);
                    break;

                case PaintTool.BlockedCell:
                    EditorGUILayout.HelpBox("Left-Click or Drag playable cells to toggle static obstacles (Blocked Cells). Right-Click clears.", MessageType.None);
                    break;

                case PaintTool.ExitGate:
                    DrawColorRow();
                    _gateLength = EditorGUILayout.IntSlider("Gate Length", _gateLength, 1, 4);
                    EditorGUILayout.HelpBox("Click near an outer/void edge of a boundary cell to place or remove an Exit Gate. Right-Click removes.", MessageType.None);
                    break;

                case PaintTool.PlaceBlock:
                    DrawColorRow();
                    _blockUnlockCount = Mathf.Max(0, EditorGUILayout.IntField("Unlock Count (0 = Unlocked)", _blockUnlockCount));
                    DrawShapePicker();
                    EditorGUILayout.HelpBox("Click an empty cell to place selected shape, drag existing blocks to move, or drag a BlockShapeSO asset directly onto the grid. Right-Click deletes.", MessageType.None);
                    break;

                case PaintTool.LockBlock:
                    _toolLockCount = EditorGUILayout.IntSlider("Lock Unlock Count", _toolLockCount, 0, 10);
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.PrefixLabel("Quick Lock");
                    for (int preset = 0; preset <= 4; preset++)
                    {
                        Color prev = GUI.backgroundColor;
                        if (_toolLockCount == preset)
                        {
                            GUI.backgroundColor = new Color(0.95f, 0.72f, 0.25f, 1f);
                        }
                        string presetLabel = preset == 0 ? "Unlock (0)" : $"X:{preset}";
                        if (GUILayout.Button(presetLabel, GUILayout.Height(20f)))
                        {
                            _toolLockCount = preset;
                        }
                        GUI.backgroundColor = prev;
                    }
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.HelpBox("Click any placed block on the grid to apply/toggle its Lock (X) count. Locked blocks display an X overlay in both the Editor and in-game until enough blocks are cleared.", MessageType.None);
                    break;

                case PaintTool.MoveOrErase:
                    EditorGUILayout.HelpBox("Drag placed blocks to reposition them. Right-Click any cell to remove block / gate / obstacle / void.", MessageType.None);
                    break;
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawToolTab(PaintTool tool, string label)
        {
            Color prevBg = GUI.backgroundColor;
            if (_activeTool == tool)
            {
                GUI.backgroundColor = new Color(0.35f, 0.72f, 1f, 1f);
            }

            if (GUILayout.Button(label, GUILayout.Height(26f)))
            {
                _activeTool = tool;
                _draggingBlockIndex = -1;
                _isPaintingDrag = false;
            }

            GUI.backgroundColor = prevBg;
        }

        private void DrawColorRow()
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("Color");
            BlockColor[] colors = (BlockColor[])System.Enum.GetValues(typeof(BlockColor));
            for (int i = 0; i < colors.Length; i++)
            {
                BlockColor c = colors[i];
                Color prev = GUI.backgroundColor;
                Color swatch = GetDisplayColor((LevelDataSO)target, c);
                GUI.backgroundColor = _selectedColor == c ? swatch : Color.Lerp(swatch, Color.gray, 0.45f);
                string btnText = _selectedColor == c ? $"[{c}]" : c.ToString();
                if (GUILayout.Button(btnText, GUILayout.Height(22f)))
                {
                    _selectedColor = c;
                }
                GUI.backgroundColor = prev;
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawShapePicker()
        {
            EditorGUILayout.BeginHorizontal();
            _selectedShape = (BlockShapeSO)EditorGUILayout.ObjectField("Shape Asset", _selectedShape, typeof(BlockShapeSO), false);
            if (GUILayout.Button("Refresh", GUILayout.Width(64f)))
            {
                RefreshAvailableShapes();
            }
            EditorGUILayout.EndHorizontal();

            if (_availableShapes.Count > 0)
            {
                int perRow = 4;
                for (int i = 0; i < _availableShapes.Count; i += perRow)
                {
                    EditorGUILayout.BeginHorizontal();
                    for (int k = 0; k < perRow && i + k < _availableShapes.Count; k++)
                    {
                        BlockShapeSO shape = _availableShapes[i + k];
                        Color prev = GUI.backgroundColor;
                        if (_selectedShape == shape)
                        {
                            GUI.backgroundColor = new Color(0.4f, 0.85f, 0.55f, 1f);
                        }
                        string shortName = shape.name.Replace("Shape_", string.Empty);
                        if (GUILayout.Button(shortName, GUILayout.Height(20f)))
                        {
                            _selectedShape = shape;
                        }
                        GUI.backgroundColor = prev;
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }
        }

        private void DrawInteractiveBoard(LevelDataSO level)
        {
            float availWidth = Mathf.Max(260f, EditorGUIUtility.currentViewWidth - 48f);
            float margin = 20f;
            float maxGridPx = Mathf.Min(availWidth - margin * 2f, 440f);
            float cellPx = Mathf.Floor(Mathf.Clamp(maxGridPx / Mathf.Max(level.cols, level.rows), 26f, 54f));
            float gap = 3f;

            float boardWidth = level.cols * cellPx + (level.cols - 1) * gap;
            float boardHeight = level.rows * cellPx + (level.rows - 1) * gap;

            Rect containerRect = GUILayoutUtility.GetRect(availWidth, boardHeight + margin * 2f);
            float startX = containerRect.x + (containerRect.width - boardWidth) * 0.5f;
            float startY = containerRect.y + margin;
            Rect boardRect = new Rect(startX, startY, boardWidth, boardHeight);

            Event evt = Event.current;
            Vector2Int hoveredCell = ScreenPosToGrid(evt.mousePosition, boardRect, level.cols, level.rows, cellPx, gap, out Rect hoveredCellRect);
            bool insideBoard = level.IsInsideGrid(hoveredCell);

            if (evt.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(
                    new Rect(boardRect.x - 10f, boardRect.y - 10f, boardRect.width + 20f, boardRect.height + 20f),
                    new Color(0.12f, 0.13f, 0.16f, 1f));

                DrawGridCells(level, boardRect, cellPx, gap);
                DrawPlacedBlocks(level, boardRect, cellPx, gap);
                DrawExitGates(level, boardRect, cellPx, gap);

                if (insideBoard)
                {
                    DrawHoverPreview(level, hoveredCell, hoveredCellRect, boardRect, cellPx, gap, evt.mousePosition);
                }
            }

            HandleBoardEvents(level, evt, boardRect, hoveredCell, hoveredCellRect, insideBoard);

            if (insideBoard && evt.type == EventType.MouseMove)
            {
                Repaint();
            }
        }

        private Rect GetCellRect(Rect boardRect, int x, int y, int rows, float cellPx, float gap)
        {
            int visualRow = rows - 1 - y;
            float px = boardRect.x + x * (cellPx + gap);
            float py = boardRect.y + visualRow * (cellPx + gap);
            return new Rect(px, py, cellPx, cellPx);
        }

        private Vector2Int ScreenPosToGrid(Vector2 mousePos, Rect boardRect, int cols, int rows, float cellPx, float gap, out Rect cellRect)
        {
            cellRect = Rect.zero;
            if (!boardRect.Contains(mousePos))
            {
                return new Vector2Int(-1, -1);
            }

            float step = cellPx + gap;
            int x = Mathf.FloorToInt((mousePos.x - boardRect.x) / step);
            int visualRow = Mathf.FloorToInt((mousePos.y - boardRect.y) / step);
            int y = rows - 1 - visualRow;

            if (x < 0 || x >= cols || y < 0 || y >= rows)
            {
                return new Vector2Int(-1, -1);
            }

            cellRect = GetCellRect(boardRect, x, y, rows, cellPx, gap);
            return new Vector2Int(x, y);
        }

        private void DrawGridCells(LevelDataSO level, Rect boardRect, float cellPx, float gap)
        {
            GUIStyle coordStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.LowerRight,
                fontSize = 8
            };
            coordStyle.normal.textColor = new Color(1f, 1f, 1f, 0.25f);

            GUIStyle voidStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 9
            };
            voidStyle.normal.textColor = new Color(1f, 1f, 1f, 0.22f);

            for (int y = 0; y < level.rows; y++)
            {
                for (int x = 0; x < level.cols; x++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    Rect r = GetCellRect(boardRect, x, y, level.rows, cellPx, gap);

                    if (level.voidCells.Contains(cell))
                    {
                        EditorGUI.DrawRect(r, new Color(0.08f, 0.09f, 0.11f, 0.7f));
                        GUI.Label(r, "VOID", voidStyle);
                        continue;
                    }

                    if (level.blockedCells.Contains(cell))
                    {
                        EditorGUI.DrawRect(r, new Color(0.35f, 0.36f, 0.40f, 1f));
                        Handles.color = new Color(0.75f, 0.30f, 0.30f, 0.9f);
                        Handles.DrawLine(new Vector3(r.x + 5f, r.y + 5f), new Vector3(r.xMax - 5f, r.yMax - 5f));
                        Handles.DrawLine(new Vector3(r.xMax - 5f, r.y + 5f), new Vector3(r.x + 5f, r.yMax - 5f));
                        continue;
                    }

                    bool odd = ((x + y) & 1) == 1;
                    EditorGUI.DrawRect(r, odd ? new Color(0.24f, 0.26f, 0.31f, 1f) : new Color(0.27f, 0.29f, 0.35f, 1f));
                    GUI.Label(r, $"{x},{y}", coordStyle);
                }
            }
        }

        private void DrawPlacedBlocks(LevelDataSO level, Rect boardRect, float cellPx, float gap)
        {
            GUIStyle blockLabelStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11
            };
            blockLabelStyle.normal.textColor = Color.white;

            for (int i = 0; i < level.blocks.Count; i++)
            {
                BlockPlacementData block = level.blocks[i];
                if (block.shape == null)
                {
                    continue;
                }

                Color baseCol = GetDisplayColor(level, block.color);
                if (i == _draggingBlockIndex)
                {
                    baseCol.a = 0.55f;
                }

                List<Vector2Int> occupied = block.shape.GetOccupiedCells(block.anchor);
                var occupiedSet = new HashSet<Vector2Int>(occupied);

                for (int c = 0; c < occupied.Count; c++)
                {
                    Vector2Int cell = occupied[c];
                    if (!level.IsInsideGrid(cell))
                    {
                        continue;
                    }

                    Rect r = GetCellRect(boardRect, cell.x, cell.y, level.rows, cellPx, gap);
                    Rect fillRect = new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f);
                    Color cellCol = block.unlockCount > 0
                        ? Color.Lerp(baseCol, new Color(0.16f, 0.16f, 0.20f, 1f), 0.42f)
                        : baseCol;
                    EditorGUI.DrawRect(fillRect, cellCol);

                    if (occupiedSet.Contains(cell + Vector2Int.right))
                    {
                        EditorGUI.DrawRect(new Rect(r.xMax - 2f, r.y + 2f, gap + 4f, r.height - 4f), cellCol);
                    }
                    if (occupiedSet.Contains(cell + Vector2Int.up))
                    {
                        EditorGUI.DrawRect(new Rect(r.x + 2f, r.y - gap - 2f, r.width - 4f, gap + 4f), cellCol);
                    }

                    if (block.unlockCount > 0)
                    {
                        float pad = Mathf.Max(7f, cellPx * 0.22f);
                        Vector3 tl = new Vector3(r.x + pad, r.y + pad, 0f);
                        Vector3 br = new Vector3(r.xMax - pad, r.yMax - pad, 0f);
                        Vector3 tr = new Vector3(r.xMax - pad, r.y + pad, 0f);
                        Vector3 bl = new Vector3(r.x + pad, r.yMax - pad, 0f);

                        Handles.color = new Color(0.08f, 0.08f, 0.10f, 0.9f);
                        Handles.DrawAAPolyLine(5f, tl, br);
                        Handles.DrawAAPolyLine(5f, tr, bl);
                        Handles.color = new Color(1f, 1f, 1f, 0.95f);
                        Handles.DrawAAPolyLine(2.6f, tl, br);
                        Handles.DrawAAPolyLine(2.6f, tr, bl);
                    }

                    if (cell == block.anchor)
                    {
                        string text = block.unlockCount > 0 ? $"#{i + 1} (X:{block.unlockCount})" : $"#{i + 1}";
                        EditorGUI.DrawRect(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), new Color(0f, 0f, 0f, 0.22f));
                        GUI.Label(r, text, blockLabelStyle);
                    }
                }
            }
        }

        private void DrawExitGates(LevelDataSO level, Rect boardRect, float cellPx, float gap)
        {
            for (int i = 0; i < level.exits.Count; i++)
            {
                ExitGateData exit = level.exits[i];
                Color gateColor = GetDisplayColor(level, exit.color);

                for (int k = 0; k < exit.length; k++)
                {
                    Vector2Int gateCell = LevelDataSO.GetGateCell(exit, k);
                    if (!level.IsInsideGrid(gateCell))
                    {
                        continue;
                    }

                    Rect r = GetCellRect(boardRect, gateCell.x, gateCell.y, level.rows, cellPx, gap);
                    Rect bar = GetWallBarRect(r, exit.wall, 7f, 3f);

                    EditorGUI.DrawRect(new Rect(bar.x - 1f, bar.y - 1f, bar.width + 2f, bar.height + 2f), Color.white);
                    EditorGUI.DrawRect(bar, gateColor);
                }
            }
        }

        private Rect GetWallBarRect(Rect cellRect, WallDirection wall, float thickness, float outwardOffset)
        {
            return wall switch
            {
                WallDirection.Top => new Rect(cellRect.x - 1f, cellRect.y - thickness * 0.5f - outwardOffset, cellRect.width + 2f, thickness),
                WallDirection.Bottom => new Rect(cellRect.x - 1f, cellRect.yMax - thickness * 0.5f + outwardOffset, cellRect.width + 2f, thickness),
                WallDirection.Left => new Rect(cellRect.x - thickness * 0.5f - outwardOffset, cellRect.y - 1f, thickness, cellRect.height + 2f),
                WallDirection.Right => new Rect(cellRect.xMax - thickness * 0.5f + outwardOffset, cellRect.y - 1f, thickness, cellRect.height + 2f),
                _ => cellRect
            };
        }

        private void DrawHoverPreview(LevelDataSO level, Vector2Int hoveredCell, Rect hoveredCellRect, Rect boardRect, float cellPx, float gap, Vector2 mousePos)
        {
            if (_activeTool == PaintTool.ExitGate)
            {
                if (TryGetBestExposedWall(level, hoveredCell, hoveredCellRect, mousePos, out WallDirection wall))
                {
                    Color previewCol = GetDisplayColor(level, _selectedColor);
                    previewCol.a = 0.65f;
                    ExitGateData previewExit = ResolveBestExitGate(level, hoveredCell, wall, _gateLength, _selectedColor);
                    for (int k = 0; k < previewExit.length; k++)
                    {
                        Vector2Int c = LevelDataSO.GetGateCell(previewExit, k);
                        if (!level.IsInsideGrid(c)) continue;
                        Rect r = GetCellRect(boardRect, c.x, c.y, level.rows, cellPx, gap);
                        EditorGUI.DrawRect(GetWallBarRect(r, wall, 8f, 3f), previewCol);
                    }
                }
                return;
            }

            if (_activeTool == PaintTool.LockBlock)
            {
                int hitIdx = FindBlockAtCell(level, hoveredCell);
                if (hitIdx >= 0 && level.blocks[hitIdx].shape != null)
                {
                    List<Vector2Int> cells = level.blocks[hitIdx].shape.GetOccupiedCells(level.blocks[hitIdx].anchor);
                    Color tint = new Color(1f, 0.85f, 0.25f, 0.35f);
                    for (int i = 0; i < cells.Count; i++)
                    {
                        if (!level.IsInsideGrid(cells[i])) continue;
                        Rect r = GetCellRect(boardRect, cells[i].x, cells[i].y, level.rows, cellPx, gap);
                        EditorGUI.DrawRect(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), tint);
                    }
                }
                else
                {
                    EditorGUI.DrawRect(hoveredCellRect, new Color(1f, 1f, 1f, 0.12f));
                }
                return;
            }

            BlockShapeSO previewShape = null;
            int ignoreIndex = -1;
            Vector2Int previewAnchor = hoveredCell;

            if (_draggingBlockIndex >= 0 && _draggingBlockIndex < level.blocks.Count)
            {
                previewShape = level.blocks[_draggingBlockIndex].shape;
                ignoreIndex = _draggingBlockIndex;
                previewAnchor = hoveredCell - _dragGrabOffset;
            }
            else if (DragAndDrop.objectReferences != null && DragAndDrop.objectReferences.Length > 0 && DragAndDrop.objectReferences[0] is BlockShapeSO draggedAsset)
            {
                previewShape = draggedAsset;
            }
            else if (_activeTool == PaintTool.PlaceBlock && _selectedShape != null && FindBlockAtCell(level, hoveredCell) < 0)
            {
                previewShape = _selectedShape;
            }

            if (previewShape != null)
            {
                bool canPlace = CanPlaceBlock(level, previewShape, previewAnchor, ignoreIndex);
                Color tint = canPlace ? new Color(0.25f, 0.95f, 0.45f, 0.45f) : new Color(0.95f, 0.25f, 0.25f, 0.50f);
                List<Vector2Int> cells = previewShape.GetOccupiedCells(previewAnchor);
                for (int i = 0; i < cells.Count; i++)
                {
                    if (!level.IsInsideGrid(cells[i])) continue;
                    Rect r = GetCellRect(boardRect, cells[i].x, cells[i].y, level.rows, cellPx, gap);
                    EditorGUI.DrawRect(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), tint);
                }
                return;
            }

            EditorGUI.DrawRect(hoveredCellRect, new Color(1f, 1f, 1f, 0.12f));
        }

        private void HandleBoardEvents(LevelDataSO level, Event evt, Rect boardRect, Vector2Int hoveredCell, Rect hoveredCellRect, bool insideBoard)
        {
            if (evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform)
            {
                if (insideBoard && DragAndDrop.objectReferences != null && DragAndDrop.objectReferences.Length > 0 && DragAndDrop.objectReferences[0] is BlockShapeSO draggedShape)
                {
                    bool canPlace = CanPlaceBlock(level, draggedShape, hoveredCell, -1);
                    DragAndDrop.visualMode = canPlace ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
                    if (evt.type == EventType.DragPerform && canPlace)
                    {
                        DragAndDrop.AcceptDrag();
                        Undo.RecordObject(level, "Drop Block On Grid");
                        level.blocks.Add(new BlockPlacementData
                        {
                            shape = draggedShape,
                            color = _selectedColor,
                            anchor = hoveredCell,
                            unlockCount = _blockUnlockCount
                        });
                        EditorUtility.SetDirty(level);
                        _lastSolveResult = null;
                    }
                    evt.Use();
                }
                return;
            }

            if (evt.type == EventType.MouseDown && insideBoard)
            {
                if (evt.button == 1)
                {
                    SmartEraseAtCell(level, hoveredCell);
                    evt.Use();
                    return;
                }

                if (evt.button == 0)
                {
                    HandleLeftMouseDown(level, hoveredCell, hoveredCellRect, evt.mousePosition);
                    evt.Use();
                }
                return;
            }

            if (evt.type == EventType.MouseDrag && evt.button == 0)
            {
                if (_isPaintingDrag && insideBoard && hoveredCell != _lastPaintedCell)
                {
                    ApplyDragPaint(level, hoveredCell);
                    _lastPaintedCell = hoveredCell;
                    evt.Use();
                }
                else if (_draggingBlockIndex >= 0 && insideBoard)
                {
                    Vector2Int nextAnchor = hoveredCell - _dragGrabOffset;
                    if (nextAnchor != _dragStartAnchor)
                    {
                        _didMoveDraggedBlock = true;
                    }
                    Repaint();
                    evt.Use();
                }
                return;
            }

            if (evt.type == EventType.MouseUp && evt.button == 0)
            {
                if (_draggingBlockIndex >= 0)
                {
                    if (insideBoard && _didMoveDraggedBlock && _draggingBlockIndex < level.blocks.Count)
                    {
                        Vector2Int newAnchor = hoveredCell - _dragGrabOffset;
                        BlockPlacementData moving = level.blocks[_draggingBlockIndex];
                        if (CanPlaceBlock(level, moving.shape, newAnchor, _draggingBlockIndex))
                        {
                            Undo.RecordObject(level, "Move Block");
                            moving.anchor = newAnchor;
                            level.blocks[_draggingBlockIndex] = moving;
                            EditorUtility.SetDirty(level);
                            _lastSolveResult = null;
                        }
                    }
                    _draggingBlockIndex = -1;
                    _didMoveDraggedBlock = false;
                    evt.Use();
                }

                if (_isPaintingDrag)
                {
                    _isPaintingDrag = false;
                    _lastPaintedCell = new Vector2Int(-999, -999);
                    evt.Use();
                }
            }
        }

        private void HandleLeftMouseDown(LevelDataSO level, Vector2Int cell, Rect cellRect, Vector2 mousePos)
        {
            switch (_activeTool)
            {
                case PaintTool.VoidCell:
                    _isPaintingDrag = true;
                    _paintEraseMode = level.voidCells.Contains(cell);
                    _lastPaintedCell = cell;
                    ApplyDragPaint(level, cell);
                    break;

                case PaintTool.BlockedCell:
                    _isPaintingDrag = true;
                    _paintEraseMode = level.blockedCells.Contains(cell);
                    _lastPaintedCell = cell;
                    ApplyDragPaint(level, cell);
                    break;

                case PaintTool.ExitGate:
                    ToggleExitGateAtCell(level, cell, cellRect, mousePos);
                    break;

                case PaintTool.PlaceBlock:
                {
                    int hitBlock = FindBlockAtCell(level, cell);
                    if (hitBlock >= 0)
                    {
                        _draggingBlockIndex = hitBlock;
                        _dragStartAnchor = level.blocks[hitBlock].anchor;
                        _dragGrabOffset = cell - _dragStartAnchor;
                        _didMoveDraggedBlock = false;
                    }
                    else if (_selectedShape != null && CanPlaceBlock(level, _selectedShape, cell, -1))
                    {
                        Undo.RecordObject(level, "Place Block");
                        level.blocks.Add(new BlockPlacementData
                        {
                            shape = _selectedShape,
                            color = _selectedColor,
                            anchor = cell,
                            unlockCount = _blockUnlockCount
                        });
                        EditorUtility.SetDirty(level);
                        _lastSolveResult = null;
                    }
                    break;
                }

                case PaintTool.LockBlock:
                {
                    int hitBlock = FindBlockAtCell(level, cell);
                    if (hitBlock >= 0)
                    {
                        Undo.RecordObject(level, "Toggle Block Lock");
                        BlockPlacementData b = level.blocks[hitBlock];
                        b.unlockCount = (_toolLockCount > 0 && b.unlockCount == _toolLockCount) ? 0 : _toolLockCount;
                        level.blocks[hitBlock] = b;
                        EditorUtility.SetDirty(level);
                        _lastSolveResult = null;
                    }
                    break;
                }

                case PaintTool.MoveOrErase:
                {
                    int hitBlock = FindBlockAtCell(level, cell);
                    if (hitBlock >= 0)
                    {
                        _draggingBlockIndex = hitBlock;
                        _dragStartAnchor = level.blocks[hitBlock].anchor;
                        _dragGrabOffset = cell - _dragStartAnchor;
                        _didMoveDraggedBlock = false;
                    }
                    else
                    {
                        SmartEraseAtCell(level, cell);
                    }
                    break;
                }
            }
        }

        private void ApplyDragPaint(LevelDataSO level, Vector2Int cell)
        {
            if (_activeTool == PaintTool.VoidCell)
            {
                Undo.RecordObject(level, "Paint Void Cells");
                if (_paintEraseMode)
                {
                    level.voidCells.Remove(cell);
                }
                else
                {
                    if (!level.voidCells.Contains(cell))
                    {
                        level.voidCells.Add(cell);
                    }
                    level.blockedCells.Remove(cell);
                    RemoveBlocksAtCell(level, cell);
                    RemoveExitsUsingCell(level, cell);
                }
                EditorUtility.SetDirty(level);
                _lastSolveResult = null;
            }
            else if (_activeTool == PaintTool.BlockedCell)
            {
                if (level.voidCells.Contains(cell))
                {
                    return;
                }
                Undo.RecordObject(level, "Paint Blocked Cells");
                if (_paintEraseMode)
                {
                    level.blockedCells.Remove(cell);
                }
                else
                {
                    if (!level.blockedCells.Contains(cell))
                    {
                        level.blockedCells.Add(cell);
                    }
                    RemoveBlocksAtCell(level, cell);
                    RemoveExitsUsingCell(level, cell);
                }
                EditorUtility.SetDirty(level);
                _lastSolveResult = null;
            }
        }

        private void ToggleExitGateAtCell(LevelDataSO level, Vector2Int cell, Rect cellRect, Vector2 mousePos)
        {
            if (!TryGetBestExposedWall(level, cell, cellRect, mousePos, out WallDirection wall))
            {
                return;
            }

            Undo.RecordObject(level, "Toggle Exit Gate");
            int existingIdx = FindExitAtCell(level, cell, wall);
            if (existingIdx >= 0)
            {
                level.exits.RemoveAt(existingIdx);
                EditorUtility.SetDirty(level);
                _lastSolveResult = null;
                return;
            }

            ExitGateData candidate = ResolveBestExitGate(level, cell, wall, _gateLength, _selectedColor);
            if (CanPlaceExitGate(level, candidate))
            {
                level.exits.Add(candidate);
                EditorUtility.SetDirty(level);
                _lastSolveResult = null;
            }
        }

        private void SmartEraseAtCell(LevelDataSO level, Vector2Int cell)
        {
            Undo.RecordObject(level, "Erase Cell Content");
            int hitBlock = FindBlockAtCell(level, cell);
            if (hitBlock >= 0)
            {
                level.blocks.RemoveAt(hitBlock);
                EditorUtility.SetDirty(level);
                _lastSolveResult = null;
                return;
            }

            if (RemoveExitsUsingCell(level, cell))
            {
                EditorUtility.SetDirty(level);
                _lastSolveResult = null;
                return;
            }

            if (level.blockedCells.Remove(cell))
            {
                EditorUtility.SetDirty(level);
                _lastSolveResult = null;
                return;
            }

            if (level.voidCells.Remove(cell))
            {
                EditorUtility.SetDirty(level);
                _lastSolveResult = null;
            }
        }

        private void DrawQuickActionsAndValidation(LevelDataSO level)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Full Board (Clear Void)"))
            {
                Undo.RecordObject(level, "Clear Void Cells");
                level.voidCells.Clear();
                EditorUtility.SetDirty(level);
                _lastSolveResult = null;
            }

            if (GUILayout.Button("Cut 4 Corners"))
            {
                Undo.RecordObject(level, "Cut 4 Corners");
                Vector2Int[] corners =
                {
                    new Vector2Int(0, 0),
                    new Vector2Int(level.cols - 1, 0),
                    new Vector2Int(0, level.rows - 1),
                    new Vector2Int(level.cols - 1, level.rows - 1)
                };
                for (int i = 0; i < corners.Length; i++)
                {
                    Vector2Int c = corners[i];
                    if (!level.voidCells.Contains(c))
                    {
                        level.voidCells.Add(c);
                    }
                    level.blockedCells.Remove(c);
                    RemoveBlocksAtCell(level, c);
                    RemoveExitsUsingCell(level, c);
                }
                EditorUtility.SetDirty(level);
                _lastSolveResult = null;
            }

            if (GUILayout.Button("Solve Level (BFS)"))
            {
                _lastSolveResult = LevelSolver.Solve(level, 30000);
            }
            EditorGUILayout.EndHorizontal();

            bool isValid = level.ValidateLevel(out string error);
            if (isValid)
            {
                EditorGUILayout.HelpBox($"Valid Layout · Playable: {level.cols * level.rows - level.voidCells.Count} cells · Blocks: {level.blocks.Count} · Exits: {level.exits.Count}", MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox($"Invalid Layout: {error}", MessageType.Error);
            }

            if (_lastSolveResult != null)
            {
                if (!_lastSolveResult.IsValidData)
                {
                    EditorGUILayout.HelpBox($"Solver: {_lastSolveResult.ValidationError}", MessageType.Error);
                }
                else if (_lastSolveResult.IsSolvable)
                {
                    string moveWarn = (_lastSolveResult.MaxMovesAllowed > 0 && !_lastSolveResult.WithinMaxMoves)
                        ? $" (Exceeds maxMoves={_lastSolveResult.MaxMovesAllowed}!)"
                        : string.Empty;
                    EditorGUILayout.HelpBox($"SOLVABLE in {_lastSolveResult.MinMoves} moves (Explored: {_lastSolveResult.ExploredStates} states){moveWarn}", MessageType.Info);
                }
                else
                {
                    EditorGUILayout.HelpBox($"UNSOLVABLE (Explored: {_lastSolveResult.ExploredStates} states)", MessageType.Warning);
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawBlocksSummary(LevelDataSO level)
        {
            if (level.blocks.Count == 0 && level.exits.Count == 0)
            {
                return;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"Placed Blocks ({level.blocks.Count}) & Exit Gates ({level.exits.Count})", EditorStyles.boldLabel);

            for (int i = 0; i < level.blocks.Count; i++)
            {
                BlockPlacementData b = level.blocks[i];
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"#{i + 1}", GUILayout.Width(28f));

                EditorGUI.BeginChangeCheck();
                BlockShapeSO nextShape = (BlockShapeSO)EditorGUILayout.ObjectField(b.shape, typeof(BlockShapeSO), false);
                BlockColor nextColor = (BlockColor)EditorGUILayout.EnumPopup(b.color, GUILayout.Width(72f));
                int nextUnlock = EditorGUILayout.IntField(b.unlockCount, GUILayout.Width(40f));
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(level, "Edit Block Properties");
                    b.shape = nextShape;
                    b.color = nextColor;
                    b.unlockCount = Mathf.Max(0, nextUnlock);
                    level.blocks[i] = b;
                    EditorUtility.SetDirty(level);
                    _lastSolveResult = null;
                }

                if (GUILayout.Button("X", GUILayout.Width(24f)))
                {
                    Undo.RecordObject(level, "Delete Block");
                    level.blocks.RemoveAt(i);
                    EditorUtility.SetDirty(level);
                    _lastSolveResult = null;
                    EditorGUILayout.EndHorizontal();
                    break;
                }
                EditorGUILayout.EndHorizontal();
            }

            for (int i = 0; i < level.exits.Count; i++)
            {
                ExitGateData e = level.exits[i];
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"Gate {i + 1}: {e.wall} | idx {e.startIndex} | len {e.length} | coord {e.wallCoord}", GUILayout.MinWidth(140f));
                EditorGUI.BeginChangeCheck();
                BlockColor nextColor = (BlockColor)EditorGUILayout.EnumPopup(e.color, GUILayout.Width(72f));
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(level, "Edit Gate Color");
                    e.color = nextColor;
                    level.exits[i] = e;
                    EditorUtility.SetDirty(level);
                    _lastSolveResult = null;
                }
                if (GUILayout.Button("X", GUILayout.Width(24f)))
                {
                    Undo.RecordObject(level, "Delete Exit Gate");
                    level.exits.RemoveAt(i);
                    EditorUtility.SetDirty(level);
                    _lastSolveResult = null;
                    EditorGUILayout.EndHorizontal();
                    break;
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawRawDataFoldout()
        {
            _showRawLists = EditorGUILayout.Foldout(_showRawLists, "Raw Data Lists (Advanced)");
            if (_showRawLists)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("voidCells"), true);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("blockedCells"), true);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("exits"), true);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("blocks"), true);
            }
        }

        private bool TryGetBestExposedWall(LevelDataSO level, Vector2Int cell, Rect cellRect, Vector2 mousePos, out WallDirection bestWall)
        {
            bestWall = WallDirection.Top;
            if (!level.IsInsideGrid(cell) || level.voidCells.Contains(cell) || level.blockedCells.Contains(cell))
            {
                return false;
            }

            WallDirection[] dirs = { WallDirection.Top, WallDirection.Bottom, WallDirection.Left, WallDirection.Right };
            float bestDist = float.MaxValue;
            bool found = false;

            for (int i = 0; i < dirs.Length; i++)
            {
                WallDirection w = dirs[i];
                Vector2Int outside = cell + LevelDataSO.GetOutwardDirection(w);
                bool exposed = !level.IsInsideGrid(outside) || level.voidCells.Contains(outside);
                if (!exposed)
                {
                    continue;
                }

                float dist = w switch
                {
                    WallDirection.Top => Mathf.Abs(mousePos.y - cellRect.y),
                    WallDirection.Bottom => Mathf.Abs(mousePos.y - cellRect.yMax),
                    WallDirection.Left => Mathf.Abs(mousePos.x - cellRect.x),
                    WallDirection.Right => Mathf.Abs(mousePos.x - cellRect.xMax),
                    _ => float.MaxValue
                };

                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestWall = w;
                    found = true;
                }
            }

            return found;
        }

        private ExitGateData ResolveBestExitGate(LevelDataSO level, Vector2Int clickedCell, WallDirection wall, int length, BlockColor color)
        {
            ExitGateData primary = CreateExitGate(clickedCell, wall, length, color);
            if (CanPlaceExitGate(level, primary))
            {
                return primary;
            }

            for (int shift = 1; shift < length; shift++)
            {
                ExitGateData shifted = primary;
                shifted.startIndex -= shift;
                if (shifted.startIndex >= 0 && CanPlaceExitGate(level, shifted))
                {
                    return shifted;
                }
            }

            return primary;
        }

        private ExitGateData CreateExitGate(Vector2Int startCell, WallDirection wall, int length, BlockColor color)
        {
            bool isHorizontal = wall == WallDirection.Top || wall == WallDirection.Bottom;
            return new ExitGateData
            {
                wall = wall,
                startIndex = isHorizontal ? startCell.x : startCell.y,
                length = Mathf.Max(1, length),
                wallCoord = isHorizontal ? startCell.y : startCell.x,
                color = color
            };
        }

        private bool CanPlaceExitGate(LevelDataSO level, ExitGateData exit)
        {
            Vector2Int outward = LevelDataSO.GetOutwardDirection(exit.wall);
            for (int k = 0; k < exit.length; k++)
            {
                Vector2Int c = LevelDataSO.GetGateCell(exit, k);
                if (!level.IsInsideGrid(c) || level.voidCells.Contains(c) || level.blockedCells.Contains(c))
                {
                    return false;
                }

                Vector2Int outside = c + outward;
                if (level.IsInsideGrid(outside) && !level.voidCells.Contains(outside))
                {
                    return false;
                }

                if (FindExitAtCell(level, c, exit.wall) >= 0)
                {
                    return false;
                }
            }
            return true;
        }

        private int FindExitAtCell(LevelDataSO level, Vector2Int cell, WallDirection wall)
        {
            for (int i = 0; i < level.exits.Count; i++)
            {
                ExitGateData e = level.exits[i];
                if (e.wall != wall) continue;
                for (int k = 0; k < e.length; k++)
                {
                    if (LevelDataSO.GetGateCell(e, k) == cell)
                    {
                        return i;
                    }
                }
            }
            return -1;
        }

        private bool CanPlaceBlock(LevelDataSO level, BlockShapeSO shape, Vector2Int anchor, int ignoreBlockIndex)
        {
            if (shape == null) return false;

            List<Vector2Int> cells = shape.GetOccupiedCells(anchor);
            for (int i = 0; i < cells.Count; i++)
            {
                Vector2Int c = cells[i];
                if (!level.IsInsideGrid(c) || level.voidCells.Contains(c) || level.blockedCells.Contains(c))
                {
                    return false;
                }

                int occupant = FindBlockAtCell(level, c);
                if (occupant >= 0 && occupant != ignoreBlockIndex)
                {
                    return false;
                }
            }
            return true;
        }

        private int FindBlockAtCell(LevelDataSO level, Vector2Int cell)
        {
            for (int i = 0; i < level.blocks.Count; i++)
            {
                BlockShapeSO shape = level.blocks[i].shape;
                if (shape == null) continue;
                if (shape.GetOccupiedCells(level.blocks[i].anchor).Contains(cell))
                {
                    return i;
                }
            }
            return -1;
        }

        private void RemoveBlocksAtCell(LevelDataSO level, Vector2Int cell)
        {
            for (int i = level.blocks.Count - 1; i >= 0; i--)
            {
                BlockShapeSO shape = level.blocks[i].shape;
                if (shape != null && shape.GetOccupiedCells(level.blocks[i].anchor).Contains(cell))
                {
                    level.blocks.RemoveAt(i);
                }
            }
        }

        private bool RemoveExitsUsingCell(LevelDataSO level, Vector2Int cell)
        {
            bool removedAny = false;
            for (int i = level.exits.Count - 1; i >= 0; i--)
            {
                ExitGateData e = level.exits[i];
                for (int k = 0; k < e.length; k++)
                {
                    if (LevelDataSO.GetGateCell(e, k) == cell)
                    {
                        level.exits.RemoveAt(i);
                        removedAny = true;
                        break;
                    }
                }
            }
            return removedAny;
        }

        private void SanitizeOutOfBounds(LevelDataSO level)
        {
            for (int i = level.voidCells.Count - 1; i >= 0; i--)
            {
                if (!level.IsInsideGrid(level.voidCells[i]))
                {
                    level.voidCells.RemoveAt(i);
                }
            }

            for (int i = level.blockedCells.Count - 1; i >= 0; i--)
            {
                if (!level.IsInsideGrid(level.blockedCells[i]))
                {
                    level.blockedCells.RemoveAt(i);
                }
            }

            for (int i = level.blocks.Count - 1; i >= 0; i--)
            {
                BlockShapeSO shape = level.blocks[i].shape;
                if (shape == null) continue;
                List<Vector2Int> cells = shape.GetOccupiedCells(level.blocks[i].anchor);
                for (int k = 0; k < cells.Count; k++)
                {
                    if (!level.IsInsideGrid(cells[k]))
                    {
                        level.blocks.RemoveAt(i);
                        break;
                    }
                }
            }

            for (int i = level.exits.Count - 1; i >= 0; i--)
            {
                if (!CanPlaceExitGate(level, level.exits[i]))
                {
                    level.exits.RemoveAt(i);
                }
            }
        }

        private Color GetDisplayColor(LevelDataSO level, BlockColor color)
        {
            if (level != null && level.boardConfig != null)
            {
                Color cfgCol = level.boardConfig.GetColor(color);
                if (cfgCol != Color.white)
                {
                    return cfgCol;
                }
            }

            return color switch
            {
                BlockColor.Red => new Color(0.90f, 0.25f, 0.25f, 1f),
                BlockColor.Blue => new Color(0.22f, 0.55f, 0.95f, 1f),
                BlockColor.Green => new Color(0.22f, 0.78f, 0.38f, 1f),
                BlockColor.Yellow => new Color(0.95f, 0.80f, 0.18f, 1f),
                BlockColor.Purple => new Color(0.68f, 0.32f, 0.88f, 1f),
                BlockColor.Orange => new Color(0.96f, 0.52f, 0.16f, 1f),
                _ => Color.white
            };
        }
    }
}
