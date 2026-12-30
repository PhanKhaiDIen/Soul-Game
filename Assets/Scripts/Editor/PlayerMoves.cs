using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

// Đọc file .hmoves (hướng từng xương, 60 khung mỗi giây) thành các AnimationClip và bảng nhịp đòn.
// Không dùng dạng cơ người (humanoid): xoắn cẳng tay ở đó nhảy cả vòng giữa hai khung làm mũi kiếm văng đi
[ScriptedImporter(3, "hmoves")]
public class PlayerMoves : ScriptedImporter
{
    const string ModelPath = "Assets/Model/KNIGHTT(1).fbx";

    public override void OnImportAsset(AssetImportContext context)
    {
        var set = ScriptableObject.CreateInstance<PlayerMoveSet>();
        context.AddObjectToAsset("Moves", set);
        context.SetMainObject(set);
        var moves = new List<PlayerMoveSet.Move>();
        using (var file = new BinaryReader(File.OpenRead(context.assetPath)))
        {
            string[] bones = Enumerable.Range(0, file.ReadInt32()).Select(i => file.ReadString()).ToArray();
            // Mỗi clip lần lượt có: quãng đường x, z; vị trí hông; rồi hướng của từng xương
            EditorCurveBinding[] channels = "xyz".Select(c => EditorCurveBinding.FloatCurve(bones[0], typeof(Transform), "m_LocalPosition." + c))
                .Concat(bones.SelectMany(b => "xyzw".Select(c => EditorCurveBinding.FloatCurve(b, typeof(Transform), "m_LocalRotation." + c)))).ToArray();
            for (int left = file.ReadInt32(); left > 0; left--)
            {
                var move = new PlayerMoveSet.Move { name = file.ReadString(), length = file.ReadSingle() };
                bool loop = file.ReadBoolean();
                move.hit = file.ReadSingle();
                move.next = file.ReadSingle();
                move.end = file.ReadSingle();
                move.from = file.ReadSingle();
                move.to = file.ReadSingle();
                move.power = file.ReadSingle();
                move.reach = file.ReadSingle();
                int count = file.ReadInt32();
                AnimationCurve[] curves = new[] { 2, 3 }.Concat(bones.Select(b => 4)).SelectMany(size => Curves(file, size, count, loop)).ToArray();
                move.x = curves[0];
                move.z = curves[1];
                moves.Add(move);

                var clip = new AnimationClip { name = move.name, frameRate = 60f };
                AnimationUtility.SetEditorCurves(clip, channels, curves.Skip(2).ToArray());
                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                context.AddObjectToAsset(clip.name, clip);
            }
        }
        set.moves = moves.ToArray();
    }

    // Các kênh của cùng một xương phải có số khoá như nhau, nên chỉ rút gọn khi cả nhóm đứng yên
    static AnimationCurve[] Curves(BinaryReader file, int size, int count, bool loop)
    {
        float[][] all = Enumerable.Range(0, size).Select(c => Enumerable.Range(0, count).Select(i => file.ReadSingle()).ToArray()).ToArray();
        if (all.All(v => v.Max() - v.Min() < 1e-5f)) return all.Select(v => AnimationCurve.Constant(0f, (count - 1) / 60f, v[0])).ToArray();
        return all.Select(v =>
        {
            var keys = new Keyframe[count];
            for (int i = 0; i < count; i++)
            {
                float before = i > 0 ? v[i - 1] : loop ? v[count - 2] : v[0], after = i < count - 1 ? v[i + 1] : loop ? v[1] : v[i];
                float slope = (after - before) * (loop || i > 0 && i < count - 1 ? 30f : 60f);
                keys[i] = new Keyframe(i / 60f, v[i], slope, slope);
            }
            return new AnimationCurve(keys);
        }).ToArray();
    }

    // Đổi hướng xương toàn cục do cong-cu tính (player.raw) sang hướng so với xương cha, ghi ra .hmoves. Trả về sai số lớn nhất khi phát lại
    public static string Bake(string rawPath, string outPath)
    {
        var root = new GameObject("Bake") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            Dictionary<string, Transform> bones = Spawn(root);
            using (var file = new BinaryReader(File.OpenRead(rawPath)))
            using (var output = new BinaryWriter(File.Create(outPath)))
            {
                Transform[] order = Enumerable.Range(0, file.ReadInt32()).Select(i => bones[file.ReadString()]).ToArray();
                output.Write(order.Length);
                foreach (Transform bone in order) output.Write(AnimationUtility.CalculateTransformPath(bone, root.transform));
                int clips = file.ReadInt32();
                output.Write(clips);
                for (; clips > 0; clips--)
                {
                    output.Write(file.ReadString());
                    output.Write(file.ReadSingle());
                    output.Write(file.ReadBoolean());
                    for (int i = 0; i < 7; i++) output.Write(file.ReadSingle());
                    int count = file.ReadInt32();
                    output.Write(count);
                    var data = new float[5 + 4 * order.Length, count];
                    var last = new Quaternion[order.Length];
                    for (int f = 0; f < count; f++)
                    {
                        data[0, f] = file.ReadSingle();
                        data[1, f] = file.ReadSingle();
                        ReadPose(file, order);
                        for (int i = 0; i < 3; i++) data[2 + i, f] = order[0].localPosition[i];
                        for (int b = 0; b < order.Length; b++)
                        {
                            Quaternion q = order[b].localRotation;
                            if (f > 0 && Quaternion.Dot(q, last[b]) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                            last[b] = q;
                            for (int i = 0; i < 4; i++) data[5 + 4 * b + i, f] = q[i];
                        }
                    }
                    for (int c = 0; c < data.GetLength(0); c++)
                        for (int f = 0; f < count; f++) output.Write(data[c, f]);
                }
            }
        }
        finally { DestroyImmediate(root); }
        AssetDatabase.ImportAsset(outPath);
        return Compare(rawPath, outPath);
    }

    static Dictionary<string, Transform> Spawn(GameObject root)
    {
        var model = (GameObject)Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath), root.transform);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.name = "KNIGHTT(1)";
        foreach (Animator extra in model.GetComponentsInChildren<Animator>()) DestroyImmediate(extra);
        foreach (Transform t in model.GetComponentsInChildren<Transform>()) t.localScale = Vector3.one;
        return model.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
    }

    static void ReadPose(BinaryReader file, Transform[] order)
    {
        var hips = new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
        for (int i = 0; i < order.Length; i++)
        {
            order[i].rotation = new Quaternion(file.ReadSingle(), file.ReadSingle(), file.ReadSingle(), file.ReadSingle()).normalized;
            if (i == 0) order[0].position = hips;
        }
    }

    // Phát lại clip vừa nhập rồi so vị trí tay, chân, đầu với bản gốc
    static string Compare(string rawPath, string clipPath)
    {
        var a = new GameObject("A") { hideFlags = HideFlags.HideAndDontSave };
        var b = new GameObject("B") { hideFlags = HideFlags.HideAndDontSave };
        var text = new System.Text.StringBuilder();
        try
        {
            Dictionary<string, Transform> want = Spawn(a), got = Spawn(b);
            AnimationClip[] all = AssetDatabase.LoadAllAssetsAtPath(clipPath).OfType<AnimationClip>().ToArray();
            using (var file = new BinaryReader(File.OpenRead(rawPath)))
            {
                Transform[] order = Enumerable.Range(0, file.ReadInt32()).Select(i => want[file.ReadString()]).ToArray();
                for (int clips = file.ReadInt32(); clips > 0; clips--)
                {
                    string name = file.ReadString();
                    AnimationClip clip = all.First(c => c.name == name);
                    file.ReadSingle();
                    file.ReadBoolean();
                    for (int i = 0; i < 7; i++) file.ReadSingle();
                    int count = file.ReadInt32();
                    var worst = new Dictionary<string, float>();
                    for (int f = 0; f < count; f++)
                    {
                        file.ReadSingle();
                        file.ReadSingle();
                        ReadPose(file, order);
                        if (f % 3 != 0) continue;
                        b.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        clip.SampleAnimation(b, f / 60f);
                        foreach (string bone in new[] { "pelvis", "head", "hand_r", "hand_l", "foot_l", "foot_r" })
                            worst[bone] = Mathf.Max(worst.TryGetValue(bone, out float w) ? w : 0f, Vector3.Distance(want[bone].position, got[bone].position));
                        worst["góc kiếm"] = Mathf.Max(worst.TryGetValue("góc kiếm", out float v) ? v : 0f, Quaternion.Angle(want["hand_r"].rotation, got["hand_r"].rotation) / 1000f);
                    }
                    text.AppendLine(clip.name + " (mm, độ): " + string.Join("  ", worst.Select(p => p.Key + " " + (p.Value * 1000f).ToString("F0"))));
                }
            }
        }
        finally
        {
            DestroyImmediate(a);
            DestroyImmediate(b);
        }
        return text.ToString();
    }
}
