using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Viste el dungeon procedural como un bosque low-poly: suelo continuo, lindes de árboles,
/// puentes de madera, vegetación y atmósfera. No modifica combate, spawns ni progresión.
/// </summary>
[DisallowMultipleComponent]
public class ForestDresser : MonoBehaviour
{
    [Header("Prefabs del bosque (legado / respaldo)")]
    [SerializeField] private GameObject treePrefab;
    [SerializeField] private GameObject treeFruitPrefab;
    [SerializeField] private GameObject bushPrefab;
    [SerializeField] private GameObject bushFruitPrefab;
    [SerializeField] private GameObject rockPrefab;
    [SerializeField] private GameObject rockTallPrefab;
    [SerializeField] private GameObject grassPrefab;
    [SerializeField] private GameObject plantPrefab;

    [Header("Variantes KayKit del bosque")]
    [SerializeField] private GameObject[] kayKitTrees;
    [SerializeField] private GameObject[] kayKitBushes;
    [SerializeField] private GameObject[] kayKitRocks;
    [SerializeField] private GameObject[] kayKitGrass;
    [SerializeField] private GameObject[] kayKitLogs;

    [Header("Materiales del bosque")]
    [SerializeField] private Material kayKitForestMaterial;
    [SerializeField] private Material kayKitResourceBitsMaterial;
    [SerializeField] private Material groundMaterial;
    [SerializeField] private Material borderMaterial;
    [SerializeField] private Material woodMaterial;
    [SerializeField] private Material floorA;
    [SerializeField] private Material floorB;
    [SerializeField] private Material floorC;

    [Header("Linde de árboles")]
    [SerializeField, Min(1.5f)] private float treeLineSpacing = 5.2f;
    [SerializeField, Min(0.4f)] private float treeLineOffset = 3.0f;
    [SerializeField, Range(0.3f, 1.2f)] private float treeMinScale = 0.62f;
    [SerializeField, Range(0.3f, 1.5f)] private float treeMaxScale = 0.84f;
    [SerializeField, Range(0f, 1f)] private float fruitTreeChance = 0.12f;

    [Header("Decoración de sala")]
    [SerializeField, Min(1.6f)] private float propSpacing = 2.9f;
    [SerializeField, Range(0f, 1f)] private float propSkipChance = 0.32f;

    [Header("Bosque exterior")]
    [SerializeField, Min(10f)] private float exteriorRadius = 55f;
    [SerializeField, Min(6f)] private float exteriorSpacing = 6.5f;
    [SerializeField, Min(2f)] private float exteriorClearance = 4.2f;

    [Header("Atmósfera")]
    [SerializeField] private bool enableAtmosphere = true;
    [SerializeField] private Color skyColor = new Color(0.72f, 0.80f, 0.69f, 1f);
    [SerializeField] private Color fogColor = new Color(0.72f, 0.80f, 0.69f, 1f);
    [SerializeField] private Color ambientSky = new Color(0.60f, 0.70f, 0.58f, 1f);
    [SerializeField] private Color ambientEquator = new Color(0.42f, 0.50f, 0.40f, 1f);
    [SerializeField] private Color ambientGround = new Color(0.20f, 0.24f, 0.18f, 1f);
    [SerializeField, Min(1f)] private float fogStart = 38f;
    [SerializeField, Min(2f)] private float fogEnd = 92f;

    private Material[] floors;
    private bool initialized;
    private readonly List<LevelGrassDetails.PropAnchor> propAnchors = new List<LevelGrassDetails.PropAnchor>(256);

    public bool IsReady => (kayKitTrees != null && kayKitTrees.Length > 0) || (treePrefab != null && bushPrefab != null && rockPrefab != null);
    public float ExteriorClearance => exteriorClearance;
    public IReadOnlyList<LevelGrassDetails.PropAnchor> PropAnchors => propAnchors;

    public void ClearPropAnchors()
    {
        propAnchors.Clear();
    }

    private void RegisterPropAnchor(Transform parent, Vector3 localPos, float innerClearRadius, float lushRadius, float strength)
    {
        Vector3 worldPos = parent != null ? parent.TransformPoint(localPos) : localPos;
        propAnchors.Add(new LevelGrassDetails.PropAnchor
        {
            xz = new Vector2(worldPos.x, worldPos.z),
            innerClearRadius = innerClearRadius,
            lushRadius = lushRadius,
            strength = strength
        });
    }
    public void Initialize()
    {
        if (initialized) return;
        LoadAssetsIfMissing();
        floors = new[] { floorA, floorB, floorC };
        initialized = true;
    }

    /// <summary>Devuelve una variante de césped estable por coordenada de sala.</summary>
    public Material PickFloor(Vector2Int coord)
    {
        if (!initialized) Initialize();
        if (floors == null || floors.Length == 0) return null;
        int index = Mathf.Abs(coord.x * 3 + coord.y * 7) % floors.Length;
        return floors[index];
    }

    /// <summary>Crea una alfombra de césped bajo todo el nivel para que no se vea el vacío entre salas.</summary>
    public void BuildGround(Vector2 min, Vector2 max)
    {
        if (groundMaterial == null) return;

        float width = Mathf.Max(60f, max.x - min.x + 160f);
        float depth = Mathf.Max(60f, max.y - min.y + 160f);
        Vector3 center = new Vector3((min.x + max.x) * 0.5f, -0.06f, (min.y + max.y) * 0.5f);

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Quad);
        ground.name = "ForestGround";
        ground.transform.SetParent(transform, false);
        ground.transform.position = center;
        ground.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        ground.transform.localScale = new Vector3(width, depth, 1f);

        Renderer renderer = ground.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = groundMaterial;
        Destroy(ground.GetComponent<Collider>());
        SetGroundLayer(ground);

        ScatterGroundPatches(min, max);
    }

public void ScatterExterior(Vector2 min, Vector2 max, List<Bounds> protectedAreas)
    {
        if (protectedAreas == null || protectedAreas.Count == 0) return;

        float spacing = Mathf.Max(6f, exteriorSpacing);
        Vector2 scatterMin = min - Vector2.one * exteriorRadius;
        Vector2 scatterMax = max + Vector2.one * exteriorRadius;
        float area = (scatterMax.x - scatterMin.x) * (scatterMax.y - scatterMin.y);
        int targetCount = Mathf.Min(500, Mathf.CeilToInt(area / (spacing * spacing) * 0.55f));
        if (targetCount <= 0) return;

        int seed = Hash(new Vector2Int(Mathf.RoundToInt(min.x + min.y), Mathf.RoundToInt(max.x + max.y)), 1777);
        System.Random rng = new System.Random(seed);
        float noiseOffset = Rand(rng, -1000f, 1000f);
        List<Vector2> placedPositions = new List<Vector2>(targetCount);
        List<float> placedSeparations = new List<float>(targetCount);

        for (int attempt = 0; attempt < targetCount * 12 && placedPositions.Count < targetCount; attempt++)
        {
            Vector3 position = new Vector3(Rand(rng, scatterMin.x, scatterMax.x), 0f, Rand(rng, scatterMin.y, scatterMax.y));
            if (IsProtectedPosition(protectedAreas, position)) continue;

            float density = Mathf.Lerp(0.45f, 1f, Mathf.PerlinNoise((position.x + noiseOffset) * 0.035f, (position.z + noiseOffset) * 0.035f));
            if (rng.NextDouble() > density) continue;

            float yaw = Rand(rng, 0f, 360f);
            double roll = rng.NextDouble();
            float separation = roll < 0.42 ? 5f : roll < 0.64 ? 3.6f : 3f;
            Vector2 candidate = new Vector2(position.x, position.z);
            bool tooClose = false;
            for (int i = 0; i < placedPositions.Count; i++)
            {
                float minDistance = (separation + placedSeparations[i]) * 0.5f;
                if ((candidate - placedPositions[i]).sqrMagnitude < minDistance * minDistance)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;

            if (roll < 0.42)
            {
                CreateTree(transform, position, Rand(rng, 0.54f, 0.76f), yaw, Vector3.zero, rng);
            }
            else if (roll < 0.64)
            {
                SpawnBush(transform, position, Rand(rng, 0.42f, 0.62f), yaw, rng);
            }
            else if (roll < 0.81)
            {
                SpawnRock(transform, position, Rand(rng, 0.52f, 0.82f), yaw, rng);
            }
            else if (roll < 0.94)
            {
                SpawnGrass(transform, position, Rand(rng, 0.78f, 1.08f), yaw, rng);
            }
            else
            {
                SpawnLogOrStump(transform, position, rng);
            }

            placedPositions.Add(candidate);
            placedSeparations.Add(separation);
        }
    }

    private static bool IsProtectedPosition(List<Bounds> protectedAreas, Vector3 position)
    {
        for (int i = 0; i < protectedAreas.Count; i++)
        {
            if (protectedAreas[i].Contains(position)) return true;
        }
        return false;
    }


    /// <summary>Manchas de césped de distinto tono verde para romper la planitud del suelo.</summary>
private void ScatterGroundPatches(Vector2 min, Vector2 max)
    {
        System.Random rng = new System.Random(Hash(Vector2Int.zero, 733));
        Vector2 expandedMin = min - new Vector2(46f, 46f);
        Vector2 expandedMax = max + new Vector2(46f, 46f);

        for (int i = 0; i < 110; i++)
        {
            float x = Rand(rng, expandedMin.x, expandedMax.x);
            float z = Rand(rng, expandedMin.y, expandedMax.y);
            float radius = Rand(rng, 2.2f, 4.8f);

            GameObject patch = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            patch.name = "GroundPatch";
            patch.transform.SetParent(transform, false);
            patch.transform.position = new Vector3(x, -0.042f, z);
            patch.transform.rotation = Quaternion.Euler(0f, Rand(rng, 0f, 360f), 0f);
            patch.transform.localScale = new Vector3(radius, 0.008f, radius * Rand(rng, 0.7f, 1.3f));

            Renderer renderer = patch.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = PatchMaterial(rng);
            Destroy(patch.GetComponent<Collider>());
            SetGroundLayer(patch);
        }
    }

private Material PatchMaterial(System.Random rng)
    {
        if (floors == null) return groundMaterial;

        double roll = rng.NextDouble();
        Material chosen = roll < 0.32 ? floorA : roll < 0.64 ? floorC : groundMaterial;
        return chosen != null ? chosen : groundMaterial;
    }

    /// <summary>Convierte un segmento de muro en un linde de árboles, arbustos, rocas y troncos.</summary>
public void DressWallSegment(Transform room, Vector3 localPos, Vector3 size)
    {
        if (room == null) return;

        bool alongX = size.x >= size.z;
        Vector3 outward = alongX
            ? new Vector3(0f, 0f, Mathf.Sign(localPos.z))
            : new Vector3(Mathf.Sign(localPos.x), 0f, 0f);
        if (outward.sqrMagnitude < 0.01f) outward = Vector3.forward;
        Vector3 tangent = alongX ? Vector3.right : Vector3.forward;

        if (borderMaterial != null)
        {
            GameObject border = GameObject.CreatePrimitive(PrimitiveType.Cube);
            border.name = "ForestBorder";
            border.transform.SetParent(room, false);
            border.transform.localPosition = new Vector3(localPos.x, 0.18f, localPos.z);
            border.transform.localScale = new Vector3(size.x, 0.36f, size.z);
            Renderer borderRenderer = border.GetComponent<Renderer>();
            if (borderRenderer != null) borderRenderer.sharedMaterial = borderMaterial;
            Destroy(border.GetComponent<Collider>());
        }

        float length = alongX ? size.x : size.z;
        if (length < 7f) return;

        int seed = unchecked((int)(localPos.x * 73856093f) ^ (int)(localPos.z * 19349663f)
                    ^ (int)(room.position.x * 83492791f) ^ (int)(room.position.z * 2718281f));
        System.Random rng = new System.Random(seed);
        int count = Mathf.Clamp(Mathf.RoundToInt(length / Mathf.Max(1.5f, treeLineSpacing)), 1, 14);
        float edgeMargin = Mathf.Min(2f, length * 0.18f);
        float usableLength = length - edgeMargin * 2f;
        float minSeparation = count > 1
            ? Mathf.Min(treeLineSpacing * 0.6f, usableLength / (count - 1) * 0.8f)
            : 0f;
        List<float> placedPositions = new List<float>(count);

        for (int i = 0; i < count; i++)
        {
            float tangentPos = 0f;
            bool foundPosition = false;
            for (int attempt = 0; attempt < 24 && !foundPosition; attempt++)
            {
                tangentPos = Rand(rng, -length * 0.5f + edgeMargin, length * 0.5f - edgeMargin);
                foundPosition = true;
                for (int j = 0; j < placedPositions.Count; j++)
                {
                    if (Mathf.Abs(tangentPos - placedPositions[j]) < minSeparation)
                    {
                        foundPosition = false;
                        break;
                    }
                }
            }

            if (!foundPosition)
            {
                float fraction = (i + 0.5f) / count;
                tangentPos = Mathf.Lerp(-length * 0.5f + edgeMargin, length * 0.5f - edgeMargin, fraction);
                tangentPos += Rand(rng, -minSeparation * 0.2f, minSeparation * 0.2f);
            }
            placedPositions.Add(tangentPos);

            Vector3 position = new Vector3(localPos.x, 0f, localPos.z) + outward * treeLineOffset;
            position += tangent * tangentPos;
            position += outward * Rand(rng, 0f, 0.35f);
            CreateTree(room, position, Rand(rng, treeMinScale, treeMaxScale), Rand(rng, 0f, 360f), outward, rng);

            if (rng.NextDouble() < 0.34)
            {
                Vector3 grassPos = position + outward * Rand(rng, -0.2f, 0.9f) + tangent * Rand(rng, -0.8f, 0.8f);
                grassPos.y = 0f;
                SpawnGrass(room, grassPos, Rand(rng, 0.72f, 1.05f), Rand(rng, 0f, 360f), rng);
            }

            if (rng.NextDouble() < 0.25)
            {
                Vector3 bushPos = position + outward * Rand(rng, 0.1f, 1.0f) + tangent * Rand(rng, -0.8f, 0.8f);
                bushPos.y = 0f;
                SpawnBush(room, bushPos, Rand(rng, 0.3f, 0.43f), Rand(rng, 0f, 360f), rng);
            }

            if (rng.NextDouble() < 0.16)
            {
                Vector3 rockPos = position + outward * Rand(rng, 0.2f, 1.0f) + tangent * Rand(rng, -0.7f, 0.7f);
                rockPos.y = 0f;
                SpawnRock(room, rockPos, Rand(rng, 0.5f, 0.76f), Rand(rng, 0f, 360f), rng);
            }

            if (rng.NextDouble() < 0.08)
            {
                Vector3 logPos = position + outward * Rand(rng, 0.25f, 1.1f) + tangent * Rand(rng, -0.7f, 0.7f);
                logPos.y = 0f;
                SpawnLogOrStump(room, logPos, rng);
            }
        }
    }

    /// <summary>Rellena el anillo exterior de la sala y esquinas sin invadir el centro de combate ni las puertas.</summary>
    public void DressRoom(Transform room, RoomType type, Vector2 size, Vector2Int coord)
    {
        if (room == null) return;

        System.Random rng = new System.Random(Hash(coord, 17));
        float edgeX = size.x * 0.5f - 2.95f;
        float edgeZ = size.y * 0.5f - 2.5f;

        List<Vector3> slots = new List<Vector3>();
        for (float x = -edgeX; x <= edgeX + 0.01f; x += propSpacing)
        {
            if (Mathf.Abs(x) < 3.6f) continue;
            if (Mathf.Abs(Mathf.Abs(x) - edgeX) < 1.5f) continue;
            slots.Add(new Vector3(x, 0f, edgeZ));
            slots.Add(new Vector3(x, 0f, -edgeZ));
        }
        for (float z = -edgeZ; z <= edgeZ + 0.01f; z += propSpacing)
        {
            if (Mathf.Abs(z) < 3.6f) continue;
            if (Mathf.Abs(Mathf.Abs(z) - edgeZ) < 1.5f) continue;
            slots.Add(new Vector3(edgeX, 0f, z));
            slots.Add(new Vector3(-edgeX, 0f, z));
        }

        for (int i = slots.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            Vector3 tmp = slots[i];
            slots[i] = slots[j];
            slots[j] = tmp;
        }

        for (int i = 0; i < slots.Count; i++)
        {
            if (rng.NextDouble() < propSkipChance) continue;

            Vector3 p = slots[i];
            p.x += Rand(rng, -0.35f, 0.35f);
            p.z += Rand(rng, -0.35f, 0.35f);

            double roll = rng.NextDouble();
            if (roll < 0.36)
            {
                SpawnGrass(room, p, Rand(rng, 0.72f, 1.15f), Rand(rng, 0f, 360f), rng);
            }
            else if (roll < 0.60)
            {
                SpawnBush(room, p, Rand(rng, 0.34f, 0.48f), Rand(rng, 0f, 360f), rng);
            }
            else if (roll < 0.80)
            {
                SpawnRock(room, p, Rand(rng, 0.52f, 0.82f), Rand(rng, 0f, 360f), rng);
            }
            else if (roll < 0.95)
            {
                SpawnLogOrStump(room, p, rng);
            }
            else if (plantPrefab != null)
            {
                Spawn(plantPrefab, room, p, Rand(rng, 0.8f, 1.15f), Rand(rng, 0f, 360f), 0f);
            }
        }

        // Matas de pasto bajas en zonas de esquina para dar textura al suelo sin estorbar el combate.
        for (int i = 0; i < 6; i++)
        {
            float sx = (rng.Next(2) == 0 ? -1f : 1f) * Rand(rng, 6.2f, size.x * 0.5f - 2.2f);
            float sz = (rng.Next(2) == 0 ? -1f : 1f) * Rand(rng, 3.8f, size.y * 0.5f - 2.0f);
            SpawnGrass(room, new Vector3(sx, 0f, sz), Rand(rng, 0.55f, 0.82f), Rand(rng, 0f, 360f), rng);
        }

        if (type == RoomType.Final)
        {
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 2f / 8f;
                Vector3 p = new Vector3(Mathf.Cos(angle) * 3.8f, 0f, Mathf.Sin(angle) * 3.8f);
                SpawnRock(room, p, Rand(rng, 0.52f, 0.74f), Rand(rng, 0f, 360f), rng);
            }
            Material tallMat = (rockTallPrefab != null && rockTallPrefab.name.Contains("Color1")) ? kayKitForestMaterial : null;
            Spawn(rockTallPrefab, room, new Vector3(-5.0f, 0f, 0f), 0.85f, 25f, 0f, tallMat);
            Spawn(rockTallPrefab, room, new Vector3(5.0f, 0f, 0f), 0.85f, 205f, 0f, tallMat);
            SpawnBush(room, new Vector3(-5.8f, 0f, 1.6f), 0.42f, 40f, rng);
            SpawnBush(room, new Vector3(5.8f, 0f, -1.6f), 0.42f, 220f, rng);
            SpawnGrass(room, new Vector3(-4.2f, 0f, -1.5f), 0.85f, 15f, rng);
            SpawnGrass(room, new Vector3(4.2f, 0f, 1.5f), 0.85f, 195f, rng);
        }
    }

    /// <summary>Puente de tablones con postes, barandas y detalles vegetales en sus extremos.</summary>
public void BuildBridge(Vector3 worldCenter, bool alongZ)
    {
        GameObject root = new GameObject(alongZ ? "Bridge_NS" : "Bridge_EW");
        root.transform.SetParent(transform, false);
        root.transform.position = worldCenter;

        const float span = 7.7f;
        const float deckWidth = 3.62f;
        GameObject deckCollision = new GameObject("BridgeDeckCollision");
        deckCollision.transform.SetParent(root.transform, false);
        BoxCollider deckCollider = deckCollision.AddComponent<BoxCollider>();
        deckCollider.size = alongZ
            ? new Vector3(deckWidth, 0.08f, span)
            : new Vector3(span, 0.08f, deckWidth);
        SetGroundLayer(deckCollision);

        const int plankCount = 10;
        float plankSpan = 7.3f;
        float step = plankSpan / (plankCount - 1);
        for (int i = 0; i < plankCount; i++)
        {
            float t = -plankSpan * 0.5f + i * step;
            GameObject plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plank.name = "Plank";
            plank.transform.SetParent(root.transform, false);
            plank.transform.localPosition = alongZ ? new Vector3(0f, 0.015f, t) : new Vector3(t, 0.015f, 0f);
            plank.transform.localScale = alongZ ? new Vector3(deckWidth, 0.05f, 0.66f) : new Vector3(0.66f, 0.05f, deckWidth);
            SetWood(plank);
            Destroy(plank.GetComponent<Collider>());
        }

        for (int side = -1; side <= 1; side += 2)
        {
            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beam.name = "BridgeBeam";
            beam.transform.SetParent(root.transform, false);
            beam.transform.localPosition = alongZ ? new Vector3(side * 1.78f, 0.14f, 0f) : new Vector3(0f, 0.14f, side * 1.78f);
            beam.transform.localScale = alongZ ? new Vector3(0.16f, 0.16f, span) : new Vector3(span, 0.16f, 0.16f);
            SetWood(beam);
            Destroy(beam.GetComponent<Collider>());

            GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = "BridgeRail";
            rail.transform.SetParent(root.transform, false);
            rail.transform.localPosition = alongZ ? new Vector3(side * 1.82f, 0.96f, 0f) : new Vector3(0f, 0.96f, side * 1.82f);
            rail.transform.localScale = alongZ ? new Vector3(0.13f, 0.13f, span) : new Vector3(span, 0.13f, 0.13f);
            SetWood(rail);
            Destroy(rail.GetComponent<Collider>());

            GameObject railCollision = new GameObject("BridgeRailCollision");
            railCollision.transform.SetParent(root.transform, false);
            railCollision.transform.localPosition = alongZ
                ? new Vector3(side * 1.82f, 0.55f, 0f)
                : new Vector3(0f, 0.55f, side * 1.82f);
            BoxCollider railCollider = railCollision.AddComponent<BoxCollider>();
            railCollider.size = alongZ
                ? new Vector3(0.18f, 1.1f, span)
                : new Vector3(span, 1.1f, 0.18f);

            for (int end = -1; end <= 1; end++)
            {
                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = "BridgePost";
                post.transform.SetParent(root.transform, false);
                float t = end * 3.55f;
                post.transform.localPosition = alongZ
                    ? new Vector3(side * 1.82f, 0.5f, t)
                    : new Vector3(t, 0.5f, side * 1.82f);
                post.transform.localScale = new Vector3(0.17f, 1.0f, 0.17f);
                SetWood(post);
                Destroy(post.GetComponent<Collider>());
            }
        }
    }

    /// <summary>Añade ramas de madera a la barrera de la puerta para que parezca un cierre vegetal.</summary>
    public void StyleDoorBarrier(GameObject barrier, Vector3 worldSize, bool alongX)
    {
        if (barrier == null || woodMaterial == null) return;
        Vector3 parentScale = barrier.transform.localScale;
        if (Mathf.Abs(parentScale.x) < 0.001f || Mathf.Abs(parentScale.y) < 0.001f || Mathf.Abs(parentScale.z) < 0.001f)
            return;

        float width = alongX ? worldSize.x : worldSize.z;
        float[] offsets = { -0.38f, -0.13f, 0.13f, 0.38f };
        for (int i = 0; i < offsets.Length; i++)
        {
            float offset = offsets[i] * width;
            Vector3 branchSize = alongX ? new Vector3(0.17f, 3.05f, 0.62f) : new Vector3(0.62f, 3.05f, 0.17f);
            Vector3 branchPos = alongX ? new Vector3(offset, 0f, 0f) : new Vector3(0f, 0f, offset);
            AddBarrierBranch(barrier.transform, branchSize, branchPos, parentScale);
        }

        for (int i = 0; i < 2; i++)
        {
            float y = i == 0 ? -0.72f : 0.72f;
            Vector3 beamSize = alongX ? new Vector3(width * 0.94f, 0.22f, 0.62f) : new Vector3(0.62f, 0.22f, width * 0.94f);
            AddBarrierBranch(barrier.transform, beamSize, new Vector3(0f, y, 0f), parentScale);
        }

        // Troncos cortos que sobresalen para dar volumen de maleza al cierre.
        for (int i = 0; i < 3; i++)
        {
            float offset = (i - 1) * width * 0.3f;
            float y = i == 0 ? -0.35f : i == 1 ? 0.25f : 0.9f;
            Vector3 stubSize = alongX ? new Vector3(0.3f, 0.3f, 0.95f) : new Vector3(0.95f, 0.3f, 0.3f);
            Vector3 stubPos = alongX ? new Vector3(offset, y, 0f) : new Vector3(0f, y, offset);
            AddBarrierBranch(barrier.transform, stubSize, stubPos, parentScale);
        }
    }

    public void ApplyAtmosphere()
    {
        if (!enableAtmosphere) return;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = ambientSky;
        RenderSettings.ambientEquatorColor = ambientEquator;
        RenderSettings.ambientGroundColor = ambientGround;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogStartDistance = fogStart;
        RenderSettings.fogEndDistance = fogEnd;

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = skyColor;
        }
    }

    private void CreateTree(Transform room, Vector3 localPos, float scale, float yaw, Vector3 outward, System.Random rng)
    {
        float speciesScale = 1f;
        GameObject prefab = PickTreeVariant(rng, out speciesScale);
        bool usesKayKit = prefab != null && kayKitTrees != null && Array.IndexOf(kayKitTrees, prefab) >= 0;
        if (prefab == null) return;

        GameObject anchor = new GameObject("ForestTree");
        anchor.transform.SetParent(room, false);
        anchor.transform.localPosition = localPos;
        anchor.transform.localRotation = Quaternion.identity;

        float width = 4.6f * scale;
        BoxCollider collider = anchor.AddComponent<BoxCollider>();
        collider.size = new Vector3(width, 8.8f * scale, width);
        collider.center = outward * (width * 0.5f - 0.35f) + Vector3.up * (4.4f * scale);

        GameObject tree = Instantiate(prefab, anchor.transform);
        tree.name = prefab.name;
        tree.transform.localPosition = Vector3.zero;
        tree.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
        tree.transform.localScale = prefab.transform.localScale * (scale * speciesScale);
        if (usesKayKit) ApplyMaterial(tree, kayKitForestMaterial);

        RegisterPropAnchor(room, localPos, 0.70f * scale, 4.2f * scale + 1.2f, 1.0f);
    }

    private GameObject PickTreeVariant(System.Random rng, out float speciesScale)
    {
        speciesScale = 1f;
        if (kayKitTrees != null && kayKitTrees.Length > 0)
        {
            double roll = rng.NextDouble();
            int idx = roll < 0.34 ? 0 : roll < 0.58 ? 1 : roll < 0.80 ? 2 : roll < 0.92 ? 3 : 4;
            idx = Mathf.Clamp(idx, 0, kayKitTrees.Length - 1);
            GameObject chosen = kayKitTrees[idx];
            if (chosen != null)
            {
                if (idx == 0) speciesScale = 0.85f;
                else if (idx == 1) speciesScale = 0.94f;
                else if (idx == 2) speciesScale = 1.18f;
                else if (idx == 3) speciesScale = 0.72f;
                else if (idx == 4) speciesScale = 0.95f;
                return chosen;
            }
            GameObject fallback = PickFrom(kayKitTrees, rng);
            if (fallback != null) return fallback;
        }

        if (treeFruitPrefab != null && rng.NextDouble() < fruitTreeChance) return treeFruitPrefab;
        return treePrefab;
    }

    private GameObject Spawn(GameObject prefab, Transform parent, Vector3 localPos, float scale, float yaw, float yOffset, Material overrideMaterial = null)
    {
        if (prefab == null) return null;
        GameObject go = Instantiate(prefab, parent);
        go.name = prefab.name;
        go.transform.localPosition = localPos + Vector3.up * yOffset;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
        go.transform.localScale = prefab.transform.localScale * scale;

        if (overrideMaterial != null) ApplyMaterial(go, overrideMaterial);

        Collider[] colliders = go.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++) Destroy(colliders[i]);
        return go;
    }

    private void SpawnBush(Transform parent, Vector3 localPos, float scale, float yaw, System.Random rng)
    {
        RegisterPropAnchor(parent, localPos, 0.45f * scale + 0.15f, 2.4f + scale, 0.90f);
        GameObject kayKit = PickFrom(kayKitBushes, rng);
        if (kayKit != null)
        {
            Spawn(kayKit, parent, localPos, scale * 1.45f, yaw, 0f, kayKitForestMaterial);
            return;
        }

        GameObject legacy = (bushFruitPrefab != null && rng.NextDouble() < 0.18) ? bushFruitPrefab : bushPrefab;
        Spawn(legacy, parent, localPos, scale, yaw, 0f);
    }

    private void SpawnGrass(Transform parent, Vector3 localPos, float scale, float yaw, System.Random rng)
    {
        GameObject kayKit = PickFrom(kayKitGrass, rng);
        if (kayKit != null)
        {
            Spawn(kayKit, parent, localPos, scale, yaw, 0f, kayKitForestMaterial);
            return;
        }

        Spawn(grassPrefab, parent, localPos, scale, yaw, -0.945f * scale);
    }

    private void SpawnRock(Transform parent, Vector3 localPos, float scale, float yaw, System.Random rng)
    {
        RegisterPropAnchor(parent, localPos, 0.55f * scale + 0.15f, 2.2f + scale, 0.65f);
        GameObject kayKit = PickFrom(kayKitRocks, rng);
        if (kayKit != null)
        {
            Spawn(kayKit, parent, localPos, scale, yaw, 0f, kayKitForestMaterial);
            return;
        }

        Spawn(rockPrefab, parent, localPos, scale, yaw, 0f);
    }

    private void SpawnLogOrStump(Transform parent, Vector3 localPos, System.Random rng)
    {
        RegisterPropAnchor(parent, localPos, 0.50f, 2.3f, 0.70f);
        GameObject logPrefab = PickFrom(kayKitLogs, rng);
        if (logPrefab != null)
        {
            float scale = Rand(rng, 0.95f, 1.3f);
            Spawn(logPrefab, parent, localPos, scale, Rand(rng, 0f, 360f), 0.2f * scale, kayKitResourceBitsMaterial);
            return;
        }

        CreateStump(parent, localPos, rng);
    }

    private static GameObject PickFrom(GameObject[] pool, System.Random rng)
    {
        if (pool == null || pool.Length == 0) return null;
        int start = rng.Next(pool.Length);
        for (int i = 0; i < pool.Length; i++)
        {
            GameObject candidate = pool[(start + i) % pool.Length];
            if (candidate != null) return candidate;
        }
        return null;
    }

    private static void ApplyMaterial(GameObject target, Material material)
    {
        if (target == null || material == null) return;
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null) renderers[i].sharedMaterial = material;
        }
    }

    private void CreateStump(Transform room, Vector3 localPos, System.Random rng)
    {
        if (woodMaterial == null) return;
        GameObject stump = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        stump.name = "ForestStump";
        stump.transform.SetParent(room, false);
        stump.transform.localPosition = localPos + Vector3.up * 0.26f;
        stump.transform.localRotation = Quaternion.Euler(0f, Rand(rng, 0f, 360f), 0f);
        stump.transform.localScale = new Vector3(0.95f, 0.26f, 0.95f);
        SetWood(stump);
        Destroy(stump.GetComponent<Collider>());
    }

    private void AddBarrierBranch(Transform parent, Vector3 worldSize, Vector3 worldPos, Vector3 parentScale)
    {
        GameObject branch = GameObject.CreatePrimitive(PrimitiveType.Cube);
        branch.name = "Branch";
        branch.transform.SetParent(parent, false);
        branch.transform.localPosition = new Vector3(
            worldPos.x / parentScale.x, worldPos.y / parentScale.y, worldPos.z / parentScale.z);
        branch.transform.localScale = new Vector3(
            worldSize.x / parentScale.x, worldSize.y / parentScale.y, worldSize.z / parentScale.z);
        SetWood(branch);
        Destroy(branch.GetComponent<Collider>());
    }

    private void SetWood(GameObject target)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        if (renderer != null && woodMaterial != null) renderer.sharedMaterial = woodMaterial;
    }

    private static void SetGroundLayer(GameObject target)
    {
        int groundLayer = LayerMask.NameToLayer("Ground");
        if (groundLayer >= 0) target.layer = groundLayer;
    }

    private static float Rand(System.Random rng, float min, float max)
    {
        return min + (float)rng.NextDouble() * (max - min);
    }

    private static int Hash(Vector2Int coord, int salt)
    {
        unchecked
        {
            int hash = 17;
            hash = hash * 31 + coord.x;
            hash = hash * 31 + coord.y;
            hash = hash * 31 + salt;
            return hash;
        }
    }

    private void LoadAssetsIfMissing()
    {
#if UNITY_EDITOR
        if (kayKitTrees == null || kayKitTrees.Length == 0)
        {
            kayKitTrees = new[]
            {
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Tree_1_C_Color1.fbx"),
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Tree_2_D_Color1.fbx"),
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Tree_3_C_Color1.fbx"),
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Tree_4_C_Color1.fbx"),
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Tree_Bare_1_C_Color1.fbx")
            };
        }
        if (kayKitBushes == null || kayKitBushes.Length == 0)
        {
            kayKitBushes = new[]
            {
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Bush_1_G_Color1.fbx"),
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Bush_2_E_Color1.fbx"),
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Bush_3_C_Color1.fbx"),
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Bush_4_D_Color1.fbx")
            };
        }
        if (kayKitRocks == null || kayKitRocks.Length == 0)
        {
            kayKitRocks = new[]
            {
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Rock_1_D_Color1.fbx"),
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Rock_1_G_Color1.fbx"),
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Rock_3_G_Color1.fbx")
            };
        }
        if (kayKitGrass == null || kayKitGrass.Length == 0)
        {
            kayKitGrass = new[]
            {
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Grass_1_D_Color1.fbx"),
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Grass_2_D_Color1.fbx")
            };
        }
        if (kayKitLogs == null || kayKitLogs.Length == 0)
        {
            kayKitLogs = new[]
            {
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Wood_Log_A.fbx"),
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Wood_Log_B.fbx")
            };
        }

        if (treePrefab == null) treePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/FBX/Tree.fbx");
        if (treeFruitPrefab == null) treeFruitPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/FBX/Tree_Fruit.fbx");
        if (bushPrefab == null) bushPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/FBX/Bush.fbx");
        if (bushFruitPrefab == null) bushFruitPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/FBX/Bush_Fruit.fbx");
        if (rockPrefab == null) rockPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/FBX/Rock_1.fbx");
        if (rockTallPrefab == null) rockTallPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/KayKit/FBX/Rock_2_E_Color1.fbx");
        if (grassPrefab == null) grassPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Nature/FBX/Grass_1.fbx");
        if (plantPrefab == null) plantPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Level and Mechanics/FBX/Plant_Large.fbx");

        if (kayKitForestMaterial == null) kayKitForestMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_KayKit_Forest.mat");
        if (kayKitResourceBitsMaterial == null) kayKitResourceBitsMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_KayKit_ResourceBits.mat");
        if (groundMaterial == null) groundMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_ForestGround.mat");
        if (borderMaterial == null) borderMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_ForestBorder.mat");
        if (woodMaterial == null) woodMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_Wood.mat");
        if (floorA == null) floorA = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_ForestGrass_A.mat");
        if (floorB == null) floorB = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_ForestGrass_B.mat");
        if (floorC == null) floorC = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_ForestGrass_C.mat");
#endif
    }
}

    
