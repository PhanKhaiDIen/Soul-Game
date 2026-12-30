using UnityEngine;

// Đồng hồ của tuyệt kỹ. Mọi hình ảnh đều tính từ một số giây "truyện" 0-15, nên tua tới lui được
// và lần tung sau chỉ cần chạy đồng hồ nhanh hơn. Các mốc khớp với clip HeavensEnd trong Dragon.moves
public static class CosmicTimeline
{
    public const float Length = 15f;
    public const float Launch = 1.93f, Hover = 3.4f, Pierce = 5.05f, Torn = 6.95f, Mark = 8.6f, Lock = 9.2f, Dive = 9.86f, Impact = 10.55f, Rise = 14f;

    public static readonly string[] Stages =
    {
        "Tĩnh lặng", "Thăng thiên", "Trời sập", "Xé trời", "Vũ trụ", "Long hồn", "Hấp thụ", "Thần rơi", "Diệt thế", "Tàn cuộc"
    };
    public static readonly float[] StageStarts = { 0f, 1.5f, 3.5f, 5f, 6.6f, 7f, 8f, 9.5f, 10.5f, 12.5f };

    // Hai tay kéo giật từng nấc, vết rách mở đúng theo tay. Bảng này trùng với TEAR trong clips.py
    static readonly Vector2[] tear = { new Vector2(5.4f, 0f), new Vector2(5.75f, 0.22f), new Vector2(6f, 0.3f), new Vector2(6.35f, 0.66f), new Vector2(6.55f, 0.72f), new Vector2(Torn, 1f) };
    // Lần tung sau: giây thật -> giây truyện
    static readonly Vector2[] brief =
    {
        new Vector2(0f, 0.5f), new Vector2(0.7f, 1.5f), new Vector2(1.15f, Launch), new Vector2(2.05f, Hover), new Vector2(2.6f, Pierce),
        new Vector2(4f, Torn), new Vector2(4.7f, 8.1f), new Vector2(5.3f, Lock), new Vector2(5.95f, Dive), new Vector2(6.65f, Impact),
        new Vector2(8.3f, 12.5f), new Vector2(10.4f, Length)
    };

    public static float Tear(float story) => Curve(tear, story, true);
    public static float Story(float real, bool isBrief, float duration)
    {
        float scaled = real * Length / Mathf.Max(duration, 0.1f);
        return isBrief ? Curve(brief, scaled, false) : Mathf.Min(scaled, Length);
    }

    static float Curve(Vector2[] keys, float x, bool smooth)
    {
        if (x <= keys[0].x) return keys[0].y;
        for (int i = 1; i < keys.Length; i++)
            if (x < keys[i].x)
            {
                float u = Mathf.InverseLerp(keys[i - 1].x, keys[i].x, x);
                return Mathf.Lerp(keys[i - 1].y, keys[i].y, smooth ? u * u * (3f - 2f * u) : u);
            }
        return keys[keys.Length - 1].y;
    }

    public static float Ramp(float t, float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));
    // Lên rồi xuống: 0 ở from, 1 từ a tới b, về 0 ở to
    public static float Bell(float t, float from, float a, float b, float to) => Ramp(t, from, a) * (1f - Ramp(t, b, to));
    // Loé lên tức thì rồi tắt dần
    public static float Flash(float t, float at, float decay) => t < at ? 0f : Mathf.Exp((at - t) * decay);

    // Chỗ đứng của boss: nhún, vọt lên, treo giữa trời, giáng xuống
    public static Vector3 Path(float t, Vector3 start, Vector3 hover, Vector3 landing)
    {
        if (t < Launch) return start;
        if (t < Dive)
        {
            float u = Mathf.InverseLerp(Launch, Hover, t), climb = 1f - Mathf.Pow(1f - u, 3f);
            Vector3 p = Vector3.Lerp(start, hover, Mathf.SmoothStep(0f, 1f, u));
            p.y = Mathf.Lerp(start.y, hover.y, climb) + Mathf.Sin((t - Hover) * 1.9f) * 0.5f * Ramp(t, Hover, Hover + 1f) * (1f - Ramp(t, 9.4f, Dive)) + 2.2f * Ramp(t, Lock, Dive);
            return p;
        }
        float fall = Mathf.InverseLerp(Dive, Impact, t);
        return Vector3.Lerp(hover + Vector3.up * 2.2f, landing, Mathf.Pow(fall, 2.2f));
    }

    // Bay lên thì thân lớn dần để ở xa vẫn áp đảo, lúc rơi xuống thu về đúng cỡ trước khi nắm đấm chạm sàn
    public static float Grown(float t) => 1f + 0.9f * Bell(t, 2.3f, 3.7f, Dive + 0.05f, Impact - 0.08f);

    public static float Hash(int seed)
    {
        uint n = (uint)seed * 747796405u + 2891336453u;
        n = ((n >> (int)((n >> 28) + 4u)) ^ n) * 277803737u;
        return ((n >> 22) ^ n) / 4294967295f;
    }
}
