using UnityEngine;
using UnityEngine.Rendering;

// Lột xác sang giai đoạn hai: thân cũ cuộn tròn hoá thành vỏ, nứt theo từng nhịp tim, nổ tung, con thú bay vút lên rồi xoè cánh gầm.
// Monster giữ đồng hồ và chỗ đứng, ở đây là hình và tiếng. Các mốc khớp với clip Cocoon và Rebirth trong clips.py
public class DragonRebirth : MonoBehaviour
{
    public const float Burst = 4.6f, Open = Burst + 1.17f, Roar = Burst + 2.0f, Dive = Burst + 3.78f, Land = Burst + 4.2f, End = Burst + 5.2f;
    public static readonly float[] Beats = { 1.55f, 2.35f, 3f, 3.5f, 3.9f, 4.2f };      // Nhịp tim dồn dần
    public const float Height = 7.5f;

    public Mesh shell;                  // Thân body1 đã cắt rời từng mảnh, cùng bộ xương
    public Material shellCoat, embryoCoat, newbornCoat, rayCoat;

    private Monster boss;
    private MonsterFx fx;
    private DragonVoice voice;
    private SkinnedMeshRenderer old, crust;
    private Material[] oldCoat;
    private SkinnedMeshRenderer[] born;
    private Material[][] bornCoat;
    private Renderer rays;
    private MeshRenderer debris;
    private Mesh pieces;
    private MaterialPropertyBlock props;
    private Transform chest, flesh;
    private Vector3 size;
    private float before, burstAt, glow, swell, nextSpark;
    private Light lamp;                 // Ánh sáng trong trứng hắt xuống sàn, rồi theo thân mới bay lên

    static readonly int Stone = Shader.PropertyToID("_Stone"), Grow = Shader.PropertyToID("_Grow"), Heat = Shader.PropertyToID("_Heat"), Lift = Shader.PropertyToID("_Lift"), BurstId = Shader.PropertyToID("_Burst"),
        FloorId = Shader.PropertyToID("_Floor"), Core = Shader.PropertyToID("_Core"), Fade = Shader.PropertyToID("_Fade"), Cool = Shader.PropertyToID("_Cool");
    const float Remain = 14f;           // Mảnh vỏ nằm lại trên sân bao nhiêu giây

    void Awake()
    {
        boss = GetComponent<Monster>();
        fx = GetComponent<MonsterFx>();
        voice = GetComponent<DragonVoice>();
        props = new MaterialPropertyBlock();
    }

    // ---- Các đường cong, tính thẳng từ số giây nên tua tới lui được
    // Vết nứt lan thêm một đoạn ở mỗi nhịp tim chứ không bò đều
    public static float Cracked(float t)
    {
        float sum = 0f;
        for (int i = 0; i < Beats.Length; i++) sum += Mathf.SmoothStep(0f, 1f, (t - Beats[i] + 0.03f) / 0.16f) * (0.16f + 0.05f * i);
        return sum + 0.02f * Mathf.Clamp01(t - Beats[0]);
    }

    // Lên nhanh rồi chững ở đỉnh, treo giữa trời, giáng xuống
    public static float Up(float t)
    {
        if (t <= Burst + 0.12f) return 0f;
        float rise = 1f - Mathf.Pow(1f - Mathf.Clamp01((t - Burst - 0.12f) / 0.95f), 3f), hang = Mathf.Sin((t - Open) * 2.6f) * 0.35f * Mathf.Clamp01((t - Open) * 2f);
        float fall = Mathf.Clamp01((t - Dive) / (Land - Dive));
        return Height * rise * (1f - Mathf.Pow(fall, 2.2f)) + hang * (1f - Mathf.Clamp01((t - Dive + 0.3f) / 0.3f));
    }

    // Trên trời thân lớn hẳn lên để ở xa vẫn áp đảo, chạm đất thì đã về đúng cỡ
    public static float Grown(float t) => 1f + 0.5f * Mathf.SmoothStep(0f, 1f, (t - Burst - 0.2f) / 0.9f) * (1f - Mathf.SmoothStep(0f, 1f, (t - Dive + 0.1f) / (Land - Dive)));

    bool Passed(float now, float at) => before < at && now >= at;

    public void Begin(Animator body)
    {
        before = 0f;
        chest = System.Array.Find(body.GetComponentsInChildren<Transform>(), b => b.name == "Chest");
        old = body.GetComponentInChildren<SkinnedMeshRenderer>();
        if (shell == null || shellCoat == null || old == null) return;
        oldCoat = old.sharedMaterials;
        crust = new GameObject("Vỏ").AddComponent<SkinnedMeshRenderer>();
        crust.gameObject.layer = old.gameObject.layer;
        crust.transform.SetParent(old.transform.parent, false);
        crust.sharedMesh = shell;
        crust.bones = old.bones;
        crust.rootBone = old.rootBone;
        crust.localBounds = old.localBounds;
        crust.sharedMaterial = shellCoat;
        crust.updateWhenOffscreen = true;
        Paint(crust, 0f);
        // Thân cũ lui vào trong làm phôi sáng, nhìn thấy qua kẽ nứt
        old.sharedMaterial = embryoCoat;
        old.shadowCastingMode = ShadowCastingMode.Off;
        old.enabled = false;            // Chưa nứt thì chưa có gì để thấy, mà gai nhọn mảnh hơn lớp vỏ sẽ chọc ra ngoài
        rays = new GameObject("Tia sáng qua kẽ nứt", typeof(MeshFilter), typeof(MeshRenderer)).GetComponent<Renderer>();
        rays.GetComponent<MeshFilter>().sharedMesh = Fan();
        rays.sharedMaterial = rayCoat;
        rays.shadowCastingMode = ShadowCastingMode.Off;
        rays.enabled = false;
        lamp = new GameObject("Đèn trong trứng").AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(0.42f, 0.68f, 1f);
        lamp.range = 15f;
        lamp.intensity = 0f;
        flesh = body.transform;
        size = flesh.localScale;
        pieces = new Mesh { indexFormat = IndexFormat.UInt32 };
        if (voice != null) voice.Say(voice.pain, 1f, 0.9f, true);
    }

    // Quạt tia sáng toả ra mọi phía từ tâm, tia dưới sàn thì bỏ
    static Mesh Fan()
    {
        const int Count = 34;
        var points = new Vector3[Count * 4];
        var ways = new Vector3[Count * 4];
        var uv = new Vector2[Count * 4];
        var random = new Vector2[Count * 4];
        var tris = new int[Count * 6];
        for (int i = 0; i < Count; i++)
        {
            float y = Mathf.Lerp(-0.12f, 0.98f, CosmicTimeline.Hash(i * 3 + 5)), turn = i * 2.39996f, r = Mathf.Sqrt(1f - y * y);
            for (int k = 0; k < 4; k++)
            {
                int n = i * 4 + k;
                ways[n] = new Vector3(Mathf.Cos(turn) * r, y, Mathf.Sin(turn) * r);
                uv[n] = new Vector2(k % 2 * 2 - 1, k / 2);
                random[n] = new Vector2(CosmicTimeline.Hash(i * 3 + 1), 0.25f + 1.4f * CosmicTimeline.Hash(i * 3 + 2));
            }
            int[] quad = { 0, 1, 2, 2, 1, 3 };
            for (int k = 0; k < 6; k++) tris[i * 6 + k] = i * 4 + quad[k];
        }
        var mesh = new Mesh { vertices = points, normals = ways, uv = uv, uv2 = random, triangles = tris };
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 40f);
        return mesh;
    }

    Vector3 Middle => chest != null ? chest.position - boss.transform.forward * 0.4f + Vector3.down * 0.5f : boss.transform.position + Vector3.up * 2f;

    void Paint(Renderer part, float t)
    {
        float grown = Cracked(t), beat = 0f;
        foreach (float at in Beats) if (t >= at) beat = Mathf.Exp((at - t) * 5f);
        bool hush = t > Burst - 0.22f && t < Burst;                // Nín một nhịp trước khi nổ: ánh sáng dồn hết vào trong rồi mới bung
        glow = Mathf.Clamp01(grown * 3.5f) * (0.85f + 0.15f * grown + 0.7f * beat) * (hush ? 1.7f : 1f);
        swell = 0.045f * beat * Mathf.Clamp01(0.4f + grown);
        part.GetPropertyBlock(props);
        props.SetFloat(Stone, Mathf.Clamp01((t - 0.35f) / 1.15f));
        props.SetFloat(Grow, grown);
        props.SetFloat(Heat, glow);
        props.SetFloat(Lift, 0.05f + 0.16f * Mathf.Clamp01(grown - 0.4f) + 0.10f * beat * grown);
        props.SetFloat(BurstId, -1f);
        props.SetVector(Core, Middle);
        part.SetPropertyBlock(props);
    }

    // t: giây kể từ lúc bắt đầu lột xác
    public void Tick(float t)
    {
        if (crust != null)
        {
            if (Passed(t, Burst - 0.1f)) Bake();       // Làm lúc trứng đang nín yên, để đúng khoảnh khắc nổ không bị khựng
            Paint(crust, t);
            old.enabled = t > Beats[1];
            old.GetPropertyBlock(props);
            props.SetFloat(Heat, 0.35f + glow);
            old.SetPropertyBlock(props);
            rays.enabled = t > Beats[1];
            rays.transform.position = Middle;
            rays.GetPropertyBlock(props);
            props.SetFloat(Heat, Mathf.Clamp01(Cracked(t) - 0.25f) * (0.5f + glow));
            rays.SetPropertyBlock(props);
        }
        for (int i = 0; i < Beats.Length; i++) if (Passed(t, Beats[i])) Beat(i);
        if (t > Beats[2] && t < Burst && fx != null && Time.time >= nextSpark)
        {
            nextSpark = Time.time + Mathf.Lerp(0.22f, 0.05f, (t - Beats[2]) / (Burst - Beats[2]));
            fx.Leak(Middle, 2.2f);
        }
        if (voice != null)
        {
            if (Passed(t, 1.25f)) voice.Say(voice.muffled, 1f, 1f, true);
            if (Passed(t, Burst + 0.2f)) voice.Flap(0.7f);
            if (Passed(t, Open - 0.3f)) voice.Flap(1f);
            if (Passed(t, Roar - 0.12f)) voice.Say(voice.reborn, 1f, 1f, true);
            if (Passed(t, Open + 0.35f) || Passed(t, Roar + 0.45f) || Passed(t, Roar + 1.1f)) voice.Flap(0.6f);
            if (Passed(t, Dive)) BossSound.Current?.Play("swoop", 1f, null, 0.8f);
            if (Passed(t, Land + 0.35f)) voice.Say(voice.snarls[0], 0.9f, 0.85f);
        }
        if (fx != null)
        {
            if (Passed(t, Open)) fx.Unfold(boss.transform.position + Vector3.up * 5f, Height);
            if (Passed(t, Roar + 0.12f)) fx.Quake(1.7f, 1.7f);
            if (t > Roar + 0.12f && t < Roar + 1.4f && Time.time >= nextSpark)
            {
                nextSpark = Time.time + 0.12f;
                Vector3 floor = boss.transform.position + Vector3.down * Up(t);
                if (Arena.Current != null) Arena.Current.Blow(floor, 3f, 13f, 7, 0.34f);
            }
        }
        if (flesh != null) flesh.localScale = size * (crust != null ? 1f + swell : Grown(t));
        if (lamp != null)
        {
            lamp.transform.position = Middle;           // Trong lòng trứng: chỉ hắt ra sàn, không rọi trắng mặt vỏ
            lamp.intensity = t < Burst ? 60f * glow * Mathf.Clamp01(Cracked(t) * 2f) : 90f * Mathf.Exp((Burst - t) * 0.9f);
        }
        before = t;
    }

    // Một nhịp tim: vết nứt chạy thêm một đoạn, vụn vỏ rơi, sàn quanh trứng rạn ra
    void Beat(int i)
    {
        float power = 0.35f + 0.65f * i / (Beats.Length - 1f);
        if (voice != null)
        {
            voice.Hit(voice.heart, 0.75f + 0.25f * power, 1f + 0.05f * i);
            voice.Hit(voice.cracks[Mathf.Min(i * voice.cracks.Length / Beats.Length, voice.cracks.Length - 1)], 0.6f + 0.4f * power, Random.Range(0.92f, 1.08f));
        }
        if (fx != null) fx.Pulse(Middle, power);
    }

    // Chụp lại vỏ ở dáng cuộn, mất chừng 80 mili giây
    void Bake()
    {
        crust.BakeMesh(pieces, true);
        Centers(pieces, crust.transform.localToWorldMatrix);
    }

    // Vỏ nổ. Gọi ngay trước khi đổi sang thân mới, khi thân cũ còn đang ở đúng dáng cuộn
    public void Shatter()
    {
        burstAt = Time.time;
        if (voice != null) voice.Hit(voice.shatter, 1f, 1f);
        if (crust == null) return;
        Vector3 middle = Middle;
        if (pieces.vertexCount == 0) Bake();
        debris = new GameObject("Mảnh vỏ", typeof(MeshFilter), typeof(MeshRenderer)).GetComponent<MeshRenderer>();
        debris.gameObject.layer = Arena.Loose;
        debris.transform.SetPositionAndRotation(crust.transform.position, crust.transform.rotation);
        debris.transform.localScale = crust.transform.lossyScale;
        pieces.bounds = new Bounds(Vector3.zero, Vector3.one * 20f);
        debris.GetComponent<MeshFilter>().sharedMesh = pieces;
        debris.sharedMaterial = shellCoat;
        props.Clear();
        props.SetFloat(Stone, 1f);
        props.SetFloat(Grow, 2f);
        props.SetFloat(Heat, 1.9f);
        props.SetVector(Core, middle);
        props.SetFloat(FloorId, boss.transform.position.y);
        props.SetFloat(BurstId, 0f);
        debris.SetPropertyBlock(props);
        rays.enabled = false;
        Destroy(crust.gameObject);
        crust = null;
        old.enabled = true;
        old.sharedMaterials = oldCoat;
        old.shadowCastingMode = ShadowCastingMode.On;
        flesh.localScale = size;
    }

    // Tâm và cỡ của từng mảnh ở dáng lúc nổ, ghi vào từng đỉnh để shader tự cho mảnh bay
    public static void Centers(Mesh mesh, Matrix4x4 place)
    {
        var plate = new System.Collections.Generic.List<Vector4>();
        mesh.GetUVs(1, plate);
        Vector3[] points = mesh.vertices;
        int many = 0;
        foreach (Vector4 p in plate) many = Mathf.Max(many, (int)p.x + 1);
        var sum = new Vector4[many];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = place.MultiplyPoint3x4(points[i]);
            sum[(int)plate[i].x] += new Vector4(points[i].x, points[i].y, points[i].z, 1f);
        }
        for (int i = 0; i < many; i++) if (sum[i].w > 0f) sum[i] /= sum[i].w;
        var size = new float[many];
        for (int i = 0; i < points.Length; i++) size[(int)plate[i].x] = Mathf.Max(size[(int)plate[i].x], (points[i] - (Vector3)sum[(int)plate[i].x]).magnitude);
        var center = new Vector4[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            int n = (int)plate[i].x;
            center[i] = new Vector4(sum[n].x, sum[n].y, sum[n].z, size[n]);
        }
        mesh.SetUVs(2, center);
    }

    // Thân mới còn đỏ hỏn: phủ thêm một lớp da phôi sáng, nguội dần theo giây
    public void Born(Animator body)
    {
        chest = System.Array.Find(body.GetComponentsInChildren<Transform>(true), b => b.name == "Chest");
        flesh = body.transform;
        size = flesh.localScale;
        if (newbornCoat == null) return;
        born = body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        bornCoat = System.Array.ConvertAll(born, b => b.sharedMaterials);
        foreach (var part in born) part.sharedMaterials = new[] { part.sharedMaterial, newbornCoat };
    }

    void LateUpdate()
    {
        if (burstAt <= 0f) return;
        float age = Time.time - burstAt;
        if (debris != null)
        {
            debris.GetPropertyBlock(props);
            props.SetFloat(BurstId, age);
            props.SetFloat(Fade, Mathf.Clamp01((age - Remain) / 2.5f));
            debris.SetPropertyBlock(props);
            if (age > Remain + 2.6f) Destroy(debris.gameObject);
        }
        if (born == null) return;
        float cool = Mathf.Clamp01((age - 0.9f) / 3.4f);
        foreach (var part in born)
        {
            if (part == null) continue;
            part.GetPropertyBlock(props);
            props.SetFloat(Cool, cool);
            props.SetFloat(Heat, Mathf.Lerp(1.35f, 0.85f, cool));
            part.SetPropertyBlock(props);
        }
        if (cool < 1f) return;
        for (int i = 0; i < born.Length; i++) if (born[i] != null) born[i].sharedMaterials = bornCoat[i];
        born = null;
        if (lamp != null) Destroy(lamp.gameObject);
    }

    void OnDestroy()
    {
        if (debris != null) Destroy(debris.gameObject);
        if (lamp != null) Destroy(lamp.gameObject);
        if (rays != null)
        {
            Destroy(rays.GetComponent<MeshFilter>().sharedMesh);
            Destroy(rays.gameObject);
        }
        if (pieces != null) Destroy(pieces);
    }
}
