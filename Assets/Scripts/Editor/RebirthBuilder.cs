using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Dựng vỏ trứng của màn lột xác và gắn tiếng cho trùm.
// shell.bin và shell_cracks.png do rong-than\cong-cu\lot-xac\shell.py làm, tiếng do rong-than\cong-cu\am-thanh làm
public static class RebirthBuilder
{
    const string Boss = "Assets/Boss/", Vfx = "Assets/VFX/Boss/", Sound = "Assets/Audio/Boss/";

    [System.Serializable] class Header { public int verts = 0, tris = 0; }

    [MenuItem("Tools/Boss/Build Rebirth")]
    public static void Build()
    {
        Picture("shell_cracks", false);
        Picture("shell_inner", true);
        Picture("membrane", true);
        Shell();
        var skin = AssetDatabase.LoadAssetAtPath<Material>(Boss + "body1.mat");
        Material shell = Coat("Shell", "BossShell"), embryo = Coat("Embryo", "BossEmbryo"), newborn = Coat("Newborn", "BossEmbryo"), ray = Coat("Ray", "BossRay");
        foreach (string map in new[] { "_BaseMap", "_BumpMap", "_OcclusionMap" }) shell.SetTexture(map, skin.GetTexture(map));
        shell.SetTexture("_CrackMap", Load("shell_cracks"));
        shell.SetTexture("_InnerMap", Load("shell_inner"));
        foreach (Material mat in new[] { shell, embryo, newborn, ray }) mat.SetTexture("_MembraneMap", Load("membrane"));
        embryo.SetFloat("_Inset", 0.03f);
        newborn.SetFloat("_Into", (float)BlendMode.One);
        embryo.SetFloat("_Pull", 1f);
        newborn.SetFloat("_Pull", -1f);
        newborn.SetFloat("_Write", 0f);
        newborn.SetFloat("_Inset", -0.012f);
        newborn.renderQueue = (int)RenderQueue.GeometryLast + 1;
        foreach (Material mat in new[] { shell, embryo, newborn, ray }) EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
    }

    static Texture2D Load(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Vfx + name + ".png");

    static void Picture(string name, bool colour)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(Vfx + name + ".png");
        importer.sRGBTexture = colour;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.maxTextureSize = 2048;
        importer.anisoLevel = 4;
        importer.alphaIsTransparency = false;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
    }

    static Material Coat(string name, string look)
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Vfx + look + ".shader");
        if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new System.InvalidOperationException(look);
        string path = Vfx + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) AssetDatabase.CreateAsset(mat = new Material(shader), path);
        mat.shader = shader;
        return mat;
    }

    static void Shell()
    {
        byte[] data = File.ReadAllBytes(Boss + "Art~/shell.bin");
        int length = System.BitConverter.ToInt32(data, 0), at = 4 + length;
        var header = JsonUtility.FromJson<Header>(System.Text.Encoding.UTF8.GetString(data, 4, length));
        int n = header.verts;
        T[] Take<T>(int count) { var a = new T[count]; System.Buffer.BlockCopy(data, at, a, 0, count * 4); at += count * 4; return a; }
        float[] p = Take<float>(n * 3), normal = Take<float>(n * 3), uv = Take<float>(n * 2), plate = Take<float>(n * 4);
        int[] tris = Take<int>(header.tris * 3), bone = Take<int>(n * 4);
        float[] w = Take<float>(n * 4);
        Vector3 V3(float[] a, int i) => new Vector3(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]);
        var mesh = new Mesh { name = "shell", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = Enumerable.Range(0, n).Select(i => V3(p, i)).ToArray();
        mesh.normals = Enumerable.Range(0, n).Select(i => V3(normal, i)).ToArray();
        mesh.uv = Enumerable.Range(0, n).Select(i => new Vector2(uv[i * 2], uv[i * 2 + 1])).ToArray();
        mesh.SetUVs(1, Enumerable.Range(0, n).Select(i => new Vector4(plate[i * 4], plate[i * 4 + 1], plate[i * 4 + 2], plate[i * 4 + 3])).ToArray());
        mesh.triangles = tris;
        mesh.boneWeights = Enumerable.Range(0, n).Select(i => new BoneWeight
        {
            boneIndex0 = bone[i * 4], boneIndex1 = bone[i * 4 + 1], boneIndex2 = bone[i * 4 + 2], boneIndex3 = bone[i * 4 + 3],
            weight0 = w[i * 4], weight1 = w[i * 4 + 1], weight2 = w[i * 4 + 2], weight3 = w[i * 4 + 3]
        }).ToArray();
        mesh.bindposes = AssetDatabase.LoadAssetAtPath<Mesh>(Boss + "body1.asset").bindposes;
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        AssetDatabase.DeleteAsset(Boss + "shell.asset");
        AssetDatabase.CreateAsset(mesh, Boss + "shell.asset");      // Để đọc được lúc chạy: phải ghi tâm từng mảnh vào lúc nổ
    }

    // BossVfxBuilder gọi mỗi lần gắn lại hiệu ứng cho trùm
    public static void Wire(Monster boss)
    {
        T Part<T>() where T : Component => boss.TryGetComponent(out T part) ? part : boss.gameObject.AddComponent<T>();
        Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(Vfx + name + ".mat");
        AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>(Sound + name + ".wav") ?? throw new FileNotFoundException(Sound + name);
        AudioClip[] Set(string name, int many) => Enumerable.Range(1, many).Select(i => Clip(name + "_" + i)).ToArray();

        var rebirth = Part<DragonRebirth>();
        rebirth.shell = AssetDatabase.LoadAssetAtPath<Mesh>(Boss + "shell.asset");
        rebirth.shellCoat = Mat("Shell");
        rebirth.embryoCoat = Mat("Embryo");
        rebirth.newbornCoat = Mat("Newborn");
        rebirth.rayCoat = Mat("Ray");

        var voice = Part<DragonVoice>();
        voice.wake = Clip("roar_wake");
        voice.rage = Clip("roar_rage");
        voice.reborn = Clip("roar_reborn");
        voice.muffled = Clip("muffled");
        voice.pain = Clip("pain");
        voice.death = Clip("death");
        voice.growls = Set("growl", 4);
        voice.snarls = Set("snarl", 4);
        voice.breaths = Set("breath", 2);
        voice.cracks = Set("crack", 4);
        voice.heart = Clip("heart");
        voice.shatter = Clip("shatter");
        foreach (Component part in new Component[] { rebirth, voice })
        {
            EditorUtility.SetDirty(part);
            if (PrefabUtility.IsPartOfPrefabInstance(part)) PrefabUtility.RecordPrefabInstancePropertyModifications(part);
        }
    }
}
