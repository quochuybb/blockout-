using System.Collections.Generic;
using UnityEngine;
using BlockOut.Core;
using BlockOut.Data;
using BlockOut.Gameplay;

namespace BlockOut.Managers
{
    /// <summary>
    /// Reads <see cref="LevelDataSO"/>, <see cref="BoardConfigSO"/>, and <see cref="BlockShapeSO"/>
    /// to build the playable board, obstacles, walls, exit gates, and color blocks.
    /// </summary>
    public class LoadMapManager : MonoBehaviour
    {
        [Header("Scene Hierarchy")]
        [SerializeField] private Transform mapRoot;

        [Header("Fallback Config & Prefabs")]
        [Tooltip("Used when LevelDataSO.boardConfig is not assigned.")]
        [SerializeField] private BoardConfigSO defaultBoardConfig;
        [Tooltip("Optional unit cell prefab for multi-cell blocks when BlockShapeSO.customPrefab is null.")]
        [SerializeField] private GameObject blockCellPrefab;

        private readonly List<GameObject> _spawnedObjects = new List<GameObject>();
        private readonly Dictionary<int, BlockView> _spawnedBlocks = new Dictionary<int, BlockView>();

        public LevelDataSO CurrentLevelData { get; private set; }
        public BoardConfigSO ActiveBoardConfig { get; private set; }
        public IReadOnlyDictionary<int, BlockView> SpawnedBlocks => _spawnedBlocks;

        private void Awake()
        {
            if (FindFirstObjectByType<BoardCameraFitter>(FindObjectsInactive.Include) == null)
            {
                Camera mainCam = Camera.main;
                if (mainCam != null)
                {
                    mainCam.gameObject.AddComponent<BoardCameraFitter>();
                }
            }
        }

        public void LoadLevel(LevelDataSO levelData)
        {
            if (levelData == null)
            {
                Debug.LogError("[LoadMapManager] LevelDataSO is null.");
                return;
            }

            BoardConfigSO config = levelData.boardConfig != null ? levelData.boardConfig : defaultBoardConfig;
            if (config == null)
            {
                Debug.LogError($"[LoadMapManager] Missing BoardConfigSO on {levelData.name} and no defaultBoardConfig assigned.");
                return;
            }

            if (!levelData.ValidateLevel(out string validationError))
            {
                Debug.LogWarning($"[LoadMapManager] Level '{levelData.name}' validation warning: {validationError}", levelData);
            }

            ClearCurrentMap();

            CurrentLevelData = levelData;
            ActiveBoardConfig = config;

            Transform root = EnsureMapRoot();
            Transform floorRoot = CreateSectionRoot("Floor", root);
            Transform wallRoot = CreateSectionRoot("WallsAndGates", root);
            Transform obstacleRoot = CreateSectionRoot("Obstacles", root);
            Transform blockRoot = CreateSectionRoot("Blocks", root);

            BuildFloorCells(levelData, config, floorRoot);
            BuildBlockedCells(levelData, config, obstacleRoot);

            HashSet<(WallDirection wall, Vector2Int cell)> gateEdges = BuildExitGates(levelData, config, wallRoot);
            BuildOuterWalls(levelData, config, gateEdges, wallRoot);
            BuildBlocks(levelData, config, blockRoot);

            GameEvents.RaiseLevelLoaded(levelData);
        }

        public void ClearCurrentMap()
        {
            for (int i = 0; i < _spawnedObjects.Count; i++)
            {
                if (_spawnedObjects[i] != null)
                {
                    Destroy(_spawnedObjects[i]);
                }
            }

            _spawnedObjects.Clear();
            _spawnedBlocks.Clear();
            CurrentLevelData = null;
            ActiveBoardConfig = null;
        }

        private Transform EnsureMapRoot()
        {
            if (mapRoot == null)
            {
                var rootObj = new GameObject("MapRoot");
                mapRoot = rootObj.transform;
            }
            return mapRoot;
        }

        private Transform CreateSectionRoot(string sectionName, Transform parent)
        {
            var go = new GameObject(sectionName);
            go.transform.SetParent(parent, false);
            _spawnedObjects.Add(go);
            return go.transform;
        }

        private void BuildFloorCells(LevelDataSO levelData, BoardConfigSO config, Transform parent)
        {
            for (int y = 0; y < levelData.rows; y++)
            {
                for (int x = 0; x < levelData.cols; x++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (!levelData.IsPlayableCell(cell))
                    {
                        continue;
                    }

                    Vector3 worldPos = config.GridToWorld(cell, levelData.rows, levelData.cols);
                    GameObject tile = SpawnVisual(config.cellTilePrefab, $"Cell_{x}_{y}", worldPos, Quaternion.identity, parent, config.cellSize);
                    if (config.cellTilePrefab == null)
                    {
                        ApplyVisualTint(tile, new Color(0.22f, 0.24f, 0.29f, 1f), null);
                    }
                }
            }
        }

        private void BuildBlockedCells(LevelDataSO levelData, BoardConfigSO config, Transform parent)
        {
            for (int i = 0; i < levelData.blockedCells.Count; i++)
            {
                Vector2Int cell = levelData.blockedCells[i];
                if (!levelData.IsPlayableCell(cell))
                {
                    continue;
                }

                Vector3 worldPos = config.GridToWorld(cell, levelData.rows, levelData.cols);
                worldPos.z = -0.05f;

                GameObject prefab = config.obstaclePrefab != null ? config.obstaclePrefab : config.wallPrefab;
                GameObject obstacle = SpawnVisual(prefab, $"Obstacle_{cell.x}_{cell.y}", worldPos, Quaternion.identity, parent, config.cellSize);
                if (prefab == null)
                {
                    ApplyVisualTint(obstacle, new Color(0.12f, 0.12f, 0.14f, 1f), null);
                }
            }
        }

        private HashSet<(WallDirection wall, Vector2Int cell)> BuildExitGates(
            LevelDataSO levelData,
            BoardConfigSO config,
            Transform parent)
        {
            var gateEdges = new HashSet<(WallDirection wall, Vector2Int cell)>();

            for (int i = 0; i < levelData.exits.Count; i++)
            {
                ExitGateData exit = levelData.exits[i];
                if (exit.length < 1)
                {
                    continue;
                }

                for (int k = 0; k < exit.length; k++)
                {
                    gateEdges.Add((exit.wall, LevelDataSO.GetGateCell(exit, k)));
                }

                Vector2Int firstCell = LevelDataSO.GetGateCell(exit, 0);
                Vector2Int lastCell = LevelDataSO.GetGateCell(exit, exit.length - 1);
                Vector3 firstWorld = config.GridToWorld(firstCell, levelData.rows, levelData.cols);
                Vector3 lastWorld = config.GridToWorld(lastCell, levelData.rows, levelData.cols);

                Vector2Int outward = LevelDataSO.GetOutwardDirection(exit.wall);
                Vector3 edgeOffset = new Vector3(outward.x, outward.y, 0f) * (config.StepSize * 0.5f);
                Vector3 gatePos = (firstWorld + lastWorld) * 0.5f + edgeOffset;
                gatePos.z = -0.05f;

                Quaternion rotation = GetWallRotation(exit.wall);
                GameObject gateObj = SpawnVisual(
                    config.exitGatePrefab,
                    $"ExitGate_{exit.color}_{i}",
                    gatePos,
                    rotation,
                    parent,
                    config.cellSize);

                Vector3 scale = gateObj.transform.localScale;
                float thicknessMultiplier = config.exitGatePrefab == null ? 0.25f : 1f;
                gateObj.transform.localScale = new Vector3(scale.x * exit.length, scale.y * thicknessMultiplier, scale.z);

                ApplyPaletteColor(gateObj, config, exit.color);
            }

            return gateEdges;
        }

        private void BuildOuterWalls(
            LevelDataSO levelData,
            BoardConfigSO config,
            HashSet<(WallDirection wall, Vector2Int cell)> gateEdges,
            Transform parent)
        {
            WallDirection[] directions =
            {
                WallDirection.Top,
                WallDirection.Bottom,
                WallDirection.Left,
                WallDirection.Right
            };

            for (int y = 0; y < levelData.rows; y++)
            {
                for (int x = 0; x < levelData.cols; x++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (!levelData.IsPlayableCell(cell))
                    {
                        continue;
                    }

                    Vector3 cellWorld = config.GridToWorld(cell, levelData.rows, levelData.cols);

                    for (int d = 0; d < directions.Length; d++)
                    {
                        WallDirection dir = directions[d];
                        Vector2Int outward = LevelDataSO.GetOutwardDirection(dir);
                        Vector2Int neighbor = cell + outward;

                        if (levelData.IsPlayableCell(neighbor) || gateEdges.Contains((dir, cell)))
                        {
                            continue;
                        }

                        Vector3 wallPos = cellWorld + new Vector3(outward.x, outward.y, 0f) * (config.StepSize * 0.5f);
                        wallPos.z = -0.05f;

                        GameObject wallObj = SpawnVisual(
                            config.wallPrefab,
                            $"Wall_{dir}_{x}_{y}",
                            wallPos,
                            GetWallRotation(dir),
                            parent,
                            config.cellSize);

                        if (config.wallPrefab == null)
                        {
                            Vector3 scale = wallObj.transform.localScale;
                            wallObj.transform.localScale = new Vector3(scale.x, scale.y * 0.2f, scale.z);
                            ApplyVisualTint(wallObj, new Color(0.45f, 0.47f, 0.52f, 1f), null);
                        }
                    }
                }
            }
        }

        private void BuildBlocks(LevelDataSO levelData, BoardConfigSO config, Transform parent)
        {
            for (int i = 0; i < levelData.blocks.Count; i++)
            {
                BlockPlacementData placement = levelData.blocks[i];
                if (placement.shape == null)
                {
                    Debug.LogWarning($"[LoadMapManager] Block index {i} in '{levelData.name}' has no BlockShapeSO.");
                    continue;
                }

                Vector3 anchorWorld = config.GridToWorld(placement.anchor, levelData.rows, levelData.cols);
                anchorWorld.z = -0.1f;

                GameObject blockRoot;
                if (placement.shape.customPrefab != null)
                {
                    blockRoot = Instantiate(placement.shape.customPrefab, anchorWorld, Quaternion.identity, parent);
                    blockRoot.name = $"Block_{i}_{placement.color}";
                }
                else
                {
                    blockRoot = new GameObject($"Block_{i}_{placement.color}");
                    blockRoot.transform.SetParent(parent, false);
                    blockRoot.transform.position = anchorWorld;

                    for (int c = 0; c < placement.shape.localCells.Count; c++)
                    {
                        Vector2Int localCell = placement.shape.localCells[c];
                        Vector3 localOffset = new Vector3(localCell.x * config.StepSize, localCell.y * config.StepSize, 0f);
                        GameObject part = SpawnVisual(
                            blockCellPrefab,
                            $"Part_{localCell.x}_{localCell.y}",
                            anchorWorld + localOffset,
                            Quaternion.identity,
                            blockRoot.transform,
                            config.cellSize * 0.92f,
                            trackInSpawnList: false);
                        part.transform.localPosition = localOffset;
                    }
                }

                ApplyPaletteColor(blockRoot, config, placement.color);

                BlockView view = blockRoot.GetComponent<BlockView>();
                if (view == null)
                {
                    view = blockRoot.AddComponent<BlockView>();
                }
                view.Initialize(i, placement.color, config.dragMoveSpeed);

                _spawnedObjects.Add(blockRoot);
                _spawnedBlocks[i] = view;
            }
        }

        private GameObject SpawnVisual(
            GameObject prefab,
            string objectName,
            Vector3 worldPos,
            Quaternion rotation,
            Transform parent,
            float fallbackSize,
            bool trackInSpawnList = true)
        {
            GameObject instance;
            if (prefab != null)
            {
                instance = Instantiate(prefab, worldPos, rotation, parent);
            }
            else
            {
                instance = GameObject.CreatePrimitive(PrimitiveType.Quad);
                instance.transform.SetParent(parent, false);
                instance.transform.SetPositionAndRotation(worldPos, rotation);
                instance.transform.localScale = new Vector3(fallbackSize, fallbackSize, 1f);
            }

            instance.name = objectName;
            if (trackInSpawnList)
            {
                _spawnedObjects.Add(instance);
            }
            return instance;
        }

        private static Quaternion GetWallRotation(WallDirection wall)
        {
            return (wall == WallDirection.Left || wall == WallDirection.Right)
                ? Quaternion.Euler(0f, 0f, 90f)
                : Quaternion.identity;
        }

        private static void ApplyPaletteColor(GameObject target, BoardConfigSO config, BlockColor blockColor)
        {
            Color displayColor = config.GetColor(blockColor);
            Material customMaterial = null;

            for (int i = 0; i < config.colorPalette.Count; i++)
            {
                if (config.colorPalette[i].blockColor == blockColor)
                {
                    customMaterial = config.colorPalette[i].material;
                    break;
                }
            }

            ApplyVisualTint(target, displayColor, customMaterial);
        }

        private static void ApplyVisualTint(GameObject target, Color color, Material material)
        {
            SpriteRenderer[] sprites = target.GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < sprites.Length; i++)
            {
                sprites[i].color = color;
            }

            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] is SpriteRenderer)
                {
                    continue;
                }

                if (material != null)
                {
                    renderers[i].sharedMaterial = material;
                }
                else
                {
                    renderers[i].material.color = color;
                }
            }
        }
    }
}
