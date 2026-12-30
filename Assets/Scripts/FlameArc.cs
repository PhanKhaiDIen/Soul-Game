using System.Collections.Generic;
using UnityEngine;

// Một dải lửa cong: lưỡi liềm của kiếm khí, tường lửa của chấn địa, vầng mặt trời của trảm thiên. Mép trước sắc, lửa tuôn về phía sau
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class FlameArc : MonoBehaviour
{
    public float radius = 2f;
    [Range(20f, 360f)] public float span = 150f;    // 360 là khép kín thành vòng
    public float tail = 1.6f, lift = 0.7f;          // Lửa kéo vào trong và bốc lên bao nhiêu mét
    public int sheets = 2;                          // Nhiều lớp nghiêng khác nhau thì nhìn từ góc nào cũng dày
    public float from = 0.4f, to = 1f;              // Phóng to dần từ cỡ này tới cỡ kia
    public float life = 1f;
    public float heat = 1.2f;
    [Range(0f, 1f)] public float ragged = 0.3f;     // Ngọn lửa chỗ cao chỗ thấp, vòng lửa méo nhẹ thay vì tròn như vẽ bằng compa

    static readonly int Heat = Shader.PropertyToID("_Heat"), Power = Shader.PropertyToID("_Power"), Seed = Shader.PropertyToID("_Seed");

    private MaterialPropertyBlock block;
    private Mesh mesh;
    private float age, seed;

    void Awake()
    {
        seed = Random.value * 9f;
        Show(0f);
    }

    void OnDestroy()
    {
        if (mesh != null) DestroyImmediate(mesh);
    }

    void Update()
    {
        age += Time.deltaTime;
        Show(age);
    }

    public void Show(float at)
    {
        if (mesh == null) GetComponent<MeshFilter>().sharedMesh = mesh = Build();
        block ??= new MaterialPropertyBlock();
        float u = Mathf.Clamp01(at / life), open = 1f - (1f - u) * (1f - u) * (1f - u);
        transform.localScale = Vector3.one * Mathf.Lerp(from, to, open);
        // Cháy bùng ngay, giữ, rồi lửa tự rách từ đuôi lên mép trước
        block.SetFloat(Heat, heat * Mathf.Clamp01(at / 0.05f + 0.3f) * (1f - 0.5f * u));
        block.SetFloat(Power, Mathf.Lerp(1.4f, -3.6f, Mathf.InverseLerp(0.45f, 1f, u)));
        block.SetFloat(Seed, seed);
        var body = GetComponent<MeshRenderer>();
        body.SetPropertyBlock(block);
        body.enabled = u < 1f;
    }

    Mesh Build()
    {
        const int Rows = 9;
        bool ring = span >= 360f;
        int columns = Mathf.CeilToInt(span / 3f);
        var points = new List<Vector3>();
        var uv = new List<Vector3>();
        var triangles = new List<int>();
        for (int s = 0; s < sheets; s++)
        {
            float tilt = sheets > 1 ? Mathf.Lerp(1f, ring ? 0.55f : -0.45f, s / (sheets - 1f)) : 1f;
            for (int c = 0; c <= columns; c++)
            {
                float along = (float)c / columns, angle = (along - 0.5f) * span * Mathf.Deg2Rad;
                float full = ring ? 1f : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(along * Mathf.PI)), 0.7f);      // Hai đầu lưỡi liềm thon nhọn
                Vector3 outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                // Đi vòng trên ảnh nhiễu nên hai đầu của vòng khép kín khớp nhau
                float wild = Mathf.PerlinNoise(outward.x * radius * 0.9f + 20f + s * 7f, outward.z * radius * 0.9f + 20f) * 2f - 1f;
                float reach = radius * (1f + 0.10f * ragged * wild), tall = full * (1f + 1.5f * ragged * wild);
                Vector3 back = ring ? -outward : Vector3.Lerp(-outward, Vector3.back, 0.6f);
                for (int r = 0; r < Rows; r++)
                {
                    float a = r / (Rows - 1f);
                    points.Add(outward * reach + (back * tail * a + Vector3.up * (lift * tilt * (ring ? a : a * a))) * tall);
                    // Vòng khép kín thì số mét phải chẵn chu kỳ ảnh nhiễu để chỗ nối không lộ
                    uv.Add(new Vector3(a, ring ? 0.5f : along, (ring ? along * Mathf.Max(1f, Mathf.Round(radius * 1.4f)) / 0.22f : along * span * Mathf.Deg2Rad * radius) + s * 3.7f));
                    if (c == columns || r == Rows - 1) continue;
                    int i = points.Count - 1;
                    triangles.AddRange(new[] { i, i + 1, i + Rows, i + 1, i + Rows + 1, i + Rows });
                }
            }
        }
        var made = new Mesh { name = "FlameArc", hideFlags = HideFlags.HideAndDontSave };
        made.SetVertices(points);
        made.SetUVs(0, uv);
        made.SetTriangles(triangles, 0);
        made.RecalculateBounds();
        return made;
    }
}
