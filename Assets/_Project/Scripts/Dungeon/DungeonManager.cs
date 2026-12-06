using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Procedurally generates an Isaac-style interconnected grid of rooms for Level 1,
/// manages room progression, combat triggers, minimap data, and the final room clear.
/// Locks access to the final room until all prior rooms have been fully cleared.
/// </summary>
public class DungeonManager : MonoBehaviour
{
    public static DungeonManager Instance { get; private set; }

    [Header("Dungeon Configuration")]
    [SerializeField, Range(4, 10)] private int targetRoomCount = 6;
    [SerializeField] private Vector2 roomDimensions = new Vector2(24f, 16f);
    [SerializeField] private float corridorWidth = 4f;
    [SerializeField] private float wallHeight = 3.5f;
    [SerializeField] private float wallThickness = 1.2f;
    [SerializeField] private float spacingX = 32f;
    [SerializeField] private float spacingZ = 24f;

    [Header("Encounter Tuning")]
    [SerializeField] private int enemiesPerCombatRoom = 3;
    [SerializeField] private int enemiesInFinalRoom = 5;

    [Header("Prefabs & Materials")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private GameObject healthPickupPrefab;
    [SerializeField] private GameObject treePrefab;
    [SerializeField] private GameObject bushPrefab;
    [SerializeField] private GameObject rockPrefab;
    [SerializeField] private Material floorMaterial;
    [SerializeField] private Material wallMaterial;
    [SerializeField] private Material doorLockedMaterial;
    [SerializeField] private Material doorOpenMaterial;
    [SerializeField] private Material portalMaterial;

    [Header("Forest Dressing")]
    [SerializeField] private ForestDresser forestDresser;

    [Header("Terrain Details (hierba)")]
    [SerializeField] private LevelGrassDetails levelGrass;

    [Header("UI Reference")]
    [SerializeField] private GameObject victoryPanel;

    private readonly Dictionary<Vector2Int, DungeonRoom> rooms = new Dictionary<Vector2Int, DungeonRoom>();
    private readonly HashSet<Vector2Int> generatedCoords = new HashSet<Vector2Int>();
    private Vector2Int finalRoomCoord;
    private DungeonRoom activeRoom;
    private int clearedRoomsCount;
    private int totalKills;
    private float startTime;
    private bool levelCompleted;
    private bool isFinalRoomUnlocked;

    public int TotalRooms => targetRoomCount;
    public int ClearedRooms => levelCompleted ? targetRoomCount : clearedRoomsCount;
    public int TotalKills => totalKills;
    public float ElapsedTime => Time.time - startTime;
    public DungeonRoom ActiveRoom => activeRoom;
    public IReadOnlyDictionary<Vector2Int, DungeonRoom> AllRooms => rooms;
    public Vector2Int FinalRoomCoord => finalRoomCoord;
    public bool IsLevelCompleted => levelCompleted;
    public bool IsFinalRoomUnlocked => isFinalRoomUnlocked;

    /// <summary>Total de salas de combate que se deben limpiar antes de la sala final.</summary>
    public int TotalCombatRooms
    {
        get
        {
            int count = 0;
            foreach (KeyValuePair<Vector2Int, DungeonRoom> pair in rooms)
            {
                if (pair.Value.Type == RoomType.Combat) count++;
            }
            return count;
        }
    }

    /// <summary>Cantidad de salas de combate actualmente limpiadas.</summary>
    public int ClearedCombatRooms
    {
        get
        {
            int count = 0;
            foreach (KeyValuePair<Vector2Int, DungeonRoom> pair in rooms)
            {
                if (pair.Value.Type == RoomType.Combat && pair.Value.IsCleared) count++;
            }
            return count;
        }
    }

    /// <summary>Indica si todas las salas previas a la final (inicio y combate) han sido completadas.</summary>
    public bool AreAllPreFinalRoomsCleared()
    {
        foreach (KeyValuePair<Vector2Int, DungeonRoom> pair in rooms)
        {
            if (pair.Value.Type == RoomType.Combat && !pair.Value.IsCleared)
            {
                return false;
            }
        }
        return true;
    }

    public event Action<DungeonRoom> RoomEntered;
    public event Action<DungeonRoom> RoomCleared;
    public event Action FinalRoomUnlocked;
    public event Action LevelFinished;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        startTime = Time.time;
        LoadAssetsIfMissing();
        GenerateDungeon();
        SetupPlayerPosition();
    }

    private void LoadAssetsIfMissing()
    {
        if (enemyPrefab == null)
            enemyPrefab = Resources.Load<GameObject>("Enemies/Enemy") ??
                          AssetDatabaseLoad<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy.prefab");

        if (healthPickupPrefab == null)
            healthPickupPrefab = AssetDatabaseLoad<GameObject>("Assets/_Project/Prefabs/Collectibles/HealthPickup.prefab");

        if (treePrefab == null)
            treePrefab = AssetDatabaseLoad<GameObject>("Assets/_Project/Art/Environment/Nature/Tree.fbx");
        if (bushPrefab == null)
            bushPrefab = AssetDatabaseLoad<GameObject>("Assets/_Project/Art/Environment/Nature/Bush.fbx");
        if (rockPrefab == null)
            rockPrefab = AssetDatabaseLoad<GameObject>("Assets/_Project/Art/Environment/Nature/Rock_1.fbx");

        if (floorMaterial == null)
            floorMaterial = AssetDatabaseLoad<Material>("Assets/_Project/Materials/Mat_Island.mat");

        if (wallMaterial == null)
        {
            Shader standardShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            wallMaterial = new Material(standardShader) { color = new Color(0.28f, 0.28f, 0.32f) };
        }

        if (doorLockedMaterial == null)
        {
            Shader standardShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            doorLockedMaterial = new Material(standardShader) { color = new Color(0.85f, 0.15f, 0.15f) };
        }

        if (doorOpenMaterial == null)
        {
            Shader standardShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            doorOpenMaterial = new Material(standardShader) { color = new Color(0.2f, 0.8f, 0.3f) };
        }

        if (portalMaterial == null)
        {
            Shader standardShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            portalMaterial = new Material(standardShader) { color = new Color(0.1f, 0.85f, 0.95f) };
        }

        if (forestDresser == null) forestDresser = GetComponent<ForestDresser>();
        if (forestDresser == null) forestDresser = gameObject.AddComponent<ForestDresser>();
        forestDresser.Initialize();
    }

    private static T AssetDatabaseLoad<T>(string path) where T : UnityEngine.Object
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
#else
        return null;
#endif
    }

    private void GenerateDungeon()
    {
        // 1. Generate room coordinates on a grid (Random Walk with branching)
        generatedCoords.Clear();
        rooms.Clear();
        isFinalRoomUnlocked = false;

        Vector2Int startCoord = Vector2Int.zero;
        generatedCoords.Add(startCoord);

        Vector2Int[] directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        System.Random random = new System.Random();

        while (generatedCoords.Count < targetRoomCount)
        {
            List<Vector2Int> currentList = new List<Vector2Int>(generatedCoords);
            Vector2Int branchFrom = currentList[random.Next(currentList.Count)];
            Vector2Int chosenDir = directions[random.Next(directions.Length)];
            Vector2Int candidate = branchFrom + chosenDir;

            generatedCoords.Add(candidate);
        }

        // 2. Identify the Final Room (furthest from start)
        int maxDist = -1;
        foreach (Vector2Int coord in generatedCoords)
        {
            int dist = Mathf.Abs(coord.x) + Mathf.Abs(coord.y);
            if (dist > maxDist)
            {
                maxDist = dist;
                finalRoomCoord = coord;
            }
        }

        // 3. Instantiate physical rooms and corridors
        foreach (Vector2Int coord in generatedCoords)
        {
            RoomType type = (coord == startCoord) ? RoomType.Start :
                            (coord == finalRoomCoord) ? RoomType.Final : RoomType.Combat;

            int enemies = (type == RoomType.Final) ? enemiesInFinalRoom : enemiesPerCombatRoom;
            BuildRoom(coord, type, enemies);
        }

        // 4. Connect adjacent rooms with doorways
        foreach (KeyValuePair<Vector2Int, DungeonRoom> pair in rooms)
        {
            Vector2Int coord = pair.Key;
            DungeonRoom room = pair.Value;

            BuildDoorwayIfNeighbor(room, coord, Vector2Int.up, "Door_North");
            BuildDoorwayIfNeighbor(room, coord, Vector2Int.down, "Door_South");
            BuildDoorwayIfNeighbor(room, coord, Vector2Int.right, "Door_East");
            BuildDoorwayIfNeighbor(room, coord, Vector2Int.left, "Door_West");
        }

        // 5. Ambientar el conjunto como bosque low-poly (suelo, lindes, puentes, atmósfera)
        DecorateForest();

        // 6. Bloquear el acceso a la sala final con la pared roja hasta limpiar todas las salas
        InitializeFinalRoomLock();

        // Reveal adjacent rooms to Start on minimap
        if (rooms.TryGetValue(startCoord, out DungeonRoom startRoom))
        {
            startRoom.MarkDiscovered();
            activeRoom = startRoom;
            RevealNeighbors(startCoord);
        }
    }

    /// <summary>
    /// Aplica la ambientación de bosque sobre el dungeon ya generado. Es puramente visual:
    /// conserva colliders de muros, suelos y puertas, y no toca spawns ni progresión.
    /// </summary>
private void DecorateForest()
    {
        if (forestDresser == null) return;
        forestDresser.Initialize();
        forestDresser.ClearPropAnchors();

        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        foreach (KeyValuePair<Vector2Int, DungeonRoom> pair in rooms)
        {
            Vector3 p = pair.Value.transform.position;
            min.x = Mathf.Min(min.x, p.x - roomDimensions.x * 0.5f);
            min.y = Mathf.Min(min.y, p.z - roomDimensions.y * 0.5f);
            max.x = Mathf.Max(max.x, p.x + roomDimensions.x * 0.5f);
            max.y = Mathf.Max(max.y, p.z + roomDimensions.y * 0.5f);
        }

        forestDresser.BuildGround(min, max);
        List<Bounds> protectedAreas = BuildForestClearanceZones(forestDresser.ExteriorClearance);

        foreach (KeyValuePair<Vector2Int, DungeonRoom> pair in rooms)
        {
            DressRoomWalls(pair.Value.transform);
            forestDresser.DressRoom(pair.Value.transform, pair.Value.Type, roomDimensions, pair.Key);
        }

        forestDresser.ScatterExterior(min, max, protectedAreas);
        PaintTerrainGrass(min, max);
        forestDresser.ApplyAtmosphere();
    }

private List<Bounds> BuildForestClearanceZones(float clearance)
    {
        List<Bounds> protectedAreas = new List<Bounds>(rooms.Count + generatedCoords.Count * 2);
        const float height = 20f;

        foreach (KeyValuePair<Vector2Int, DungeonRoom> pair in rooms)
        {
            Vector3 center = pair.Value.transform.position;
            Vector3 size = new Vector3(roomDimensions.x + clearance * 2f, height, roomDimensions.y + clearance * 2f);
            protectedAreas.Add(new Bounds(center, size));
        }

        foreach (Vector2Int coord in generatedCoords)
        {
            Vector3 center = new Vector3(coord.x * spacingX, 0f, coord.y * spacingZ);
            if (generatedCoords.Contains(coord + Vector2Int.up))
            {
                float gap = Mathf.Max(0f, spacingZ - roomDimensions.y);
                Vector3 hallCenter = center + new Vector3(0f, 0f, roomDimensions.y * 0.5f + gap * 0.5f);
                Vector3 hallSize = new Vector3(corridorWidth + clearance * 2f, height, gap + clearance * 2f);
                protectedAreas.Add(new Bounds(hallCenter, hallSize));
            }

            if (generatedCoords.Contains(coord + Vector2Int.right))
            {
                float gap = Mathf.Max(0f, spacingX - roomDimensions.x);
                Vector3 hallCenter = center + new Vector3(roomDimensions.x * 0.5f + gap * 0.5f, 0f, 0f);
                Vector3 hallSize = new Vector3(gap + clearance * 2f, height, corridorWidth + clearance * 2f);
                protectedAreas.Add(new Bounds(hallCenter, hallSize));
            }
        }

        return protectedAreas;
    }

/// <summary>
    /// Pinta la hierba de Terrain Details en exterior y bordes/esquinas de salas, respetando puentes,
    /// puertas, centro de combate y arboles/rocas colocados.
    /// </summary>
    private void PaintTerrainGrass(Vector2 min, Vector2 max)
    {
        if (levelGrass == null) levelGrass = FindObjectOfType<LevelGrassDetails>();
        if (levelGrass == null) return;

        List<LevelGrassDetails.RoomArea> roomAreas = new List<LevelGrassDetails.RoomArea>(rooms.Count);
        foreach (KeyValuePair<Vector2Int, DungeonRoom> pair in rooms)
        {
            Vector2Int coord = pair.Key;
            Vector3 c = pair.Value.transform.position;
            roomAreas.Add(new LevelGrassDetails.RoomArea
            {
                bounds = new Rect(
                    c.x - roomDimensions.x * 0.5f,
                    c.z - roomDimensions.y * 0.5f,
                    roomDimensions.x,
                    roomDimensions.y),
                isFinal = pair.Value.Type == RoomType.Final,
                hasNorthDoor = generatedCoords.Contains(coord + Vector2Int.up),
                hasSouthDoor = generatedCoords.Contains(coord + Vector2Int.down),
                hasEastDoor = generatedCoords.Contains(coord + Vector2Int.right),
                hasWestDoor = generatedCoords.Contains(coord + Vector2Int.left),
                corridorWidth = corridorWidth,
                wallThickness = wallThickness
            });
        }

        List<Rect> blockedPaths = new List<Rect>(generatedCoords.Count * 2);
        const float railPad = 0.45f;
        const float doorApron = 2.2f;
        foreach (Vector2Int coord in generatedCoords)
        {
            Vector3 center = new Vector3(coord.x * spacingX, 0f, coord.y * spacingZ);
            if (generatedCoords.Contains(coord + Vector2Int.up))
            {
                float gap = Mathf.Max(0f, spacingZ - roomDimensions.y);
                blockedPaths.Add(new Rect(
                    center.x - (corridorWidth * 0.5f + railPad),
                    center.z + roomDimensions.y * 0.5f - doorApron,
                    corridorWidth + railPad * 2f,
                    gap + doorApron * 2f));
            }
            if (generatedCoords.Contains(coord + Vector2Int.right))
            {
                float gap = Mathf.Max(0f, spacingX - roomDimensions.x);
                blockedPaths.Add(new Rect(
                    center.x + roomDimensions.x * 0.5f - doorApron,
                    center.z - (corridorWidth * 0.5f + railPad),
                    gap + doorApron * 2f,
                    corridorWidth + railPad * 2f));
            }
        }

        levelGrass.Build(min, max, roomAreas, blockedPaths, forestDresser != null ? forestDresser.PropAnchors : null);
    }



    /// <summary>Oculta el renderer de los muros (conservando su collider) y planta su linde de árboles.</summary>
    private void DressRoomWalls(Transform room)
    {
        List<Transform> walls = new List<Transform>();
        for (int i = 0; i < room.childCount; i++)
        {
            Transform child = room.GetChild(i);
            if (child.name == "Wall") walls.Add(child);
        }

        for (int i = 0; i < walls.Count; i++)
        {
            Transform wall = walls[i];
            Renderer renderer = wall.GetComponent<Renderer>();
            if (renderer != null) renderer.enabled = false;
            forestDresser.DressWallSegment(room, wall.localPosition, wall.localScale);
        }
    }

    private void BuildRoom(Vector2Int coord, RoomType type, int enemies)
    {
        Vector3 worldPos = new Vector3(coord.x * spacingX, 0f, coord.y * spacingZ);
        GameObject roomObj = new GameObject($"Room_{coord.x}_{coord.y}_{type}");
        roomObj.transform.SetParent(transform, false);
        roomObj.transform.position = worldPos;

        DungeonRoom roomComponent = roomObj.AddComponent<DungeonRoom>();
        roomComponent.Setup(coord, type, roomDimensions, enemyPrefab, enemies);

        // Room trigger for player detection
        BoxCollider roomTrigger = roomObj.AddComponent<BoxCollider>();
        roomTrigger.isTrigger = true;
        roomTrigger.size = new Vector3(roomDimensions.x - 1f, 5f, roomDimensions.y - 1f);
        roomTrigger.center = new Vector3(0f, 2.5f, 0f);

        // Floor
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
        floor.name = "Floor";
        floor.layer = LayerMask.NameToLayer("Ground");
        if (floor.layer < 0) floor.layer = 9;
        floor.transform.SetParent(roomObj.transform, false);
        floor.transform.localPosition = Vector3.zero;
        floor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        floor.transform.localScale = new Vector3(roomDimensions.x, roomDimensions.y, 1f);

        Renderer floorRenderer = floor.GetComponent<Renderer>();
        if (floorRenderer != null)
        {
            Material roomFloor = forestDresser != null ? forestDresser.PickFloor(coord) : null;
            if (roomFloor != null) floorRenderer.sharedMaterial = roomFloor;
            else if (floorMaterial != null) floorRenderer.sharedMaterial = floorMaterial;
        }

        // BoxCollider on floor
        Destroy(floor.GetComponent<MeshCollider>());
        BoxCollider floorCol = floor.AddComponent<BoxCollider>();
        floorCol.size = new Vector3(1f, 1f, 0.2f);
        floorCol.center = new Vector3(0f, 0f, 0.1f);

        // Surrounding walls
        BuildRoomWalls(roomObj, coord);

        // Room dressing (decorations)
        DressRoom(roomObj, coord, type);

        if (type == RoomType.Combat || type == RoomType.Final)
            SpawnRecoveryItems(roomObj, coord, type);

        // Visual Presentation Banners
        if (type == RoomType.Start)
        {
            CreateRoomBanner(roomObj, "NIVEL 1: ENTRADA", "Explora y limpia todas las salas para abrir la Sala Final\nWASD: Moverse  |  Click Izq: Disparar");
        }
        else if (type == RoomType.Final)
        {
            CreateRoomBanner(roomObj, "SALA FINAL", "Elimina a los guardianes para activar el portal");
            GameObject portal = CreateExitPortal(roomObj);
            roomComponent.SetPortalObject(portal);
        }

        rooms.Add(coord, roomComponent);
    }

    private void SpawnRecoveryItems(GameObject roomObj, Vector2Int coord, RoomType type)
    {
        if (healthPickupPrefab == null) return;

        int count = type == RoomType.Final ? 2 : 1;
        float side = ((coord.x + coord.y) & 1) == 0 ? 1f : -1f;
        for (int i = 0; i < count; i++)
        {
            float x = i == 0 ? 0f : 4f * side;
            float z = (i == 0 ? -5f : 4f) * (((coord.x - coord.y) & 1) == 0 ? 1f : -1f);
            GameObject pickup = Instantiate(healthPickupPrefab, roomObj.transform);
            pickup.name = "HealthPickup";
            pickup.transform.localPosition = new Vector3(x, 0.65f, z);
            pickup.transform.localRotation = Quaternion.identity;
        }
    }

    private void CreateRoomBanner(GameObject parent, string title, string subtitle)
    {
        GameObject bannerObj = new GameObject("RoomBanner");
        bannerObj.transform.SetParent(parent.transform, false);
        bannerObj.transform.localPosition = new Vector3(0f, 4.35f, roomDimensions.y * 0.24f);
        bannerObj.transform.localRotation = Quaternion.Euler(30f, 45f, 0f);

        TextMeshPro tmp = bannerObj.AddComponent<TextMeshPro>();
        tmp.text = $"<b>{title}</b>\n<size=65%><color=#AADDFF>{subtitle}</color></size>";
        tmp.fontSize = 6.2f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        tmp.rectTransform.sizeDelta = new Vector2(22f, 5f);
    }

    private void BuildRoomWalls(GameObject roomObj, Vector2Int coord)
    {
        float halfW = roomDimensions.x * 0.5f;
        float halfD = roomDimensions.y * 0.5f;
        float halfDoor = corridorWidth * 0.5f;

        // North Wall (+Z)
        if (generatedCoords.Contains(coord + Vector2Int.up))
        {
            CreateWallSegment(roomObj, new Vector3(-(halfW + halfDoor) * 0.5f, wallHeight * 0.5f, halfD),
                new Vector3(halfW - halfDoor, wallHeight, wallThickness));
            CreateWallSegment(roomObj, new Vector3((halfW + halfDoor) * 0.5f, wallHeight * 0.5f, halfD),
                new Vector3(halfW - halfDoor, wallHeight, wallThickness));
        }
        else
        {
            CreateWallSegment(roomObj, new Vector3(0f, wallHeight * 0.5f, halfD),
                new Vector3(roomDimensions.x, wallHeight, wallThickness));
        }

        // South Wall (-Z)
        if (generatedCoords.Contains(coord + Vector2Int.down))
        {
            CreateWallSegment(roomObj, new Vector3(-(halfW + halfDoor) * 0.5f, wallHeight * 0.5f, -halfD),
                new Vector3(halfW - halfDoor, wallHeight, wallThickness));
            CreateWallSegment(roomObj, new Vector3((halfW + halfDoor) * 0.5f, wallHeight * 0.5f, -halfD),
                new Vector3(halfW - halfDoor, wallHeight, wallThickness));
        }
        else
        {
            CreateWallSegment(roomObj, new Vector3(0f, wallHeight * 0.5f, -halfD),
                new Vector3(roomDimensions.x, wallHeight, wallThickness));
        }

        // East Wall (+X)
        if (generatedCoords.Contains(coord + Vector2Int.right))
        {
            CreateWallSegment(roomObj, new Vector3(halfW, wallHeight * 0.5f, -(halfD + halfDoor) * 0.5f),
                new Vector3(wallThickness, wallHeight, halfD - halfDoor));
            CreateWallSegment(roomObj, new Vector3(halfW, wallHeight * 0.5f, (halfD + halfDoor) * 0.5f),
                new Vector3(wallThickness, wallHeight, halfD - halfDoor));
        }
        else
        {
            CreateWallSegment(roomObj, new Vector3(halfW, wallHeight * 0.5f, 0f),
                new Vector3(wallThickness, wallHeight, roomDimensions.y));
        }

        // West Wall (-X)
        if (generatedCoords.Contains(coord + Vector2Int.left))
        {
            CreateWallSegment(roomObj, new Vector3(-halfW, wallHeight * 0.5f, -(halfD + halfDoor) * 0.5f),
                new Vector3(wallThickness, wallHeight, halfD - halfDoor));
            CreateWallSegment(roomObj, new Vector3(-halfW, wallHeight * 0.5f, (halfD + halfDoor) * 0.5f),
                new Vector3(wallThickness, wallHeight, halfD - halfDoor));
        }
        else
        {
            CreateWallSegment(roomObj, new Vector3(-halfW, wallHeight * 0.5f, 0f),
                new Vector3(wallThickness, wallHeight, roomDimensions.y));
        }
    }

    private void CreateWallSegment(GameObject parent, Vector3 localPos, Vector3 size)
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "Wall";
        wall.transform.SetParent(parent.transform, false);
        wall.transform.localPosition = localPos;
        wall.transform.localScale = size;

        Renderer r = wall.GetComponent<Renderer>();
        if (r != null && wallMaterial != null) r.sharedMaterial = wallMaterial;
    }

    private void BuildDoorwayIfNeighbor(DungeonRoom room, Vector2Int coord, Vector2Int dir, string doorName)
    {
        Vector2Int neighborCoord = coord + dir;
        if (!generatedCoords.Contains(neighborCoord)) return;

        float halfW = roomDimensions.x * 0.5f;
        float halfD = roomDimensions.y * 0.5f;

        Vector3 doorLocalPos;
        Vector3 barrierSize;

        if (dir == Vector2Int.up)
        {
            doorLocalPos = new Vector3(0f, 1.5f, halfD);
            barrierSize = new Vector3(corridorWidth, 3f, 0.4f);
        }
        else if (dir == Vector2Int.down)
        {
            doorLocalPos = new Vector3(0f, 1.5f, -halfD);
            barrierSize = new Vector3(corridorWidth, 3f, 0.4f);
        }
        else if (dir == Vector2Int.right)
        {
            doorLocalPos = new Vector3(halfW, 1.5f, 0f);
            barrierSize = new Vector3(0.4f, 3f, corridorWidth);
        }
        else // left
        {
            doorLocalPos = new Vector3(-halfW, 1.5f, 0f);
            barrierSize = new Vector3(0.4f, 3f, corridorWidth);
        }

        GameObject doorObj = new GameObject(doorName);
        doorObj.transform.SetParent(room.transform, false);
        doorObj.transform.localPosition = doorLocalPos;

        // Visual barrier
        GameObject barrier = GameObject.CreatePrimitive(PrimitiveType.Cube);
        barrier.name = "Barrier";
        barrier.transform.SetParent(doorObj.transform, false);
        barrier.transform.localPosition = Vector3.zero;
        barrier.transform.localScale = barrierSize;

        BoxCollider col = barrier.GetComponent<BoxCollider>();
        Renderer ren = barrier.GetComponent<Renderer>();

        DungeonDoor door = doorObj.AddComponent<DungeonDoor>();
        door.Setup(barrier, col, ren, doorLockedMaterial, doorOpenMaterial);
        room.AddDoor(door);

        if (forestDresser != null)
        {
            bool alongX = dir == Vector2Int.up || dir == Vector2Int.down;
            forestDresser.StyleDoorBarrier(barrier, barrierSize, alongX);
        }

        // Build connecting hallway floor between this room and the neighbor
        if (dir == Vector2Int.up || dir == Vector2Int.right)
        {
            BuildConnectingHallway(room.transform.position, dir);
        }
    }

    private void BuildConnectingHallway(Vector3 fromRoomPos, Vector2Int dir)
    {
        Vector3 hallwayCenter = fromRoomPos;
        Vector3 hallwayScale = Vector3.one;

        if (dir == Vector2Int.up)
        {
            float dist = spacingZ - roomDimensions.y;
            hallwayCenter += new Vector3(0f, 0f, roomDimensions.y * 0.5f + dist * 0.5f);
            hallwayScale = new Vector3(corridorWidth, dist, 1f);
        }
        else if (dir == Vector2Int.right)
        {
            float dist = spacingX - roomDimensions.x;
            hallwayCenter += new Vector3(roomDimensions.x * 0.5f + dist * 0.5f, 0f, 0f);
            hallwayScale = new Vector3(dist, corridorWidth, 1f);
        }

        GameObject hallwayFloor = GameObject.CreatePrimitive(PrimitiveType.Quad);
        hallwayFloor.name = "HallwayFloor";
        hallwayFloor.layer = LayerMask.NameToLayer("Ground");
        if (hallwayFloor.layer < 0) hallwayFloor.layer = 9;
        hallwayFloor.transform.SetParent(transform, true);
        hallwayFloor.transform.position = hallwayCenter;
        hallwayFloor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        hallwayFloor.transform.localScale = hallwayScale;

        Renderer ren = hallwayFloor.GetComponent<Renderer>();
        if (ren != null && floorMaterial != null) ren.sharedMaterial = floorMaterial;

        Destroy(hallwayFloor.GetComponent<MeshCollider>());
        BoxCollider bc = hallwayFloor.AddComponent<BoxCollider>();
        bc.size = new Vector3(1f, 1f, 0.2f);
        bc.center = new Vector3(0f, 0f, 0.1f);

        if (forestDresser != null)
            forestDresser.BuildBridge(hallwayCenter, dir == Vector2Int.up);
    }

    private void DressRoom(GameObject roomObj, Vector2Int coord, RoomType type)
    {
        float limitX = roomDimensions.x * 0.5f - (wallThickness * 0.5f + 0.3f);
        float limitZ = roomDimensions.y * 0.5f - (wallThickness * 0.5f + 0.3f);

        // La vegetación del perímetro la coloca ForestDresser. Aquí solo quedan las
        // rocas de cobertura centrales para conservar el ritmo de combate original.
        if (type == RoomType.Combat && rockPrefab != null)
        {
            float coverX = (roomDimensions.x * 0.5f - 2f) * 0.45f;
            PlaceProp(roomObj.transform, rockPrefab, new Vector2(-coverX, 0f), false, limitX, limitZ);
            PlaceProp(roomObj.transform, rockPrefab, new Vector2(coverX, 0f), false, limitX, limitZ);
        }
    }

    private void PlaceProp(Transform room, GameObject prefab, Vector2 localXZ, bool randomYaw, float limitX, float limitZ)
    {
        if (prefab == null) return;

        GameObject prop = Instantiate(prefab, room);
        Quaternion yaw = Quaternion.Euler(0f, randomYaw ? UnityEngine.Random.Range(0f, 360f) : 0f, 0f);
        prop.transform.rotation = yaw * prefab.transform.rotation;
        prop.transform.position = room.position + new Vector3(localXZ.x, 0f, localXZ.y);

        Renderer[] renderers = prop.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        Vector3 shift = new Vector3(0f, room.position.y - bounds.min.y, 0f);
        float minX = room.position.x - limitX;
        float maxX = room.position.x + limitX;
        float minZ = room.position.z - limitZ;
        float maxZ = room.position.z + limitZ;
        if (bounds.max.x > maxX) shift.x = maxX - bounds.max.x;
        else if (bounds.min.x < minX) shift.x = minX - bounds.min.x;
        if (bounds.max.z > maxZ) shift.z = maxZ - bounds.max.z;
        else if (bounds.min.z < minZ) shift.z = minZ - bounds.min.z;
        prop.transform.position += shift;
    }

    private GameObject CreateExitPortal(GameObject parent)
    {
        GameObject portalObj = new GameObject("ExitPortal");
        portalObj.transform.SetParent(parent.transform, false);
        portalObj.transform.localPosition = new Vector3(0f, 0f, 0f);

        // Pedestal base
        GameObject baseCylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        baseCylinder.name = "PortalPedestal";
        baseCylinder.transform.SetParent(portalObj.transform, false);
        baseCylinder.transform.localPosition = new Vector3(0f, 0.15f, 0f);
        baseCylinder.transform.localScale = new Vector3(3f, 0.15f, 3f);

        Renderer baseRen = baseCylinder.GetComponent<Renderer>();
        if (baseRen != null && portalMaterial != null) baseRen.sharedMaterial = portalMaterial;

        // Rotating Magic Ring / Diamond
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ring.name = "RotatingPortalCore";
        ring.transform.SetParent(portalObj.transform, false);
        ring.transform.localPosition = new Vector3(0f, 1.4f, 0f);
        ring.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
        ring.transform.localScale = new Vector3(1f, 1f, 1f);

        Renderer ringRen = ring.GetComponent<Renderer>();
        if (ringRen != null && portalMaterial != null) ringRen.sharedMaterial = portalMaterial;
        Destroy(ring.GetComponent<Collider>());

        // Glow light + rising portal particles
        GameObject lightObj = new GameObject("PortalLight");
        lightObj.transform.SetParent(portalObj.transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        Light portalLight = lightObj.AddComponent<Light>();
        portalLight.type = LightType.Point;
        portalLight.color = new Color(0.2f, 0.9f, 1f);
        portalLight.range = 7.5f;
        portalLight.intensity = 2.4f;

        CreatePortalParticles(portalObj.transform);

        // Trigger Collider
        BoxCollider trigger = portalObj.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(2.5f, 3f, 2.5f);
        trigger.center = new Vector3(0f, 1.5f, 0f);

        ExitPortal exitPortal = portalObj.AddComponent<ExitPortal>();
        exitPortal.Setup(ring.transform);

        return portalObj;
    }

    private static void CreatePortalParticles(Transform parent)
    {
        GameObject vfxObj = new GameObject("PortalParticles");
        vfxObj.transform.SetParent(parent, false);
        vfxObj.transform.localPosition = new Vector3(0f, 0.35f, 0f);

        ParticleSystem ps = vfxObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 2f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.25f, 0.95f, 1f, 0.9f),
            new Color(0.65f, 1f, 0.9f, 0.9f));
        main.maxParticles = 48;

        var emission = ps.emission;
        emission.rateOverTime = 18f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 1.15f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
        if (shader != null) renderer.material = new Material(shader);

        ps.Play();
    }

    private void SetupPlayerPosition()
    {
        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            playerObj.transform.position = new Vector3(0f, 1.5f, 0f);
            PlayerController pc = playerObj.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.SetWorldLimits(new Vector2(1000f, 1000f));
            }
        }
    }

    /// <summary>
    /// Bloquea las puertas de la sala final con la pared roja al generar el nivel
    /// y configura el indicador visual de bloqueo que muestra el progreso de salas restantes.
    /// </summary>
    private void InitializeFinalRoomLock()
    {
        if (!rooms.TryGetValue(finalRoomCoord, out DungeonRoom finalRoom)) return;

        isFinalRoomUnlocked = false;
        finalRoom.LockAllDoors();

        string lockTitle = "<color=#FF3333>SALA FINAL BLOQUEADA</color>";
        string lockSubtitle = $"Limpia todas las salas primero ({ClearedCombatRooms}/{TotalCombatRooms})";

        IReadOnlyList<DungeonDoor> doorsList = finalRoom.Doors;
        for (int i = 0; i < doorsList.Count; i++)
        {
            DungeonDoor door = doorsList[i];
            if (door == null) continue;

            GameObject bannerObj = new GameObject("FinalDoorLockBanner");
            bannerObj.transform.SetParent(door.transform, false);
            bannerObj.transform.localPosition = new Vector3(0f, 1.85f, 0f);
            bannerObj.transform.localRotation = Quaternion.Euler(30f, 45f, 0f);

            TextMeshPro tmp = bannerObj.AddComponent<TextMeshPro>();
            tmp.text = $"<b>{lockTitle}</b>\n<size=70%><color=#FFDD88>{lockSubtitle}</color></size>";
            tmp.fontSize = 4.2f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(8f, 2.2f);

            door.SetLockBanner(bannerObj, tmp);
        }
    }

    /// <summary>
    /// Actualiza el texto de los indicadores de bloqueo en las puertas de la sala final.
    /// </summary>
    private void UpdateFinalRoomLockBanners()
    {
        if (isFinalRoomUnlocked) return;
        if (!rooms.TryGetValue(finalRoomCoord, out DungeonRoom finalRoom)) return;

        string lockTitle = "<color=#FF3333>SALA FINAL BLOQUEADA</color>";
        string lockSubtitle = $"Limpia todas las salas primero ({ClearedCombatRooms}/{TotalCombatRooms})";

        IReadOnlyList<DungeonDoor> doorsList = finalRoom.Doors;
        for (int i = 0; i < doorsList.Count; i++)
        {
            if (doorsList[i] != null)
            {
                doorsList[i].UpdateLockText(lockTitle, lockSubtitle);
            }
        }
    }

    /// <summary>
    /// Desbloquea el acceso a la sala final: retira la pared roja, oculta los carteles de bloqueo
    /// y emite feedback sonoro y visual para alertar al jugador.
    /// </summary>
    public void UnlockFinalRoom()
    {
        if (isFinalRoomUnlocked) return;
        isFinalRoomUnlocked = true;

        if (rooms.TryGetValue(finalRoomCoord, out DungeonRoom finalRoom))
        {
            finalRoom.UnlockAllDoors();
        }

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayHit();
        }

        ShowScreenNotification("¡SALA FINAL DESBLOQUEADA!", "Has despejado todas las salas. El acceso a la Sala Final está abierto.");
        FinalRoomUnlocked?.Invoke();
    }

    public void NotifyRoomEntered(DungeonRoom room)
    {
        activeRoom = room;
        room.MarkDiscovered();
        RevealNeighbors(room.GridPos);
        RoomEntered?.Invoke(room);
    }

    public void NotifyRoomCleared(DungeonRoom room)
    {
        clearedRoomsCount++;
        totalKills += room.EnemiesDefeated;
        RoomCleared?.Invoke(room);

        UpdateFinalRoomLockBanners();

        if (!isFinalRoomUnlocked && AreAllPreFinalRoomsCleared())
        {
            UnlockFinalRoom();
        }
    }

    private void RevealNeighbors(Vector2Int coord)
    {
        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        for (int i = 0; i < dirs.Length; i++)
        {
            if (rooms.TryGetValue(coord + dirs[i], out DungeonRoom neighbor))
            {
                neighbor.MarkDiscovered();
            }
        }
    }

    public void CompleteLevel()
    {
        if (levelCompleted) return;
        levelCompleted = true;

        if (victoryPanel != null)
        {
            victoryPanel.SetActive(true);
        }

        Time.timeScale = 0f;
        LevelFinished?.Invoke();
    }

    /// <summary>
    /// Muestra una notificación temporal elegante en la interfaz de usuario de la pantalla.
    /// </summary>
    public void ShowScreenNotification(string title, string subtitle)
    {
        StartCoroutine(ScreenNotificationRoutine(title, subtitle));
    }

    private IEnumerator ScreenNotificationRoutine(string title, string subtitle)
    {
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null) yield break;

        GameObject bannerObj = new GameObject("ScreenNotificationBanner");
        bannerObj.transform.SetParent(canvas.transform, false);

        RectTransform rt = bannerObj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.82f);
        rt.anchorMax = new Vector2(0.5f, 0.82f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(580f, 75f);
        rt.anchoredPosition = Vector2.zero;

        Image bg = bannerObj.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.12f, 0.18f, 0.92f);
        bg.raycastTarget = false;

        CanvasGroup cg = bannerObj.AddComponent<CanvasGroup>();
        cg.alpha = 0f;

        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(bannerObj.transform, false);
        RectTransform textRt = textObj.AddComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.sizeDelta = Vector2.zero;
        textRt.anchoredPosition = Vector2.zero;

        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.text = $"<size=115%><b><color=#55FF55>{title}</color></b></size>\n<size=80%><color=#EAEAEA>{subtitle}</color></size>";
        tmp.fontSize = 20f;
        tmp.font = TMP_Settings.defaultFontAsset;
        tmp.raycastTarget = false;

        // Fade in
        float duration = 0.35f;
        float t = 0f;
        while (t < duration)
        {
            if (cg == null) yield break;
            t += Time.unscaledDeltaTime;
            cg.alpha = Mathf.Clamp01(t / duration);
            yield return null;
        }
        if (cg == null) yield break;
        cg.alpha = 1f;

        // Hold
        yield return new WaitForSecondsRealtime(3.0f);
        if (cg == null) yield break;

        // Fade out
        duration = 0.45f;
        t = 0f;
        while (t < duration)
        {
            if (cg == null) yield break;
            t += Time.unscaledDeltaTime;
            cg.alpha = Mathf.Clamp01(1f - (t / duration));
            yield return null;
        }

        if (bannerObj != null) Destroy(bannerObj);
    }
}
