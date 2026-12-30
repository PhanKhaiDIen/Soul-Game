using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

// Đọc file .moves (động tác đã tính sẵn cho từng xương) thành các AnimationClip
[ScriptedImporter(3, "moves")]
public class DragonMoves : ScriptedImporter
{
    static readonly string[][] Channels =
    {
        new[] { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" },
        new[] { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" }
    };

    public override void OnImportAsset(AssetImportContext context)
    {
        // Unity đổi tên object chính theo tên file, nên object chính phải là thứ khác chứ không phải một clip
        var main = new TextAsset("Động tác của Rồng thần") { name = "Dragon" };
        context.AddObjectToAsset("Dragon", main);
        context.SetMainObject(main);
        using (var file = new BinaryReader(File.OpenRead(context.assetPath)))
            for (int left = file.ReadInt32(); left > 0; left--)
            {
                AnimationClip clip = Read(file);
                context.AddObjectToAsset(clip.name, clip);
            }
    }

    static AnimationClip Read(BinaryReader file)
    {
        var clip = new AnimationClip { name = file.ReadString(), frameRate = 60f };
        file.ReadSingle();
        bool loop = file.ReadBoolean();
        int bones = file.ReadInt32();
        var bindings = new System.Collections.Generic.List<EditorCurveBinding>();
        var curves = new System.Collections.Generic.List<AnimationCurve>();
        for (; bones > 0; bones--)
        {
            string path = file.ReadString();
            string[] names = Channels[file.ReadSByte()];
            int count = file.ReadInt32();
            Keyframe[][] keys = names.Select(n => new Keyframe[count]).ToArray();
            for (int k = 0; k < count; k++)
            {
                float time = file.ReadSingle();
                float[] value = names.Select(n => file.ReadSingle()).ToArray();
                for (int c = 0; c < names.Length; c++)
                {
                    float slope = file.ReadSingle();
                    keys[c][k] = new Keyframe(time, value[c], slope, slope);
                }
            }
            for (int c = 0; c < names.Length; c++)
            {
                bindings.Add(EditorCurveBinding.FloatCurve(path, typeof(Transform), names[c]));
                curves.Add(new AnimationCurve(keys[c]));
            }
        }
        AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        if (clip.name == "Flinch") AnimationUtility.SetAdditiveReferencePose(clip, clip, 0f);   // Chỉ lấy phần lệch so với khung đầu
        return clip;
    }
}
