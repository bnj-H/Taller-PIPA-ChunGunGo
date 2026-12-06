using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Hierba del Nivel 1 mediante Terrain Details (Paint Details > Edit Details > Add Grass Texture).
///
/// Genera una distribucion organica tanto en el exterior como en las zonas perimetrales e
/// interiores seguras de cada sala (sin tapar caminos, puentes, puertas ni el centro de combate),
/// adaptandose a arboles, arbustos y rocas del escenario.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Terrain))]
public class LevelGrassDetails : MonoBehaviour
{
    public struct RoomArea
    {
        public Rect bounds;
        public bool isFinal;
        public bool hasNorthDoor;
        public bool hasSouthDoor;
        public bool hasEastDoor;
        public bool hasWestDoor;
        public float corridorWidth;
        public float wallThickness;
    }

    public struct PropAnchor
    {
        public Vector2 xz;
        public float innerClearRadius;
        public float lushRadius;
        public float strength;
    }

    [Header("Plantilla (Paint Details > Edit Details)")]
    [Tooltip("TerrainData con los DetailPrototype ya configurados. No se modifica: se clona al generar el nivel.")]
    [SerializeField] private TerrainData templateData;

    [Header("Cobertura")]
    [Tooltip("Metros de hierba mas alla de la sala mas lejana (debe cubrir lo que ve la camara).")]
    [SerializeField, Min(10f)] private float margin = 55f;
    [Tooltip("Tamano aproximado de cada celda del mapa de detalles, en metros.")]
    [SerializeField, Range(0.35f, 1.5f)] private float cellSize = 0.55f;
    [Tooltip("Altura del suelo visual (ForestGround esta en -0.06).")]
    [SerializeField] private float groundY = -0.05f;

    [Header("Render (Terrain Settings)")]
    [Tooltip("Detail Distance: a partir de aqui la hierba se desvanece.")]
    [SerializeField, Range(10f, 250f)] private float detailDistance = 65f;
    [Tooltip("Detail Density global (1 = toda la hierba pintada).")]
    [SerializeField, Range(0f, 1f)] private float detailDensity = 1f;

    [Header("Distribucion")]
    [Tooltip("Cobertura minima en los claros suaves del prado.")]
    [SerializeField, Range(0f, 0.7f)] private float clearingCoverage = 0.42f;
    [Tooltip("Multiplicador global de abundancia.")]
    [SerializeField, Range(0.4f, 2f)] private float abundance = 0.88f;
    [Tooltip("Abundancia dentro de las salas (mas alta y viva, aunque menor que el exterior).")]
    [SerializeField, Range(0f, 2f)] private float interiorAbundance = 0.88f;
    [SerializeField] private int seedOffset = 0;
    [SerializeField] private bool logStats = true;

    private Terrain terrain;
    private TerrainData runtimeData;

    // Maximo de instancias por celda de cada prototipo:
    // 0 tuft medio, 1 hierba alta, 2 helecho/hoja ancha, 3 flores sutiles, 4 cesped corto.
    private static readonly float[] MaxPerCell = { 2.40f, 1.60f, 1.25f, 0.55f, 2.25f };

    public bool IsBuilt { get; private set; }

    private void OnDestroy()
    {
        ReleaseRuntimeData();
    }

    private void ReleaseRuntimeData()
    {
        if (runtimeData != null)
        {
            Destroy(runtimeData);
            runtimeData = null;
        }
    }

    /// <summary>Compatibilidad con llamadas simples basadas solo en zonas bloqueadas.</summary>
    public void Build(Vector2 levelMin, Vector2 levelMax, IList<Rect> keepOutZones)
    {
        IReadOnlyList<Rect> paths = keepOutZones as IReadOnlyList<Rect> ?? (keepOutZones != null ? new List<Rect>(keepOutZones) : null);
        Build(levelMin, levelMax, null, paths, null);
    }

    /// <summary>
    /// Rellena la capa de detalles usando el trazado real de salas, puentes/pasillos bloqueados
    /// y anclas de vegetacion/rocas para lograr transiciones suaves e integracion natural.
    /// </summary>
    public void Build(
        Vector2 levelMin,
        Vector2 levelMax,
        IReadOnlyList<RoomArea> roomAreas,
        IReadOnlyList<Rect> blockedPaths,
        IReadOnlyList<PropAnchor> propAnchors)
    {
        if (templateData == null || templateData.detailPrototypes == null || templateData.detailPrototypes.Length == 0)
        {
            Debug.LogWarning("[LevelGrassDetails] Falta el TerrainData plantilla o no tiene DetailPrototype; no se pinta hierba.", this);
            return;
        }

        Stopwatch watch = Stopwatch.StartNew();
        terrain = GetComponent<Terrain>();
        ReleaseRuntimeData();

        const int patch = 16;
        Vector2 center = (levelMin + levelMax) * 0.5f;
        float span = Mathf.Max(levelMax.x - levelMin.x, levelMax.y - levelMin.y) + margin * 2f;
        int resolution = Mathf.Clamp(Mathf.CeilToInt(span / cellSize / patch) * patch, patch * 8, 1024);
        float cell = span / resolution;
        float originX = center.x - span * 0.5f;
        float originZ = center.y - span * 0.5f;

        runtimeData = Instantiate(templateData);
        runtimeData.name = templateData.name + " (runtime)";
        runtimeData.size = new Vector3(span, 1f, span);
        runtimeData.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
        runtimeData.SetDetailResolution(resolution, patch);

        int layerCount = Mathf.Min(runtimeData.detailPrototypes.Length, MaxPerCell.Length);
        int[][,] layers = new int[layerCount][,];
        for (int l = 0; l < layerCount; l++) layers[l] = new int[resolution, resolution];

        int pathCount = blockedPaths != null ? blockedPaths.Count : 0;
        float[] pMinX = new float[pathCount], pMaxX = new float[pathCount], pMinZ = new float[pathCount], pMaxZ = new float[pathCount];
        for (int i = 0; i < pathCount; i++)
        {
            pMinX[i] = blockedPaths[i].xMin; pMaxX[i] = blockedPaths[i].xMax;
            pMinZ[i] = blockedPaths[i].yMin; pMaxZ[i] = blockedPaths[i].yMax;
        }

        int roomCount = roomAreas != null ? roomAreas.Count : 0;
        int propCount = propAnchors != null ? propAnchors.Count : 0;

        // Rejilla espacial para consultar solo los props cercanos a cada celda (acelera Build ~10x).
        const float bucketSize = 5f;
        int gridDim = Mathf.Max(1, Mathf.CeilToInt(span / bucketSize));
        List<int>[] propBuckets = propCount > 0 ? new List<int>[gridDim * gridDim] : null;
        if (propBuckets != null)
        {
            for (int p = 0; p < propCount; p++)
            {
                PropAnchor anchor = propAnchors[p];
                int bx = Mathf.Clamp(Mathf.FloorToInt((anchor.xz.x - originX) / bucketSize), 0, gridDim - 1);
                int bz = Mathf.Clamp(Mathf.FloorToInt((anchor.xz.y - originZ) / bucketSize), 0, gridDim - 1);
                int bIdx = bz * gridDim + bx;
                if (propBuckets[bIdx] == null) propBuckets[bIdx] = new List<int>(4);
                propBuckets[bIdx].Add(p);
            }
        }

        int seed = unchecked(Mathf.RoundToInt(levelMin.x * 31f + levelMin.y * 17f + levelMax.x * 13f + levelMax.y * 7f) * 7919
                             + (roomCount + pathCount) * 104729 + seedOffset);
        System.Random rng = new System.Random(seed);
        float[] off = new float[20];
        for (int i = 0; i < off.Length; i++) off[i] = 4000f + (float)rng.NextDouble() * 3000f;

        long instances = 0;
        float[] amounts = new float[MaxPerCell.Length];

        for (int iz = 0; iz < resolution; iz++)
        {
            float wz = originZ + (iz + 0.5f) * cell;
            int cellBz = Mathf.Clamp(Mathf.FloorToInt((wz - originZ) / bucketSize), 0, gridDim - 1);
            for (int ix = 0; ix < resolution; ix++)
            {
                float wx = originX + (ix + 0.5f) * cell;

                // 1. Puentes y umbrales de puertas: siempre despejados, con transicion suave lateral.
                float pathFade = 1f;
                if (pathCount > 0)
                {
                    float pathSqr = float.MaxValue;
                    for (int i = 0; i < pathCount; i++)
                    {
                        float dx = Mathf.Max(Mathf.Max(pMinX[i] - wx, 0f), wx - pMaxX[i]);
                        float dz = Mathf.Max(Mathf.Max(pMinZ[i] - wz, 0f), wz - pMaxZ[i]);
                        float sq = dx * dx + dz * dz;
                        if (sq < pathSqr) pathSqr = sq;
                        if (pathSqr <= 0f) break;
                    }
                    float dPath = Mathf.Sqrt(pathSqr);
                    if (dPath <= 0.08f) continue;

                    float edgeJitter = Mathf.PerlinNoise(wx * 0.24f + off[16], wz * 0.24f + off[17]) * 0.55f;
                    pathFade = Smooth(0.08f, 0.95f + edgeJitter, dPath);
                    if (pathFade <= 0.001f) continue;
                }

                // 2. Comprobar si estamos dentro de una sala o en el exterior.
                int insideRoomIdx = -1;
                float minDistToRoomOuter = float.MaxValue;
                float nearestWallHalf = 0.6f;

                for (int r = 0; r < roomCount; r++)
                {
                    Rect b = roomAreas[r].bounds;
                    if (wx >= b.xMin && wx <= b.xMax && wz >= b.yMin && wz <= b.yMax)
                    {
                        insideRoomIdx = r;
                        break;
                    }
                    float dx = Mathf.Max(Mathf.Max(b.xMin - wx, 0f), wx - b.xMax);
                    float dz = Mathf.Max(Mathf.Max(b.yMin - wz, 0f), wz - b.yMax);
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d < minDistToRoomOuter)
                    {
                        minDistToRoomOuter = d;
                        nearestWallHalf = Mathf.Max(0.4f, roomAreas[r].wallThickness * 0.5f);
                    }
                }

                // 3. Influencia de arboles, arbustos, rocas y troncos cercanos usando rejilla espacial.
                float propClear = 1f;
                float propLush = 0f;
                float propFern = 0f;
                if (propBuckets != null)
                {
                    int cellBx = Mathf.Clamp(Mathf.FloorToInt((wx - originX) / bucketSize), 0, gridDim - 1);
                    int z0 = Mathf.Max(0, cellBz - 1), z1 = Mathf.Min(gridDim - 1, cellBz + 1);
                    int x0 = Mathf.Max(0, cellBx - 1), x1 = Mathf.Min(gridDim - 1, cellBx + 1);
                    for (int bz = z0; bz <= z1; bz++)
                    {
                        for (int bx = x0; bx <= x1; bx++)
                        {
                            List<int> bucket = propBuckets[bz * gridDim + bx];
                            if (bucket == null) continue;
                            for (int bi = 0; bi < bucket.Count; bi++)
                            {
                                PropAnchor anchor = propAnchors[bucket[bi]];
                                float dx = wx - anchor.xz.x;
                                float dz = wz - anchor.xz.y;
                                float maxR = anchor.lushRadius;
                                float distSq = dx * dx + dz * dz;
                                if (distSq > maxR * maxR) continue;

                                float dist = Mathf.Sqrt(distSq);
                                if (dist < anchor.innerClearRadius)
                                {
                                    float cFactor = Smooth(anchor.innerClearRadius * 0.35f, anchor.innerClearRadius, dist);
                                    propClear = Mathf.Min(propClear, cFactor);
                                }
                                float ring = 1f - Smooth(anchor.innerClearRadius * 0.8f, maxR, dist);
                                propLush = Mathf.Max(propLush, ring * anchor.strength);
                                propFern = Mathf.Max(propFern, ring * anchor.strength);
                            }
                        }
                    }
                }
                if (propClear <= 0.02f) continue;

                for (int l = 0; l < MaxPerCell.Length; l++) amounts[l] = 0f;

                if (insideRoomIdx >= 0)
                {
                    EvaluateInteriorCell(
                        wx, wz, roomAreas[insideRoomIdx],
                        pathFade, propClear, propLush, propFern, off, amounts);
                }
                else
                {
                    EvaluateExteriorCell(
                        wx, wz, roomCount > 0 ? minDistToRoomOuter : 99f, nearestWallHalf,
                        pathFade, propClear, propLush, propFern, off, amounts);
                }

                for (int l = 0; l < layerCount; l++)
                {
                    float v = amounts[l] * MaxPerCell[l];
                    if (v <= 0.001f) continue;
                    int n = (int)v;
                    if (Hash01(ix, iz, l + seed) < v - n) n++;
                    if (n > 0)
                    {
                        layers[l][iz, ix] = Mathf.Min(n, 16);
                        instances += n;
                    }
                }
            }
        }

        for (int l = 0; l < layerCount; l++) runtimeData.SetDetailLayer(0, 0, l, layers[l]);

        transform.position = new Vector3(originX, groundY, originZ);
        terrain.terrainData = runtimeData;

        terrain.drawHeightmap = false;
        terrain.drawInstanced = false;
        terrain.drawTreesAndFoliage = true;
        terrain.allowAutoConnect = false;
        terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        terrain.detailObjectDistance = detailDistance;
        terrain.detailObjectDensity = detailDensity;

        IsBuilt = true;
        watch.Stop();
        if (logStats)
        {
            Debug.Log($"[LevelGrassDetails] {resolution}x{resolution} celdas de {cell:0.00} m ({span:0} m de lado), {layerCount} prototipos, " +
                      $"~{instances:N0} instancias, {roomCount} salas, {propCount} props, {watch.ElapsedMilliseconds} ms.", this);
        }
    }

    private void EvaluateInteriorCell(
        float wx,
        float wz,
        RoomArea room,
        float pathFade,
        float propClear,
        float propLush,
        float propFern,
        float[] off,
        float[] amounts)
    {
        float halfW = room.bounds.width * 0.5f;
        float halfD = room.bounds.height * 0.5f;
        float lx = wx - room.bounds.center.x;
        float lz = wz - room.bounds.center.y;

        // No plantar dentro de la huella del borde marron de madera.
        float edgeDist = Mathf.Min(halfW - Mathf.Abs(lx), halfD - Mathf.Abs(lz));
        float wallHalf = Mathf.Max(0.4f, room.wallThickness * 0.5f);
        if (edgeDist < wallHalf - 0.12f) return;

        // Mantener despejados los ejes hacia puertas activas para no tapar entradas ni puentes.
        float doorClear = 1f;
        float laneHalf = room.corridorWidth * 0.5f + 0.55f;
        if (room.hasNorthDoor && lz > 0f)
            doorClear = Mathf.Min(doorClear, Smooth(laneHalf - 0.2f, laneHalf + 1.1f, Mathf.Abs(lx)));
        if (room.hasSouthDoor && lz < 0f)
            doorClear = Mathf.Min(doorClear, Smooth(laneHalf - 0.2f, laneHalf + 1.1f, Mathf.Abs(lx)));
        if (room.hasEastDoor && lx > 0f)
            doorClear = Mathf.Min(doorClear, Smooth(laneHalf - 0.2f, laneHalf + 1.1f, Mathf.Abs(lz)));
        if (room.hasWestDoor && lx < 0f)
            doorClear = Mathf.Min(doorClear, Smooth(laneHalf - 0.2f, laneHalf + 1.1f, Mathf.Abs(lz)));
        if (doorClear <= 0.02f) return;

        // En sala final el pedestal del portal central queda despejado.
        if (room.isFinal && (lx * lx + lz * lz) < 9.5f) return;

        // Centro ligeramente mas despejado para lectura de combate, pero con transicion suave de matas bajas.
        float normX = lx / Mathf.Max(1f, halfW * 0.52f);
        float normZ = lz / Mathf.Max(1f, halfD * 0.48f);
        float arenaR = Mathf.Sqrt(normX * normX + normZ * normZ);
        float arenaFade = Mathf.Lerp(0.18f, 1f, Smooth(0.45f, 1.10f, arenaR));

        // Alcance organico desde paredes y esquinas hacia el interior + parches naturales en el suelo de la sala.
        float edgeNoise = Mathf.PerlinNoise(wx * 0.14f + off[0], wz * 0.14f + off[1]);
        float innerMeadow = Smooth(0.28f, 0.72f, Mathf.PerlinNoise(wx * 0.10f + off[4], wz * 0.10f + off[5]));
        float microClump = Mathf.PerlinNoise(wx * 0.30f + off[8], wz * 0.30f + off[9]);
        float cornerFactor = Smooth(0.25f, 0.85f, Mathf.Abs(lx) / halfW) * Smooth(0.25f, 0.85f, Mathf.Abs(lz) / halfD);
        float inwardReach = Mathf.Lerp(2.90f, 6.80f, edgeNoise) + cornerFactor * 2.20f;

        float wallBand = 1f - Smooth(wallHalf + 0.45f, inwardReach, edgeDist);
        float propHalo = propLush * 0.80f;
        float floorFill = innerMeadow * 0.46f * arenaFade;

        float baseDensity = Mathf.Clamp01(Mathf.Max(wallBand * arenaFade, Mathf.Max(propHalo, floorFill)));
        if (baseDensity <= 0.02f) return;

        float clumpMask = Mathf.Lerp(0.45f, 1.25f, Smooth(0.20f, 0.78f, microClump * 0.65f + edgeNoise * 0.35f));
        float density = baseDensity * clumpMask * doorClear * pathFade * propClear * interiorAbundance;

        float fernNoise = Smooth(0.38f, 0.76f, Mathf.PerlinNoise(wx * 0.11f + off[12], wz * 0.11f + off[13]));
        float flowerNoise = Smooth(0.62f, 0.84f, Mathf.PerlinNoise(wx * 0.16f + off[14], wz * 0.16f + off[15]));
        float outerRingMask = 1f - Smooth(wallHalf + 0.3f, wallHalf + 3.4f, edgeDist);

        // Dentro de las salas: densidad apreciable y natural (menor que afuera), mas baja en el centro.
        amounts[4] = density * 0.85f;
        amounts[0] = density * (0.45f + 0.35f * outerRingMask + 0.25f * cornerFactor);
        amounts[1] = density * outerRingMask * 0.24f;
        amounts[2] = density * Mathf.Clamp01(fernNoise * 0.55f + propFern * 0.75f) * Mathf.Max(outerRingMask, propFern);
        amounts[3] = density * flowerNoise * (0.25f + 0.45f * cornerFactor) * 0.45f;
    }

    private void EvaluateExteriorCell(
        float wx,
        float wz,
        float distOutsideRoom,
        float wallHalf,
        float pathFade,
        float propClear,
        float propLush,
        float propFern,
        float[] off,
        float[] amounts)
    {
        // Evitar la mitad exterior de la viga del muro, pero permitir que la hierba abrace el borde de forma organica.
        float outsideBorder = distOutsideRoom - (wallHalf - 0.10f);
        if (outsideBorder <= 0f) return;

        float wallNoise = Mathf.PerlinNoise(wx * 0.14f + off[18], wz * 0.14f + off[19]);
        float wallFade = Smooth(0f, Mathf.Lerp(0.35f, 2.10f, wallNoise), outsideBorder);

        // Ruido multi-escala con deformacion de dominio para prados, claros abiertos y transiciones suaves.
        float warpX = (Mathf.PerlinNoise(wx * 0.042f + off[0], wz * 0.042f + off[1]) - 0.5f) * 14f;
        float warpZ = (Mathf.PerlinNoise(wx * 0.042f + off[2], wz * 0.042f + off[3]) - 0.5f) * 14f;

        float macroNoise = Mathf.PerlinNoise((wx + warpX) * 0.026f + off[4], (wz + warpZ) * 0.026f + off[5]) * 0.58f
                         + Mathf.PerlinNoise((wx + warpX) * 0.068f + off[6], (wz + warpZ) * 0.068f + off[7]) * 0.28f
                         + Mathf.PerlinNoise(wx * 0.16f + off[8], wz * 0.16f + off[9]) * 0.14f;

        float meadow = Smooth(0.16f, 0.58f, macroNoise);
        float cover = Mathf.Lerp(clearingCoverage, 1f, meadow);

        // Cerca de arboles, arbustos y linde de muros la vegetacion se vuelve naturalmente mas frondosa.
        float wallLineLush = 0.26f * (1f - Smooth(1.2f, 8.5f, outsideBorder)) * Smooth(0.25f, 0.75f, wallNoise);
        float body = Mathf.Clamp01(cover + propLush * 0.55f + wallLineLush) * wallFade * pathFade * propClear * abundance;
        if (body <= 0.01f) return;

        // Ruido de micro-grupos (alta varianza) para evitar alineaciones de rejilla y crear volumen por capas.
        float clump = Smooth(0.22f, 0.78f, Mathf.PerlinNoise(wx * 0.36f + off[8], wz * 0.36f + off[9]));
        float microClump = Mathf.Lerp(0.48f, 1.38f, clump);
        float tallZone = Mathf.Lerp(0.32f, 1f, Smooth(0.32f, 0.72f, Mathf.PerlinNoise(wx * 0.072f + off[10], wz * 0.072f + off[11])));
        float fernZone = Smooth(0.46f, 0.78f, Mathf.PerlinNoise(wx * 0.058f + off[12], wz * 0.058f + off[13]));
        float flowerZone = Smooth(0.62f, 0.82f, Mathf.PerlinNoise(wx * 0.095f + off[14], wz * 0.095f + off[15])) * meadow;

        amounts[0] = body * microClump * (0.65f + 0.35f * meadow);
        amounts[1] = body * microClump * Mathf.Clamp01(tallZone * (0.45f + 0.55f * meadow) + propLush * 0.35f);
        amounts[2] = body * Mathf.Clamp01(fernZone * 0.80f + propFern * 0.75f);
        amounts[3] = wallFade * pathFade * propClear * flowerZone * 0.65f * abundance;
        amounts[4] = wallFade * pathFade * propClear * Mathf.Clamp01(body * 0.62f + propLush * 0.25f) * microClump * abundance;
    }

    private static float Smooth(float a, float b, float x)
    {
        if (Mathf.Approximately(a, b)) return x >= a ? 1f : 0f;
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    private static float Hash01(int x, int z, int salt)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + z * 668265263 + salt * 1274126177 + 1013904223);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }
}
