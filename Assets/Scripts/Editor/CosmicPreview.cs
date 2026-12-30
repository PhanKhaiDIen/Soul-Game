using UnityEditor;
using UnityEngine;

// Bảng xem thử Thiên Long Diệt Thế trong Play Mode: tung thật, nhảy tới từng cảnh, tua, chỉnh thông số, trả sân về như cũ
public class CosmicPreview : EditorWindow
{
    float story, speed = 1f, wait;
    bool playing, scrub, safe = true;
    Vector2 scroll;
    double last;
    Editor sheet;

    [MenuItem("Tools/Boss/Celestial Rupture Preview")]
    static void Open() => GetWindow<CosmicPreview>("Thiên Long Diệt Thế");

    void OnDisable()
    {
        Leave();
        if (sheet != null) DestroyImmediate(sheet);
    }

    static CosmicUltimate Find() => FindFirstObjectByType<CosmicUltimate>();

    void Update()
    {
        float step = Mathf.Min(0.1f, (float)(EditorApplication.timeSinceStartup - last));
        last = EditorApplication.timeSinceStartup;
        if (!EditorApplication.isPlaying || EditorApplication.isPaused)
        {
            if (!EditorApplication.isPlaying) scrub = playing = false;
            return;
        }
        var prey = FindFirstObjectByType<PlayerStats>();
        if (safe && prey != null && !prey.IsDead) prey.currentHealth = prey.maxHealth;
        if (!scrub) return;
        CosmicUltimate ultimate = Find();
        if (ultimate == null || prey == null || !ultimate.TryGetComponent(out Monster boss)) return;
        if (!ReadyToScrub(boss, step)) return;
        if (playing) story = Mathf.Repeat(story + step * speed, CosmicTimeline.Length);
        ultimate.Preview(story, boss.Body, prey.transform);
        Repaint();
    }

    // Boss phải có thân giai đoạn 2 và trời đã tối hẳn thì mới bắt đầu tua
    bool ReadyToScrub(Monster boss, float step)
    {
        if (!boss.enabled) return true;
        if (boss.Phase == 1)
        {
            boss.TakeDamage(boss.maxHealth);
            wait = 4.5f;
            return false;
        }
        wait -= step;
        if (wait > 0f || boss.IsInvulnerable) return false;
        boss.CancelAttack();
        boss.enabled = false;
        return true;
    }

    void Leave()
    {
        scrub = playing = false;
        if (!EditorApplication.isPlaying) return;
        CosmicUltimate ultimate = Find();
        if (ultimate == null) return;
        ultimate.EndPreview();
        if (ultimate.TryGetComponent(out Monster boss)) boss.enabled = true;
    }

    void Cast(bool brief)
    {
        Leave();
        CosmicUltimate ultimate = Find();
        if (ultimate == null) return;
        ultimate.Seen = brief;
        ultimate.GetComponent<Monster>().Unleash();
    }

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        if (!EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox("Bấm Play rồi dùng bảng này. Mọi thứ ở đây chỉ để xem thử, không sửa vào scene.", MessageType.Info);
            if (GUILayout.Button("Play")) EditorApplication.isPlaying = true;
        }
        using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
        {
            safe = EditorGUILayout.ToggleLeft("Người chơi bất tử (chế độ thử an toàn)", safe);
            EditorGUILayout.LabelField("Đánh thật, có sát thương và âm thanh", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Tung bản đầy đủ")) Cast(false);
                if (GUILayout.Button("Tung bản ngắn")) Cast(true);
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Tua từng cảnh, boss đứng yên theo thanh trượt", EditorStyles.boldLabel);
            for (int row = 0; row < CosmicTimeline.Stages.Length; row += 5)
                using (new EditorGUILayout.HorizontalScope())
                    for (int i = row; i < row + 5; i++)
                        if (GUILayout.Button(CosmicTimeline.Stages[i]))
                        {
                            story = CosmicTimeline.StageStarts[i] + 0.35f;
                            scrub = true;
                        }
            EditorGUI.BeginChangeCheck();
            story = EditorGUILayout.Slider("Giây", story, 0f, CosmicTimeline.Length);
            if (EditorGUI.EndChangeCheck()) scrub = true;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(playing ? "Dừng" : "Chạy"))
                {
                    playing = !playing;
                    scrub |= playing;
                }
                speed = EditorGUILayout.Slider(speed, 0.1f, 2f);
            }
            if (GUILayout.Button("Trả sân về như cũ")) Leave();
        }

        CosmicUltimate owner = Find();
        if (owner != null && owner.profile != null)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Thông số (lưu vào CosmicProfile)", EditorStyles.boldLabel);
            Editor.CreateCachedEditor(owner.profile, null, ref sheet);
            sheet.OnInspectorGUI();
            if (owner.Stage != null) EditorGUILayout.LabelField("Mức hình đang chạy", new[] { "Thấp", "Vừa", "Cao" }[owner.Stage.Level]);
        }
        EditorGUILayout.EndScrollView();
    }
}
