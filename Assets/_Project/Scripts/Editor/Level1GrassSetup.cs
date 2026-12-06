#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Prepara la hierba del Nivel 1 con Terrain Details: genera las texturas de hierba low-poly
/// en tonos verdes naturales coherentes con el bosque, crea el TerrainData plantilla con los
/// DetailPrototype y deja en la escena el Terrain portador "Level1_GrassTerrain".
/// Es idempotente: se puede relanzar para reajustar valores.
/// </summary>
public static class Level1GrassSetup
{
    private const string GrassFolder = "Assets/_Project/Art/Environment/Terrain/Grass";
    private const string TerrainDataPath = "Assets/_Project/Art/Environment/Terrain/Level1_GrassTerrainData.asset";
    private const string TerrainObjectName = "Level1_GrassTerrain";

    [MenuItem("Chungungo/Nivel 1/Configurar hierba (Terrain Details)")]
    public static void Setup()
    {
        EnsureFolder("Assets/_Project/Art/Environment/Terrain", "Grass");

        Texture2D tuft = BuildTexture("Grass_Tuft", PaintTuft, new Color(0.20f, 0.50f, 0.16f));
        Texture2D tall = BuildTexture("Grass_Tall", PaintTall, new Color(0.18f, 0.48f, 0.15f));
        Texture2D fern = BuildTexture("Grass_Leafy", PaintLeafy, new Color(0.15f, 0.44f, 0.15f));
        Texture2D flowers = BuildTexture("Grass_Flowers", PaintFlowers, new Color(0.20f, 0.50f, 0.16f));
        Texture2D shortTuft = BuildTexture("Grass_Short", PaintShort, new Color(0.19f, 0.49f, 0.16f));

        TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
        if (data == null)
        {
            data = new TerrainData();
            AssetDatabase.CreateAsset(data, TerrainDataPath);
        }

        data.heightmapResolution = 33;
        data.baseMapResolution = 32;
        data.alphamapResolution = 16;
        data.size = new Vector3(100f, 1f, 100f);
        data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
        data.SetDetailResolution(128, 16);

        // Las texturas ya llevan el degradado verde bosque -> verde fresco; healthy/dry solo
        // introducen variaciones organicas entre verde vivo y verde musgo profundo (sin tonos secos/amarillos).
        data.detailPrototypes = new[]
        {
            // 0 - Matas medias: base natural del prado con buen volumen vertical.
            Proto(tuft, 0.62f, 1.15f, 0.56f, 0.98f, 0.24f,
                  new Color(0.98f, 1.00f, 0.90f), new Color(0.46f, 0.68f, 0.44f), false, 11),
            // 1 - Hierba alta y fina: rompe la planitud aportando altura y movimiento en todo el prado.
            Proto(tall, 0.50f, 0.92f, 0.85f, 1.48f, 0.28f,
                  new Color(0.96f, 1.00f, 0.88f), new Color(0.44f, 0.66f, 0.42f), false, 23),
            // 2 - Hojas anchas tipo helecho: volumen frondoso junto a arboles, rocas, muros y matas.
            Proto(fern, 0.78f, 1.36f, 0.46f, 0.82f, 0.26f,
                  new Color(0.92f, 0.98f, 0.88f), new Color(0.42f, 0.64f, 0.42f), false, 37),
            // 3 - Flores silvestres sutiles: acentos puntuales sin saturar ni amarillear.
            Proto(flowers, 0.46f, 0.74f, 0.48f, 0.76f, 0.34f,
                  new Color(0.96f, 0.99f, 0.95f), new Color(0.72f, 0.84f, 0.70f), true, 51),
            // 4 - Cesped corto y compacto: relleno natural en salas y transiciones con altura legible.
            Proto(shortTuft, 0.50f, 0.94f, 0.38f, 0.66f, 0.30f,
                  new Color(0.98f, 1.00f, 0.90f), new Color(0.50f, 0.74f, 0.48f), false, 67)
        };

        // En Built-in RP (Linear), wavingGrassTint actua como multiplicador en el shader de detalles:
        // este tinte equilibra un verde fresco y vivo bajo la luz del nivel sin quemarse a amarillo.
        data.wavingGrassStrength = 0.42f;
        data.wavingGrassAmount = 0.24f;
        data.wavingGrassSpeed = 0.35f;
        data.wavingGrassTint = new Color(0.80f, 0.90f, 0.74f, 1f);

        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();

        SetupSceneObject(data);
        Debug.Log("[Level1GrassSetup] Hierba del Nivel 1 configurada: " + TerrainDataPath);
    }

    private static DetailPrototype Proto(Texture2D tex, float minW, float maxW, float minH, float maxH, float noiseSpread,
                                         Color healthy, Color dry, bool billboard, int noiseSeed)
    {
        return new DetailPrototype
        {
            usePrototypeMesh = false,
            prototypeTexture = tex,
            minWidth = minW,
            maxWidth = maxW,
            minHeight = minH,
            maxHeight = maxH,
            noiseSeed = noiseSeed,
            noiseSpread = noiseSpread,
            holeEdgePadding = 0f,
            healthyColor = healthy,
            dryColor = dry,
            renderMode = billboard ? DetailRenderMode.GrassBillboard : DetailRenderMode.Grass
        };
    }

    private static void SetupSceneObject(TerrainData data)
    {
        LevelGrassDetails existing = Object.FindObjectOfType<LevelGrassDetails>(true);
        GameObject go = existing != null ? existing.gameObject : null;
        if (go == null)
        {
            go = new GameObject(TerrainObjectName);
            Undo.RegisterCreatedObjectUndo(go, "Crear Level1_GrassTerrain");
        }

        Terrain terrain = go.GetComponent<Terrain>();
        if (terrain == null) terrain = go.AddComponent<Terrain>();
        terrain.terrainData = data;
        terrain.drawHeightmap = false;
        terrain.drawInstanced = false;
        terrain.drawTreesAndFoliage = true;
        terrain.allowAutoConnect = false;
        terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        terrain.detailObjectDistance = 65f;
        terrain.detailObjectDensity = 1f;

        LevelGrassDetails grass = go.GetComponent<LevelGrassDetails>();
        if (grass == null) grass = go.AddComponent<LevelGrassDetails>();
        SerializedObject so = new SerializedObject(grass);
        so.FindProperty("templateData").objectReferenceValue = data;
        so.FindProperty("cellSize").floatValue = 0.55f;
        so.FindProperty("detailDistance").floatValue = 65f;
        so.FindProperty("clearingCoverage").floatValue = 0.42f;
        so.FindProperty("abundance").floatValue = 0.88f;
        so.FindProperty("interiorAbundance").floatValue = 0.88f;
        so.ApplyModifiedPropertiesWithoutUndo();

        DungeonManager dungeon = Object.FindObjectOfType<DungeonManager>(true);
        if (dungeon != null)
        {
            SerializedObject dso = new SerializedObject(dungeon);
            SerializedProperty prop = dso.FindProperty("levelGrass");
            if (prop != null)
            {
                prop.objectReferenceValue = grass;
                dso.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        EditorUtility.SetDirty(go);
        EditorSceneManager.MarkSceneDirty(go.scene);
    }

    // ---------------------------------------------------------------- texturas

    private delegate void Painter(Canvas c, System.Random rng);

    private static Texture2D BuildTexture(string name, Painter painter, Color bleedFill)
    {
        const int size = 256;
        Canvas canvas = new Canvas(size, size, 3);
        painter(canvas, new System.Random(name.GetHashCode() ^ 0x5EED));
        Texture2D tex = canvas.ToTexture(bleedFill);

        string path = GrassFolder + "/" + name + ".png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = true;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.mipMapsPreserveCoverage = true;
        importer.alphaTestReferenceValue = 0.48f;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.maxTextureSize = 256;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Matas medias: abanico natural con degradado de verde bosque profundo en la base a verde fresco en la punta.
    private static void PaintTuft(Canvas c, System.Random rng)
    {
        const int blades = 11;
        for (int i = 0; i < blades; i++)
        {
            float t = i / (float)(blades - 1);
            float baseX = Mathf.Lerp(0.35f, 0.65f, t) * c.W + R(rng, -4f, 4f);
            float angle = Mathf.Lerp(-42f, 42f, t) + R(rng, -8f, 8f);
            float centerBias = 1f - Mathf.Abs(t - 0.5f) * 1.15f;
            float length = c.H * (0.48f + 0.44f * centerBias) * R(rng, 0.90f, 1f);
            Vector2 b = new Vector2(baseX, 4f);
            Vector2 tip = b + new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad)) * length;
            float bend = R(rng, 0.04f, 0.11f) * (angle < 0f ? -1f : 1f);
            float hueShift = R(rng, -0.05f, 0.05f);
            c.Blade(b, tip, c.W * R(rng, 0.058f, 0.090f), bend, hueShift);
        }
    }

    // Hierba alta: hojas finas y esbeltas con curvatura variada.
    private static void PaintTall(Canvas c, System.Random rng)
    {
        const int blades = 7;
        for (int i = 0; i < blades; i++)
        {
            float t = i / (float)(blades - 1);
            float baseX = Mathf.Lerp(0.38f, 0.62f, t) * c.W + R(rng, -5f, 5f);
            float angle = Mathf.Lerp(-26f, 26f, t) + R(rng, -6f, 6f);
            float length = c.H * R(rng, 0.74f, 0.96f);
            Vector2 b = new Vector2(baseX, 4f);
            Vector2 tip = b + new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad)) * length;
            float bend = R(rng, 0.08f, 0.17f) * (i % 2 == 0 ? -1f : 1f);
            float hueShift = R(rng, -0.05f, 0.05f);
            c.Blade(b, tip, c.W * R(rng, 0.044f, 0.066f), bend, hueShift);
        }
    }

    // Cesped corto: matas bajas y compactas para bordes de salas y transiciones.
    private static void PaintShort(Canvas c, System.Random rng)
    {
        const int blades = 9;
        for (int i = 0; i < blades; i++)
        {
            float t = i / (float)(blades - 1);
            float baseX = Mathf.Lerp(0.30f, 0.70f, t) * c.W + R(rng, -4f, 4f);
            float angle = Mathf.Lerp(-48f, 48f, t) + R(rng, -7f, 7f);
            float centerBias = 1f - Mathf.Abs(t - 0.5f) * 1.1f;
            float length = c.H * (0.44f + 0.36f * centerBias) * R(rng, 0.88f, 1f);
            Vector2 b = new Vector2(baseX, 4f);
            Vector2 tip = b + new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad)) * length;
            float bend = R(rng, 0.03f, 0.08f) * (angle < 0f ? -1f : 1f);
            float hueShift = R(rng, -0.04f, 0.06f);
            c.Blade(b, tip, c.W * R(rng, 0.068f, 0.10f), bend, hueShift);
        }
    }

    // Hojas anchas facetadas (aspecto de helecho / plantas bajas junto a arboles y rocas).
    private static void PaintLeafy(Canvas c, System.Random rng)
    {
        const int leaves = 9;
        for (int i = 0; i < leaves; i++)
        {
            float t = i / (float)(leaves - 1);
            float angle = Mathf.Lerp(-72f, 72f, t) + R(rng, -7f, 7f);
            float centerBias = 1f - Mathf.Abs(t - 0.5f) * 1.1f;
            float length = c.H * (0.38f + 0.48f * centerBias) * R(rng, 0.90f, 1f);
            Vector2 b = new Vector2(c.W * 0.5f + R(rng, -6f, 6f), 5f);
            Vector2 tip = b + new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad)) * length;
            float hueShift = R(rng, -0.05f, 0.04f);
            c.Leaf(b, tip, c.W * R(rng, 0.075f, 0.105f), hueShift);
        }
    }

    // Flores silvestres delicadas (blancas, azuladas, rosadas, lila) sobre tallos verde bosque.
    private static void PaintFlowers(Canvas c, System.Random rng)
    {
        Color stem = new Color(0.14f, 0.42f, 0.14f);
        Color leaf = new Color(0.20f, 0.54f, 0.17f);
        Color[] petals =
        {
            new Color(0.56f, 0.76f, 0.98f), // azul celeste
            new Color(0.95f, 0.96f, 0.93f), // blanca
            new Color(0.96f, 0.56f, 0.70f), // rosa suave
            new Color(0.70f, 0.58f, 0.95f)  // lila
        };
        float[] xs = { 0.18f, 0.41f, 0.63f, 0.83f };
        float[] hs = { 0.58f, 0.78f, 0.48f, 0.68f };

        for (int i = 0; i < xs.Length; i++)
        {
            Vector2 b = new Vector2(xs[i] * c.W, 4f);
            float lean = R(rng, -10f, 10f) * Mathf.Deg2Rad;
            Vector2 top = b + new Vector2(Mathf.Sin(lean), Mathf.Cos(lean)) * (hs[i] * c.H);
            c.FlatBlade(b, top, c.W * 0.022f, stem);

            c.FlatBlade(b + new Vector2(-1f, 6f), b + new Vector2(-c.W * 0.08f, c.H * 0.17f), c.W * 0.038f, leaf);
            c.FlatBlade(b + new Vector2(1f, 10f), b + new Vector2(c.W * 0.08f, c.H * 0.21f), c.W * 0.038f, leaf);

            Color petal = petals[i];
            Color center = new Color(0.95f, 0.74f, 0.22f);
            c.Flower(top, c.W * 0.078f, petal, center);
        }

        c.Flower(new Vector2(0.29f * c.W, 0.28f * c.H), c.W * 0.034f, petals[2], new Color(0.95f, 0.78f, 0.25f));
        c.Flower(new Vector2(0.73f * c.W, 0.26f * c.H), c.W * 0.034f, petals[0], new Color(0.95f, 0.78f, 0.25f));
    }

    private static float R(System.Random rng, float a, float b)
    {
        return a + (float)rng.NextDouble() * (b - a);
    }

    private static void EnsureFolder(string parent, string child)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + child)) AssetDatabase.CreateFolder(parent, child);
    }

    /// <summary>Rasterizador minimo con supermuestreo para dibujar poligonos low-poly con alfa.</summary>
    private sealed class Canvas
    {
        public readonly int W, H;
        private readonly int ss, sw, sh;
        private readonly float[] r, g, b;
        private readonly bool[] filled;

        public Canvas(int w, int h, int supersample)
        {
            W = w; H = h; ss = supersample; sw = w * ss; sh = h * ss;
            r = new float[sw * sh]; g = new float[sw * sh]; b = new float[sw * sh]; filled = new bool[sw * sh];
        }

        public void Tri(Vector2 a, Vector2 b2, Vector2 c, Color col)
        {
            a *= ss; b2 *= ss; c *= ss;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b2.x, c.x))));
            int x1 = Mathf.Min(sw - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b2.x, c.x))));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b2.y, c.y))));
            int y1 = Mathf.Min(sh - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b2.y, c.y))));
            float area = Edge(a, b2, c);
            if (Mathf.Abs(area) < 1e-4f) return;

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float w0 = Edge(b2, c, p), w1 = Edge(c, a, p), w2 = Edge(a, b2, p);
                    bool inside = area > 0f ? (w0 >= 0f && w1 >= 0f && w2 >= 0f) : (w0 <= 0f && w1 <= 0f && w2 <= 0f);
                    if (!inside) continue;
                    int idx = y * sw + x;
                    r[idx] = col.r; g[idx] = col.g; b[idx] = col.b; filled[idx] = true;
                }
            }
        }

        private static float Edge(Vector2 a, Vector2 b, Vector2 p)
        {
            return (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
        }

        private static Color LushGreen(float t, float shade, float hueShift)
        {
            // Rampa con mayor contraste base-punta para dar sensacion 3D y profundidad bajo camara isometrica.
            Color root = new Color(0.05f, 0.22f, 0.08f, 1f);
            Color mid = new Color(0.18f, 0.54f, 0.16f, 1f);
            Color tip = new Color(0.36f, 0.78f, 0.23f, 1f);

            Color c = t < 0.5f
                ? Color.Lerp(root, mid, t * 2f)
                : Color.Lerp(mid, tip, (t - 0.5f) * 2f);

            c.r = Mathf.Clamp01(c.r + hueShift * 0.35f) * shade;
            c.g = Mathf.Clamp01(c.g + hueShift * 0.65f) * shade;
            c.b = Mathf.Clamp01(c.b - hueShift * 0.25f) * shade;
            c.a = 1f;
            return c;
        }

        /// <summary>Hoja en dos tramos y dos caras (clara/oscura), con marcado contraste facetado.</summary>
        public void Blade(Vector2 baseP, Vector2 tipP, float width, float bend, float hueShift)
        {
            Vector2 dir = tipP - baseP;
            float len = dir.magnitude;
            Vector2 d = dir / len;
            Vector2 n = new Vector2(-d.y, d.x);
            Vector2 mid = baseP + d * len * 0.5f + n * bend * len;
            Vector2 bl = baseP - n * width * 0.5f, br = baseP + n * width * 0.5f;
            Vector2 ml = mid - n * width * 0.38f, mr = mid + n * width * 0.38f;

            Color baseDark = LushGreen(0.02f, 0.72f, hueShift);
            Color baseLight = LushGreen(0.14f, 0.94f, hueShift);
            Color midDark = LushGreen(0.55f, 0.80f, hueShift);
            Color midLight = LushGreen(0.70f, 1.00f, hueShift);

            Tri(bl, baseP, mid, baseDark); Tri(bl, mid, ml, baseDark);
            Tri(baseP, br, mr, baseLight); Tri(baseP, mr, mid, baseLight);
            Tri(ml, mid, tipP, midDark);
            Tri(mid, mr, tipP, midLight);
        }

        public void Leaf(Vector2 baseP, Vector2 tipP, float halfWidth, float hueShift)
        {
            Vector2 dir = tipP - baseP;
            float len = dir.magnitude;
            Vector2 d = dir / len;
            Vector2 n = new Vector2(-d.y, d.x);
            Vector2 p1 = baseP + d * len * 0.38f, p2 = baseP + d * len * 0.72f;
            Vector2 l1 = p1 - n * halfWidth, l2 = p2 - n * halfWidth * 0.62f;
            Vector2 r1 = p1 + n * halfWidth, r2 = p2 + n * halfWidth * 0.62f;

            Color lBase = LushGreen(0.03f, 0.72f, hueShift);
            Color lMid = LushGreen(0.45f, 0.80f, hueShift);
            Color lTip = LushGreen(0.86f, 0.88f, hueShift);
            Color rBase = LushGreen(0.08f, 0.88f, hueShift);
            Color rMid = LushGreen(0.54f, 0.96f, hueShift);
            Color rTip = LushGreen(0.94f, 1.00f, hueShift);

            Tri(baseP, l1, p1, lBase); Tri(p1, l1, l2, lMid); Tri(p1, l2, p2, lMid); Tri(p2, l2, tipP, lTip);
            Tri(baseP, r1, p1, rBase); Tri(p1, r1, r2, rMid); Tri(p1, r2, p2, rMid); Tri(p2, r2, tipP, rTip);
        }

        public void FlatBlade(Vector2 baseP, Vector2 tipP, float width, Color col)
        {
            Vector2 d = (tipP - baseP).normalized;
            Vector2 n = new Vector2(-d.y, d.x);
            Tri(baseP - n * width * 0.5f, baseP + n * width * 0.5f, tipP, col);
        }

        public void Flower(Vector2 center, float radius, Color petal, Color core)
        {
            const int points = 6;
            for (int i = 0; i < points; i++)
            {
                float a0 = (i / (float)points) * Mathf.PI * 2f + 0.3f;
                float a1 = ((i + 1) / (float)points) * Mathf.PI * 2f + 0.3f;
                Vector2 p0 = center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius;
                Vector2 p1 = center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius;
                Color shade = (i % 2 == 0) ? petal : Color.Lerp(petal, Color.black, 0.12f);
                Tri(center, p0, p1, shade);
            }
            float cr = radius * 0.38f;
            for (int i = 0; i < points; i++)
            {
                float a0 = (i / (float)points) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)points) * Mathf.PI * 2f;
                Tri(center, center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * cr, center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * cr, core);
            }
        }

        public Texture2D ToTexture(Color fill)
        {
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[W * H];
            float inv = 1f / (ss * ss);
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float rr = 0f, gg = 0f, bb = 0f, aa = 0f;
                    for (int sy = 0; sy < ss; sy++)
                    {
                        for (int sx = 0; sx < ss; sx++)
                        {
                            int idx = (y * ss + sy) * sw + (x * ss + sx);
                            if (!filled[idx]) continue;
                            rr += r[idx]; gg += g[idx]; bb += b[idx]; aa += 1f;
                        }
                    }
                    if (aa <= 0f) { pixels[y * W + x] = new Color(fill.r, fill.g, fill.b, 0f); continue; }
                    pixels[y * W + x] = new Color(rr / aa, gg / aa, bb / aa, aa * inv);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }
    }
}
#endif
