using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Curve = UnityEngine.ParticleSystem.MinMaxCurve;
using Mode = UnityEngine.ParticleSystemRenderMode;
using Stream = UnityEngine.ParticleSystemVertexStream;

public static partial class BossVfxBuilder
{
    const string Folder = "Assets/VFX/Boss/";
    const string Boss = "Assets/Boss/";
    static Material burst, plume, flame, soil, flash, gold, trail, swipe, stone, clash, earth;
    static Mesh[] rocks;

    [MenuItem("Tools/Boss/Build Fire VFX")]
    public static void Build()
    {
        foreach (string name in new[] { "smoke", "fire", "flame", "dirt", "crack0", "crack1", "gouge" }) Import(Folder + name + ".png", name.StartsWith("crack") || name == "gouge" ? 1024 : 2048);
        // Màu là độ phản xạ thật của đất, bụi đá, muội; sáng tối do nắng và chớp lửa quyết định
        burst = Frames("Burst", "fire", new Color(0.21f, 0.2f, 0.19f), 1f, 0.7f, 0.95f);
        burst.SetFloat("_Rift", 1f);
        flame = Frames("Flame", "flame", new Color(0.05f, 0.05f, 0.05f), 1.15f, 0.25f, 1f);
        plume = Frames("Dust", "smoke", new Color(0.56f, 0.52f, 0.47f), 0f, 1.6f, 0.95f);
        soil = Frames("Soil", "dirt", new Color(0.41f, 0.36f, 0.31f), 0f, 0.6f, 1.35f);
        flash = Streak("Flash", 1.1f);
        gold = Streak("Gold", 1.5f);
        trail = Streak("Claw", 0.6f);
        swipe = Paint("Swipe", "Trail");
        swipe.SetFloat("_Air", 0.7f);
        swipe.SetFloat("_Intensity", 1.25f);
        swipe.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Sky + "noise.png"));
        foreach (string name in new[] { "clash", "earth", "strip" }) Import(Folder + name + ".png", 2048);
        ((TextureImporter)AssetImporter.GetAtPath(Folder + "strip.png")).wrapMode = TextureWrapMode.Repeat;
        AssetDatabase.WriteImportSettingsIfDirty(Folder + "strip.png");
        AssetDatabase.ImportAsset(Folder + "strip.png");
        swipe.SetTexture("_Strip", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "strip.png"));
        clash = Picture("Clash", "clash", Color.white, false, 5.5f, 0f);
        earth = Picture("Earth", "earth", new Color(0.8f, 0.77f, 0.74f), true, 0f, 0.35f);
        stone = RockCoat();
        rocks = Enumerable.Range(0, 3).Select(Boulder).ToArray();
        Impact(false);
        Impact(true);
        Footstep();
        Clash();
        Claw();
        Pillars();
        Cut();
        Blast(false);
        Blast(true);
        Body();
        Assign();
        BuildArena();
        AssetDatabase.SaveAssets();
    }

    static void Import(string path, int size)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new System.IO.FileNotFoundException(path);
        if (importer.GetPlatformTextureSettings("Standalone").format == TextureImporterFormat.BC7) return;     // Đã nhập đúng từ lần trước
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = importer.alphaIsTransparency = false;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.anisoLevel = size == 1024 ? 4 : 1;
        importer.maxTextureSize = size;
        var settings = importer.GetPlatformTextureSettings("Standalone");
        settings.name = "Standalone";
        settings.overridden = true;
        settings.maxTextureSize = size;
        settings.format = TextureImporterFormat.BC7;
        importer.SetPlatformTextureSettings(settings);
        importer.SaveAndReimport();
    }

    static Material Paint(string name, string look)
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + "Boss" + look + ".shader");
        if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new System.InvalidOperationException("Boss" + look + ".shader");
        string path = Folder + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) AssetDatabase.CreateAsset(mat = new Material(shader), path);
        mat.shader = shader;
        mat.renderQueue = -1;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Ảnh 8x8 khung mô phỏng
    static Material Frames(string name, string texture, Color albedo, float heat, float soft, float thick)
    {
        Material mat = Paint(name, "Smoke");
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + texture + ".png"));
        mat.SetColor("_Tint", albedo);
        mat.SetFloat("_Heat", heat > 0f ? 1f : 0f);
        if (heat > 0f) mat.EnableKeyword("_HEAT"); else mat.DisableKeyword("_HEAT");
        mat.SetFloat("_Intensity", heat);
        mat.SetFloat("_SoftDistance", soft);
        mat.SetFloat("_Thick", thick);
        return mat;
    }

    static Material Streak(string name, float intensity)
    {
        Material mat = Paint(name, "Fire");
        mat.SetTexture("_BaseMap", null);
        mat.SetFloat("_Intensity", intensity);
        mat.SetFloat("_SoftDistance", name == "Flash" ? 0.5f : 0f);
        mat.SetFloat("_Flipbook", 0f);
        mat.DisableKeyword("_FLIPBOOKBLENDING_ON");
        mat.SetFloat("_Gold", 0f);
        mat.SetFloat("_Streak", 1f);
        mat.renderQueue = 3003;
        return mat;
    }

    // Bốn ảnh chụp trong một tấm
    static Material Picture(string name, string texture, Color tint, bool lit, float glow, float soft)
    {
        Material mat = Paint(name, "Sprite");
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + texture + ".png"));
        mat.SetColor("_Tint", tint);
        mat.SetFloat("_Lit", lit ? 1f : 0f);
        mat.SetFloat("_Intensity", glow);
        mat.SetFloat("_SoftDistance", soft);
        return mat;
    }

    static void OneOfFour(ParticleSystem ps)
    {
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = sheet.numTilesY = 2;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = 0f;
        sheet.startFrame = new Curve(0f, 0.999f);
    }

    // Đất đá phụt lên theo ảnh chụp thật: bật lên rất nhanh rồi sụt, bụi mảnh tan trước, cục đất tan sau
    static ParticleSystem Clods(ParticleSystem root, int count, float width, float height, float life, float radius)
    {
        var ps = Layer(root, "Clods", earth, 1f, life, count, Mode.VerticalBillboard);
        Floor(ps, width, height, 0.03f);
        OneOfFour(ps);
        var main = ps.main;
        main.startSizeX = new Curve(width * 0.7f, width * 1.25f);
        main.startSizeY = new Curve(height * 0.6f, height * 1.2f);
        main.startDelay = new Curve(0f, 0.04f);
        Last(ps, life * 0.7f, life);
        ps.GetComponent<ParticleSystemRenderer>().flip = new Vector3(0.5f, 0f, 0f);
        var shape = ps.shape;
        shape.enabled = radius > 0f;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.rotation = new Vector3(90f, 0f, 0f);
        shape.radius = radius;
        var grow = ps.sizeOverLifetime;
        grow.enabled = true;
        grow.separateAxes = true;
        grow.x = new Curve(1f, new AnimationCurve(new Keyframe(0f, 0.45f, 4f, 4f), new Keyframe(0.3f, 0.95f), new Keyframe(1f, 1.2f)));
        grow.y = new Curve(1f, new AnimationCurve(new Keyframe(0f, 0.12f, 9f, 9f), new Keyframe(0.22f, 0.92f), new Keyframe(0.45f, 1f), new Keyframe(1f, 0.62f)));
        grow.z = 1f;
        Fade(ps, 0.22f);
        return ps;
    }

    // Chùm tia thép: ảnh chụp trải dọc hướng bay, chỉ sống vài khung hình
    static void Jet(ParticleSystem root, int count, float length, float life, float spread)
    {
        var ps = Layer(root, "Jet", clash, 1f, life, count, Mode.Stretch);
        OneOfFour(ps);
        var main = ps.main;
        main.startSpeed = new Curve(2f, 5f);
        main.startSize = new Curve(length * 0.32f, length * 0.5f);
        Last(ps, life * 0.6f, life);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.velocityScale = 0f;
        r.lengthScale = 2f;
        var cone = ps.shape;
        cone.enabled = true;
        cone.shapeType = ParticleSystemShapeType.Cone;
        cone.angle = spread;
        cone.radius = 0.05f;
        Fade(ps, 0.15f);
    }

    // Lưỡi kiếm dội khỏi tay giáp: hướng tới trước (z) là hướng tia văng ra
    static void Clash()
    {
        var root = Layer(null, "Clash", gold, 0.02f, 0.34f, 60, Mode.Stretch);
        Vary(root, 0.009f, 0.022f);
        Last(root, 0.1f, 0.34f);
        var look = root.GetComponent<ParticleSystemRenderer>();
        look.velocityScale = 0.03f;
        Fan(root, 30f, 0.6f, 2.5f);
        var cone = root.shape;
        cone.shapeType = ParticleSystemShapeType.Cone;
        cone.rotation = Vector3.zero;
        cone.angle = 48f;
        cone.radius = 0.12f;
        Cool(root);
        Jet(root, 5, 3.4f, 0.13f, 38f);
        Molten(root, "Drops", 22, 9f, 0.045f);
        Embers(root, 14, 3f, 1.6f);
        Shock(root, 5f, 0.16f);
        Save(root);
    }

    // Vuốt hoặc chân bấu sàn: đất đá thật bật lên, kèm sỏi và tia lửa sát đất. Hướng tới trước là hướng đất văng
    static void Claw()
    {
        var root = Puffs(null, "Claw", 2.4f, 1.5f, 5);
        Ring(root, 0.5f, 3f);
        Sized(root, 1.1f, 2.4f, 0.5f);
        Drag(root, 1f, 4f, 2.6f);
        Clods(root, 3, 3f, 2.8f, 0.85f, 0.45f);
        Debris(root, "Chips", 5, 0.2f, 7f);
        Debris(root, "Grit", 14, 0.08f, 9f);
        Jet(root, 2, 2f, 0.11f, 60f);
        Save(root);
    }

    static bool Sheet(Material mat) => mat.shader.name == "Soul/Boss Smoke";

    static ParticleSystem Layer(ParticleSystem parent, string name, Material mat, float size, float life,
        int count = 1, Mode mode = Mode.Billboard, float rate = 0f)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent.transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = rate > 0f;
        main.duration = rate > 0f ? 1f : 0.05f;
        main.playOnAwake = true;
        main.stopAction = parent == null ? ParticleSystemStopAction.Destroy : ParticleSystemStopAction.None;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startSpeed = 0f;
        main.startSize = size;
        main.startLifetime = life;
        main.maxParticles = rate > 0f ? Mathf.CeilToInt(rate * life) + 1 : count;
        var shape = ps.shape;
        shape.enabled = false;
        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = rate;
        if (rate == 0f) emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = mode;
        r.maxParticleSize = 8f;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        var streams = new List<Stream> { Stream.Position, Stream.Color, Stream.UV };
        if (Sheet(mat))
        {
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = sheet.numTilesY = 8;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            // Khói nở nhanh lúc đầu rồi lững lờ tan, lửa và đất văng thì chạy đúng nhịp mô phỏng
            sheet.frameOverTime = new Curve(1f, mat == plume ? new AnimationCurve(new Keyframe(0f, 0.16f, 1.6f, 1.6f), new Keyframe(0.3f, 0.45f, 0.75f, 0.75f), new Keyframe(1f, 0.97f, 0.7f, 0.7f))
                : AnimationCurve.Linear(0f, 0f, 1f, mat == flame ? 1f : 63f / 64f));
            streams.Add(Stream.UV2);
            streams.Add(Stream.AnimBlend);
        }
        r.SetActiveVertexStreams(streams);
        return ps;
    }

    static void Save(ParticleSystem ps)
    {
        try
        {
            PrefabUtility.SaveAsPrefabAsset(ps.gameObject, Folder + ps.name + ".prefab", out bool ok);
            if (!ok) throw new System.InvalidOperationException(ps.name);
        }
        finally { Object.DestroyImmediate(ps.gameObject); }
    }

    static void Fade(ParticleSystem ps, float hold, float cool = 1f)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0f, 1f, 1f), cool) },
            new[] { new GradientAlphaKey(1f, hold), new GradientAlphaKey(0f, 1f) });
        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = g;
    }

    static void Fan(ParticleSystem ps, float speed, float gravity, float drag)
    {
        var main = ps.main;
        main.startSpeed = new Curve(speed * 0.28f, speed);
        main.gravityModifier = gravity;
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        shape.radius = 0.18f;
        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 100f;
        limit.drag = drag;
        limit.multiplyDragByParticleSize = limit.multiplyDragByParticleVelocity = false;
    }

    static ParticleSystem Sparks(ParticleSystem root, int count, float speed, float life, float rate = 0f)
    {
        var ps = Layer(root, "Sparks", gold, 0.03f, life, count, Mode.Stretch, rate);
        var main = ps.main;
        main.startSize = new Curve(0.012f, 0.034f);
        main.startLifetime = new Curve(life * 0.3f, life);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.velocityScale = 0.026f;
        r.lengthScale = 1.2f;
        Fan(ps, speed, 1.4f, 1.7f);
        Cool(ps);
        return ps;
    }

    // Tia lửa bật ra trắng nóng, nguội thành cam rồi tắt
    static void Cool(ParticleSystem ps)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.72f, 1f, 1f), 0.35f), new GradientColorKey(new Color(0.3f, 1f, 1f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = g;
    }

    static void Floor(ParticleSystem ps, float width, float height, float baseUV)
    {
        var main = ps.main;
        main.startSize3D = true;
        main.startSizeX = width;
        main.startSizeY = height;
        main.startSizeZ = 1f;
        ps.GetComponent<ParticleSystemRenderer>().pivot = Vector3.up * (0.5f - baseUV);
    }

    static void Drag(ParticleSystem ps, float slow, float fast, float drag)
    {
        var main = ps.main;
        main.startSpeed = new Curve(slow, fast);
        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 100f;
        limit.drag = drag;
        limit.multiplyDragByParticleSize = limit.multiplyDragByParticleVelocity = false;
    }

    static void Last(ParticleSystem ps, float shortest, float longest)
    {
        var main = ps.main;
        main.startLifetime = new Curve(shortest, longest);
    }

    static void Turned(ParticleSystem ps)
    {
        var main = ps.main;
        main.startRotation = new Curve(0f, Mathf.PI * 2f);
        ps.GetComponent<ParticleSystemRenderer>().flip = new Vector3(0.5f, 0.5f, 0f);
    }

    // Đất đá phụt lên theo quỹ đạo thật, chân ảnh đứng trên sàn
    static ParticleSystem Jets(ParticleSystem root, string name, int count, float width, float height, float life)
    {
        var ps = Layer(root, name, soil, 1f, life, count, Mode.VerticalBillboard);
        Floor(ps, width, height, 0.1f);
        var main = ps.main;
        main.startSizeX = new Curve(width * 0.75f, width * 1.2f);
        main.startSizeY = new Curve(height * 0.7f, height * 1.15f);
        main.startDelay = new Curve(0f, 0.05f);
        Last(ps, life * 0.8f, life);
        ps.GetComponent<ParticleSystemRenderer>().flip = new Vector3(0.5f, 0f, 0f);
        return ps;
    }

    static void Fireballs(ParticleSystem root, int count, float small, float big, float life, float speed)
    {
        var ps = Layer(root, "Fire", burst, big, life, count);
        Vary(ps, small, big);
        Last(ps, life * 0.65f, life);
        Turned(ps);
        Fan(ps, speed, -0.05f, 2.6f);
        var shape = ps.shape;
        shape.radius = big * 0.2f;
        shape.position = Vector3.up * (big * 0.22f);
        ps.GetComponent<ParticleSystemRenderer>().sortMode = ParticleSystemSortMode.YoungestInFront;
    }

    static void Embers(ParticleSystem root, int count, float speed, float life)
    {
        var ps = Layer(root, "Embers", gold, 0.03f, life, count);
        Fan(ps, speed, 0.05f, 1.35f);
        Vary(ps, 0.012f, 0.036f);
        Last(ps, life * 0.4f, life);
        Cool(ps);
        var drift = ps.noise;
        drift.enabled = true;
        drift.strength = 0.8f;
        drift.frequency = 0.6f;
        drift.quality = ParticleSystemNoiseQuality.Low;
    }

    // Tia chói mảnh như kim bắn toả sát đất, chỉ sống vài khung hình: cái làm cú chạm trông đanh
    static void Rays(ParticleSystem root, int count, float speed, float thick)
    {
        var ps = Layer(root, "Rays", gold, thick, 0.2f, count, Mode.Stretch);
        Vary(ps, thick * 0.35f, thick);
        Last(ps, 0.09f, 0.22f);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.velocityScale = 0.05f;
        r.lengthScale = 1.5f;
        Fan(ps, speed, 0f, 5f);
        var flat = ps.shape;
        flat.scale = new Vector3(1f, 1f, 0.42f);
        flat.radius = 0.9f;         // Toả từ vành quanh nắm đấm, không chồng thành một cục sáng ở tâm
        flat.radiusThickness = 0.4f;
        Fade(ps, 0.25f);
    }

    // Mảnh đá nóng chảy: bay cong, nảy trên sàn, nguội dần. delay để đợt sau rơi xuống sau cú nổ
    static void Molten(ParticleSystem root, string name, int count, float speed, float size, float delay = 0f)
    {
        var ps = Layer(root, name, gold, size, 1.9f, count, Mode.Stretch);
        Vary(ps, size * 0.35f, size);
        Last(ps, 0.8f, 1.9f);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.velocityScale = 0.018f;
        r.lengthScale = 1.1f;
        Fan(ps, speed, 2.1f, 0.3f);
        Bounce(ps, root.transform);
        Cool(ps);
        var main = ps.main;
        main.startDelay = new Curve(delay * 0.5f, delay);
        var from = ps.shape;
        from.radius = delay > 0f ? 2.6f : 0.9f;
        var shrink = ps.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new Curve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 0.7f), new Keyframe(1f, 0f)));
    }

    // Không khí bị nén thành vỏ cầu trong suốt phóng ra, bẻ cong cảnh phía sau
    static void Shock(ParticleSystem root, float wide, float life)
    {
        var ps = Layer(root, "Shock", AssetDatabase.LoadAssetAtPath<Material>(Sky + "Warp.mat"), wide, life, 1, Mode.Mesh);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.mesh = Primitive(PrimitiveType.Sphere);
        r.SetActiveVertexStreams(new List<Stream> { Stream.Position, Stream.Normal, Stream.Color, Stream.UV });
        var grow = ps.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new Curve(1f, new AnimationCurve(new Keyframe(0f, 0.08f, 3.2f, 3.2f), new Keyframe(1f, 1f, 0.2f, 0.2f)));
        var main = ps.main;
        main.startColor = new Color(1f, 1f, 1f, 0.45f);
        Fade(ps, 0f);
    }

    // Cú nện: vành bụi toé sát đất, đất phụt lên, đá văng. Cú nổ thêm cầu lửa
    static void Impact(bool fire)
    {
        var root = Puffs(null, fire ? "Explosion" : "Smash", 7.5f, 2.8f, 26);
        Ring(root, 1.6f, 9f);
        Sized(root, 4f, 7.6f, 0.6f);
        Drag(root, 4f, 15f, 3.2f);
        Last(root, 1.5f, 2.8f);
        var low = root.shape;
        low.position = Vector3.up * 0.9f;
        Columns(root, 8, 7.5f, 4.2f, 2.6f);
        Jets(root, "Soil", fire ? 3 : 4, 13f, 13f, 1.85f);
        Clods(root, 3, 5.6f, 4.8f, 1.05f, 2f);
        if (fire) Fireballs(root, 14, 3f, 6.6f, 1.55f, 5.2f);
        else Fireballs(root, 6, 1.5f, 3.1f, 0.95f, 5f);
        Sparks(root, fire ? 90 : 50, fire ? 25f : 19f, 1.2f);
        Embers(root, fire ? 40 : 16, 9f, 2.6f);
        Debris(root, "Chips", fire ? 10 : 15, 0.55f, 13f);
        Debris(root, "Grit", 36, 0.15f, 15f);
        Rays(root, fire ? 56 : 46, fire ? 66f : 58f, fire ? 0.1f : 0.09f);
        Molten(root, "Molten", fire ? 34 : 20, fire ? 19f : 14f, 0.085f);
        Molten(root, "Late", fire ? 30 : 14, fire ? 13f : 9f, 0.05f, 0.34f);
        Shock(root, fire ? 17f : 11f, fire ? 0.36f : 0.26f);
        // Chớp chạm chỉ sống ba bốn khung, rồi vành bụi mỏng quét sát sàn trước khi cột bụi lớn dâng lên
        // Dùng ảnh lửa xé chứ không dùng đốm sáng tròn: đốm tròn nhìn như bong bóng
        var kiss = Layer(root, "Kiss", burst, 3.4f, 0.1f, 4);
        Vary(kiss, 2f, fire ? 4.6f : 3.6f);
        Last(kiss, 0.06f, 0.13f);
        Turned(kiss);
        Ring(kiss, 0.7f, 5f);
        kiss.transform.localPosition = Vector3.up * 0.5f;
        var rush = Puffs(root, "Rush", 2.4f, 0.8f, 26);
        Ring(rush, 1.2f, 30f);
        Sized(rush, 1.2f, 2.6f, 0.4f);
        Drag(rush, 24f, 36f, 6.5f);
        Last(rush, 0.45f, 0.9f);
        Save(root);
    }

    // Bụi dưới bàn chân, mỗi bước một nhúm
    static void Footstep()
    {
        var root = Puffs(null, "Step", 2.6f, 1.6f, 6);
        Ring(root, 0.9f, 3f);
        Sized(root, 1.5f, 2.9f, 0.6f);
        Drag(root, 1.5f, 5f, 2.8f);
        var low = root.shape;
        low.position = Vector3.up * 0.55f;
        Debris(root, "Grit", 6, 0.1f, 5f);
        Save(root);
    }

    // Đá văng nảy trên sàn rồi nằm lại
    static void Debris(ParticleSystem root, string name, int count, float size, float speed)
    {
        var ps = Layer(root, name, stone, size, 2.6f, count, Mode.Mesh);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.SetMeshes(rocks);
        r.SetActiveVertexStreams(new List<Stream> { Stream.Position, Stream.Normal, Stream.Tangent, Stream.UV });
        r.shadowCastingMode = size > 0.2f ? ShadowCastingMode.On : ShadowCastingMode.Off;
        r.receiveShadows = true;
        var main = ps.main;
        main.startSize = new Curve(size * 0.3f, size);
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new Curve(0f, 6.28f);
        Last(ps, 1.7f, 2.6f);
        var spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = spin.y = spin.z = new Curve(-9f, 9f);
        Fan(ps, speed, 1.7f, 0.25f);
        Bounce(ps, root.transform);
        var shrink = ps.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new Curve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.82f, 1f), new Keyframe(1f, 0f)));
    }

    static void Bounce(ParticleSystem ps, Transform ground)
    {
        var hit = ps.collision;
        hit.enabled = true;
        hit.type = ParticleSystemCollisionType.Planes;
        hit.SetPlane(0, ground);
        hit.bounce = new Curve(0.18f, 0.42f);
        hit.dampen = new Curve(0.3f, 0.55f);
        hit.radiusScale = 0.4f;
    }

    static void Pillars()
    {
        // Khe nứt sắp phụt: hơi nóng rỉ lên cùng tàn lửa
        var tell = Puffs(null, "Telegraph", 1.6f, 1.1f, 1, 9f);
        Ring(tell, 0.75f, 0f);
        Sized(tell, 0.8f, 1.7f, 0.4f);
        Rising(tell, 0.9f, 1.8f);
        var warm = Layer(tell, "Embers", gold, 0.03f, 0.8f, 1, Mode.Billboard, 26f);
        Ring(warm, 0.85f, 0f);
        Vary(warm, 0.012f, 0.034f);
        Rising(warm, 1.5f, 4f);
        Cool(warm);
        Save(tell);

        var strike = Puffs(null, "FirePillar", 4f, 2.2f, 9);
        Ring(strike, 0.9f, 5f);
        Sized(strike, 2.2f, 4.2f, 0.75f);
        Drag(strike, 3f, 11f, 3.2f);
        Jets(strike, "Soil", 2, 7f, 10f, 1.6f);
        Fireballs(strike, 4, 2.4f, 4.6f, 1.05f, 7f);
        Sparks(strike, 34, 17f, 1f);
        Debris(strike, "Chips", 5, 0.32f, 9f);
        Rays(strike, 18, 40f, 0.05f);
        Molten(strike, "Molten", 14, 13f, 0.07f);
        Save(strike);

        var eruption = Puffs(null, "FissureBurst", 3.2f, 1.9f, 3);
        Ring(eruption, 0.7f, 3f);
        Sized(eruption, 2.2f, 3.8f, 0.7f);
        Jets(eruption, "Soil", 1, 6.4f, 8.4f, 1.45f);
        Fireballs(eruption, 2, 2.6f, 4.4f, 1f, 6.5f);
        Sparks(eruption, 8, 13f, 0.9f);
        Molten(eruption, "Molten", 6, 11f, 0.06f);
        Save(eruption);
    }

    // Gió của cú vung: bụi và sỏi bị cuốn theo chiều vuốt đi, về phía x âm
    static void Cut()
    {
        var cut = Puffs(null, "Slash", 3.4f, 1.4f, 9);
        Sized(cut, 1.8f, 3.6f, 0.5f);
        Drag(cut, 0f, 0f, 2.6f);
        var grit = Layer(cut, "Grit", stone, 0.08f, 1.1f, 12, Mode.Mesh);
        var r = grit.GetComponent<ParticleSystemRenderer>();
        r.SetMeshes(rocks);
        r.SetActiveVertexStreams(new List<Stream> { Stream.Position, Stream.Normal, Stream.Tangent, Stream.UV });
        Vary(grit, 0.03f, 0.09f);
        var fall = grit.main;
        fall.gravityModifier = 1.5f;
        // Tia sáng mảnh bị cuốn theo lưỡi vuốt
        var streaks = Layer(cut, "Streaks", gold, 0.03f, 0.42f, 22, Mode.Stretch);
        Vary(streaks, 0.012f, 0.036f);
        Last(streaks, 0.14f, 0.42f);
        Cool(streaks);
        streaks.GetComponent<ParticleSystemRenderer>().velocityScale = 0.04f;
        foreach (var ps in new[] { cut, grit, streaks })
        {
            var box = ps.shape;
            box.enabled = true;
            box.shapeType = ParticleSystemShapeType.Box;
            box.scale = new Vector3(4.4f, ps == streaks ? 2.6f : 0.3f, 1.8f);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = ps == streaks ? new Curve(-26f, -9f) : new Curve(-9f, -3f);
            velocity.y = ps == cut ? new Curve(0.2f, 1.3f) : new Curve(1f, 5f);
            velocity.z = new Curve(-1f, 2.5f);
            velocity.speedModifier = new Curve(1f, new AnimationCurve(new Keyframe(0f, 1.6f), new Keyframe(0.4f, 0.35f), new Keyframe(1f, 0.08f)));
        }
        Save(cut);
    }

    // Chưởng: lõi chói, lửa cuộn và khói kéo lại phía sau trong không gian thật
    static void Blast(bool big)
    {
        float k = big ? 1.9f : 1f;
        var core = Layer(null, big ? "HeavyBlast" : "Blast", flash, 0.3f * k, 0.06f, 1, Mode.Billboard, 34f);
        Vary(core, 0.18f * k, 0.36f * k);
        // Đầu chưởng là cụm lửa cuộn xé liên tục quanh lõi, không phải một quả cầu tròn
        var head = Layer(core, "Head", burst, 1.7f * k, 0.2f, 1, Mode.Billboard, 42f);
        Vary(head, 1.1f * k, 2f * k);
        Turned(head);
        From(head, 0.07f, 0.3f);
        // Nhả theo quãng đường chứ không theo thời gian, để đuôi lửa liền mạch dù chưởng bay nhanh
        var fire = Layer(core, "Fire", burst, 1.8f * k, 0.5f, 1, Mode.Billboard, 14f);
        Vary(fire, 1.1f * k, 2.1f * k);
        Last(fire, 0.26f, 0.55f);
        Turned(fire);
        From(fire, 0.12f, 0.6f);
        Trailing(fire, big ? 2.2f : 3.4f);
        var wake = Puffs(core, "Wake", 2f * k, 1.4f, 1, 4f);
        Sized(wake, 1.1f * k, 2.2f * k, 0.3f);
        Trailing(wake, big ? 0.8f : 1.2f);
        var sparks = Sparks(core, 1, 5f, 0.6f, big ? 70f : 38f);
        foreach (var ps in new[] { fire, wake, sparks })
        {
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
        }
        Save(core);
    }

    // Chỉ dùng một đoạn của thước phim mô phỏng: bỏ mấy khung đầu còn bé tí, kẻo đuôi lửa thành chuỗi hạt
    static void From(ParticleSystem ps, float first, float last)
    {
        var sheet = ps.textureSheetAnimation;
        sheet.frameOverTime = new Curve(1f, AnimationCurve.Linear(0f, first, 1f, last));
    }

    static void Trailing(ParticleSystem ps, float perMetre)
    {
        var emission = ps.emission;
        emission.rateOverDistance = perMetre;
        var main = ps.main;
        main.maxParticles = 90;
    }

    static void Body()
    {
        // Tụ lực: bụi sáng bị hút vào lòng bàn tay, ở giữa là một đốm chói. MonsterFx thêm hồ quang giữa hai tay
        var charge = Layer(null, "Charge", gold, 0.03f, 0.35f, 1, Mode.Stretch, 60f);
        Vary(charge, 0.012f, 0.03f);
        var glow = Layer(charge, "Core", flash, 0.7f, 0.1f, 1, Mode.Billboard, 24f);
        Vary(glow, 0.35f, 0.8f);
        var pull = charge.main;
        pull.startSpeed = -9f;
        var ball = charge.shape;
        ball.enabled = true;
        ball.shapeType = ParticleSystemShapeType.Sphere;
        ball.radius = 3.1f;
        ball.radiusThickness = 0f;
        charge.GetComponent<ParticleSystemRenderer>().velocityScale = 0.03f;
        foreach (var ps in new[] { charge, glow })
        {
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Local;
        }
        Save(charge);

        // Hơi nóng mỏng và tàn lửa bốc lên từ vai, tay, đuôi ở giai đoạn hai
        var aura = Puffs(null, "BodyFire", 1.3f, 1.5f, 1, 4f);
        Sized(aura, 0.6f, 1.4f, 0.15f);
        Rising(aura, 0.6f, 1.5f);
        var embers = Layer(aura, "Embers", gold, 0.03f, 1.1f, 1, Mode.Billboard, 5f);
        Vary(embers, 0.012f, 0.03f);
        Rising(embers, 0.6f, 2.2f);
        Cool(embers);
        foreach (var ps in new[] { aura, embers })
        {
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
        }
        Save(aura);
    }

    static ParticleSystem Effect(string name) =>
        AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab").GetComponent<ParticleSystem>();

    static void Wire(Monster boss)
    {
        if (!boss.TryGetComponent(out MonsterFx fx)) fx = boss.gameObject.AddComponent<MonsterFx>();
        fx.explosion = Effect("Explosion");
        fx.smash = Effect("Smash");
        fx.slash = Effect("Slash");
        fx.charge = Effect("Charge");
        fx.bodyFire = Effect("BodyFire");
        fx.step = Effect("Step");
        fx.clash = Effect("Clash");
        fx.claw = Effect("Claw");
        fx.clawFire = swipe;
        fx.bolt = AssetDatabase.LoadAssetAtPath<Material>(Sky + "Bolt.mat");
        fx.phaseTwoGlow = new Color(0.9f, 1.7f, 3f);
        fx.sunColor = new Color(0.66f, 0.74f, 0.9f);
        fx.sunIntensity = 0.8f;
        fx.ambient = new Color(0.17f, 0.19f, 0.235f);
        fx.fog = new Color(0.105f, 0.125f, 0.16f);
        RebirthBuilder.Wire(boss);
        boss.lightPillar = AssetDatabase.LoadAssetAtPath<GameObject>(Boss + "LightPillar.prefab").GetComponent<LightPillar>();
        boss.shockwave = AssetDatabase.LoadAssetAtPath<GameObject>(Boss + "Shockwave.prefab").GetComponent<Shockwave>();
        boss.blast = AssetDatabase.LoadAssetAtPath<GameObject>(Boss + "DragonBlast.prefab").GetComponent<DragonBlast>();
        EditorUtility.SetDirty(fx);
        EditorUtility.SetDirty(boss);
        if (PrefabUtility.IsPartOfPrefabInstance(boss))
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(fx);
            PrefabUtility.RecordPrefabInstancePropertyModifications(boss);
        }
    }

    static void Assign()
    {
        using (var scope = new PrefabUtility.EditPrefabContentsScope(Boss + "LightPillar.prefab"))
        {
            var p = scope.prefabContentsRoot.GetComponent<LightPillar>();
            p.telegraph = Effect("Telegraph");
            p.firePillar = Effect("FirePillar");
            p.fissureBurst = Effect("FissureBurst");
            Object.DestroyImmediate(p.GetComponent<LineRenderer>());
        }
        using (var scope = new PrefabUtility.EditPrefabContentsScope(Boss + "Shockwave.prefab"))
            Object.DestroyImmediate(scope.prefabContentsRoot.GetComponent<LineRenderer>());
        using (var scope = new PrefabUtility.EditPrefabContentsScope(Boss + "DragonBlast.prefab"))
        {
            var blast = scope.prefabContentsRoot.GetComponent<DragonBlast>();
            blast.fire = Effect("Blast");
            blast.heavyFire = Effect("HeavyBlast");
            Object.DestroyImmediate(blast.GetComponent<TrailRenderer>());
            Transform palm = blast.transform.Find("Palm");
            if (palm != null) Object.DestroyImmediate(palm.gameObject);
        }
        foreach (string body in new[] { "body1", "body2" })
        {
            using var scope = new PrefabUtility.EditPrefabContentsScope(Boss + body + ".prefab");
            foreach (var slash in scope.prefabContentsRoot.GetComponent<DragonParts>().slashes) slash.sharedMaterial = swipe;
        }
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Boss" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<Monster>() == null) continue;
            using var scope = new PrefabUtility.EditPrefabContentsScope(path);
            Wire(scope.prefabContentsRoot.GetComponent<Monster>());
        }
        foreach (var boss in Object.FindObjectsByType<Monster>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (boss.name != "Dragon Boss") continue;
            Wire(boss);
            EditorSceneManager.MarkSceneDirty(boss.gameObject.scene);
        }
    }
}
