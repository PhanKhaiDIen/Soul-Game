using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// Mọi tia sét của tuyệt kỹ nằm chung một lưới, vẽ một lần. Mỗi khung hình gọi Begin, các hàm vẽ, rồi End
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class CosmicLightning : MonoBehaviour
{
    struct Vertex { public Vector3 position; public Vector4 data; }     // data: ngang tia -1..1, dọc tia, độ sáng

    const int Quads = 12000;
    private Mesh mesh;
    private NativeArray<Vertex> vertices;
    private int used;
    private Vector3 eye;
    private readonly Vector3[] path = new Vector3[321];

    public int Used => used;

    void Awake()
    {
        mesh = new Mesh { name = "Sét", bounds = new Bounds(Vector3.zero, Vector3.one * 5000f) };
        mesh.MarkDynamic();
        vertices = new NativeArray<Vertex>(Quads * 4, Allocator.Persistent);
        mesh.SetVertexBufferParams(Quads * 4, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4));
        var indices = new int[Quads * 6];
        for (int i = 0; i < Quads; i++)
        {
            indices[i * 6] = i * 4;
            indices[i * 6 + 1] = indices[i * 6 + 3] = i * 4 + 2;
            indices[i * 6 + 2] = indices[i * 6 + 5] = i * 4 + 1;
            indices[i * 6 + 4] = i * 4 + 3;
        }
        mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt32);
        mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    void OnDestroy()
    {
        if (vertices.IsCreated) vertices.Dispose();
        Destroy(mesh);
    }

    public void Begin(Vector3 camera)
    {
        eye = camera;
        used = 0;
    }

    public void End()
    {
        const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;
        if (used > 0) mesh.SetVertexBufferData(vertices, 0, 0, used * 4, 0, quiet);
        mesh.subMeshCount = 1;
        mesh.SetSubMesh(0, new SubMeshDescriptor(0, used * 6), quiet);
    }

    // Tia sét từ a tới b, bề rộng quầng sáng đi từ wide tới wideEnd mét, forks nhánh con
    public void Bolt(Vector3 a, Vector3 b, float wide, float wideEnd, float power, int forks, int seed, float jag = 0.12f)
    {
        if (power <= 0.01f) return;
        float length = Vector3.Distance(a, b);
        if (length < 0.05f) return;
        // Càng gần mắt đốt càng ngắn: tia sát máy quay mà đốt dài thì trông như que gãy
        float gap = Mathf.Min(Vector3.Distance(eye, b), Vector3.Distance(eye, (a + b) * 0.5f));
        int count = Mathf.Clamp((int)(length * Mathf.Clamp(70f / Mathf.Max(gap, 1f), 0.3f, 9f)), forks > 0 ? 60 : 20, forks > 0 ? 320 : 110);
        Vector3 along = (b - a) / length, x = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized, y = Vector3.Cross(along, x);
        for (int i = 0; i <= count; i++)
        {
            float u = (float)i / count, tame = Mathf.Sqrt(Mathf.Sin(u * Mathf.PI)) * length * jag;
            path[i] = a + along * (length * u) + (x * Wobble(u, seed, count) + y * Wobble(u, seed + 977, count)) * tame;
        }
        Ribbon(count, wide, wideEnd, power);
        if (forks <= 0) return;
        // Chép các gốc nhánh ra trước vì nhánh con dùng lại mảng path
        for (int k = 0; k < forks; k++)
        {
            float u = 0.08f + 0.8f * CosmicTimeline.Hash(seed + k * 31 + 5);
            Vector3 root = Vector3.zero;
            float at = u * count;
            int n = Mathf.Min((int)at, count - 1);
            root = a + along * (length * n / count) + (x * Wobble((float)n / count, seed, count) + y * Wobble((float)n / count, seed + 977, count)) * (Mathf.Sqrt(Mathf.Sin((float)n / count * Mathf.PI)) * length * jag);
            float turn = CosmicTimeline.Hash(seed + k * 53 + 11) * 6.2832f, reach = length * (0.10f + 0.24f * CosmicTimeline.Hash(seed + k * 71 + 3));
            Vector3 way = (along * 1.1f + x * Mathf.Cos(turn) + y * Mathf.Sin(turn)).normalized;
            float size = Mathf.Lerp(wide, wideEnd, u) * 0.5f;
            Bolt(root, root + way * reach, size, size * 0.15f, power * 0.6f, 0, seed + k * 97 + 1, jag * 1.25f);
        }
    }

    // Dòng điện quấn quanh trục a-b
    public void Spiral(Vector3 a, Vector3 b, float radius, float radiusEnd, float turns, float phase, float wide, float power, int seed)
    {
        if (power <= 0.01f) return;
        const int count = 32;
        Vector3 along = (b - a).normalized;
        Vector3 x = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized, y = Vector3.Cross(along, x);
        for (int i = 0; i <= count; i++)
        {
            float u = (float)i / count, angle = phase + u * turns * 6.2832f + 0.9f * Wobble(u, seed + 3, count), r = Mathf.Lerp(radius, radiusEnd, u) * (1f + 0.9f * Wobble(u, seed, count));
            path[i] = Vector3.Lerp(a, b, u + 0.07f * Wobble(u, seed + 7, count) * Mathf.Sin(u * Mathf.PI)) + (x * Mathf.Cos(angle) + y * Mathf.Sin(angle)) * r;
        }
        Ribbon(count, wide, wide, power);
    }

    // Nhiễu gấp khúc nhiều tầng, -1..1
    static float Wobble(float u, int seed, int count)
    {
        float sum = 0f, size = 0.56f;
        for (int k = 0, cells = 4; k < 7 && cells < count; k++, cells = cells * 2 + 3, size *= 0.64f)
        {
            float at = u * cells;
            int cell = (int)at;
            float p = CosmicTimeline.Hash(seed + cell + k * 4096), q = CosmicTimeline.Hash(seed + cell + 1 + k * 4096);
            sum += (p + (q - p) * (at - cell) - 0.5f) * 2f * size;
        }
        return sum;
    }

    void Ribbon(int count, float wide, float wideEnd, float power)
    {
        Vector3 before = Vector3.zero;
        for (int i = 0; i <= count; i++)
        {
            Vector3 way = path[Mathf.Min(i + 1, count)] - path[Mathf.Max(i - 1, 0)];
            float u = (float)i / count;
            // Tia ở xa mà mảnh hơn hai điểm ảnh thì đứt thành nét chấm
            Vector3 side = Vector3.Cross(way, path[i] - eye).normalized * (Mathf.Max(Mathf.Lerp(wide, wideEnd, u), Vector3.Distance(path[i], eye) * 0.026f) * 0.5f);
            if (i > 0)
            {
                if (used >= Quads) return;
                int at = used++ * 4;
                float v = u - 1f / count;
                vertices[at] = new Vertex { position = path[i - 1] - before, data = new Vector4(-1f, v, power) };
                vertices[at + 1] = new Vertex { position = path[i - 1] + before, data = new Vector4(1f, v, power) };
                vertices[at + 2] = new Vertex { position = path[i] - side, data = new Vector4(-1f, u, power) };
                vertices[at + 3] = new Vertex { position = path[i] + side, data = new Vector4(1f, u, power) };
            }
            before = side;
        }
    }
}
