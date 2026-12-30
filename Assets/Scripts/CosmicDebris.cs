using UnityEngine;
using UnityEngine.Rendering;

// Đá của tuyệt kỹ: bay lên, cuộn theo rồng, văng ra, rơi xuống, và những phiến sàn dựng lên quanh hố.
// Không có GameObject nào, chỗ đứng của từng viên tính thẳng từ giây truyện rồi vẽ theo lô
public class CosmicDebris : MonoBehaviour
{
    public Mesh[] rocks;
    public Mesh[] slabs;
    public Material material;

    const int Max = 260;
    private readonly Matrix4x4[][] lots = new Matrix4x4[6][];
    private readonly int[] counts = new int[6];
    private RenderParams look, flat;
    private Bounds floor;

    public int Drawn { get; private set; }

    void Awake()
    {
        for (int i = 0; i < lots.Length; i++) lots[i] = new Matrix4x4[Max];
        var bounds = new Bounds(Vector3.zero, Vector3.one * 600f);
        look = new RenderParams(material) { worldBounds = bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
        flat = new RenderParams(material) { worldBounds = bounds, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true };
    }

    static float Hash(int n) => CosmicTimeline.Hash(n);
    static Vector3 Around(float turns) => new Vector3(Mathf.Cos(turns * 6.2832f), 0f, Mathf.Sin(turns * 6.2832f));

    void Add(int lot, Vector3 at, Quaternion turn, Vector3 size)
    {
        if (counts[lot] >= Max || size.x < 0.01f) return;
        if (at.y < floor.max.y + 2.5f && (at.x < floor.min.x || at.x > floor.max.x || at.z < floor.min.z || at.z > floor.max.z)) return;   // Không nằm lơ lửng ngoài mép sân
        lots[lot][counts[lot]++] = Matrix4x4.TRS(at, turn, size);
    }

    public void Begin(Bounds ground)
    {
        floor = ground;
        System.Array.Clear(counts, 0, counts.Length);
    }

    public void End()
    {
        Drawn = 0;
        for (int i = 0; i < lots.Length; i++)
        {
            if (counts[i] == 0) continue;
            Drawn += counts[i];
            Graphics.RenderMeshInstanced(i < 3 ? look : flat, i < 3 ? rocks[i] : slabs[i - 3], 0, lots[i], counts[i]);
        }
    }

    // Đá rời quanh boss: run rẩy, nhấc khỏi đất, cuộn quanh rồng rồi rơi trở lại
    public void Loose(float t, float clock, int count, Vector3 start, Vector3 hover, Vector3 landing, float fade)
    {
        for (int i = 0; i < count; i++)
        {
            float a = Hash(i * 7 + 1), b = Hash(i * 7 + 2), c = Hash(i * 7 + 3), d = Hash(i * 7 + 4), size = 0.12f + 0.75f * Mathf.Pow(Hash(i * 7 + 5), 3f);
            float lift = CosmicTimeline.Ramp(t, 0.3f + 0.7f * c, 1.6f), climb = CosmicTimeline.Ramp(t, CosmicTimeline.Launch + 0.3f * c, 2.9f + 1.1f * d), pull = CosmicTimeline.Ramp(t, 7.9f, 9.3f);
            Vector3 p = start + Around(a) * (3f + 13f * b - 1.4f * lift) + Vector3.up * (size * 0.2f + lift * (0.2f + 1.7f * d) + Mathf.Sin(clock * 11f + i) * 0.05f * lift);
            float held = Mathf.Min(t, CosmicTimeline.Dive), turns = a + held * (0.05f + 0.07f * c) + 0.55f * pull * c;
            Vector3 body = CosmicTimeline.Path(held, start, hover, landing);
            Vector3 orbit = body + Around(turns) * Mathf.Lerp(5f + 13f * b, 2.6f + 4f * b, pull) + Vector3.up * ((d - 0.42f) * Mathf.Lerp(17f, 9f, pull));
            p = Vector3.Lerp(p, orbit, climb);
            float spin = Mathf.Min(t, CosmicTimeline.Dive) * (20f + 90f * c) * (0.3f + climb), drop = t - CosmicTimeline.Dive - 0.35f * c;
            if (drop > 0f)
            {
                float land = Mathf.Sqrt(Mathf.Max(0.01f, p.y - start.y) / 15f), fall = Mathf.Min(drop, land);
                p += Around(a + 0.1f) * (fall * (2f + 5f * b));
                p.y = Mathf.Max(start.y + size * 0.15f, p.y - 15f * fall * fall);
                spin += fall * 260f;
            }
            Add(i % 3, p, Quaternion.AngleAxis(spin + a * 360f, new Vector3(b - 0.5f, 0.6f, d - 0.5f).normalized), Vector3.one * (size * fade));
        }
    }

    // Đá văng ra khi nắm đấm chạm đất, nảy một nhịp rồi nằm lại
    public void Burst(float since, int count, Vector3 center, float force, int seed, float fade)
    {
        if (since <= 0f) return;
        for (int i = 0; i < count; i++)
        {
            int n = seed + i * 11;
            float a = Hash(n), b = Hash(n + 1), c = Hash(n + 2), size = (0.14f + 1.15f * Mathf.Pow(Hash(n + 3), 4f)) * Mathf.Lerp(0.6f, 1f, force);
            float u = Mathf.Max(0f, since - 0.10f * c), up = (7f + 15f * b) * force / (0.7f + size * 0.5f), land = up / 11f, bounce = up * 0.028f;
            float run = (3f + 15f * c) * force, far = 1.2f + 2.5f * b + run * Mathf.Min(u, land) + run * 0.3f * Mathf.Clamp(u - land, 0f, bounce);
            float y = u < land ? up * u - 11f * u * u : Mathf.Max(0f, up * 0.3f * (u - land) - 11f * (u - land) * (u - land));
            float spin = Mathf.Min(u, land + bounce) * (180f + 420f * b);
            Add(i % 3, center + Around(a) * far + Vector3.up * (y + size * 0.12f), Quaternion.AngleAxis(spin + c * 360f, new Vector3(b - 0.5f, 0.3f, a - 0.5f).normalized), Vector3.one * (size * fade));
        }
    }

    // Phiến sàn vỡ bật nghiêng thành miệng hố. rise 0..1 dựng lên (vượt quá 1 một nhịp rồi về), settle 0..1 sụt bớt xuống
    public void Crater(float since, float settle, Vector3 center, float scale, int seed, float fade)
    {
        if (since <= 0f) return;
        for (int ring = 0; ring < 3; ring++)
        {
            int count = 9 + ring * 5;
            float u = Mathf.Clamp01((since - ring * 0.06f) / 0.24f), rise = u <= 0f ? 0f : 1f + 2.2f * Mathf.Pow(u - 1f, 3f) + 1.2f * Mathf.Pow(u - 1f, 2f);
            rise *= 1f - 0.5f * settle;
            for (int i = 0; i < count; i++)
            {
                int n = seed + ring * 100 + i * 5;
                float j = Hash(n), k = Hash(n + 1), l = Hash(n + 2);
                if (l < 0.16f) continue;            // Chừa khe hở, miệng hố không đều tăm tắp
                float turn = (i + (j - 0.5f) * 0.7f) / count, radius = (4.6f + ring * 3.1f + (k - 0.5f) * 1.5f) * scale;
                Vector3 way = Around(turn);
                float size = (2.7f - ring * 0.45f) * (0.7f + 0.6f * k) * scale, tilt = (44f - ring * 14f) * (0.6f + 0.7f * l) * rise;
                Quaternion lean = Quaternion.LookRotation(way) * Quaternion.Euler(-tilt, (j - 0.5f) * 40f, (k - 0.5f) * 22f * rise);
                float high = Mathf.Sin(tilt * Mathf.Deg2Rad) * size * 0.34f - size * 0.17f * (1f - Mathf.Clamp01(rise * 3f));
                Add(3 + i % 3, center + way * radius + Vector3.up * (high - 0.10f * size), lean, Vector3.one * (size * fade));
            }
        }
    }
}
