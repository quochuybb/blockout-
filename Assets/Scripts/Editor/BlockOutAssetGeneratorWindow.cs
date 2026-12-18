using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using BlockOut.Data;
using BlockOut.Gameplay;
using BlockOut.InputSystem;
using BlockOut.Managers;
using BlockOut.Network;
using BlockOut.UI;

namespace BlockOut.EditorTools
{
    public class BlockOutAssetGeneratorWindow : EditorWindow
    {
        private string _rootFolder = "Assets/ScriptObjects";
        private bool _overwriteExisting = false;

        private string _shapeName = "Shape_Custom";
        private readonly bool[,] _shapeGrid = new bool[4, 4];

        private string _configName = "BoardConfig_Default";
        private float _cellSize = 1f;
        private float _cellSpacing = 0.05f;
        private float _dragMoveSpeed = 35f;

        private int _levelNumber = 1;
        private int _rows = 6;
        private int _cols = 6;
        private float _timeLimit = 60f;
        private int _maxMoves = 0;
        private BoardConfigSO _selectedBoardConfig;

        private LevelDataSO _solverTargetLevel;
        private int _solverMaxStates = 50000;
        private readonly List<SolveResult> _solverResults = new List<SolveResult>();

        private Vector2 _scrollPos;

        [MenuItem("Tools/BlockOut/ScriptableObject Generator", false, 1)]
        public static void ShowWindow()
        {
            var window = GetWindow<BlockOutAssetGeneratorWindow>("BlockOut SO Tool");
            window.minSize = new Vector2(420f, 540f);
        }

        [MenuItem("Tools/BlockOut/Generate Default Config, Shapes & 5 Levels", false, 20)]
        public static void GenerateAllFromMenu()
        {
            GenerateAllDefaults("Assets/ScriptObjects", overwrite: false);
        }

        [MenuItem("Tools/BlockOut/Validate All LevelDataSO Assets", false, 21)]
        public static void ValidateAllLevelsFromMenu()
        {
            string[] guids = AssetDatabase.FindAssets("t:LevelDataSO");
            if (guids.Length == 0)
            {
                EditorUtility.DisplayDialog("Validate Levels", "Chưa tìm thấy file LevelDataSO nào trong project.", "OK");
                return;
            }

            int errorCount = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var level = AssetDatabase.LoadAssetAtPath<LevelDataSO>(path);
                if (level != null && !level.ValidateLevel(out string error))
                {
                    errorCount++;
                    Debug.LogError($"[Validate] {path}: {error}", level);
                }
            }

            string msg = errorCount == 0
                ? $"Tất cả {guids.Length} LevelDataSO đều hợp lệ!"
                : $"Phát hiện {errorCount}/{guids.Length} màn bị lỗi. Xem Console để biết chi tiết.";
            EditorUtility.DisplayDialog("Validate Levels", msg, "OK");
        }

        [MenuItem("Tools/BlockOut/Generate 5 Default Prefabs & Link BoardConfig", false, 22)]
        public static void GeneratePrefabsFromMenu()
        {
            BoardConfigSO config = FindFirstBoardConfig();
            GenerateDefaultPrefabs(config, overwrite: false);
        }

        [MenuItem("Tools/BlockOut/Setup Scene (Managers & UI)", false, 23)]
        public static void SetupSceneFromMenu()
        {
            SetupSceneManagersAndUI();
        }

        [MenuItem("Tools/BlockOut/Solve & Verify All Levels (Bonus Tool)", false, 24)]
        public static void SolveAllLevelsFromMenu()
        {
            List<LevelDataSO> levels = LoadAllLevelsSorted();
            if (levels.Count == 0)
            {
                EditorUtility.DisplayDialog("Level Solver", "Chưa tìm thấy file LevelDataSO nào trong project.", "OK");
                return;
            }

            int solvableCount = 0;
            var summary = new System.Text.StringBuilder();

            for (int i = 0; i < levels.Count; i++)
            {
                SolveResult res = LevelSolver.Solve(levels[i]);
                if (!res.IsValidData)
                {
                    summary.AppendLine($"• {res.LevelName}: INVALID ({res.ValidationError})");
                    Debug.LogError($"[LevelSolver] {res.LevelName}: INVALID - {res.ValidationError}", levels[i]);
                    continue;
                }

                if (res.IsSolvable)
                {
                    solvableCount++;
                    string movesNote = res.MaxMovesAllowed > 0 && !res.WithinMaxMoves
                        ? $" (VƯỢT maxMoves={res.MaxMovesAllowed}!)"
                        : string.Empty;
                    summary.AppendLine($"• {res.LevelName}: SOLVABLE — tối thiểu {res.MinMoves} bước{movesNote}");

                    string stepsText = string.Join("\n   ", res.Steps);
                    Debug.Log($"[LevelSolver] {res.LevelName}: SOLVABLE in {res.MinMoves} moves ({res.ExploredStates} states)\n   {stepsText}", levels[i]);
                }
                else
                {
                    string reason = res.LimitReached ? "Vượt giới hạn duyệt trạng thái" : "Không tìm thấy lời giải";
                    summary.AppendLine($"• {res.LevelName}: UNSOLVABLE ({reason})");
                    Debug.LogWarning($"[LevelSolver] {res.LevelName}: UNSOLVABLE ({reason}, {res.ExploredStates} states)", levels[i]);
                }
            }

            summary.Insert(0, $"Kết quả: {solvableCount}/{levels.Count} màn giải được.\n\n");
            EditorUtility.DisplayDialog("BlockOut Level Solver", summary.ToString(), "OK");
        }

        [MenuItem("Tools/BlockOut/Generate 3 Default Shop Items", false, 25)]
        public static void GenerateShopItemsFromMenu()
        {
            GenerateDefaultShopItems("Assets/ScriptObjects", overwrite: false);
        }

        private void OnEnable()
        {
            _shapeGrid[0, 0] = true;
            TryAutoFindDefaultBoardConfig();
        }

        private void OnGUI()
        {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.LabelField("BlockOut ScriptableObject Generator", EditorStyles.boldLabel);
            EditorGUILayout.Space(4f);

            _rootFolder = EditorGUILayout.TextField("Root Folder", _rootFolder);
            _overwriteExisting = EditorGUILayout.Toggle("Overwrite Existing", _overwriteExisting);

            EditorGUILayout.Space(8f);
            DrawQuickGenerateSection();
            EditorGUILayout.Space(10f);
            DrawBoardConfigSection();
            EditorGUILayout.Space(10f);
            DrawBlockShapeSection();
            EditorGUILayout.Space(10f);
            DrawLevelDataSection();
            EditorGUILayout.Space(10f);
            DrawLevelSolverSection();

            EditorGUILayout.EndScrollView();
        }

        private void DrawQuickGenerateSection()
        {
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("1. Tạo nhanh toàn bộ bộ mẫu", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Tạo sẵn BoardConfig_Default (đủ 6 màu), 7 BlockShapeSO cơ bản (1x1, 2x1, 1x2, 3x1, 2x2, L, L ngược) và 5 LevelDataSO tăng dần độ khó.",
                MessageType.Info);

            if (GUILayout.Button("Generate Config + 7 Shapes + 5 Levels", GUILayout.Height(30f)))
            {
                GenerateAllDefaults(_rootFolder, _overwriteExisting);
                TryAutoFindDefaultBoardConfig();
            }

            if (GUILayout.Button("Generate 5 Prefabs & Link BoardConfig", GUILayout.Height(28f)))
            {
                TryAutoFindDefaultBoardConfig();
                GenerateDefaultPrefabs(_selectedBoardConfig, _overwriteExisting);
            }

            if (GUILayout.Button("Setup Scene (Managers & UI)", GUILayout.Height(28f)))
            {
                SetupSceneManagersAndUI();
            }

            if (GUILayout.Button("Validate All LevelDataSO"))
            {
                ValidateAllLevelsFromMenu();
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawBoardConfigSection()
        {
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("2. Tạo BoardConfigSO", EditorStyles.boldLabel);

            _configName = EditorGUILayout.TextField("Asset Name", _configName);
            _cellSize = EditorGUILayout.FloatField("Cell Size", Mathf.Max(0.1f, _cellSize));
            _cellSpacing = EditorGUILayout.FloatField("Cell Spacing", Mathf.Max(0f, _cellSpacing));
            _dragMoveSpeed = EditorGUILayout.FloatField("Drag Move Speed", Mathf.Max(1f, _dragMoveSpeed));

            if (GUILayout.Button("Create BoardConfigSO"))
            {
                string folder = CombineAssetPath(_rootFolder, "Config");
                EnsureFolderExists(folder);
                string path = CombineAssetPath(folder, $"{_configName}.asset");

                BoardConfigSO config = CreateOrLoadAsset<BoardConfigSO>(path, _overwriteExisting, out bool created);
                if (config != null)
                {
                    config.cellSize = _cellSize;
                    config.cellSpacing = _cellSpacing;
                    config.dragMoveSpeed = _dragMoveSpeed;
                    config.colorPalette = BuildDefaultColorPalette();
                    SaveAsset(config, path, created);
                    _selectedBoardConfig = config;
                }
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawBlockShapeSection()
        {
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("3. Tạo BlockShapeSO (vẽ trên lưới 4x4)", EditorStyles.boldLabel);

            _shapeName = EditorGUILayout.TextField("Shape Name", _shapeName);

            EditorGUILayout.LabelField("Chọn các ô localCells (y=0 ở hàng dưới cùng):");
            for (int y = 3; y >= 0; y--)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                for (int x = 0; x < 4; x++)
                {
                    GUI.backgroundColor = _shapeGrid[x, y] ? new Color(0.35f, 0.8f, 0.45f) : Color.white;
                    if (GUILayout.Button($"{x},{y}", GUILayout.Width(38f), GUILayout.Height(28f)))
                    {
                        _shapeGrid[x, y] = !_shapeGrid[x, y];
                    }
                }
                GUI.backgroundColor = Color.white;
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }

            if (GUILayout.Button("Create BlockShapeSO"))
            {
                var cells = new List<Vector2Int>();
                for (int y = 0; y < 4; y++)
                {
                    for (int x = 0; x < 4; x++)
                    {
                        if (_shapeGrid[x, y])
                        {
                            cells.Add(new Vector2Int(x, y));
                        }
                    }
                }

                if (cells.Count == 0)
                {
                    EditorUtility.DisplayDialog("Invalid Shape", "Hãy chọn ít nhất 1 ô trên lưới.", "OK");
                }
                else
                {
                    string folder = CombineAssetPath(_rootFolder, "Shapes");
                    EnsureFolderExists(folder);
                    string path = CombineAssetPath(folder, $"{_shapeName}.asset");

                    BlockShapeSO shape = CreateOrLoadAsset<BlockShapeSO>(path, _overwriteExisting, out bool created);
                    if (shape != null)
                    {
                        shape.shapeName = _shapeName;
                        shape.localCells = cells;
                        SaveAsset(shape, path, created);
                    }
                }
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawLevelDataSection()
        {
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("4. Tạo LevelDataSO mới", EditorStyles.boldLabel);

            _levelNumber = EditorGUILayout.IntSlider("Level Number", _levelNumber, 1, 99);
            _selectedBoardConfig = (BoardConfigSO)EditorGUILayout.ObjectField("Board Config", _selectedBoardConfig, typeof(BoardConfigSO), false);
            _rows = EditorGUILayout.IntSlider("Rows", _rows, 3, 12);
            _cols = EditorGUILayout.IntSlider("Cols", _cols, 3, 12);
            _timeLimit = EditorGUILayout.FloatField("Time Limit (s)", Mathf.Max(0f, _timeLimit));
            _maxMoves = EditorGUILayout.IntField("Max Moves (0 = unlimited)", Mathf.Max(0, _maxMoves));

            if (GUILayout.Button($"Create Level_{_levelNumber:00}.asset"))
            {
                string folder = CombineAssetPath(_rootFolder, "Levels");
                EnsureFolderExists(folder);
                string path = CombineAssetPath(folder, $"Level_{_levelNumber:00}.asset");

                LevelDataSO level = CreateOrLoadAsset<LevelDataSO>(path, _overwriteExisting, out bool created);
                if (level != null)
                {
                    level.levelNumber = _levelNumber;
                    level.boardConfig = _selectedBoardConfig;
                    level.rows = _rows;
                    level.cols = _cols;
                    level.timeLimit = _timeLimit;
                    level.maxMoves = _maxMoves;
                    SaveAsset(level, path, created);
                }
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawLevelSolverSection()
        {
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("5. Level Solver (Điểm cộng: Kiểm tra giải được & số bước tối thiểu)", EditorStyles.boldLabel);

            _solverTargetLevel = (LevelDataSO)EditorGUILayout.ObjectField("Target Level", _solverTargetLevel, typeof(LevelDataSO), false);
            _solverMaxStates = EditorGUILayout.IntSlider("Max States", _solverMaxStates, 1000, 100000);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Solve Selected Level", GUILayout.Height(26f)))
            {
                _solverResults.Clear();
                if (_solverTargetLevel != null)
                {
                    _solverResults.Add(LevelSolver.Solve(_solverTargetLevel, _solverMaxStates));
                }
            }

            if (GUILayout.Button("Solve All Levels", GUILayout.Height(26f)))
            {
                _solverResults.Clear();
                List<LevelDataSO> allLevels = LoadAllLevelsSorted();
                for (int i = 0; i < allLevels.Count; i++)
                {
                    _solverResults.Add(LevelSolver.Solve(allLevels[i], _solverMaxStates));
                }
            }
            EditorGUILayout.EndHorizontal();

            for (int i = 0; i < _solverResults.Count; i++)
            {
                SolveResult res = _solverResults[i];
                MessageType msgType = !res.IsValidData || !res.IsSolvable
                    ? MessageType.Error
                    : (res.MaxMovesAllowed > 0 && !res.WithinMaxMoves ? MessageType.Warning : MessageType.Info);

                string status = !res.IsValidData
                    ? $"INVALID: {res.ValidationError}"
                    : res.IsSolvable
                        ? $"SOLVABLE — Min Moves: {res.MinMoves} (States: {res.ExploredStates})"
                        : $"UNSOLVABLE (States: {res.ExploredStates})";

                EditorGUILayout.HelpBox($"{res.LevelName}: {status}", msgType);

                if (res.IsSolvable && res.Steps.Count > 0)
                {
                    EditorGUI.indentLevel++;
                    for (int s = 0; s < res.Steps.Count; s++)
                    {
                        EditorGUILayout.LabelField($"{s + 1}. {res.Steps[s]}", EditorStyles.miniLabel);
                    }
                    EditorGUI.indentLevel--;
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void TryAutoFindDefaultBoardConfig()
        {
            if (_selectedBoardConfig == null)
            {
                _selectedBoardConfig = FindFirstBoardConfig();
            }
        }

        private static void GenerateAllDefaults(string rootFolder, bool overwrite)
        {
            string configFolder = CombineAssetPath(rootFolder, "Config");
            string shapesFolder = CombineAssetPath(rootFolder, "Shapes");
            string levelsFolder = CombineAssetPath(rootFolder, "Levels");

            EnsureFolderExists(configFolder);
            EnsureFolderExists(shapesFolder);
            EnsureFolderExists(levelsFolder);

            string configPath = CombineAssetPath(configFolder, "BoardConfig_Default.asset");
            BoardConfigSO boardConfig = CreateOrLoadAsset<BoardConfigSO>(configPath, overwrite, out bool configCreated);
            if (boardConfig != null)
            {
                boardConfig.cellSize = 1f;
                boardConfig.cellSpacing = 0.05f;
                boardConfig.dragMoveSpeed = 35f;
                boardConfig.colorPalette = BuildDefaultColorPalette();
                SaveAsset(boardConfig, configPath, configCreated, selectAsset: false);
            }
            else
            {
                boardConfig = AssetDatabase.LoadAssetAtPath<BoardConfigSO>(configPath);
            }

            BlockShapeSO s1x1 = CreateShape(shapesFolder, "Shape_1x1", overwrite, new[] { new Vector2Int(0, 0) });
            BlockShapeSO s2x1 = CreateShape(shapesFolder, "Shape_2x1", overwrite, new[] { new Vector2Int(0, 0), new Vector2Int(1, 0) });
            BlockShapeSO s1x2 = CreateShape(shapesFolder, "Shape_1x2", overwrite, new[] { new Vector2Int(0, 0), new Vector2Int(0, 1) });
            BlockShapeSO s3x1 = CreateShape(shapesFolder, "Shape_3x1", overwrite, new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0) });
            BlockShapeSO s2x2 = CreateShape(shapesFolder, "Shape_2x2", overwrite, new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) });
            BlockShapeSO sL3 = CreateShape(shapesFolder, "Shape_L3", overwrite, new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1) });
            BlockShapeSO sL3Flip = CreateShape(shapesFolder, "Shape_L3_Flipped", overwrite, new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(1, 1) });

            CreateSampleLevel1(levelsFolder, boardConfig, s1x1, overwrite);
            CreateSampleLevel2(levelsFolder, boardConfig, s1x1, s2x1, s1x2, overwrite);
            CreateSampleLevel3(levelsFolder, boardConfig, s1x1, s2x1, s1x2, sL3, overwrite);
            CreateSampleLevel4(levelsFolder, boardConfig, s1x1, s2x1, s1x2, overwrite);
            CreateSampleLevel5(levelsFolder, boardConfig, s1x1, s2x1, s3x1, s2x2, sL3, sL3Flip, overwrite);

            GenerateDefaultShopItems(rootFolder, overwrite);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[BlockOutTool] Generated default ScriptableObjects under '{rootFolder}'.");
        }

        private static List<ShopItemSO> GenerateDefaultShopItems(string rootFolder, bool overwrite)
        {
            string itemsFolder = CombineAssetPath(rootFolder, "Items");
            EnsureFolderExists(itemsFolder);

            var items = new List<ShopItemSO>
            {
                CreateShopItem(itemsFolder, "Item_AddTime", "add_time", "+15s Time", "Add 15 seconds to the level timer.", 50, ItemType.AddTime, 15f, overwrite),
                CreateShopItem(itemsFolder, "Item_HintMove", "hint_move", "Auto Hint", "Solve 1 optimal move automatically.", 75, ItemType.HintMove, 1f, overwrite),
                CreateShopItem(itemsFolder, "Item_RemoveBlock", "remove_block", "Hammer", "Remove 1 block from the board immediately.", 100, ItemType.RemoveBlock, 1f, overwrite)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return items;
        }

        private static ShopItemSO CreateShopItem(
            string folder,
            string assetName,
            string itemId,
            string itemName,
            string description,
            int price,
            ItemType itemType,
            float effectValue,
            bool overwrite)
        {
            string path = CombineAssetPath(folder, $"{assetName}.asset");
            ShopItemSO item = CreateOrLoadAsset<ShopItemSO>(path, overwrite, out bool created);
            if (item != null)
            {
                item.itemId = itemId;
                item.itemName = itemName;
                item.description = description;
                item.price = price;
                item.itemType = itemType;
                item.effectValue = effectValue;
                SaveAsset(item, path, created, selectAsset: false);
                return item;
            }
            return AssetDatabase.LoadAssetAtPath<ShopItemSO>(path);
        }

        private static BlockShapeSO CreateShape(string folder, string shapeName, bool overwrite, Vector2Int[] cells)
        {
            string path = CombineAssetPath(folder, $"{shapeName}.asset");
            BlockShapeSO shape = CreateOrLoadAsset<BlockShapeSO>(path, overwrite, out bool created);
            if (shape != null)
            {
                shape.shapeName = shapeName;
                shape.localCells = new List<Vector2Int>(cells);
                SaveAsset(shape, path, created, selectAsset: false);
                return shape;
            }
            return AssetDatabase.LoadAssetAtPath<BlockShapeSO>(path);
        }

        private static void CreateSampleLevel1(string folder, BoardConfigSO config, BlockShapeSO s1x1, bool overwrite)
        {
            CreateLevelAsset(folder, 1, config, 4, 4, 60f, 0, overwrite, level =>
            {
                level.exits.Add(new ExitGateData { wall = WallDirection.Top, startIndex = 1, length = 1, wallCoord = 3, color = BlockColor.Red });
                level.exits.Add(new ExitGateData { wall = WallDirection.Bottom, startIndex = 2, length = 1, wallCoord = 0, color = BlockColor.Blue });

                level.blocks.Add(new BlockPlacementData { shape = s1x1, color = BlockColor.Red, anchor = new Vector2Int(1, 1) });
                level.blocks.Add(new BlockPlacementData { shape = s1x1, color = BlockColor.Blue, anchor = new Vector2Int(2, 2) });
            });
        }

        private static void CreateSampleLevel2(string folder, BoardConfigSO config, BlockShapeSO s1x1, BlockShapeSO s2x1, BlockShapeSO s1x2, bool overwrite)
        {
            CreateLevelAsset(folder, 2, config, 5, 5, 80f, 0, overwrite, level =>
            {
                level.exits.Add(new ExitGateData { wall = WallDirection.Top, startIndex = 1, length = 2, wallCoord = 4, color = BlockColor.Red });
                level.exits.Add(new ExitGateData { wall = WallDirection.Bottom, startIndex = 2, length = 2, wallCoord = 0, color = BlockColor.Blue });
                level.exits.Add(new ExitGateData { wall = WallDirection.Left, startIndex = 1, length = 2, wallCoord = 0, color = BlockColor.Green });
                level.exits.Add(new ExitGateData { wall = WallDirection.Right, startIndex = 2, length = 2, wallCoord = 4, color = BlockColor.Yellow });
                level.exits.Add(new ExitGateData { wall = WallDirection.Top, startIndex = 4, length = 1, wallCoord = 4, color = BlockColor.Purple });

                level.blocks.Add(new BlockPlacementData { shape = s2x1, color = BlockColor.Red, anchor = new Vector2Int(1, 1) });
                level.blocks.Add(new BlockPlacementData { shape = s2x1, color = BlockColor.Blue, anchor = new Vector2Int(2, 3) });
                level.blocks.Add(new BlockPlacementData { shape = s1x2, color = BlockColor.Green, anchor = new Vector2Int(3, 1) });
                level.blocks.Add(new BlockPlacementData { shape = s1x2, color = BlockColor.Yellow, anchor = new Vector2Int(1, 2) });
                level.blocks.Add(new BlockPlacementData { shape = s1x1, color = BlockColor.Purple, anchor = new Vector2Int(0, 4) });
            });
        }

        private static void CreateSampleLevel3(string folder, BoardConfigSO config, BlockShapeSO s1x1, BlockShapeSO s2x1, BlockShapeSO s1x2, BlockShapeSO sL3, bool overwrite)
        {
            CreateLevelAsset(folder, 3, config, 7, 7, 100f, 0, overwrite, level =>
            {
                level.voidCells.AddRange(new[]
                {
                    new Vector2Int(0, 5), new Vector2Int(6, 5),
                    new Vector2Int(0, 4), new Vector2Int(1, 4), new Vector2Int(5, 4), new Vector2Int(6, 4),
                    new Vector2Int(0, 3), new Vector2Int(1, 3), new Vector2Int(5, 3), new Vector2Int(6, 3),
                    new Vector2Int(0, 2), new Vector2Int(1, 2), new Vector2Int(5, 2), new Vector2Int(6, 2),
                    new Vector2Int(0, 1), new Vector2Int(6, 1)
                });

                level.exits.Add(new ExitGateData { wall = WallDirection.Top, startIndex = 2, length = 2, wallCoord = 6, color = BlockColor.Red });
                level.exits.Add(new ExitGateData { wall = WallDirection.Bottom, startIndex = 3, length = 2, wallCoord = 0, color = BlockColor.Blue });
                level.exits.Add(new ExitGateData { wall = WallDirection.Top, startIndex = 4, length = 2, wallCoord = 6, color = BlockColor.Green });
                level.exits.Add(new ExitGateData { wall = WallDirection.Bottom, startIndex = 1, length = 2, wallCoord = 0, color = BlockColor.Yellow });
                level.exits.Add(new ExitGateData { wall = WallDirection.Right, startIndex = 5, length = 1, wallCoord = 5, color = BlockColor.Purple });
                level.exits.Add(new ExitGateData { wall = WallDirection.Left, startIndex = 1, length = 1, wallCoord = 1, color = BlockColor.Orange });

                level.blocks.Add(new BlockPlacementData { shape = s2x1, color = BlockColor.Red, anchor = new Vector2Int(2, 2) });
                level.blocks.Add(new BlockPlacementData { shape = s1x2, color = BlockColor.Blue, anchor = new Vector2Int(3, 3) });
                level.blocks.Add(new BlockPlacementData { shape = sL3, color = BlockColor.Green, anchor = new Vector2Int(4, 1), unlockCount = 2 });
                level.blocks.Add(new BlockPlacementData { shape = s2x1, color = BlockColor.Yellow, anchor = new Vector2Int(1, 5), unlockCount = 1 });
                level.blocks.Add(new BlockPlacementData { shape = s1x1, color = BlockColor.Purple, anchor = new Vector2Int(3, 5) });
                level.blocks.Add(new BlockPlacementData { shape = s1x1, color = BlockColor.Orange, anchor = new Vector2Int(3, 1) });
            });
        }

        private static void CreateSampleLevel4(string folder, BoardConfigSO config, BlockShapeSO s1x1, BlockShapeSO s2x1, BlockShapeSO s1x2, bool overwrite)
        {
            CreateLevelAsset(folder, 4, config, 7, 7, 120f, 0, overwrite, level =>
            {
                level.voidCells.AddRange(new[]
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1),
                    new Vector2Int(5, 0), new Vector2Int(6, 0), new Vector2Int(5, 1), new Vector2Int(6, 1),
                    new Vector2Int(0, 5), new Vector2Int(1, 5), new Vector2Int(0, 6), new Vector2Int(1, 6),
                    new Vector2Int(5, 5), new Vector2Int(6, 5), new Vector2Int(5, 6), new Vector2Int(6, 6)
                });
                level.blockedCells.AddRange(new[]
                {
                    new Vector2Int(2, 4),
                    new Vector2Int(4, 2)
                });

                level.exits.Add(new ExitGateData { wall = WallDirection.Top, startIndex = 2, length = 2, wallCoord = 6, color = BlockColor.Red });
                level.exits.Add(new ExitGateData { wall = WallDirection.Bottom, startIndex = 3, length = 2, wallCoord = 0, color = BlockColor.Blue });
                level.exits.Add(new ExitGateData { wall = WallDirection.Left, startIndex = 2, length = 2, wallCoord = 0, color = BlockColor.Green });
                level.exits.Add(new ExitGateData { wall = WallDirection.Right, startIndex = 3, length = 2, wallCoord = 6, color = BlockColor.Yellow });
                level.exits.Add(new ExitGateData { wall = WallDirection.Bottom, startIndex = 5, length = 2, wallCoord = 2, color = BlockColor.Purple });
                level.exits.Add(new ExitGateData { wall = WallDirection.Top, startIndex = 0, length = 2, wallCoord = 4, color = BlockColor.Orange });

                level.blocks.Add(new BlockPlacementData { shape = s2x1, color = BlockColor.Red, anchor = new Vector2Int(2, 1), unlockCount = 2 });
                level.blocks.Add(new BlockPlacementData { shape = s1x2, color = BlockColor.Blue, anchor = new Vector2Int(3, 4), unlockCount = 1 });
                level.blocks.Add(new BlockPlacementData { shape = s1x2, color = BlockColor.Green, anchor = new Vector2Int(4, 3), unlockCount = 1 });
                level.blocks.Add(new BlockPlacementData { shape = s2x1, color = BlockColor.Yellow, anchor = new Vector2Int(1, 2) });
                level.blocks.Add(new BlockPlacementData { shape = s1x2, color = BlockColor.Purple, anchor = new Vector2Int(5, 3) });
                level.blocks.Add(new BlockPlacementData { shape = s1x1, color = BlockColor.Orange, anchor = new Vector2Int(3, 2) });
                level.blocks.Add(new BlockPlacementData { shape = s1x1, color = BlockColor.Red, anchor = new Vector2Int(4, 5), unlockCount = 4 });
            });
        }

        private static void CreateSampleLevel5(string folder, BoardConfigSO config, BlockShapeSO s1x1, BlockShapeSO s2x1, BlockShapeSO s3x1, BlockShapeSO s2x2, BlockShapeSO sL3, BlockShapeSO sL3Flip, bool overwrite)
        {
            CreateLevelAsset(folder, 5, config, 8, 8, 150f, 0, overwrite, level =>
            {
                level.voidCells.AddRange(new[]
                {
                    new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1),
                    new Vector2Int(6, 0), new Vector2Int(7, 0), new Vector2Int(7, 1),
                    new Vector2Int(0, 7), new Vector2Int(1, 7), new Vector2Int(0, 6),
                    new Vector2Int(6, 7), new Vector2Int(7, 7), new Vector2Int(7, 6)
                });
                level.blockedCells.AddRange(new[]
                {
                    new Vector2Int(2, 2),
                    new Vector2Int(5, 2),
                    new Vector2Int(2, 5),
                    new Vector2Int(5, 5)
                });

                level.exits.Add(new ExitGateData { wall = WallDirection.Top, startIndex = 2, length = 3, wallCoord = 7, color = BlockColor.Red });
                level.exits.Add(new ExitGateData { wall = WallDirection.Bottom, startIndex = 3, length = 2, wallCoord = 0, color = BlockColor.Blue });
                level.exits.Add(new ExitGateData { wall = WallDirection.Left, startIndex = 2, length = 2, wallCoord = 0, color = BlockColor.Green });
                level.exits.Add(new ExitGateData { wall = WallDirection.Right, startIndex = 4, length = 2, wallCoord = 7, color = BlockColor.Yellow });
                level.exits.Add(new ExitGateData { wall = WallDirection.Left, startIndex = 4, length = 2, wallCoord = 0, color = BlockColor.Purple });
                level.exits.Add(new ExitGateData { wall = WallDirection.Right, startIndex = 2, length = 2, wallCoord = 7, color = BlockColor.Orange });

                level.blocks.Add(new BlockPlacementData { shape = s3x1, color = BlockColor.Red, anchor = new Vector2Int(2, 6), unlockCount = 6 });
                level.blocks.Add(new BlockPlacementData { shape = s2x2, color = BlockColor.Blue, anchor = new Vector2Int(3, 1), unlockCount = 7 });
                level.blocks.Add(new BlockPlacementData { shape = sL3, color = BlockColor.Green, anchor = new Vector2Int(2, 3), unlockCount = 2 });
                level.blocks.Add(new BlockPlacementData { shape = s2x1, color = BlockColor.Yellow, anchor = new Vector2Int(3, 4), unlockCount = 1 });
                level.blocks.Add(new BlockPlacementData { shape = s2x1, color = BlockColor.Purple, anchor = new Vector2Int(3, 5), unlockCount = 4 });
                level.blocks.Add(new BlockPlacementData { shape = sL3Flip, color = BlockColor.Orange, anchor = new Vector2Int(5, 3), unlockCount = 1 });
                level.blocks.Add(new BlockPlacementData { shape = s1x1, color = BlockColor.Red, anchor = new Vector2Int(1, 6), unlockCount = 3 });
                level.blocks.Add(new BlockPlacementData { shape = s1x1, color = BlockColor.Blue, anchor = new Vector2Int(1, 3), unlockCount = 2 });
                level.blocks.Add(new BlockPlacementData { shape = s1x1, color = BlockColor.Yellow, anchor = new Vector2Int(6, 1) });
                level.blocks.Add(new BlockPlacementData { shape = s1x1, color = BlockColor.Purple, anchor = new Vector2Int(1, 2), unlockCount = 5 });
            });
        }

        private static void CreateLevelAsset(
            string folder,
            int levelNumber,
            BoardConfigSO config,
            int rows,
            int cols,
            float timeLimit,
            int maxMoves,
            bool overwrite,
            System.Action<LevelDataSO> populate)
        {
            string path = CombineAssetPath(folder, $"Level_{levelNumber:00}.asset");
            LevelDataSO level = CreateOrLoadAsset<LevelDataSO>(path, overwrite, out bool created);
            if (level == null)
            {
                return;
            }

            level.levelNumber = levelNumber;
            level.boardConfig = config;
            level.rows = rows;
            level.cols = cols;
            level.timeLimit = timeLimit;
            level.maxMoves = maxMoves;
            level.rewardCoins = 50 + (levelNumber - 1) * 25;
            level.voidCells.Clear();
            level.blockedCells.Clear();
            level.exits.Clear();
            level.blocks.Clear();

            populate?.Invoke(level);

            if (!level.ValidateLevel(out string error))
            {
                Debug.LogError($"[BlockOutTool] Sample Level {levelNumber} failed validation: {error}", level);
            }

            SaveAsset(level, path, created, selectAsset: false);
        }

        private static List<ColorPaletteEntry> BuildDefaultColorPalette()
        {
            return new List<ColorPaletteEntry>
            {
                new ColorPaletteEntry { blockColor = BlockColor.Red, displayColor = new Color(0.92f, 0.28f, 0.28f, 1f) },
                new ColorPaletteEntry { blockColor = BlockColor.Blue, displayColor = new Color(0.24f, 0.56f, 0.95f, 1f) },
                new ColorPaletteEntry { blockColor = BlockColor.Green, displayColor = new Color(0.25f, 0.78f, 0.42f, 1f) },
                new ColorPaletteEntry { blockColor = BlockColor.Yellow, displayColor = new Color(0.96f, 0.80f, 0.22f, 1f) },
                new ColorPaletteEntry { blockColor = BlockColor.Purple, displayColor = new Color(0.65f, 0.36f, 0.90f, 1f) },
                new ColorPaletteEntry { blockColor = BlockColor.Orange, displayColor = new Color(0.96f, 0.54f, 0.18f, 1f) }
            };
        }

        private static T CreateOrLoadAsset<T>(string assetPath, bool overwrite, out bool createdNew) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (existing != null)
            {
                createdNew = false;
                if (!overwrite)
                {
                    Debug.Log($"[BlockOutTool] Skipped existing asset (enable Overwrite to replace): {assetPath}", existing);
                    return null;
                }
                return existing;
            }

            createdNew = true;
            return CreateInstance<T>();
        }

        private static void SaveAsset(Object asset, string assetPath, bool createdNew, bool selectAsset = true)
        {
            if (createdNew)
            {
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            else
            {
                EditorUtility.SetDirty(asset);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (selectAsset)
            {
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
            }
        }

        private static BoardConfigSO FindFirstBoardConfig()
        {
            string[] guids = AssetDatabase.FindAssets("t:BoardConfigSO");
            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                return AssetDatabase.LoadAssetAtPath<BoardConfigSO>(path);
            }
            return null;
        }

        private static void GenerateDefaultPrefabs(BoardConfigSO targetConfig, bool overwrite)
        {
            const string spritesFolder = "Assets/Assets/Sprites";
            const string prefabsFolder = "Assets/Prefabs";

            EnsureFolderExists(spritesFolder);
            EnsureFolderExists(prefabsFolder);

            Sprite squareSprite = EnsureSquareSprite(CombineAssetPath(spritesFolder, "BlockOut_Square.png"));
            if (squareSprite == null)
            {
                Debug.LogError("[BlockOutTool] Failed to generate/load BlockOut_Square sprite.");
                return;
            }

            GameObject cellTile = CreateSpritePrefab(
                CombineAssetPath(prefabsFolder, "CellTile.prefab"),
                "CellTile",
                squareSprite,
                new Color(0.22f, 0.24f, 0.29f, 1f),
                new Vector3(1f, 1f, 1f),
                sortingOrder: 0,
                addCollider: false,
                overwrite: overwrite);

            GameObject wall = CreateSpritePrefab(
                CombineAssetPath(prefabsFolder, "Wall.prefab"),
                "Wall",
                squareSprite,
                new Color(0.45f, 0.47f, 0.52f, 1f),
                new Vector3(1.05f, 0.2f, 1f),
                sortingOrder: 1,
                addCollider: true,
                overwrite: overwrite);

            GameObject exitGate = CreateSpritePrefab(
                CombineAssetPath(prefabsFolder, "ExitGate.prefab"),
                "ExitGate",
                squareSprite,
                Color.white,
                new Vector3(1f, 0.25f, 1f),
                sortingOrder: 2,
                addCollider: false,
                overwrite: overwrite);

            GameObject obstacle = CreateSpritePrefab(
                CombineAssetPath(prefabsFolder, "Obstacle.prefab"),
                "Obstacle",
                squareSprite,
                new Color(0.12f, 0.12f, 0.14f, 1f),
                new Vector3(0.95f, 0.95f, 1f),
                sortingOrder: 2,
                addCollider: true,
                overwrite: overwrite);

            CreateSpritePrefab(
                CombineAssetPath(prefabsFolder, "BlockCell.prefab"),
                "BlockCell",
                squareSprite,
                Color.white,
                new Vector3(0.92f, 0.92f, 1f),
                sortingOrder: 3,
                addCollider: true,
                overwrite: overwrite);

            if (targetConfig != null)
            {
                targetConfig.cellTilePrefab = cellTile;
                targetConfig.wallPrefab = wall;
                targetConfig.exitGatePrefab = exitGate;
                targetConfig.obstaclePrefab = obstacle;
                EditorUtility.SetDirty(targetConfig);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BlockOutTool] Generated 5 prefabs in 'Assets/Prefabs/' and linked to BoardConfigSO.");
        }

        private static Sprite EnsureSquareSprite(string assetPath)
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (existing != null)
            {
                return existing;
            }

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isCornerCut =
                        (x < 2 && y < 2) ||
                        (x >= size - 2 && y < 2) ||
                        (x < 2 && y >= size - 2) ||
                        (x >= size - 2 && y >= size - 2);

                    pixels[y * size + x] = isCornerCut
                        ? new Color32(255, 255, 255, 0)
                        : new Color32(255, 255, 255, 255);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();

            string diskPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            File.WriteAllBytes(diskPath, texture.EncodeToPNG());
            DestroyImmediate(texture);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = size;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static GameObject CreateSpritePrefab(
            string prefabPath,
            string objectName,
            Sprite sprite,
            Color color,
            Vector3 scale,
            int sortingOrder,
            bool addCollider,
            bool overwrite)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null && !overwrite)
            {
                return existing;
            }

            var tempGo = new GameObject(objectName);
            try
            {
                tempGo.transform.localScale = scale;

                var renderer = tempGo.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.color = color;
                renderer.sortingOrder = sortingOrder;

                if (addCollider)
                {
                    tempGo.AddComponent<BoxCollider2D>();
                }

                return PrefabUtility.SaveAsPrefabAsset(tempGo, prefabPath);
            }
            finally
            {
                DestroyImmediate(tempGo);
            }
        }

        private static void SetupSceneManagersAndUI()
        {
            GameObject mapRootGo = GameObject.Find("MapRoot");
            if (mapRootGo == null)
            {
                mapRootGo = new GameObject("MapRoot");
                Undo.RegisterCreatedObjectUndo(mapRootGo, "Create MapRoot");
            }
            mapRootGo.transform.position = Vector3.zero;

            LoadMapManager loadMapManager = FindOrCreateComponent<LoadMapManager>("LoadMapManager");
            var loadSo = new SerializedObject(loadMapManager);
            loadSo.FindProperty("mapRoot").objectReferenceValue = mapRootGo.transform;

            BoardConfigSO defaultConfig = FindFirstBoardConfig();
            if (defaultConfig != null)
            {
                loadSo.FindProperty("defaultBoardConfig").objectReferenceValue = defaultConfig;
            }

            GameObject blockCellPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/BlockCell.prefab");
            if (blockCellPrefab != null)
            {
                loadSo.FindProperty("blockCellPrefab").objectReferenceValue = blockCellPrefab;
            }
            loadSo.ApplyModifiedPropertiesWithoutUndo();

            BoardManager boardManager = FindOrCreateComponent<BoardManager>("BoardManager");
            var bmSo = new SerializedObject(boardManager);
            bmSo.FindProperty("loadMapManager").objectReferenceValue = loadMapManager;
            bmSo.ApplyModifiedPropertiesWithoutUndo();

            BlockController blockController = FindOrCreateComponent<BlockController>("BlockController");
            var bcSo = new SerializedObject(blockController);
            bcSo.FindProperty("targetCamera").objectReferenceValue = Camera.main;
            bcSo.FindProperty("boardManager").objectReferenceValue = boardManager;
            bcSo.ApplyModifiedPropertiesWithoutUndo();

            if (Camera.main != null)
            {
                BoardCameraFitter cameraFitter = Camera.main.GetComponent<BoardCameraFitter>();
                if (cameraFitter == null)
                {
                    cameraFitter = Undo.AddComponent<BoardCameraFitter>(Camera.main.gameObject);
                }

                var fitterSo = new SerializedObject(cameraFitter);
                fitterSo.FindProperty("targetCamera").objectReferenceValue = Camera.main;
                fitterSo.FindProperty("loadMapManager").objectReferenceValue = loadMapManager;
                fitterSo.ApplyModifiedPropertiesWithoutUndo();
            }

            BackendManager backendManager = FindOrCreateComponent<BackendManager>("BackendManager");
            RankedMatchManager rankedMatchManager = FindOrCreateComponent<RankedMatchManager>("RankedMatchManager");

            GameManager gameManager = FindOrCreateComponent<GameManager>("GameManager");
            List<LevelDataSO> sortedLevels = LoadAllLevelsSorted();

            var gmSo = new SerializedObject(gameManager);
            SerializedProperty levelsProp = gmSo.FindProperty("levels");
            levelsProp.ClearArray();
            for (int i = 0; i < sortedLevels.Count; i++)
            {
                levelsProp.InsertArrayElementAtIndex(i);
                levelsProp.GetArrayElementAtIndex(i).objectReferenceValue = sortedLevels[i];
            }
            SoundManager soundManager = FindOrCreateComponent<SoundManager>("SoundManager");
            var smSo = new SerializedObject(soundManager);
            smSo.FindProperty("bgmClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Assets/Sound/BGM.wav");
            smSo.FindProperty("clickClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Assets/Sound/Click.wav");
            smSo.FindProperty("moveBlockClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Assets/Sound/MoveBlock.m4a");
            smSo.FindProperty("exitGateClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Assets/Sound/ExitGate.wav");
            smSo.FindProperty("winClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Assets/Sound/Win.wav");
            smSo.FindProperty("loseClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Assets/Sound/Lose.wav");
            smSo.ApplyModifiedPropertiesWithoutUndo();

            gmSo.FindProperty("loadMapManager").objectReferenceValue = loadMapManager;
            gmSo.FindProperty("boardManager").objectReferenceValue = boardManager;
            gmSo.FindProperty("backendManager").objectReferenceValue = backendManager;
            gmSo.FindProperty("rankedMatchManager").objectReferenceValue = rankedMatchManager;
            gmSo.FindProperty("soundManager").objectReferenceValue = soundManager;
            gmSo.ApplyModifiedPropertiesWithoutUndo();

            var rmSo = new SerializedObject(rankedMatchManager);
            rmSo.FindProperty("backendManager").objectReferenceValue = backendManager;
            rmSo.FindProperty("gameManager").objectReferenceValue = gameManager;
            rmSo.ApplyModifiedPropertiesWithoutUndo();

            ShopManager shopManager = FindOrCreateComponent<ShopManager>("ShopManager");
            List<ShopItemSO> shopItems = LoadAllShopItems();
            if (shopItems.Count == 0)
            {
                shopItems = GenerateDefaultShopItems("Assets/ScriptObjects", overwrite: false);
            }

            var shopSo = new SerializedObject(shopManager);
            SerializedProperty catalogProp = shopSo.FindProperty("catalog");
            catalogProp.ClearArray();
            for (int i = 0; i < shopItems.Count; i++)
            {
                catalogProp.InsertArrayElementAtIndex(i);
                catalogProp.GetArrayElementAtIndex(i).objectReferenceValue = shopItems[i];
            }
            shopSo.FindProperty("gameManager").objectReferenceValue = gameManager;
            shopSo.FindProperty("boardManager").objectReferenceValue = boardManager;
            shopSo.ApplyModifiedPropertiesWithoutUndo();

            SetupSceneUI(shopManager, gameManager, soundManager);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Selection.activeGameObject = gameManager.gameObject;
            Debug.Log($"[BlockOutTool] Scene setup complete! Linked {sortedLevels.Count} levels, {shopItems.Count} shop items, RankedMatchManager, and UIManager.");
        }

        private static void SetupSceneUI(ShopManager shopManager, GameManager gameManager, SoundManager soundManager)
        {
            Canvas canvas = FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
            if (canvas == null)
            {
                Debug.LogWarning("[BlockOutTool] No Canvas found in scene. Skipped UI setup.");
                return;
            }

            GameObject uiHost = GameObject.Find("GameUI");
            if (uiHost == null)
            {
                uiHost = canvas.gameObject;
            }

            UIManager uiManager = uiHost.GetComponent<UIManager>();
            if (uiManager == null)
            {
                uiManager = Undo.AddComponent<UIManager>(uiHost);
            }

            Transform canvasTransform = canvas.transform;

            Transform mainMenuTransform = canvasTransform.Find("MainMenuPanel");
            if (mainMenuTransform == null)
            {
                GameObject mainMenuGo = CreateStretchPanel("MainMenuPanel", canvasTransform, Color.clear);
                mainMenuGo.transform.SetAsFirstSibling();
                mainMenuTransform = mainMenuGo.transform;

                Transform bg = canvasTransform.Find("BG");
                if (bg != null) Undo.SetTransformParent(bg, mainMenuTransform, "Move BG into MainMenuPanel");

                Transform buttons = canvasTransform.Find("Buttons");
                if (buttons != null) Undo.SetTransformParent(buttons, mainMenuTransform, "Move Buttons into MainMenuPanel");
            }

            Transform buttonsTransform = mainMenuTransform.Find("Buttons");
            if (buttonsTransform != null && !(buttonsTransform is RectTransform))
            {
                GameObject newButtons = CreateStretchPanel("Buttons", mainMenuTransform, Color.clear);
                var children = new List<Transform>();
                for (int i = 0; i < buttonsTransform.childCount; i++)
                {
                    children.Add(buttonsTransform.GetChild(i));
                }
                for (int i = 0; i < children.Count; i++)
                {
                    Undo.SetTransformParent(children[i], newButtons.transform, "Move button to stretched Buttons panel");
                }
                Undo.DestroyObjectImmediate(buttonsTransform.gameObject);
                buttonsTransform = newButtons.transform;
            }

            Transform menuButtonsParent = buttonsTransform != null ? buttonsTransform : mainMenuTransform;
            Button playButton = FindButtonInChildren(menuButtonsParent, "PlayButton");
            ConfigureExistingButtonLayout(playButton, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(440f, 140f), 52f);

            Button settingButton = FindButtonInChildren(menuButtonsParent, "SettingButton");
            ConfigureExistingButtonLayout(settingButton, new Vector2(1f, 1f), new Vector2(-95f, -95f), new Vector2(120f, 120f), 28f);

            Button shopButton = FindButtonInChildren(menuButtonsParent, "Shop");
            ConfigureExistingButtonLayout(shopButton, new Vector2(0.5f, 0f), new Vector2(-290f, 120f), new Vector2(250f, 96f), 32f);

            Button mainMenuNavButton = FindButtonInChildren(menuButtonsParent, "MainMenuButton");
            ConfigureExistingButtonLayout(mainMenuNavButton, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(250f, 96f), 32f);

            Button rankingButton = FindButtonInChildren(menuButtonsParent, "RankingButton");
            ConfigureExistingButtonLayout(rankingButton, new Vector2(0.5f, 0f), new Vector2(290f, 120f), new Vector2(250f, 96f), 32f);

            TextMeshProUGUI userProgressText = EnsureTopLabel(menuButtonsParent, "UserProgressText", "Player • Level 1", -95f, 36f);
            TextMeshProUGUI menuCoinsLabel = EnsureTopLabel(menuButtonsParent, "MenuCoinsLabel", "Coins: 0", -155f, 38f);
            menuCoinsLabel.color = new Color(1f, 0.85f, 0.30f, 1f);
            Button logoutButton = FindOrCreateButton(menuButtonsParent, "LogoutButton", "Logout", new Vector2(0f, 1f), new Vector2(125f, -95f), new Vector2(190f, 84f), new Color(0.55f, 0.24f, 0.24f, 0.9f), 30f);
            Button exitGameButton = FindOrCreateButton(menuButtonsParent, "ExitGameButton", "Exit", new Vector2(0f, 1f), new Vector2(125f, -192f), new Vector2(190f, 76f), new Color(0.68f, 0.20f, 0.22f, 0.95f), 30f);

            Transform settingTransform = canvasTransform.Find("SettingPanel");
            if (settingTransform == null)
            {
                settingTransform = CreateStretchPanel("SettingPanel", canvasTransform, new Color(0.06f, 0.08f, 0.12f, 0.96f)).transform;
                EnsureCenterTitle(settingTransform, "SettingTitle", "AUDIO SETTINGS", 280f, 56f);
            }
            EnsureCenterLabel(settingTransform, "BgmVolumeLabel", "BGM Volume", new Vector2(-150f, 120f), new Vector2(360f, 56f), 36f);
            TextMeshProUGUI bgmVolumeValueText = EnsureCenterLabel(settingTransform, "BgmVolumeValue", "70%", new Vector2(220f, 120f), new Vector2(180f, 56f), 36f);
            Slider bgmVolumeSlider = FindOrCreateSlider(settingTransform, "BgmVolumeSlider", new Vector2(0f, 55f), new Vector2(680f, 52f), new Color(0.24f, 0.56f, 0.95f, 1f), 0.7f);

            EnsureCenterLabel(settingTransform, "SfxVolumeLabel", "SFX Volume", new Vector2(-150f, -65f), new Vector2(360f, 56f), 36f);
            TextMeshProUGUI sfxVolumeValueText = EnsureCenterLabel(settingTransform, "SfxVolumeValue", "100%", new Vector2(220f, -65f), new Vector2(180f, 56f), 36f);
            Slider sfxVolumeSlider = FindOrCreateSlider(settingTransform, "SfxVolumeSlider", new Vector2(0f, -130f), new Vector2(680f, 52f), new Color(0.25f, 0.78f, 0.42f, 1f), 1f);

            Button settingCloseButton = FindOrCreateButton(settingTransform, "CloseSettingButton", "Close", new Vector2(0.5f, 0.5f), new Vector2(0f, -275f), new Vector2(340f, 105f), new Color(0.32f, 0.35f, 0.44f, 1f), 36f);

            Transform shopTransform = canvasTransform.Find("ShopPanel");
            if (shopTransform == null)
            {
                shopTransform = CreateStretchPanel("ShopPanel", canvasTransform, new Color(0.06f, 0.08f, 0.12f, 0.96f)).transform;
                EnsureTopLabel(shopTransform, "ShopTitle", "ITEM SHOP", -90f, 56f);
            }
            TextMeshProUGUI shopCoinsLabel = EnsureTopLabel(shopTransform, "ShopCoinsLabel", "Coins: 0", -165f, 38f);
            shopCoinsLabel.color = new Color(1f, 0.85f, 0.30f, 1f);
            TextMeshProUGUI shopFeedbackText = EnsureTopLabel(shopTransform, "ShopFeedbackText", string.Empty, -220f, 28f);
            if (shopFeedbackText.TryGetComponent(out RectTransform sfRect))
            {
                sfRect.sizeDelta = new Vector2(900f, 50f);
            }
            Transform shopItemsContainer = EnsureVerticalContainer(shopTransform, "ShopItemsContainer", new Vector2(0f, 0.5f), new Vector2(0f, -20f), new Vector2(900f, 920f));
            Button shopCloseButton = FindOrCreateButton(shopTransform, "CloseShopButton", "Close", new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(320f, 100f), new Color(0.32f, 0.35f, 0.44f, 1f), 36f);

            Transform rankingTransform = canvasTransform.Find("RankingPanel");
            if (rankingTransform == null)
            {
                rankingTransform = CreateStretchPanel("RankingPanel", canvasTransform, new Color(0.06f, 0.08f, 0.12f, 0.96f)).transform;
                EnsureTopLabel(rankingTransform, "RankingTitle", "RANKING & 1v1 RACE", -85f, 52f);
            }
            TextMeshProUGUI rankingMyStatsText = EnsureTopLabel(rankingTransform, "RankingMyStatsText", "Your Rank: #1 • 1000 MMR", -155f, 32f);
            rankingMyStatsText.color = new Color(0.45f, 0.88f, 1f, 1f);
            if (rankingMyStatsText.TryGetComponent(out RectTransform rmsRect)) rmsRect.sizeDelta = new Vector2(900f, 50f);

            TextMeshProUGUI rankingStatusText = EnsureTopLabel(rankingTransform, "RankingStatusText", string.Empty, -205f, 26f);
            if (rankingStatusText.TryGetComponent(out RectTransform rsRect)) rsRect.sizeDelta = new Vector2(900f, 45f);

            Transform leaderboardContainer = EnsureVerticalContainer(rankingTransform, "LeaderboardContainer", new Vector2(0f, 0.5f), new Vector2(0f, 10f), new Vector2(900f, 960f));
            Button findRankedMatchButton = FindOrCreateButton(rankingTransform, "FindRankedMatchButton", "Find 1v1 Match (5 Maps)", new Vector2(0.5f, 0f), new Vector2(0f, 235f), new Vector2(560f, 105f), new Color(0.22f, 0.68f, 0.38f, 1f), 34f);
            Button rankingCloseButton = FindOrCreateButton(rankingTransform, "CloseRankingButton", "Close", new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(320f, 90f), new Color(0.32f, 0.35f, 0.44f, 1f), 34f);

            Transform matchmakingTransform = canvasTransform.Find("MatchmakingPanel");
            if (matchmakingTransform == null)
            {
                matchmakingTransform = CreateStretchPanel("MatchmakingPanel", canvasTransform, new Color(0.05f, 0.06f, 0.10f, 0.94f)).transform;
                EnsureCenterTitle(matchmakingTransform, "MatchmakingTitle", "MATCHMAKING", 160f, 60f);
            }
            TextMeshProUGUI matchmakingStatusText = EnsureCenterLabel(matchmakingTransform, "MatchmakingStatusText", "Searching opponent...", new Vector2(0f, 20f), new Vector2(820f, 120f), 34f);
            Button cancelMatchmakingButton = FindOrCreateButton(matchmakingTransform, "CancelMatchmakingButton", "Cancel", new Vector2(0.5f, 0.5f), new Vector2(0f, -130f), new Vector2(340f, 105f), new Color(0.75f, 0.28f, 0.28f, 1f), 36f);

            Transform authTransform = canvasTransform.Find("AuthPanel");
            if (authTransform == null)
            {
                authTransform = CreateStretchPanel("AuthPanel", canvasTransform, new Color(0.08f, 0.09f, 0.13f, 1f)).transform;
                EnsureCenterTitle(authTransform, "AuthTitle", "BLOCK OUT!", 340f, 76f);
            }
            TMP_InputField usernameInput = FindOrCreateInputField(authTransform, "UsernameInput", "Username", new Vector2(0f, 170f), new Vector2(720f, 100f), TMP_InputField.ContentType.Standard);
            TMP_InputField passwordInput = FindOrCreateInputField(authTransform, "PasswordInput", "Password", new Vector2(0f, 40f), new Vector2(720f, 100f), TMP_InputField.ContentType.Password);
            TextMeshProUGUI authStatusText = EnsureCenterLabel(authTransform, "AuthStatusText", string.Empty, new Vector2(0f, -55f), new Vector2(760f, 60f), 30f);
            Button loginButton = FindOrCreateButton(authTransform, "LoginButton", "Login", new Vector2(0.5f, 0.5f), new Vector2(-180f, -165f), new Vector2(330f, 110f), new Color(0.22f, 0.65f, 0.38f, 1f), 38f);
            Button registerButton = FindOrCreateButton(authTransform, "RegisterButton", "Register", new Vector2(0.5f, 0.5f), new Vector2(180f, -165f), new Vector2(330f, 110f), new Color(0.25f, 0.48f, 0.85f, 1f), 38f);
            Button playOfflineButton = FindOrCreateButton(authTransform, "PlayOfflineButton", "Play Offline (Guest)", new Vector2(0.5f, 0.5f), new Vector2(0f, -305f), new Vector2(690f, 100f), new Color(0.32f, 0.35f, 0.44f, 1f), 36f);
            Button authExitGameButton = FindOrCreateButton(authTransform, "AuthExitGameButton", "Exit Game", new Vector2(0.5f, 0.5f), new Vector2(0f, -430f), new Vector2(360f, 90f), new Color(0.68f, 0.20f, 0.22f, 1f), 34f);

            Transform gameplayTransform = canvasTransform.Find("GameplayPanel");
            if (gameplayTransform == null)
            {
                gameplayTransform = CreateStretchPanel("GameplayPanel", canvasTransform, Color.clear).transform;
            }
            TextMeshProUGUI levelLabel = EnsureTopLabel(gameplayTransform, "LevelLabel", "Level 1", -55f, 48f);
            TextMeshProUGUI timerLabel = EnsureTopLabel(gameplayTransform, "TimerLabel", "01:00", -115f, 36f);
            TextMeshProUGUI gameplayCoinsLabel = EnsureTopLabel(gameplayTransform, "GameplayCoinsLabel", "Coins: 0", -165f, 30f);
            gameplayCoinsLabel.color = new Color(1f, 0.85f, 0.30f, 1f);
            TextMeshProUGUI opponentProgressLabel = EnsureTopLabel(gameplayTransform, "OpponentProgressLabel", "Opponent: 0/5", -165f, 32f);
            opponentProgressLabel.color = new Color(1f, 0.52f, 0.38f, 1f);
            if (opponentProgressLabel.TryGetComponent(out RectTransform oppRect)) oppRect.sizeDelta = new Vector2(600f, 50f);
            TextMeshProUGUI gameplayFeedbackText = EnsureBottomLabel(gameplayTransform, "GameplayFeedbackText", string.Empty, 165f, 28f);
            Transform gameplayItemContainer = EnsureHorizontalContainer(gameplayTransform, "GameplayItemBar", new Vector2(0f, 75f), new Vector2(920f, 110f));
            Button restartButton = FindOrCreateButton(gameplayTransform, "RestartButton", "Restart", new Vector2(1f, 1f), new Vector2(-135f, -70f), new Vector2(210f, 84f), new Color(0.22f, 0.25f, 0.32f, 0.9f), 32f);
            Button menuButton = FindOrCreateButton(gameplayTransform, "MenuButton", "Menu", new Vector2(0f, 1f), new Vector2(125f, -70f), new Vector2(190f, 84f), new Color(0.22f, 0.25f, 0.32f, 0.9f), 32f);

            Transform winTransform = canvasTransform.Find("WinPanel");
            if (winTransform == null)
            {
                winTransform = CreateStretchPanel("WinPanel", canvasTransform, new Color(0f, 0f, 0f, 0.65f)).transform;
            }
            EnsureCenterTitle(winTransform, "WinTitle", "LEVEL COMPLETE!", 140f, 64f);
            TextMeshProUGUI winRewardLabel = EnsureCenterLabel(winTransform, "WinRewardLabel", "+50 Coins!", new Vector2(0f, 35f), new Vector2(600f, 70f), 42f);
            winRewardLabel.color = new Color(1f, 0.85f, 0.30f, 1f);
            Button nextLevelButton = FindOrCreateButton(winTransform, "NextLevelButton", "Next Level", new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(400f, 120f), new Color(0.22f, 0.72f, 0.38f, 1f), 40f);

            Transform loseTransform = canvasTransform.Find("LosePanel");
            if (loseTransform == null)
            {
                loseTransform = CreateStretchPanel("LosePanel", canvasTransform, new Color(0f, 0f, 0f, 0.65f)).transform;
                EnsureCenterTitle(loseTransform, "LoseTitle", "TRY AGAIN!");
            }
            Button retryButton = FindOrCreateButton(loseTransform, "RetryButton", "Retry", new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(400f, 120f), new Color(0.85f, 0.3f, 0.28f, 1f), 40f);

            Transform rankedResultTransform = canvasTransform.Find("RankedResultPanel");
            if (rankedResultTransform == null)
            {
                rankedResultTransform = CreateStretchPanel("RankedResultPanel", canvasTransform, new Color(0.05f, 0.06f, 0.10f, 0.90f)).transform;
            }
            TextMeshProUGUI rankedResultTitle = EnsureCenterLabel(rankedResultTransform, "RankedResultTitle", "RANKED VICTORY!", new Vector2(0f, 170f), new Vector2(820f, 100f), 60f);
            TextMeshProUGUI rankedResultDetails = EnsureCenterLabel(rankedResultTransform, "RankedResultDetails", "Score: 5/5 vs 3/5\nMMR: 1025 (+25)", new Vector2(0f, 20f), new Vector2(820f, 180f), 36f);
            Button rankedPlayAgainButton = FindOrCreateButton(rankedResultTransform, "RankedPlayAgainButton", "Play Again", new Vector2(0.5f, 0.5f), new Vector2(-180f, -150f), new Vector2(320f, 110f), new Color(0.22f, 0.68f, 0.38f, 1f), 36f);
            Button rankedMenuButton = FindOrCreateButton(rankedResultTransform, "RankedMenuButton", "Menu", new Vector2(0.5f, 0.5f), new Vector2(180f, -150f), new Vector2(320f, 110f), new Color(0.32f, 0.35f, 0.44f, 1f), 36f);

            authTransform.gameObject.SetActive(true);
            mainMenuTransform.gameObject.SetActive(false);
            settingTransform.gameObject.SetActive(false);
            shopTransform.gameObject.SetActive(false);
            rankingTransform.gameObject.SetActive(false);
            matchmakingTransform.gameObject.SetActive(false);
            gameplayTransform.gameObject.SetActive(false);
            winTransform.gameObject.SetActive(false);
            loseTransform.gameObject.SetActive(false);
            rankedResultTransform.gameObject.SetActive(false);

            var uiSo = new SerializedObject(uiManager);
            uiSo.FindProperty("shopManager").objectReferenceValue = shopManager;
            uiSo.FindProperty("gameManager").objectReferenceValue = gameManager;
            uiSo.FindProperty("soundManager").objectReferenceValue = soundManager;
            uiSo.FindProperty("settingButton").objectReferenceValue = settingButton;
            uiSo.FindProperty("settingPanel").objectReferenceValue = settingTransform.gameObject;
            uiSo.FindProperty("bgmVolumeSlider").objectReferenceValue = bgmVolumeSlider;
            uiSo.FindProperty("sfxVolumeSlider").objectReferenceValue = sfxVolumeSlider;
            uiSo.FindProperty("bgmVolumeValueText").objectReferenceValue = bgmVolumeValueText;
            uiSo.FindProperty("sfxVolumeValueText").objectReferenceValue = sfxVolumeValueText;
            uiSo.FindProperty("settingCloseButton").objectReferenceValue = settingCloseButton;
            uiSo.FindProperty("authPanel").objectReferenceValue = authTransform.gameObject;
            uiSo.FindProperty("usernameInput").objectReferenceValue = usernameInput;
            uiSo.FindProperty("passwordInput").objectReferenceValue = passwordInput;
            uiSo.FindProperty("loginButton").objectReferenceValue = loginButton;
            uiSo.FindProperty("registerButton").objectReferenceValue = registerButton;
            uiSo.FindProperty("playOfflineButton").objectReferenceValue = playOfflineButton;
            uiSo.FindProperty("authExitGameButton").objectReferenceValue = authExitGameButton;
            uiSo.FindProperty("authStatusText").objectReferenceValue = authStatusText;

            uiSo.FindProperty("mainMenuPanel").objectReferenceValue = mainMenuTransform.gameObject;
            uiSo.FindProperty("userProgressText").objectReferenceValue = userProgressText;
            uiSo.FindProperty("menuCoinsLabel").objectReferenceValue = menuCoinsLabel;
            uiSo.FindProperty("playButton").objectReferenceValue = playButton;
            uiSo.FindProperty("shopButton").objectReferenceValue = shopButton;
            uiSo.FindProperty("rankingButton").objectReferenceValue = rankingButton;
            uiSo.FindProperty("logoutButton").objectReferenceValue = logoutButton;
            uiSo.FindProperty("exitGameButton").objectReferenceValue = exitGameButton;

            uiSo.FindProperty("shopPanel").objectReferenceValue = shopTransform.gameObject;
            uiSo.FindProperty("shopCoinsLabel").objectReferenceValue = shopCoinsLabel;
            uiSo.FindProperty("shopFeedbackText").objectReferenceValue = shopFeedbackText;
            uiSo.FindProperty("shopItemsContainer").objectReferenceValue = shopItemsContainer;
            uiSo.FindProperty("shopCloseButton").objectReferenceValue = shopCloseButton;

            uiSo.FindProperty("rankingPanel").objectReferenceValue = rankingTransform.gameObject;
            uiSo.FindProperty("rankingMyStatsText").objectReferenceValue = rankingMyStatsText;
            uiSo.FindProperty("rankingStatusText").objectReferenceValue = rankingStatusText;
            uiSo.FindProperty("leaderboardContainer").objectReferenceValue = leaderboardContainer;
            uiSo.FindProperty("findRankedMatchButton").objectReferenceValue = findRankedMatchButton;
            uiSo.FindProperty("rankingCloseButton").objectReferenceValue = rankingCloseButton;
            uiSo.FindProperty("matchmakingPanel").objectReferenceValue = matchmakingTransform.gameObject;
            uiSo.FindProperty("matchmakingStatusText").objectReferenceValue = matchmakingStatusText;
            uiSo.FindProperty("cancelMatchmakingButton").objectReferenceValue = cancelMatchmakingButton;

            uiSo.FindProperty("gameplayPanel").objectReferenceValue = gameplayTransform.gameObject;
            uiSo.FindProperty("levelLabel").objectReferenceValue = levelLabel;
            uiSo.FindProperty("timerLabel").objectReferenceValue = timerLabel;
            uiSo.FindProperty("gameplayCoinsLabel").objectReferenceValue = gameplayCoinsLabel;
            uiSo.FindProperty("opponentProgressLabel").objectReferenceValue = opponentProgressLabel;
            uiSo.FindProperty("gameplayFeedbackText").objectReferenceValue = gameplayFeedbackText;
            uiSo.FindProperty("gameplayItemContainer").objectReferenceValue = gameplayItemContainer;
            uiSo.FindProperty("restartButton").objectReferenceValue = restartButton;
            uiSo.FindProperty("menuButton").objectReferenceValue = menuButton;
            uiSo.FindProperty("winPanel").objectReferenceValue = winTransform.gameObject;
            uiSo.FindProperty("winRewardLabel").objectReferenceValue = winRewardLabel;
            uiSo.FindProperty("nextLevelButton").objectReferenceValue = nextLevelButton;
            uiSo.FindProperty("losePanel").objectReferenceValue = loseTransform.gameObject;
            uiSo.FindProperty("retryButton").objectReferenceValue = retryButton;

            uiSo.FindProperty("rankedResultPanel").objectReferenceValue = rankedResultTransform.gameObject;
            uiSo.FindProperty("rankedResultTitle").objectReferenceValue = rankedResultTitle;
            uiSo.FindProperty("rankedResultDetails").objectReferenceValue = rankedResultDetails;
            uiSo.FindProperty("rankedPlayAgainButton").objectReferenceValue = rankedPlayAgainButton;
            uiSo.FindProperty("rankedMenuButton").objectReferenceValue = rankedMenuButton;
            uiSo.ApplyModifiedPropertiesWithoutUndo();

            ResponsiveCanvasController responsiveCanvas = canvas.GetComponent<ResponsiveCanvasController>();
            if (responsiveCanvas == null)
            {
                responsiveCanvas = Undo.AddComponent<ResponsiveCanvasController>(canvas.gameObject);
            }

            var rcSo = new SerializedObject(responsiveCanvas);
            SerializedProperty safePanelsProp = rcSo.FindProperty("safeAreaPanels");
            safePanelsProp.ClearArray();
            int safeIdx = 0;
            if (buttonsTransform is RectTransform buttonsRect)
            {
                safePanelsProp.InsertArrayElementAtIndex(safeIdx);
                safePanelsProp.GetArrayElementAtIndex(safeIdx++).objectReferenceValue = buttonsRect;
            }
            if (gameplayTransform is RectTransform gameplayRect)
            {
                safePanelsProp.InsertArrayElementAtIndex(safeIdx);
                safePanelsProp.GetArrayElementAtIndex(safeIdx).objectReferenceValue = gameplayRect;
            }
            rcSo.ApplyModifiedPropertiesWithoutUndo();
            responsiveCanvas.ApplyResponsiveLayout();
        }

        private static T FindOrCreateComponent<T>(string defaultName) where T : Component
        {
            T existing = FindFirstObjectByType<T>(FindObjectsInactive.Include);
            if (existing != null)
            {
                return existing;
            }

            GameObject go = GameObject.Find(defaultName);
            if (go == null)
            {
                go = new GameObject(defaultName);
                Undo.RegisterCreatedObjectUndo(go, $"Create {defaultName}");
            }

            return Undo.AddComponent<T>(go);
        }

        private static List<ShopItemSO> LoadAllShopItems()
        {
            string[] guids = AssetDatabase.FindAssets("t:ShopItemSO");
            var list = new List<ShopItemSO>(guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var item = AssetDatabase.LoadAssetAtPath<ShopItemSO>(path);
                if (item != null)
                {
                    list.Add(item);
                }
            }
            list.Sort((a, b) => a.price.CompareTo(b.price));
            return list;
        }

        private static Transform EnsureVerticalContainer(Transform parent, string name, Vector2 anchor, Vector2 anchoredPos, Vector2 size)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                return existing;
            }

            var go = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, anchor.y);
            rect.anchorMax = new Vector2(0.5f, anchor.y);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            var layout = go.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 20f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return go.transform;
        }

        private static Transform EnsureHorizontalContainer(Transform parent, string name, Vector2 anchoredPos, Vector2 size)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                return existing;
            }

            var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            var layout = go.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 20f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return go.transform;
        }

        private static TextMeshProUGUI EnsureBottomLabel(Transform parent, string labelName, string defaultText, float yFromBottom, float fontSize)
        {
            Transform existing = parent.Find(labelName);
            if (existing != null && existing.TryGetComponent(out TextMeshProUGUI existingTmp))
            {
                return existingTmp;
            }

            var go = new GameObject(labelName, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, $"Create {labelName}");
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, yFromBottom);
            rect.sizeDelta = new Vector2(720f, 50f);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = defaultText;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            return tmp;
        }

        private static List<LevelDataSO> LoadAllLevelsSorted()
        {
            string[] guids = AssetDatabase.FindAssets("t:LevelDataSO");
            var list = new List<LevelDataSO>(guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var level = AssetDatabase.LoadAssetAtPath<LevelDataSO>(path);
                if (level != null)
                {
                    list.Add(level);
                }
            }
            list.Sort((a, b) => a.levelNumber.CompareTo(b.levelNumber));
            return list;
        }

        private static GameObject CreateStretchPanel(string panelName, Transform parent, Color bgColor)
        {
            var go = new GameObject(panelName, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, $"Create {panelName}");
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            if (bgColor.a > 0f)
            {
                var img = go.AddComponent<Image>();
                img.color = bgColor;
            }

            return go;
        }

        private static Button FindButtonInChildren(Transform root, string buttonName)
        {
            Transform found = root.Find(buttonName);
            if (found != null && found.TryGetComponent(out Button directBtn))
            {
                return directBtn;
            }

            Button[] buttons = root.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i].name == buttonName)
                {
                    return buttons[i];
                }
            }
            return null;
        }

        private static void ConfigureExistingButtonLayout(
            Button button,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            float fontSize)
        {
            if (button == null)
            {
                return;
            }

            if (button.TryGetComponent(out RectTransform rect))
            {
                Undo.RecordObject(rect, $"Resize {button.name}");
                rect.anchorMin = anchor;
                rect.anchorMax = anchor;
                rect.anchoredPosition = anchoredPos;
                rect.sizeDelta = size;
            }

            TextMeshProUGUI tmp = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null)
            {
                Undo.RecordObject(tmp, $"Resize {button.name} label");
                tmp.fontSize = fontSize;
            }
        }

        private static Button FindOrCreateButton(
            Transform parent,
            string buttonName,
            string label,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            float fontSize)
        {
            Button existing = FindButtonInChildren(parent, buttonName);
            if (existing != null)
            {
                ConfigureExistingButtonLayout(existing, anchor, anchoredPos, size, fontSize);
                return existing;
            }

            var btnGo = new GameObject(buttonName, typeof(RectTransform), typeof(Image), typeof(Button));
            Undo.RegisterCreatedObjectUndo(btnGo, $"Create {buttonName}");
            btnGo.transform.SetParent(parent, false);

            var rect = btnGo.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            var img = btnGo.GetComponent<Image>();
            img.color = bgColor;

            var textGo = new GameObject("Text (TMP)", typeof(RectTransform));
            textGo.transform.SetParent(btnGo.transform, false);
            var textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            var tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;

            return btnGo.GetComponent<Button>();
        }

        private static TextMeshProUGUI EnsureTopLabel(Transform parent, string labelName, string defaultText, float yOffset, float fontSize)
        {
            Transform existing = parent.Find(labelName);
            if (existing != null && existing.TryGetComponent(out TextMeshProUGUI existingTmp))
            {
                if (existing.TryGetComponent(out RectTransform existingRect))
                {
                    Undo.RecordObject(existingRect, $"Resize {labelName}");
                    existingRect.anchoredPosition = new Vector2(0f, yOffset);
                    existingRect.sizeDelta = new Vector2(360f, 64f);
                }
                Undo.RecordObject(existingTmp, $"Resize {labelName} font");
                existingTmp.fontSize = fontSize;
                return existingTmp;
            }

            var go = new GameObject(labelName, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, $"Create {labelName}");
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, yOffset);
            rect.sizeDelta = new Vector2(360f, 64f);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = defaultText;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            return tmp;
        }

        private static void EnsureCenterTitle(Transform parent, string titleName, string text, float yPos = 80f, float fontSize = 64f)
        {
            Transform existing = parent.Find(titleName);
            if (existing != null)
            {
                if (existing.TryGetComponent(out RectTransform existingRect))
                {
                    existingRect.anchoredPosition = new Vector2(0f, yPos);
                }
                return;
            }

            var go = new GameObject(titleName, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, $"Create {titleName}");
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, yPos);
            rect.sizeDelta = new Vector2(760f, 120f);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
        }

        private static TextMeshProUGUI EnsureCenterLabel(
            Transform parent,
            string labelName,
            string text,
            Vector2 anchoredPos,
            Vector2 size,
            float fontSize)
        {
            Transform existing = parent.Find(labelName);
            if (existing != null && existing.TryGetComponent(out TextMeshProUGUI existingTmp))
            {
                return existingTmp;
            }

            var go = new GameObject(labelName, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, $"Create {labelName}");
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            return tmp;
        }

        private static TMP_InputField FindOrCreateInputField(
            Transform parent,
            string fieldName,
            string placeholderText,
            Vector2 anchoredPos,
            Vector2 size,
            TMP_InputField.ContentType contentType)
        {
            Transform existing = parent.Find(fieldName);
            if (existing != null && existing.TryGetComponent(out TMP_InputField existingField))
            {
                return existingField;
            }

            var rootGo = new GameObject(fieldName, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            Undo.RegisterCreatedObjectUndo(rootGo, $"Create {fieldName}");
            rootGo.transform.SetParent(parent, false);

            var rootRect = rootGo.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0.5f, 0.5f);
            rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.anchoredPosition = anchoredPos;
            rootRect.sizeDelta = size;

            var bg = rootGo.GetComponent<Image>();
            bg.color = new Color(0.16f, 0.18f, 0.25f, 1f);

            var textAreaGo = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            textAreaGo.transform.SetParent(rootGo.transform, false);
            var textAreaRect = textAreaGo.GetComponent<RectTransform>();
            textAreaRect.anchorMin = Vector2.zero;
            textAreaRect.anchorMax = Vector2.one;
            textAreaRect.offsetMin = new Vector2(24f, 12f);
            textAreaRect.offsetMax = new Vector2(-24f, -12f);

            var placeholderGo = new GameObject("Placeholder", typeof(RectTransform));
            placeholderGo.transform.SetParent(textAreaGo.transform, false);
            var phRect = placeholderGo.GetComponent<RectTransform>();
            phRect.anchorMin = Vector2.zero;
            phRect.anchorMax = Vector2.one;
            phRect.offsetMin = Vector2.zero;
            phRect.offsetMax = Vector2.zero;

            var phTmp = placeholderGo.AddComponent<TextMeshProUGUI>();
            phTmp.text = placeholderText;
            phTmp.fontSize = 36f;
            phTmp.fontStyle = FontStyles.Italic;
            phTmp.alignment = TextAlignmentOptions.MidlineLeft;
            phTmp.color = new Color(0.65f, 0.68f, 0.76f, 0.75f);

            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.transform.SetParent(textAreaGo.transform, false);
            var txtRect = textGo.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = Vector2.zero;
            txtRect.offsetMax = Vector2.zero;

            var txtTmp = textGo.AddComponent<TextMeshProUGUI>();
            txtTmp.text = string.Empty;
            txtTmp.fontSize = 36f;
            txtTmp.alignment = TextAlignmentOptions.MidlineLeft;
            txtTmp.color = Color.white;

            var input = rootGo.GetComponent<TMP_InputField>();
            input.textViewport = textAreaRect;
            input.textComponent = txtTmp;
            input.placeholder = phTmp;
            input.contentType = contentType;
            return input;
        }

        private static Slider FindOrCreateSlider(
            Transform parent,
            string sliderName,
            Vector2 anchoredPos,
            Vector2 size,
            Color fillColor,
            float defaultValue)
        {
            Transform existing = parent.Find(sliderName);
            if (existing != null && existing.TryGetComponent(out Slider existingSlider))
            {
                return existingSlider;
            }

            var rootGo = new GameObject(sliderName, typeof(RectTransform), typeof(Slider));
            Undo.RegisterCreatedObjectUndo(rootGo, $"Create {sliderName}");
            rootGo.transform.SetParent(parent, false);

            var rootRect = rootGo.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0.5f, 0.5f);
            rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.anchoredPosition = anchoredPos;
            rootRect.sizeDelta = size;

            var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(rootGo.transform, false);
            var bgRect = bgGo.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0f, 0.25f);
            bgRect.anchorMax = new Vector2(1f, 0.75f);
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            bgGo.GetComponent<Image>().color = new Color(0.16f, 0.19f, 0.27f, 1f);

            var fillAreaGo = new GameObject("Fill Area", typeof(RectTransform));
            fillAreaGo.transform.SetParent(rootGo.transform, false);
            var fillAreaRect = fillAreaGo.GetComponent<RectTransform>();
            fillAreaRect.anchorMin = new Vector2(0f, 0.25f);
            fillAreaRect.anchorMax = new Vector2(1f, 0.75f);
            fillAreaRect.offsetMin = new Vector2(10f, 0f);
            fillAreaRect.offsetMax = new Vector2(-10f, 0f);

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(fillAreaGo.transform, false);
            var fillRect = fillGo.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            fillGo.GetComponent<Image>().color = fillColor;

            var handleAreaGo = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleAreaGo.transform.SetParent(rootGo.transform, false);
            var handleAreaRect = handleAreaGo.GetComponent<RectTransform>();
            handleAreaRect.anchorMin = Vector2.zero;
            handleAreaRect.anchorMax = Vector2.one;
            handleAreaRect.offsetMin = new Vector2(20f, 0f);
            handleAreaRect.offsetMax = new Vector2(-20f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(handleAreaGo.transform, false);
            var handleRect = handleGo.GetComponent<RectTransform>();
            handleRect.sizeDelta = new Vector2(48f, 48f);
            var handleImg = handleGo.GetComponent<Image>();
            handleImg.color = Color.white;

            Slider slider = rootGo.GetComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = defaultValue;
            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImg;
            return slider;
        }

        private static void EnsureFolderExists(string assetFolderPath)
        {
            string normalized = assetFolderPath.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(normalized))
            {
                return;
            }

            string[] parts = normalized.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static string CombineAssetPath(string folder, string child)
        {
            return Path.Combine(folder, child).Replace('\\', '/');
        }
    }
}
