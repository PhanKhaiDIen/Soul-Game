using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Nạp cả thư mục Assets/Audio/BossAttack vào trùm đang mở trong cảnh. Chạy lại sau khi dựng tiếng mới bằng boss.py
public static class BossSoundBuilder
{
    public const string Folder = "Assets/Audio/BossAttack";

    // Tiếng gầm của DragonVoice cũng vang lên trong cú giáng của tuyệt kỹ, ở đó nó phải tắt đúng lúc cùng các tiếng khác
    public static string[] Paths => AssetDatabase.FindAssets("t:AudioClip", new[] { Folder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).Append("Assets/Audio/Boss/roar_reborn.wav").ToArray();

    [MenuItem("Tools/Boss/Link Sounds")]
    public static void Link()
    {
        string[] paths = Paths;
        foreach (string path in paths)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            // Tiếng dài để nén trong bộ nhớ, tiếng ngắn bung sẵn để phát là kêu ngay
            settings.loadType = AssetDatabase.LoadAssetAtPath<AudioClip>(path).length > 2f ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.8f;
            settings.preloadAudioData = true;
            if (settings.Equals(importer.defaultSampleSettings)) continue;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        var boss = Object.FindFirstObjectByType<Monster>();
        if (!boss.TryGetComponent(out BossSound sound)) sound = Undo.AddComponent<BossSound>(boss.gameObject);
        sound.clips = paths.Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray();
        EditorUtility.SetDirty(sound);
        EditorSceneManager.MarkSceneDirty(boss.gameObject.scene);
        Debug.Log("BossSound: " + sound.clips.Length + " tiếng");
    }
}
