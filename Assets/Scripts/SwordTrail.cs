using System.Collections.Generic;
using UnityEngine;

public sealed class SwordTrail : MonoBehaviour
{
    public Transform bladeBase, bladeTip;
    public Material material;
    public Material flame;              // Lửa cháy theo vệt chém, thay cho vệt thép khi Burn > 0
    public float lifetime = 0.18f;

    const int Capacity = 256, Steps = 8;
    const float SampleTime = 0.003f;
    const int Rows = (Capacity - 1) * Steps + 1;
    struct Pose { public Vector3 root, tip; public double time; public float way; }     // way: mũi kiếm đã đi bao nhiêu mét
    readonly Pose[] history = new Pose[Capacity];
    readonly List<Vector3> points = new List<Vector3>(Rows * 2);
    readonly List<Vector3> uv = new List<Vector3>(Rows * 2);
    readonly List<int> indices = new List<int>((Rows - 1) * 12);
    Mesh mesh;
    Animator anim;
    MaterialPropertyBlock props, fire;
    float burn;
    int head, count;
    bool emitting;
    Vector3 lastPosition;
    Quaternion lastRotation;

    // Hướng mũi kiếm đang lao đi
    public Vector3 Sweep => count > 4 ? (At(0).tip - At(4).tip).normalized : transform.forward;
    public float Power { set => props.SetFloat("_Power", value); }
    // Lửa mạnh cỡ nào, 0 là chỉ có vệt thép
    public float Burn
    {
        set
        {
            burn = value;
            fire.SetFloat("_Heat", value);
            fire.SetFloat("_Power", value);
            if (count == 0) fire.SetFloat("_Seed", Random.value * 9f);     // Nhát sau nối vào vệt cũ thì ngọn lửa cũ không được đổi hình
        }
    }
    // Lưỡi lửa dài gấp mấy lần lưỡi kiếm
    public float Length { get; set; } = 1f;

    public bool Emitting
    {
        get => emitting;
        set
        {
            emitting = value;
            anim.enabled = !value;      // Đang vung thì LateUpdate tự chạy animation
        }
    }

    void Awake()
    {
        mesh = new Mesh { name = "SwordTrail" };
        mesh.MarkDynamic();
        props = new MaterialPropertyBlock();
        fire = new MaterialPropertyBlock();
        anim = GetComponent<Animator>();
    }

    void OnDisable()
    {
        Emitting = false;
        count = 0;
    }
    void OnDestroy() { if (mesh) Destroy(mesh); }

    // Mẫu mới nhất có chỉ số 0.
    Pose At(int i) => history[(head + Mathf.Clamp(i, 0, count - 1)) % Capacity];

    // Đường cong mượt đi từ đúng b (t = 0) tới đúng c (t = 1)
    public static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        return b + 0.5f * t * ((c - a) + t * ((2*a - 5*b + 4*c - d)
            + t * (3*(b - c) + d - a)));
    }

    void Triangle(int a, int b, int c)
    {
        // Đảo thứ tự đỉnh để thấy cả hai mặt.
        indices.Add(a); indices.Add(b); indices.Add(c);
        indices.Add(c); indices.Add(b); indices.Add(a);
    }

    void AddRow(Vector3 root, Vector3 tip, float age, float way)
    {
        int n = points.Count;
        points.Add(root); points.Add(tip);
        uv.Add(new Vector3(age, 0, way)); uv.Add(new Vector3(age, 1, way));
        if (n == 0) return;
        Triangle(n - 2, n - 1, n);
        Triangle(n, n - 1, n + 1);
    }

    // Thân người chỉ được dời một lần mỗi khung hình, nên phải rải đều quãng dời đó cho các mẫu, nếu không mép vệt kiếm bị răng cưa
    Vector3 Between(Transform t, float blend) => Vector3.Lerp(lastPosition, transform.position, blend)
        + Quaternion.Slerp(lastRotation, transform.rotation, blend) * Quaternion.Inverse(transform.rotation) * (t.position - transform.position);

    void Sample(double time, float blend)
    {
        // Lúc khựng hình các mẫu gần như trùng nhau, giữ lại sẽ làm đường cong vọt ra
        if (count > 0 && time - At(0).time < SampleTime * 0.5f) return;
        Vector3 tip = Vector3.LerpUnclamped(Between(bladeBase, blend), Between(bladeTip, blend), Length);
        float way = count > 0 ? At(0).way + Vector3.Distance(At(0).tip, tip) : 0f;
        head = (head + Capacity - 1) % Capacity;
        history[head] = new Pose { root = Between(bladeBase, blend), tip = tip, time = time, way = way };
        count = Mathf.Min(count + 1, Capacity);
    }

    void LateUpdate()
    {
        double now = Time.timeAsDouble;
        // Mũi kiếm đi hơn 1 mét mỗi khung hình, nên chia khung hình thành nhiều bước nhỏ để vệt kiếm không gãy
        int samples = Mathf.Clamp(Mathf.CeilToInt(Time.deltaTime / SampleTime), 1, 16);
        for (int i = samples - 1; emitting && i >= 0; i--)
        {
            anim.Update(Time.deltaTime / samples);
            if (bladeBase && bladeTip) Sample(now - (double)Time.deltaTime * i / samples, 1f - (float)i / samples);
        }
        lastPosition = transform.position;
        lastRotation = transform.rotation;
        if (!bladeBase || !bladeTip || !material || lifetime <= 0)
        {
            count = 0;
            return;
        }
        if (count > 0 && now - At(0).time >= lifetime) count = 0;
        // Giữ một mẫu quá hạn để cắt đuôi đúng vị trí.
        while (count > 2 && now - At(count - 2).time >= lifetime) count--;
        if (count < 2) return;

        points.Clear(); uv.Clear(); indices.Clear();
        Pose first = At(0);
        props.SetFloat("_Head", first.way);
        // Vệt mới ngắn hơn lifetime thì kéo dãn tuổi cho đuôi vẫn tàn hết, nếu không lúc quay chậm nó cụt vuông như tấm bảng
        float newest = Mathf.Clamp01((float)((now - first.time) / lifetime)), oldest = Mathf.Clamp01((float)((now - At(count - 1).time) / lifetime));
        float stretch = oldest > newest ? (1f - newest) / (oldest - newest) : 1f;
        AddRow(first.root, first.tip, newest, first.way);
        for (int i = 0; i < count - 1; i++)
        {
            Pose a = At(i - 1), b = At(i), c = At(i + 1), d = At(i + 2);
            float end = Mathf.Clamp01((float)((lifetime - (now - b.time)) / (b.time - c.time)));
            for (int j = 1; j <= Steps; j++)
            {
                float t = Mathf.Min(j / (float)Steps, end);
                float age = Mathf.Clamp01((float)((now - b.time + t * (b.time - c.time)) / lifetime));
                // Mũi kiếm đi hơn 1 mét mỗi khung hình nên phải quét theo cung tròn quanh chuôi
                Vector3 root = Curve(a.root, b.root, c.root, d.root, t);
                AddRow(root, root + Vector3.Slerp(b.tip - b.root, c.tip - c.root, t), newest + (age - newest) * stretch, Mathf.Lerp(b.way, c.way, t));
                if (t >= end) break;
            }
        }

        // Đỉnh đã ở tọa độ thế giới.
        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(indices, 0, true);
        var rp = new RenderParams(material) { layer = gameObject.layer, worldBounds = mesh.bounds, matProps = props };
        if (burn > 0f && flame)
        {
            rp.material = flame;
            rp.matProps = fire;
        }
        Graphics.RenderMesh(rp, mesh, 0, Matrix4x4.identity);
    }
}
