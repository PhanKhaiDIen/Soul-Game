using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Curve = UnityEngine.ParticleSystem.MinMaxCurve;
using Mode = UnityEngine.ParticleSystemRenderMode;
using Stream = UnityEngine.ParticleSystemVertexStream;

// Dựng vật liệu, lưới, rồng linh hồn và prefab CosmicStage của Thiên Long Diệt Thế rồi gắn vào boss.
// Chạy lại bao nhiêu lần cũng được, riêng CosmicProfile giữ nguyên số đã chỉnh
public static partial class BossVfxBuilder
{
    const string Sky = "Assets/VFX/Cosmic/";

    [MenuItem("Tools/Boss/Build Celestial Rupture")]
    public static void BuildCosmic()
    {
        burst = Existing("Burst"); plume = Existing("Dust"); flame = Existing("Flame"); flash = Existing("Flash");
        gold = Existing("Gold"); trail = Existing("Claw"); soil = Existing("Soil"); stone = RockCoat();
        rocks = Enumerable.Range(0, 3).Select(Boulder).ToArray();

        Material sky = Coat("CosmicSky", "Cosmic Sky"), bolt = Energy("Bolt", 0), beam = Energy("Beam", 1), flare = Energy("Flare", 2), shell = Energy("Dome", 3), vapour = Energy("Vapour", 4),
            warp = Coat("Warp", "Cosmic Warp"), ground = Coat("Ground", "Cosmic Ground"), depth = Coat("SpiritDepth", "Cosmic Spirit"), soul = Coat("Spirit", "Cosmic Spirit"),
            wingDepth = Coat("SpiritWingDepth", "Cosmic Spirit"), wingSoul = Coat("SpiritWing", "Cosmic Spirit"), rock = RockCoat();
        // Nền phẳng cùng màu bầu trời giai đoạn 2, để lúc bắt đầu không thấy trời đổi đột ngột
        sky.SetColor("_CalmTop", new Color(0.03f, 0.045f, 0.08f));
        sky.SetColor("_CalmHorizon", new Color(0.1f, 0.14f, 0.22f));
        Skin(depth, "body2", true);
        Skin(soul, "body2", false);
        Skin(wingDepth, "wing", true);
        Skin(wingSoul, "wing", false);

        var root = new GameObject("CosmicStage");
        try
        {
            var stage = root.AddComponent<CosmicStage>();
            stage.sky = root.AddComponent<CosmicSky>();
            stage.sky.material = sky;
            stage.debris = root.AddComponent<CosmicDebris>();
            stage.debris.material = rock;
            stage.debris.rocks = Enumerable.Range(0, 3).Select(Boulder).ToArray();
            stage.debris.slabs = Enumerable.Range(0, 3).Select(Slab).ToArray();
            stage.bolts = Piece(root, "Lightning", null, bolt).gameObject.AddComponent<CosmicLightning>();

            Mesh quad = Primitive(PrimitiveType.Quad), ball = Primitive(PrimitiveType.Sphere), plumeMesh = Lathe("Plume", 0f), tube = Lathe("Column", 1f), skirt = Lathe("Skirt", 2f);
            stage.takeoffGround = Floor(root, "Takeoff Ground", quad, ground);
            stage.oldGround = Floor(root, "Old Ground", quad, ground);
            stage.impactGround = Floor(root, "Impact Ground", quad, ground);
            stage.marker = Floor(root, "Marker", quad, ground);
            stage.orb = Piece(root, "Orb", quad, flare);
            stage.corona = Piece(root, "Corona", quad, flare);
            stage.trail = Piece(root, "Trail", plumeMesh, beam);
            stage.column = Piece(root, "Column", tube, beam);
            stage.dome = Piece(root, "Dome", ball, shell);
            stage.takeoffDome = Piece(root, "Takeoff Dome", ball, shell);
            stage.warp = Piece(root, "Warp", ball, warp);
            stage.cones = Enumerable.Range(0, 3).Select(i => (Renderer)Piece(root, "Cone " + i, skirt, vapour)).ToArray();

            GameObject spirit = BossImport.Spirit(new[] { depth, soul }, new[] { wingDepth, wingSoul });
            spirit.transform.SetParent(root.transform, false);
            stage.spirit = spirit.GetComponent<Animator>();
            stage.eyes = new Renderer[] { Piece(root, "Eye L", quad, flare), Piece(root, "Eye R", quad, flare) };
            GameObject ghost = Object.Instantiate(spirit, root.transform);
            ghost.name = "Ghost";
            stage.ghost = ghost.GetComponent<Animator>();

            stage.bursts = Bursts(root).ToArray();
            PrefabUtility.SaveAsPrefabAsset(root, Boss + "CosmicStage.prefab", out bool ok);
            if (!ok) throw new System.InvalidOperationException("CosmicStage");
        }
        finally { Object.DestroyImmediate(root); }

        string file = Boss + "CosmicProfile.asset";
        if (AssetDatabase.LoadAssetAtPath<CosmicProfile>(file) == null) AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<CosmicProfile>(), file);
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Boss" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<Monster>() == null) continue;
            using var scope = new PrefabUtility.EditPrefabContentsScope(path);
            Hand(scope.prefabContentsRoot);
        }
        foreach (var boss in Object.FindObjectsByType<Monster>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (boss.name != "Dragon Boss") continue;
            Hand(boss.gameObject);
            EditorSceneManager.MarkSceneDirty(boss.gameObject.scene);
        }
        AssetDatabase.SaveAssets();
    }

    static void Hand(GameObject boss)
    {
        if (!boss.TryGetComponent(out CosmicUltimate ultimate)) ultimate = boss.AddComponent<CosmicUltimate>();
        ultimate.profile = AssetDatabase.LoadAssetAtPath<CosmicProfile>(Boss + "CosmicProfile.asset");
        ultimate.stagePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Boss + "CosmicStage.prefab").GetComponent<CosmicStage>();
        EditorUtility.SetDirty(ultimate);
        if (PrefabUtility.IsPartOfPrefabInstance(ultimate)) PrefabUtility.RecordPrefabInstancePropertyModifications(ultimate);
    }

    static Material Existing(string name) => AssetDatabase.LoadAssetAtPath<Material>(Folder + name + ".mat") ?? throw new System.IO.FileNotFoundException(name);

    static Material Coat(string name, string look)
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Sky + look.Replace(" ", "") + ".shader");
        if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new System.InvalidOperationException(look);
        string path = Sky + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) AssetDatabase.CreateAsset(mat = new Material(shader), path);
        mat.shader = shader;
        foreach (string pair in new[] { "_CosmicNoise:noise", "_CosmicCells:cells", "_Stars:stars", "_Nebula:nebula", "_Galaxy:galaxy", "_Planet:planet", "_Tempest:tempest", "_TempestLit:tempest_lit" })
        {
            string[] part = pair.Split(':');
            if (mat.HasProperty(part[0])) mat.SetTexture(part[0], AssetDatabase.LoadAssetAtPath<Texture2D>(Sky + part[1] + ".png"));
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Mỗi phần thân rồng linh hồn vẽ hai lượt: ghi độ sâu trước để không thấy xuyên qua chính nó, rồi mới tới hình
    static void Skin(Material mat, string part, bool depth)
    {
        mat.SetTexture("_Skin", AssetDatabase.LoadAssetAtPath<Texture2D>(Boss + part + "_color.png"));
        mat.SetTexture("_SkinGlow", AssetDatabase.LoadAssetAtPath<Texture2D>(Boss + part + "_glow.png"));
        mat.SetTexture("_SkinBump", AssetDatabase.LoadAssetAtPath<Texture2D>(Boss + part + "_normal.png"));
        mat.SetFloat("_DepthOnly", depth ? 1f : 0f);
        mat.SetFloat("_Write", depth ? 1f : 0f);
        mat.SetFloat("_ColorMask", depth ? 0f : 15f);
        mat.renderQueue = depth ? 2970 : 2980;
    }

    static Material Energy(string name, int kind)
    {
        Material mat = Coat(name, "Cosmic Energy");
        mat.SetFloat("_Kind", kind);
        if (kind == 0)
        {
            // Tia sét: lõi vẫn gần trắng, quầng ngả xanh điện
            mat.SetColor("_Core", new Color(2.7f, 4.1f, 6.2f));
            mat.SetColor("_Glow", new Color(0.2f, 0.54f, 1.75f));
            mat.SetColor("_Rim", new Color(0.08f, 0.2f, 0.72f));
        }
        return mat;
    }

    // Đá cùng chất với mặt sàn, vẽ theo lô
    static Material RockCoat()
    {
        string path = Sky + "Rock.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Universal Render Pipeline/Lit")), path);
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "floor.png"));
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "floor_normal.png"));
        mat.SetTextureScale("_BaseMap", Vector2.one * 2f);
        mat.SetFloat("_BumpScale", 1.8f);
        mat.EnableKeyword("_NORMALMAP");
        // Chút ánh trời hắt vào mặt khuất, kẻo tảng đá ngược sáng thành mảng đen phẳng
        mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "floor.png"));
        mat.SetColor("_EmissionColor", new Color(0.05f, 0.055f, 0.07f));
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        mat.SetColor("_BaseColor", new Color(0.95f, 0.93f, 0.9f));
        mat.SetFloat("_Smoothness", 0.12f);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static MeshRenderer Piece(GameObject root, string name, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var part = go.AddComponent<MeshRenderer>();
        part.sharedMaterial = mat;
        part.shadowCastingMode = ShadowCastingMode.Off;
        part.receiveShadows = false;
        part.lightProbeUsage = LightProbeUsage.Off;
        part.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return part;
    }

    static MeshRenderer Floor(GameObject root, string name, Mesh mesh, Material mat)
    {
        MeshRenderer part = Piece(root, name, mesh, mat);
        part.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        return part;
    }

    static Mesh Primitive(PrimitiveType type)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Mesh mesh = go.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(go);
        return mesh;
    }

    static Mesh Asset(string name)
    {
        string path = Sky + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) AssetDatabase.CreateAsset(mesh = new Mesh(), path);
        mesh.Clear();
        return mesh;
    }

    // Khối tròn xoay cao 1, bán kính 1. shape 0 đuôi sao băng, 1 cột sét, 2 vành ngưng tụ. uv.x quanh trục, uv.y dọc trục
    static Mesh Lathe(string name, float shape)
    {
        Vector2[] line = shape == 0f ? new[] { new Vector2(0f, 0f), new Vector2(0.4f, 0.006f), new Vector2(0.72f, 0.02f), new Vector2(0.95f, 0.05f), new Vector2(1f, 0.1f), new Vector2(0.92f, 0.22f), new Vector2(0.7f, 0.45f), new Vector2(0.4f, 0.75f), new Vector2(0.08f, 1f) }
            : shape == 1f ? new[] { new Vector2(1.5f, 0f), new Vector2(1.1f, 0.006f), new Vector2(0.95f, 0.02f), new Vector2(0.9f, 0.08f), new Vector2(1.1f, 0.4f), new Vector2(1.8f, 1f) }
            : new[] { new Vector2(0.55f, 0f), new Vector2(0.72f, 0.03f), new Vector2(0.88f, 0.10f), new Vector2(1f, 0.22f) };
        const int Around = 40;
        var points = new List<Vector3>();
        var uv = new List<Vector2>();
        var tris = new List<int>();
        for (int i = 0; i < line.Length; i++)
            for (int k = 0; k <= Around; k++)
            {
                float a = k * Mathf.PI * 2f / Around;
                points.Add(new Vector3(Mathf.Cos(a) * line[i].x, line[i].y, Mathf.Sin(a) * line[i].x));
                uv.Add(new Vector2((float)k / Around, shape == 2f ? i / (line.Length - 1f) : line[i].y));
                if (i == 0 || k == 0) continue;
                int d = points.Count - 1, c = d - 1, b = d - Around - 1, e = b - 1;
                tris.AddRange(new[] { e, c, b, b, c, d });
            }
        Mesh mesh = Asset(name);
        mesh.SetVertices(points);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static void Flat(Mesh mesh, List<Vector3> corners)
    {
        // Mỗi mặt có đỉnh riêng để cạnh đá sắc, ảnh đá chiếu theo hướng mặt
        var uv = new Vector2[corners.Count];
        for (int i = 0; i < corners.Count; i += 3)
        {
            Vector3 n = Vector3.Cross(corners[i + 1] - corners[i], corners[i + 2] - corners[i]);
            n = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            for (int k = i; k < i + 3; k++)
                uv[k] = (n.y >= n.x && n.y >= n.z ? new Vector2(corners[k].x, corners[k].z) : n.x >= n.z ? new Vector2(corners[k].z, corners[k].y) : new Vector2(corners[k].x, corners[k].y)) * 0.4f + Vector2.one * 0.5f;
        }
        mesh.SetVertices(corners);
        mesh.uv = uv;
        mesh.triangles = Enumerable.Range(0, corners.Count).ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        EditorUtility.SetDirty(mesh);
    }

    // Tảng đá: khối cầu thô bị chặt bằng mấy mặt phẳng ngẫu nhiên
    static Mesh Boulder(int id)
    {
        var random = new System.Random(41 + id * 7);
        float R(float a, float b) => a + (b - a) * (float)random.NextDouble();
        var cuts = Enumerable.Range(0, 11).Select(i => (way: new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)).normalized, far: R(0.27f, 0.42f))).ToArray();
        Vector3 stretch = new Vector3(1f, R(0.62f, 0.85f), R(0.75f, 1.1f));
        float g = 1.618f;
        Vector3[] v = { new Vector3(-1,g,0), new Vector3(1,g,0), new Vector3(-1,-g,0), new Vector3(1,-g,0), new Vector3(0,-1,g), new Vector3(0,1,g), new Vector3(0,-1,-g), new Vector3(0,1,-g), new Vector3(g,0,-1), new Vector3(g,0,1), new Vector3(-g,0,-1), new Vector3(-g,0,1) };
        int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        Vector3 Cut(Vector3 p)
        {
            p = p.normalized * 0.5f;
            foreach (var cut in cuts)
            {
                float over = Vector3.Dot(p, cut.way) - cut.far;
                if (over > 0f) p -= cut.way * over;
            }
            return Vector3.Scale(p, stretch);
        }
        var corners = new List<Vector3>();
        for (int i = 0; i < f.Length; i += 3)
        {
            Vector3 a = v[f[i]], b = v[f[i + 1]], c = v[f[i + 2]], ab = a.normalized + b.normalized, bc = b.normalized + c.normalized, ca = c.normalized + a.normalized;
            foreach (Vector3 p in new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca }) corners.Add(Cut(p));
        }
        Mesh mesh = Asset("Boulder" + id);
        Flat(mesh, corners);
        return mesh;
    }

    // Phiến sàn vỡ: đa giác méo, mặt trên phẳng, mép dưới lởm chởm
    static Mesh Slab(int id)
    {
        var random = new System.Random(97 + id * 13);
        float R(float a, float b) => a + (b - a) * (float)random.NextDouble();
        int n = 6 + id % 2;
        var top = new Vector3[n];
        var low = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float a = (i + R(-0.28f, 0.28f)) * Mathf.PI * 2f / n, r = R(0.36f, 0.56f);
            top[i] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r * 0.85f);
            low[i] = new Vector3(top[i].x * R(0.7f, 1.05f), -R(0.10f, 0.22f), top[i].z * R(0.7f, 1.05f));
        }
        Vector3 up = Vector3.zero, under = new Vector3(R(-0.1f, 0.1f), -0.24f, R(-0.1f, 0.1f));
        var corners = new List<Vector3>();
        for (int i = 0; i < n; i++)
        {
            int k = (i + 1) % n;
            corners.AddRange(new[] { up, top[k], top[i], under, low[i], low[k], top[i], top[k], low[i], low[i], top[k], low[k] });
        }
        Mesh mesh = Asset("Slab" + id);
        Flat(mesh, corners);
        return mesh;
    }

    // ---- Hạt. Mỗi cụm bật tắt theo giây truyện, CosmicStage đặt đúng chỗ
    static IEnumerable<CosmicStage.Burst> Bursts(GameObject root)
    {
        CosmicStage.Burst Cue(ParticleSystem ps, float from, float to, CosmicStage.Anchor at)
        {
            var main = ps.main;
            main.stopAction = ParticleSystemStopAction.None;
            ps.transform.SetParent(root.transform, false);
            return new CosmicStage.Burst { effect = ps, from = from, to = to, at = at };
        }
        const float Forever = 1000f;

        // 1. Bụi và tia sáng bò sát đất về phía boss
        var gather = Drawn("Gather", gold, new Curve(0.03f, 0.09f), 1.5f, 90f, 17f, -11f);
        var grit = Puffs(gather, "Grit", 2.6f, 1.6f, 1, 12f);
        Ring(grit, 15f, -7f);
        Sized(grit, 1.2f, 2.8f, 0.30f);
        yield return Cue(gather, 0.35f, 2.1f, CosmicStage.Anchor.Start);

        // 2. Cất cánh: ba lớp bụi loang, cột bụi dựng đứng, luồng gió xoáy lên
        var takeoff = Dust("Takeoff", 30, 22f, 9f, 2.6f, 0.9f);
        Columns(takeoff, 9, 5.5f, 13f, 2.3f);
        Sparks(takeoff, 90, 26f, 1.2f);
        Wind(takeoff, 46, 5f, 34f);
        yield return Cue(takeoff, CosmicTimeline.Launch, 6.2f, CosmicStage.Anchor.Start);

        // 3. Gió dội xuống dưới cánh lúc đang lên
        var draft = Layer(null, "Downdraft", trail, 0.12f, 0.45f, 1, Mode.Stretch, 85f);
        Flow(draft, new Vector3(13f, 1f, 6f), new Vector3(0f, -38f, 0f), 0.05f);
        yield return Cue(draft, 2.0f, 3.5f, CosmicStage.Anchor.Boss);

        // 4. Bụi sao rơi xuống sân từ vết rách, còn mãi tới hết trận
        var stardust = Layer(null, "Stardust", gold, 0.05f, 7f, 1, Mode.Billboard, 34f);
        Flow(stardust, new Vector3(46f, 1f, 40f), new Vector3(0.5f, -1.7f, -0.4f), 0f);
        stardust.transform.localPosition = Vector3.zero;
        var fall = stardust.shape;
        fall.position = Vector3.up * 11f;
        Vary(stardust, 0.025f, 0.075f);
        var drift = stardust.noise;
        drift.enabled = true;
        drift.strength = 0.7f;
        drift.frequency = 0.25f;
        drift.quality = ParticleSystemNoiseQuality.Low;
        Fade(stardust, 0.75f, 0.9f);
        yield return Cue(stardust, 6.2f, Forever, CosmicStage.Anchor.Player);

        // 5. Vệt sáng bị hút vào thân
        var inhale = Drawn("Inhale", trail, new Curve(0.06f, 0.2f), 0.8f, 170f, 19f, -25f);
        inhale.GetComponent<ParticleSystemRenderer>().velocityScale = 0.09f;
        var glitter = Layer(inhale, "Glitter", gold, 0.07f, 0.9f, 1, Mode.Stretch, 120f);
        Ball(glitter, 17f, -21f);
        yield return Cue(inhale, 7.8f, 9.35f, CosmicStage.Anchor.Boss);

        // 6. Va chạm: khói lửa, vành bụi lăn, cột bụi, tia vàng
        var impact = Dust("Impact", 36, 36f, 13f, 3.6f, 0.95f);
        Floor(Layer(impact, "Fire", burst, 1f, 1.7f, 1, Mode.VerticalBillboard), 21f, 21f, 0.12f);
        Columns(impact, 14, 8f, 19f, 3.4f);
        Sparks(impact, 260, 40f, 1.7f);
        var embers = Layer(impact, "Embers", gold, 0.07f, 4.2f, 90);
        Fan(embers, 13f, 0.05f, 1.1f);
        Vary(embers, 0.03f, 0.09f);
        Fade(embers, 0.6f);
        yield return Cue(impact, CosmicTimeline.Impact, 15.5f, CosmicStage.Anchor.Impact);

        // 7. Mảnh sao băng còn rơi lác đác sau va chạm
        var meteors = Layer(null, "Meteors", trail, 0.45f, 1.1f, 1, Mode.Stretch, 9f);
        Flow(meteors, new Vector3(52f, 1f, 52f), new Vector3(-9f, -44f, 3f), 0.13f);
        var above = meteors.shape;
        above.position = Vector3.up * 46f;
        yield return Cue(meteors, 10.9f, 13.4f, CosmicStage.Anchor.Impact);

        // 8. Khói âm ỉ và than bay lên từ hố, còn mãi
        var smoke = Puffs(null, "Smoulder", 6f, 5f, 1, 2.2f);
        Ring(smoke, 5f, 0f);
        Sized(smoke, 3f, 6.5f, 0.26f);
        Rising(smoke, 0.9f, 1.7f);
        var ash = Layer(smoke, "Ash", gold, 0.05f, 4f, 1, Mode.Billboard, 11f);
        Ring(ash, 9f, 0f);
        Vary(ash, 0.025f, 0.06f);
        Rising(ash, 0.8f, 2.6f);
        Fade(ash, 0.5f);
        yield return Cue(smoke, 11.6f, Forever, CosmicStage.Anchor.Impact);
    }

    static void Vary(ParticleSystem ps, float small, float big)
    {
        var main = ps.main;
        main.startSize = new Curve(small, big);
    }

    // Khói: to nhỏ khác nhau, xoay lệch, phình ra rồi tan
    static void Sized(ParticleSystem ps, float small, float big, float solid)
    {
        var main = ps.main;
        main.startSize = new Curve(small, big);
        Turned(ps);
        main.startColor = new Color(1f, 1f, 1f, solid);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new Curve(1f, new AnimationCurve(new Keyframe(0f, 0.45f, 2.4f, 2.4f), new Keyframe(0.4f, 1f), new Keyframe(1f, 1.35f)));
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.3f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(0.75f, 0.55f), new GradientAlphaKey(0f, 1f) });
        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = g;
    }

    static void Ball(ParticleSystem ps, float radius, float speed)
    {
        var main = ps.main;
        main.startSpeed = speed;
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        shape.radiusThickness = 0.35f;
    }

    static void Ring(ParticleSystem ps, float radius, float speed)
    {
        var main = ps.main;
        main.startSpeed = speed;
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        shape.radius = radius;
        shape.radiusThickness = 0.6f;
    }

    static void Rising(ParticleSystem ps, float slow, float fast)
    {
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new Curve(0f, 0f);
        velocity.y = new Curve(slow, fast);
        velocity.z = new Curve(0f, 0f);
    }

    static ParticleSystem Drawn(string name, Material mat, Curve size, float life, float rate, float radius, float speed)
    {
        var ps = Layer(null, name, mat, 0.05f, life, 1, Mode.Stretch, rate);
        var main = ps.main;
        main.startSize = size;
        Ball(ps, radius, speed);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.velocityScale = 0.05f;
        r.lengthScale = 1f;
        return ps;
    }

    // Luồng hạt chảy một chiều từ một mặt phẳng rộng box
    static void Flow(ParticleSystem ps, Vector3 box, Vector3 flow, float stretch)
    {
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = box;
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = flow.x;
        velocity.y = flow.y;
        velocity.z = flow.z;
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        if (stretch <= 0f) return;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.velocityScale = stretch;
        r.lengthScale = 1f;
    }

    // Vành bụi lăn sát đất, chạy nhanh rồi hãm
    static ParticleSystem Dust(string name, int count, float speed, float size, float life, float solid)
    {
        var ps = Puffs(null, name, size, life, count);
        Ring(ps, 1.6f, speed);
        Sized(ps, size * 0.55f, size, solid);
        var main = ps.main;
        main.startSpeed = new Curve(speed * 0.45f, speed);
        main.startLifetime = new Curve(life * 0.6f, life);
        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 100f;
        limit.drag = 2.3f;
        limit.multiplyDragByParticleSize = limit.multiplyDragByParticleVelocity = false;
        var shape = ps.shape;
        shape.position = Vector3.up * (size * 0.22f);
        return ps;
    }

    // Cột bụi dựng đứng: chùm khói phụt thẳng lên rồi hãm lại ở những độ cao khác nhau
    static void Columns(ParticleSystem root, int count, float width, float height, float life)
    {
        var ps = Puffs(root, "Columns", width, life, count);
        Ring(ps, width * 0.45f, 0f);
        Sized(ps, width * 0.6f, width, 0.8f);
        var main = ps.main;
        main.startLifetime = new Curve(life * 0.65f, life);
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = velocity.z = new Curve(0f, 0f);
        velocity.y = new Curve(height * 0.35f, height * 1.5f);
        velocity.speedModifier = new Curve(1f, new AnimationCurve(new Keyframe(0f, 2.4f), new Keyframe(0.25f, 0.6f), new Keyframe(1f, 0.12f)));
    }

    static ParticleSystem Puffs(ParticleSystem root, string name, float size, float life, int count, float rate = 0f)
    {
        var ps = Layer(root, name, plume, size, life, count, Mode.Billboard, rate);
        ps.GetComponent<ParticleSystemRenderer>().sortMode = ParticleSystemSortMode.Distance;
        return ps;
    }

    // Vệt gió xoáy quanh trục đứng
    static void Wind(ParticleSystem root, int count, float radius, float rise)
    {
        var ps = Layer(root, "Wind", trail, 0.14f, 1f, count, Mode.Stretch);
        Vary(ps, 0.05f, 0.16f);
        Ring(ps, radius, 1f);
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = velocity.z = new Curve(0f, 0f);
        velocity.y = new Curve(rise * 0.4f, rise);
        velocity.orbitalX = velocity.orbitalZ = new Curve(0f, 0f);
        velocity.orbitalY = new Curve(3f, 6f);
        velocity.radial = new Curve(0f, 3f);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.velocityScale = 0.07f;
        r.lengthScale = 1f;
    }
}
