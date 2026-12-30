using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Dựng lại các thân, cánh của trùm từ file .bin trong Art~ (Unity bỏ qua thư mục có dấu ~)
public static class BossImport
{
    const string Folder = "Assets/Boss/";
    const string Source = Folder + "Art~/";

    [System.Serializable] class Bone { public string name; public int parent; public float[] pos; }
    [System.Serializable] class Header { public int verts, tris; public Bone[] bones; }

    // Trả về object có xương và SkinnedMeshRenderer, xương gốc là con đầu tiên
    static Transform[] Build(string part, Transform root, Material[] coat = null)
    {
        byte[] data = File.ReadAllBytes(Source + part + ".bin");
        int length = System.BitConverter.ToInt32(data, 0), at = 4 + length;
        var header = JsonUtility.FromJson<Header>(System.Text.Encoding.UTF8.GetString(data, 4, length));
        int n = header.verts;
        System.Func<int, float[]> floats = count => { var a = new float[count]; System.Buffer.BlockCopy(data, at, a, 0, count * 4); at += count * 4; return a; };
        System.Func<int, int[]> ints = count => { var a = new int[count]; System.Buffer.BlockCopy(data, at, a, 0, count * 4); at += count * 4; return a; };
        float[] p = floats(n * 3), t = floats(n * 2);
        int[] tris = ints(header.tris * 3), j = ints(n * 4);
        float[] w = floats(n * 4);

        var bones = new Transform[header.bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            Bone b = header.bones[i];
            bones[i] = new GameObject(b.name).transform;
            bones[i].SetParent(b.parent < 0 ? root : bones[b.parent], false);
            bones[i].position = root.TransformPoint(new Vector3(b.pos[0], b.pos[1], b.pos[2]));
        }
        var mesh = new Mesh { name = part, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.vertices = Enumerable.Range(0, n).Select(i => new Vector3(p[i * 3], p[i * 3 + 1], p[i * 3 + 2])).ToArray();
        mesh.uv = Enumerable.Range(0, n).Select(i => new Vector2(t[i * 2], t[i * 2 + 1])).ToArray();
        mesh.triangles = tris;
        mesh.boneWeights = Enumerable.Range(0, n).Select(i => new BoneWeight
        {
            boneIndex0 = j[i * 4], boneIndex1 = j[i * 4 + 1], boneIndex2 = j[i * 4 + 2], boneIndex3 = j[i * 4 + 3],
            weight0 = w[i * 4], weight1 = w[i * 4 + 1], weight2 = w[i * 4 + 2], weight3 = w[i * 4 + 3]
        }).ToArray();
        mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * root.localToWorldMatrix).ToArray();
        mesh.RecalculateNormals();
        Heal(mesh);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        AssetDatabase.DeleteAsset(Folder + part + ".asset");
        AssetDatabase.CreateAsset(mesh, Folder + part + ".asset");

        var skin = new GameObject(part + " Mesh").AddComponent<SkinnedMeshRenderer>();
        skin.transform.SetParent(root, false);
        skin.sharedMesh = mesh;
        skin.bones = bones;
        skin.rootBone = bones[0];
        skin.quality = SkinQuality.Bone4;       // Ngón tay và cổ tay cần đủ 4 xương dù máy đang để mức thấp
        skin.localBounds = new Bounds(bones[0].InverseTransformPoint(root.TransformPoint(mesh.bounds.center)), mesh.bounds.size * 1.6f);
        if (coat != null) skin.sharedMaterials = coat;
        else skin.sharedMaterial = Paint(part == "wingR" ? "wing" : part);
        return bones;
    }

    // Pháp tuyến bằng 0 (hai mặt ngược nhau chung một đỉnh) làm shader ra điểm ảnh hỏng, bloom phóng thành đốm trắng
    public static int Heal(Mesh mesh)
    {
        Vector3[] normals = mesh.normals, points = mesh.vertices;
        int[] tris = mesh.triangles;
        int healed = 0;
        for (int i = 0; i < tris.Length; i++)
        {
            if (normals[tris[i]].sqrMagnitude > 0.5f) continue;
            int first = i - i % 3;
            Vector3 a = points[tris[first]] * 1000f, b = points[tris[first + 1]] * 1000f, c = points[tris[first + 2]] * 1000f;
            Vector3 face = Vector3.Cross(b - a, c - a).normalized;
            if (face == Vector3.zero) continue;
            normals[tris[i]] = face;
            healed++;
        }
        for (int i = 0; i < normals.Length; i++) if (normals[i].sqrMagnitude <= 0.5f) { normals[i] = Vector3.forward; healed++; }
        mesh.normals = normals;
        return healed;
    }

    static Texture2D Texture(string part, string kind, TextureImporterType type, bool srgb)
    {
        string path = Folder + part + "_" + kind + ".png";
        if (!File.Exists(Source + part + "_" + kind + ".png")) return null;
        File.Copy(Source + part + "_" + kind + ".png", path, true);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = type;
        importer.sRGBTexture = srgb;
        importer.maxTextureSize = kind == "glow" ? 2048 : 4096;
        importer.alphaIsTransparency = false;
        importer.mipMapsPreserveCoverage = kind == "color";
        importer.anisoLevel = 4;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Paint(string part)
    {
        string path = Folder + part + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Universal Render Pipeline/Lit")), path);
        mat.SetTexture("_BaseMap", Texture(part, "color", TextureImporterType.Default, true));
        var normal = Texture(part, "normal", TextureImporterType.NormalMap, false);
        if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
        // Nách, háng và khe giáp bị kéo căng thì phẳng lì, không che sáng sẽ phản chiếu bầu trời thành mảng trắng
        var shade = Texture(part, "ao", TextureImporterType.Default, false);
        if (shade != null) { mat.SetTexture("_OcclusionMap", shade); mat.EnableKeyword("_OCCLUSIONMAP"); }
        var mask = Texture(part, "mask", TextureImporterType.Default, false);
        if (mask != null) { mat.SetTexture("_MetallicGlossMap", mask); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); mat.SetFloat("_Smoothness", 1f); }
        else { mat.SetFloat("_Metallic", 0.25f); mat.SetFloat("_Smoothness", 0.35f); }
        mat.SetTexture("_EmissionMap", Texture(part, "glow", TextureImporterType.Default, true));
        mat.SetColor("_EmissionColor", part == "body1" ? new Color(0.8f, 1.4f, 2f) : new Color(1f, 2.1f, 3.8f));
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        mat.EnableKeyword("_EMISSION");
        // Chỉ đuôi và cánh vẽ trên tấm phẳng mới cần khoét viền
        bool cutout = !part.StartsWith("body");
        mat.SetFloat("_AlphaClip", cutout ? 1f : 0f);
        mat.SetFloat("_Cutoff", 0.5f);
        if (cutout) mat.EnableKeyword("_ALPHATEST_ON"); else mat.DisableKeyword("_ALPHATEST_ON");
        mat.renderQueue = cutout ? 2450 : -1;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Transform Find(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

    static Transform[] Attach(string part, Transform parent, Vector3 position, Quaternion rotation, float size, Material[] coat = null)
    {
        var holder = new GameObject(part).transform;
        Transform[] bones = Build(part, holder, coat);
        holder.SetParent(parent, false);
        holder.position = position;
        holder.rotation = rotation;
        holder.localScale = Vector3.one * size;
        return bones;
    }

    // Đầu móng: đỉnh lưới xa khớp nhất trong số các đỉnh bám theo xương này
    static Vector3 Tip(GameObject body, Transform bone)
    {
        var skin = body.GetComponentInChildren<SkinnedMeshRenderer>();
        int index = System.Array.IndexOf(skin.bones, bone);
        Vector3[] points = skin.sharedMesh.vertices;
        BoneWeight[] weights = skin.sharedMesh.boneWeights;
        return Enumerable.Range(0, points.Length).Where(i => weights[i].boneIndex0 == index && weights[i].weight0 > 0.6f)
            .Select(i => body.transform.TransformPoint(points[i])).OrderByDescending(p => (p - bone.position).sqrMagnitude).First();
    }

    static TrailRenderer Slash(GameObject body, string bone)
    {
        Transform hand = Find(body.transform, bone);
        var trail = new GameObject("Slash").AddComponent<TrailRenderer>();
        trail.transform.SetParent(hand, false);
        trail.transform.position = Tip(body, hand);
        trail.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/VFX/Boss/Claw.mat");
        trail.time = 0.16f;
        trail.minVertexDistance = 0.1f;
        trail.widthMultiplier = 0.13f;      // Mét thật, vệt không phóng to theo thân
        trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        trail.emitting = false;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return trail;
    }

    // Cả thân cao 1 đơn vị; trùm phóng to ở object cha
    public static GameObject Body(string part, bool feral)
    {
        var body = new GameObject(part);
        Transform[] bones = Build(part, body.transform);
        var anim = body.AddComponent<Animator>();
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animator Controller/Monster Controller.controller");
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        Transform chest = Find(body.transform, "Chest");
        var parts = body.AddComponent<DragonParts>();
        parts.tail = bones.Where(b => b.name.StartsWith("Tail")).ToArray();
        parts.slashes = new[] { "Left", "Right" }.SelectMany(side => new[] { "Index", "Middle", "Ring" }.Select(finger =>
            Slash(body, side + finger + "3"))).Append(Slash(body, parts.tail.Last().name)).ToArray();
        parts.leftWing = parts.rightWing = parts.spine = new Transform[0];
        if (feral)
        {
            Vector3 back = chest.position + new Vector3(0f, 0.05f, -0.12f);
            parts.leftWing = Attach("wing", chest, back + Vector3.left * 0.04f, Quaternion.Euler(0f, 20f, 0f), 1.15f);
            parts.rightWing = Attach("wingR", chest, back + Vector3.right * 0.04f, Quaternion.Euler(0f, -20f, 0f), 1.15f);
            parts.spine = new[] { "Spine1", "Spine2", "Spine3" }.Select(n => Find(body.transform, n)).ToArray();
            parts.hunch = 5f;
        }
        // Lưới chỉ cần đọc lúc tìm đầu móng, vào game thì không giữ bản sao trong bộ nhớ
        foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            skin.sharedMesh.UploadMeshData(true);
            EditorUtility.SetDirty(skin.sharedMesh);
        }
        return body;
    }

    // Rồng linh hồn: lưới nhẹ của chính con rồng, cùng bộ xương nên dùng chung mọi động tác. coat: lớp ghi độ sâu rồi tới lớp hình
    public static GameObject Spirit(Material[] coat, Material[] wings)
    {
        var body = new GameObject("Spirit");
        Build("spirit", body.transform, coat);
        var anim = body.AddComponent<Animator>();
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animator Controller/Monster Controller.controller");
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        anim.applyRootMotion = false;
        Transform chest = Find(body.transform, "Chest");
        Vector3 back = chest.position + new Vector3(0f, 0.05f, -0.12f);
        // Động tác tìm cánh theo tên "wing", "wingR"
        Attach("spiritwing", chest, back + Vector3.left * 0.04f, Quaternion.Euler(0f, 20f, 0f), 1.15f, wings)[0].parent.name = "wing";
        Attach("spiritwingR", chest, back + Vector3.right * 0.04f, Quaternion.Euler(0f, -20f, 0f), 1.15f, wings)[0].parent.name = "wingR";
        foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            // Chỗ đứng lúc nghỉ của từng đỉnh, để sao và hoa văn dính vào thân chứ không trôi
            skin.sharedMesh.SetUVs(1, skin.sharedMesh.vertices.Select(v => skin.transform.TransformPoint(v)).ToList());
            skin.sharedMesh.UploadMeshData(true);
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            skin.receiveShadows = false;
            EditorUtility.SetDirty(skin.sharedMesh);
        }
        return body;
    }

    // Vận tốc (phải, tới) mà bàn chân trong clip khớp với sàn, mét mỗi giây
    static readonly (string clip, float x, float z)[] Walks =
    {
        ("Idle", 0f, 0f), ("Walk", 0f, 2.25f), ("Run", 0f, 5f), ("WalkBack", 0f, -1.87f), ("StrafeR", 1.82f, 0f), ("StrafeL", -1.82f, 0f)
    };
    // Giai đoạn hai bò bốn chi
    static readonly (string clip, float x, float z)[] Prowls =
    {
        ("BIdle", 0f, 0f), ("BWalk", 0f, 3.3f), ("BRun", 0f, 10.5f), ("BBack", 0f, -3.15f), ("BStrafeR", 3.05f, 0f), ("BStrafeL", -3.05f, 0f)
    };

    // Gắn từng clip của Dragon.moves vào state cùng tên trong Monster Controller, thiếu state thì thêm.
    // Movement là cây theo tốc độ xoay, ở giữa là cây hai chiều theo hướng đi. Flinch nằm ở lớp cộng thêm riêng
    [MenuItem("Tools/Boss/Link Moves")]
    public static void LinkMoves()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath(Folder + "Dragon.moves").OfType<AnimationClip>().ToDictionary(c => c.name);
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animator Controller/Monster Controller.controller");
        foreach (var old in controller.parameters.Where(p => p.name == "Speed").ToArray()) controller.RemoveParameter(old);
        foreach (string name in new[] { "MoveX", "MoveZ", "Turn" })
            if (controller.parameters.All(p => p.name != name)) controller.AddParameter(name, AnimatorControllerParameterType.Float);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        var walking = new[] { "TurnL", "TurnR", "BTurnL", "BTurnR", "Flinch" }.Concat(Walks.Concat(Prowls).Select(w => w.clip)).ToArray();
        foreach (AnimationClip clip in clips.Values)
            if (!walking.Contains(clip.name)) State(machine, clip.name).motion = clip;

        Gait(controller, State(machine, "Movement"), "Walk", Walks, clips["TurnL"], clips["TurnR"], clips);
        Gait(controller, State(machine, "Feral"), "Prowl", Prowls, clips["BTurnL"], clips["BTurnR"], clips);

        if (controller.layers.Length < 2) controller.AddLayer("Flinch");
        AnimatorControllerLayer[] layers = controller.layers;
        layers[1].blendingMode = AnimatorLayerBlendingMode.Additive;
        layers[1].defaultWeight = 1f;
        controller.layers = layers;
        AnimatorStateMachine flinches = controller.layers[1].stateMachine;
        AnimatorState empty = State(flinches, "Empty"), flinch = State(flinches, "Flinch");
        flinches.defaultState = empty;
        flinch.motion = clips["Flinch"];
        if (flinch.transitions.Length == 0)
        {
            AnimatorStateTransition done = flinch.AddTransition(empty);
            done.hasExitTime = true;
            done.exitTime = 0.95f;
            done.duration = 0.05f;
        }
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
    }

    // Cây theo tốc độ xoay, ở giữa là cây hai chiều theo hướng đi
    static void Gait(AnimatorController controller, AnimatorState state, string name, (string clip, float x, float z)[] steps, AnimationClip left, AnimationClip right, System.Collections.Generic.Dictionary<string, AnimationClip> clips)
    {
        BlendTree Tree(string title)
        {
            var tree = new BlendTree { name = title, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, controller);
            return tree;
        }
        var turn = state.motion as BlendTree;
        if (turn == null) state.motion = turn = Tree(name + " Turn");
        BlendTree walk = turn.children.Select(c => c.motion).OfType<BlendTree>().FirstOrDefault();
        if (walk == null) walk = Tree(name);
        walk.blendType = BlendTreeType.FreeformDirectional2D;
        walk.blendParameter = "MoveX";
        walk.blendParameterY = "MoveZ";
        walk.children = steps.Select(w => new ChildMotion { motion = clips[w.clip], position = new Vector2(w.x, w.z), timeScale = 1f }).ToArray();
        turn.blendType = BlendTreeType.Simple1D;
        turn.blendParameter = "Turn";
        turn.useAutomaticThresholds = false;
        turn.children = new[]
        {
            new ChildMotion { motion = left, threshold = -1f, timeScale = 1.2f },
            new ChildMotion { motion = walk, threshold = 0f, timeScale = 1f },
            new ChildMotion { motion = right, threshold = 1f, timeScale = 1.2f }
        };
        EditorUtility.SetDirty(turn);
        EditorUtility.SetDirty(walk);
        EditorUtility.SetDirty(state);
    }

    static AnimatorState State(AnimatorStateMachine machine, string name) =>
        machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name) ?? machine.AddState(name);
}
