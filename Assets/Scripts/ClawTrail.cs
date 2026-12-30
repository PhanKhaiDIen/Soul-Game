using System.Collections.Generic;
using UnityEngine;

// Vệt vuốt là một mặt cong thật nằm trong mặt phẳng của cú vung: mép ngoài đúng đường đầu vuốt đi, bề rộng xoè vào phía vai.
// Dải quay mặt về máy quay (TrailRenderer) bị xoắn và gãy góc mỗi khi vuốt đổi hướng
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class ClawTrail : MonoBehaviour
{
    struct Point { public Vector3 tip, inward; public float born, run; public bool first; }

    const float Life = 0.27f;

    private List<Point>[] strips;
    private bool[] cut;
    private Mesh mesh;
    private Renderer face;
    private readonly List<Vector3> places = new List<Vector3>();
    private readonly List<Vector4> data = new List<Vector4>();      // tuổi 0-1, ngang 0 mép ngoài 1 mép trong, mét dọc vệt, số riêng của vệt
    private readonly List<int> corners = new List<int>();

    public static ClawTrail Create(Material look, int many)
    {
        var trail = new GameObject("Vệt vuốt", typeof(MeshFilter), typeof(MeshRenderer)).AddComponent<ClawTrail>();
        trail.strips = new List<Point>[many];
        for (int i = 0; i < many; i++) trail.strips[i] = new List<Point>();
        trail.cut = new bool[many];
        trail.mesh = new Mesh { name = "Vệt vuốt" };
        trail.mesh.MarkDynamic();
        trail.GetComponent<MeshFilter>().sharedMesh = trail.mesh;
        trail.face = trail.GetComponent<MeshRenderer>();
        trail.face.sharedMaterial = look;
        trail.face.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.face.enabled = false;
        return trail;
    }

    void OnDestroy() => Destroy(mesh);

    // Điểm thêm sau lần cắt bắt đầu một vệt mới, không nối vào vệt cũ
    public void Cut(int strip) => cut[strip] = true;

    public bool Joined(int strip) => !cut[strip] && strips[strip].Count > 0;

    public void Add(int strip, Vector3 tip, Vector3 inward, float born)
    {
        List<Point> points = strips[strip];
        bool first = cut[strip] || points.Count == 0;
        cut[strip] = false;
        points.Add(new Point { tip = tip, inward = inward, born = born, first = first, run = first ? 0f : points[points.Count - 1].run + Vector3.Distance(points[points.Count - 1].tip, tip) });
    }

    public void Draw(Vector3 eye)
    {
        places.Clear();
        data.Clear();
        corners.Clear();
        for (int s = 0; s < strips.Length; s++)
        {
            List<Point> points = strips[s];
            points.RemoveAll(p => Time.time - p.born >= Life);
            float end = 0f, wide = s < 6 ? 0.95f : 1.3f, sign = 1f;
            for (int i = 0; i < points.Count; i++)
            {
                Point p = points[i];
                bool joined = i > 0 && !p.first, next = i + 1 < points.Count && !points[i + 1].first;
                if (!joined)
                {
                    int last = i;
                    while (last + 1 < points.Count && !points[last + 1].first) last++;
                    end = points[last].run;
                }
                Vector3 along = (next ? points[i + 1].tip : p.tip) - (joined ? points[i - 1].tip : p.tip);
                // Cú vung chĩa thẳng vào máy quay thì mặt phẳng chỉ còn một nét, nên nghiêng thêm về phía người xem
                Vector3 side = Vector3.Cross(along, p.tip - eye).normalized;
                if (!joined) sign = Vector3.Dot(side, p.inward) < 0f ? -1f : 1f;
                float width = wide * Mathf.Sqrt(Mathf.Clamp01((end - p.run) / 1.5f) * Mathf.Clamp01(p.run / 1.8f));
                Vector3 across = (p.inward + side * (0.7f * sign)).normalized * width;
                float age = (Time.time - p.born) / Life;
                places.Add(p.tip);
                places.Add(p.tip + across);
                data.Add(new Vector4(age, 0f, p.run, s * 0.173f));
                data.Add(new Vector4(age, 1f, p.run, s * 0.173f));
                if (!joined) continue;
                int k = places.Count - 4;
                corners.Add(k); corners.Add(k + 1); corners.Add(k + 2);
                corners.Add(k + 2); corners.Add(k + 1); corners.Add(k + 3);
            }
        }
        face.enabled = corners.Count > 0;
        mesh.Clear();
        if (corners.Count == 0) return;
        mesh.SetVertices(places);
        mesh.SetUVs(0, data);
        mesh.SetTriangles(corners, 0);
    }
}
