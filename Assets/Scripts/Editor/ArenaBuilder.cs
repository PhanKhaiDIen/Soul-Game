using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Curve = UnityEngine.ParticleSystem.MinMaxCurve;
using Mode = UnityEngine.ParticleSystemRenderMode;

// Dựng phần sân có thể bị phá: vật liệu sàn nứt, cột đá xếp khoanh, kho đá vụn và bụi. Chạy lại thì thay sân cũ
public static partial class BossVfxBuilder
{
    const float Drum = 0.95f;

    [MenuItem("Tools/Boss/Build Breakable Arena")]
    public static void BuildArena()
    {
        GameObject plane = GameObject.Find("Plane");
        if (plane == null) throw new System.InvalidOperationException("Không thấy mặt sàn tên Plane trong scene");
        GameObject old = GameObject.Find("Arena");
        if (old != null) Object.DestroyImmediate(old);
        plume = Existing("Dust"); gold = Existing("Gold"); stone = RockCoat();
        rocks = Enumerable.Range(0, 3).Select(Boulder).ToArray();

        var root = new GameObject("Arena");
        var arena = root.AddComponent<Arena>();
        arena.floor = plane.GetComponent<Renderer>();
        arena.quad = Primitive(PrimitiveType.Quad);
        arena.cracks = new[] { Ground("Crack0", "crack0", 0.2f), Ground("Crack1", "crack1", 0.2f) };
        arena.gouge = Ground("Gouge", "gouge", 0.16f);
        arena.rocks = rocks;
        arena.rock = stone;

        arena.dust = Pool(root, Puffs(null, "Bụi", 2f, 1.4f, 340));
        Sized(arena.dust, 1.4f, 2.4f, 1f);
        Drag(arena.dust, 0f, 0f, 1.6f);
        arena.sparks = Pool(root, Sparks(null, 480, 1f, 0.5f));
        var fan = arena.sparks.shape;
        fan.enabled = false;
        arena.grit = Layer(null, "Sỏi", stone, 0.1f, 1.3f, 220, Mode.Mesh);
        var r = arena.grit.GetComponent<ParticleSystemRenderer>();
        r.SetMeshes(rocks);
        r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Tangent, ParticleSystemVertexStream.UV });
        var fall = arena.grit.main;
        fall.startRotation3D = true;
        fall.gravityModifier = 1.6f;
        Bounce(arena.grit, root.transform);
        Pool(root, arena.grit);

        Mesh[] wedges = Enumerable.Range(0, 3).Select(k => Wedge(k)).ToArray();
        var random = new System.Random(7);
        Transform ruins = new GameObject("Ruins").transform;
        ruins.SetParent(root.transform, false);
        const int Count = 12;
        for (int i = 0; i < Count; i++)
        {
            float turn = (i + 0.5f + 0.3f * ((float)random.NextDouble() - 0.5f)) / Count * Mathf.PI * 2f, far = 19f + 6f * (float)random.NextDouble();
            var at = new Vector3(Mathf.Cos(turn) * far, plane.transform.position.y, 11f + Mathf.Sin(turn) * far);
            if (Mathf.Abs(at.x) > 36f || Mathf.Abs(at.z) > 36f) continue;
            int drums = 3 + random.Next(4);
            var go = new GameObject("Cột đá " + i);
            go.transform.SetParent(ruins, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, random.Next(360), 0f));
            go.transform.localScale = Vector3.one * (1f + 0.25f * (float)random.NextDouble());
            go.AddComponent<MeshFilter>().sharedMesh = Stack(drums, wedges);
            go.AddComponent<MeshRenderer>().sharedMaterial = stone;
            var body = go.AddComponent<CapsuleCollider>();
            body.radius = 0.76f;
            body.height = drums * Drum;
            body.center = Vector3.up * (body.height * 0.5f);
            var column = go.AddComponent<RuinColumn>();
            column.wedges = wedges;
            column.rock = stone;
            column.drums = drums;
            column.drumHeight = Drum;
        }
        // Khử răng cưa cho cạnh vảy, sừng và đá
        if (Camera.main != null)
        {
            var view = Camera.main.GetUniversalAdditionalCameraData();
            view.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            view.antialiasingQuality = AntialiasingQuality.High;
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
    }

    static Material Ground(string name, string texture, float deep)
    {
        Material mat = Paint(name, "Ground");
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + texture + ".png"));
        mat.SetTexture("_FloorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "floor.png"));
        mat.SetTexture("_FloorBump", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "floor_normal.png"));
        mat.SetFloat("_Deep", deep);
        return mat;
    }

    // Hệ hạt chỉ phát khi Arena gọi Emit
    static ParticleSystem Pool(GameObject root, ParticleSystem ps)
    {
        ps.transform.SetParent(root.transform, false);
        var main = ps.main;
        main.loop = true;
        main.stopAction = ParticleSystemStopAction.None;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.SetBursts(new ParticleSystem.Burst[0]);
        emission.rateOverTime = 0f;
        return ps;
    }

    // Một phần ba khoanh cột: mặt ngoài có rãnh dọc và mẻ cạnh, hai mặt trong lởm chởm khớp với khối bên cạnh
    static Mesh Wedge(int k)
    {
        const int Arc = 7, Rows = 4, Deep = 3;
        float Rough(float x, float y, float z) => Mathf.PerlinNoise(x * 1.9f + z * 2.3f + 11.3f, y * 2.1f - z * 1.3f + 5.7f) - 0.5f;
        Vector3 Outer(int a, int row)
        {
            float turn = (k * Arc + a) % (3 * Arc) / (3f * Arc) * Mathf.PI * 2f, x = Mathf.Cos(turn), z = Mathf.Sin(turn), y = (float)row / Rows;
            bool rim = row == 0 || row == Rows;
            float radius = 0.76f + 0.09f * Rough(x, y * 2f, z) - (a % 2 == 0 ? 0.028f : 0f) - (rim ? 0.03f + 0.16f * Mathf.Max(0f, Rough(x * 2.7f, y * 9f, z * 2.7f)) : 0f);
            return new Vector3(x * radius, y * Drum, z * radius);
        }
        Vector3 Inner(int a, int step, int row)     // step 0 ở trục, Deep ở mặt ngoài
        {
            Vector3 outer = Outer(a, row), axis = Vector3.up * outer.y;
            if (step == Deep) return outer;
            int side = (k * Arc + a) % (3 * Arc);
            float free = row == 0 || row == Rows || step == 0 ? 0f : 0.34f;
            return Vector3.Lerp(axis, outer, step / (float)Deep) + Vector3.Cross(Vector3.up, outer - axis).normalized * (free * Rough(side * 3.1f, row * 1.7f, step * 2.9f));
        }
        var corners = new List<Vector3>();
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 way)
        {
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), way) < 0f;
            corners.Add(a); corners.Add(flip ? c : b); corners.Add(flip ? b : c);
        }
        for (int row = 0; row < Rows; row++)
        {
            for (int a = 0; a < Arc; a++)
            {
                Vector3 p = Outer(a, row), q = Outer(a + 1, row), s = Outer(a, row + 1), t = Outer(a + 1, row + 1), way = Vector3.ProjectOnPlane(p + q, Vector3.up);
                Face(p, s, q, way);
                Face(q, s, t, way);
            }
            foreach (int a in new[] { 0, Arc })
                for (int step = 0; step < Deep; step++)
                {
                    Vector3 p = Inner(a, step, row), q = Inner(a, step + 1, row), s = Inner(a, step, row + 1), t = Inner(a, step + 1, row + 1), way = Vector3.Cross(Vector3.up, Outer(a, 0)) * (a == 0 ? 1f : -1f);
                    Face(p, s, q, way);
                    Face(q, s, t, way);
                }
        }
        for (int a = 0; a < Arc; a++)
        {
            Face(Vector3.zero, Outer(a, 0), Outer(a + 1, 0), Vector3.down);
            Face(Vector3.up * Drum, Outer(a, Rows), Outer(a + 1, Rows), Vector3.up);
        }
        Mesh mesh = AssetIn("Wedge" + k);
        Flat(mesh, corners);
        return mesh;
    }

    static Mesh AssetIn(string name)
    {
        string path = Folder + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) AssetDatabase.CreateAsset(mesh = new Mesh(), path);
        mesh.Clear();
        return mesh;
    }

    // Cả cột ghép thành một lưới, chỉ khi vỡ mới tách từng khối
    static Mesh Stack(int drums, Mesh[] wedges)
    {
        Mesh mesh = AssetIn("Ruin" + drums);
        mesh.CombineMeshes(Enumerable.Range(0, drums).SelectMany(i => wedges.Select(w => new CombineInstance
            { mesh = w, transform = Matrix4x4.TRS(Vector3.up * (Drum * i), RuinColumn.Turn(i), Vector3.one) })).ToArray(), true, true);
        EditorUtility.SetDirty(mesh);
        return mesh;
    }
}
