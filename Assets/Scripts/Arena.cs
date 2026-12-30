using UnityEngine;

// Sân đấu bị đòn đánh tàn phá: sàn nứt và cháy sém để lại tới hết trận, đá vụn văng thật, cột đổ, bụi bị thổi.
// Mọi thứ lấy từ kho có sẵn, hết chỗ thì dùng lại cái cũ nhất
public class Arena : MonoBehaviour
{
    public static Arena Current { get; private set; }
    public const int Loose = 2;         // Lớp Ignore Raycast: đá vụn không chắn camera, không bị nhầm là mặt sàn

    [Header("Floor")]
    public Renderer floor;
    public Mesh quad;
    public Material[] cracks;
    public Material gouge;
    public int scars = 30;

    [Header("Rubble")]
    public Mesh[] rocks;
    public Material rock;
    public int rubble = 38;

    [Header("Dust")]
    public ParticleSystem dust, grit, sparks;

    class Scarred { public MeshRenderer part; public float born, size, ember, cooling, scorch, spread; public bool busy, crack; }
    private Scarred[] marks;
    private Rigidbody[] stones;
    private RuinColumn[] columns;
    private Collider[] walkers = new Collider[0];
    private MaterialPropertyBlock props;
    private int nextMark, nextStone;
    private float ground;
    private Rect inside;

    static readonly int Ember = Shader.PropertyToID("_Ember"), Scorch = Shader.PropertyToID("_Scorch"), Show = Shader.PropertyToID("_Show"), Grow = Shader.PropertyToID("_Grow"),
        FloorPlace = Shader.PropertyToID("_FloorPlace"), FloorEdge = Shader.PropertyToID("_FloorEdge");

    void Awake()
    {
        Current = this;
        props = new MaterialPropertyBlock();
        columns = GetComponentsInChildren<RuinColumn>();
        Bounds area = floor.bounds;
        ground = area.max.y;
        inside = Rect.MinMaxRect(area.min.x, area.min.z, area.max.x, area.max.z);
        // Tấm Plane có uv chạy ngược chiều x và z
        Vector2 tile = floor.sharedMaterial.mainTextureScale;
        Shader.SetGlobalVector(FloorPlace, new Vector4(-tile.x / area.size.x, -tile.y / area.size.z, tile.x * area.max.x / area.size.x, tile.y * area.max.z / area.size.z));
        Shader.SetGlobalVector(FloorEdge, new Vector4(area.min.x, area.min.z, area.max.x, area.max.z));

        marks = new Scarred[scars];
        for (int i = 0; i < scars; i++)
        {
            var go = new GameObject("Vết sàn " + i);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var part = go.AddComponent<MeshRenderer>();
            part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            part.enabled = false;
            marks[i] = new Scarred { part = part };
        }
        stones = new Rigidbody[rubble];
        for (int i = 0; i < rubble; i++)
        {
            var go = new GameObject("Đá vụn " + i) { layer = Loose };
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = rocks[i % rocks.Length];
            go.AddComponent<MeshRenderer>().sharedMaterial = rock;
            var box = go.AddComponent<BoxCollider>();
            box.size *= 0.78f;
            stones[i] = go.AddComponent<Rigidbody>();
            stones[i].angularDamping = 0.6f;
            stones[i].collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            // Sân đã cũ: một ít đá nằm sẵn từ trước trận đấu
            bool there = i < rubble / 3;
            go.transform.localScale = Vector3.one * Random.Range(0.25f, 0.7f);
            go.transform.SetPositionAndRotation(there ? OnFloor(new Vector3(Random.Range(-24f, 24f), 0.3f, Random.Range(-10f, 34f))) : Vector3.down * 50f, Random.rotation);
            go.SetActive(there);
        }
    }

    void Start()
    {
        walkers = FindObjectsByType<CharacterController>(FindObjectsSortMode.None);
        foreach (var stone in stones) Free(stone.GetComponent<Collider>());
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    Vector3 OnFloor(Vector3 at) => new Vector3(at.x, ground + at.y, at.z);
    bool Outside(Vector3 at) => !inside.Contains(new Vector2(at.x, at.z));

    // Người và trùm đi xuyên qua đá vụn, kẻo kẹt chân giữa lúc né
    public void Free(Collider piece)
    {
        foreach (var walker in walkers) if (walker != null) Physics.IgnoreCollision(piece, walker);
    }

    // ---- Mặt sàn
    // size: bán kính mét. ember: độ nóng ban đầu trong khe. spread: bao nhiêu giây thì nứt ra hết cỡ
    public Transform Scar(Vector3 at, float size, float ember, float scorch = 0f, float spread = 0.09f, float cooling = 5f) =>
        Mark(cracks[Random.Range(0, cracks.Length)], true, at, Quaternion.Euler(90f, Random.Range(0f, 360f), 0f), new Vector2(size, size) * 2f, ember, scorch, spread, cooling);

    public void Gouge(Vector3 a, Vector3 b, float width)
    {
        Vector3 way = Vector3.ProjectOnPlane(b - a, Vector3.up);
        if (way.magnitude < 0.5f) return;
        Mark(gouge, false, (a + b) * 0.5f, Quaternion.LookRotation(Vector3.down, Vector3.Cross(way, Vector3.up)), new Vector2(way.magnitude * 1.15f, width), 0.75f, 0f, 0.05f, 1.6f);
    }

    Transform Mark(Material look, bool crack, Vector3 at, Quaternion turn, Vector2 size, float ember, float scorch, float spread, float cooling)
    {
        if (Outside(at)) return null;
        // Đập lại chỗ đã nứt thì vết mới thay vết cũ, chứ không chồng mười lớp
        int pick = -1;
        for (int i = 0; i < marks.Length && pick < 0; i++)
            if (marks[i].busy && crack && marks[i].crack && marks[i].size <= size.x * 1.15f && Flat(marks[i].part.transform.position - at) < size.x * 0.17f) pick = i;
        if (pick < 0) pick = nextMark = (nextMark + 1) % marks.Length;
        Scarred mark = marks[pick];
        mark.busy = true;
        mark.crack = crack;
        mark.born = Time.time;
        mark.size = size.x;
        mark.ember = ember;
        mark.scorch = scorch;
        mark.spread = Mathf.Max(0.01f, spread);
        mark.cooling = cooling;
        mark.part.sharedMaterial = look;
        mark.part.transform.SetPositionAndRotation(new Vector3(at.x, ground + 0.012f + pick * 0.0006f, at.z), turn);
        mark.part.transform.localScale = new Vector3(size.x, size.y, 1f);
        mark.part.enabled = true;
        Paint(mark);
        return mark.part.transform;
    }

    static float Flat(Vector3 way) => new Vector2(way.x, way.z).magnitude;

    void Paint(Scarred mark)
    {
        float age = Time.time - mark.born;
        props.Clear();
        props.SetFloat(Ember, mark.ember * Mathf.Exp(-age / mark.cooling * 2.2f) * (0.94f + 0.06f * Mathf.Sin(age * 9f)));
        props.SetFloat(Scorch, mark.scorch);
        props.SetFloat(Show, 1f);
        props.SetFloat(Grow, 1.2f * Mathf.Clamp01(age / mark.spread));
        mark.part.SetPropertyBlock(props);
    }

    void LateUpdate()
    {
        // Chỉ vết còn đang lan hoặc còn nóng mới cần vẽ lại
        foreach (var mark in marks)
            if (mark.busy && Time.time - mark.born < mark.spread + mark.cooling * 2f + 0.1f) Paint(mark);
        foreach (var stone in stones)
            if (stone.gameObject.activeSelf && stone.position.y < ground - 8f) stone.gameObject.SetActive(false);
    }

    // ---- Đá
    public void Throw(Vector3 at, int count, float power, float spread = 1.4f)
    {
        if (Outside(at)) return;
        for (int i = 0; i < count; i++)
        {
            Rigidbody stone = stones[nextStone = (nextStone + 1) % stones.Length];
            float turn = Random.value * Mathf.PI * 2f, out01 = Random.value, size = 0.14f + 0.62f * Mathf.Pow(Random.value, 2.6f) * Mathf.Clamp(power, 0.6f, 1.5f);
            Vector3 way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
            stone.gameObject.SetActive(true);
            stone.transform.localScale = Vector3.one * size;
            stone.transform.SetPositionAndRotation(at + way * (spread * (0.3f + out01)) + Vector3.up * (0.3f + size * 0.5f), Random.rotation);
            stone.linearVelocity = (way * Mathf.Lerp(2f, 9f, out01) + Vector3.up * Mathf.Lerp(10f, 4f, out01) * Random.Range(0.6f, 1.15f)) * (Mathf.Sqrt(power) * (1.15f - size * 0.5f));
            stone.angularVelocity = Random.insideUnitSphere * 14f;
        }
    }

    // Mặt sóng quét từ vòng trong ra vòng ngoài: đá nằm trên đường bị hất nảy lên, cột đứng gần thì đổ
    public void Ripple(Vector3 center, float inner, float outer, float power)
    {
        foreach (var stone in stones)
        {
            if (!stone.gameObject.activeSelf) continue;
            Vector3 way = stone.position - center;
            float far = Flat(way);
            if (far < inner || far >= outer || stone.position.y > ground + 1.5f) continue;
            way.y = 0f;
            stone.linearVelocity += way.normalized * (2.6f * power) + Vector3.up * (Random.Range(1.8f, 4f) * power);
            stone.angularVelocity += Random.insideUnitSphere * (6f * power);
        }
        if (power < 0.8f) return;
        foreach (var column in columns)
        {
            float far = Flat(column.transform.position - center);
            if (!column.Broken && far >= inner - 0.8f && far < outer + 0.8f) column.Break(center, power);
        }
    }

    // Vuốt, đuôi hoặc cả thân quét qua đây
    public void Sweep(Vector3 center, float radius, float power)
    {
        foreach (var column in columns)
            if (!column.Broken && Flat(column.transform.position - center) < radius + 0.8f) column.Break(center, power);
    }

    // ---- Bụi
    public void Puff(Vector3 at, Vector3 speed, float size, float life, float solid)
    {
        if (dust == null || Outside(at)) return;
        dust.Emit(new ParticleSystem.EmitParams
        {
            position = at, velocity = speed, startSize = size, startLifetime = life, rotation = Random.Range(0f, 360f),
            startColor = new Color(1f, 1f, 1f, solid)
        }, 1);
    }

    public void Grit(Vector3 at, Vector3 speed, float size)
    {
        if (grit == null || Outside(at)) return;
        grit.Emit(new ParticleSystem.EmitParams { position = at, velocity = speed, startSize = size, startLifetime = Random.Range(0.8f, 1.6f), rotation3D = Random.insideUnitSphere * 360f, applyShapeToPosition = false }, 1);
    }

    public void Spark(Vector3 at, Vector3 speed, float size, float life)
    {
        if (sparks != null) sparks.Emit(new ParticleSystem.EmitParams { position = at, velocity = speed, startSize = size, startLifetime = life }, 1);
    }

    // Vuốt cày trên đá: tia lửa, vụn đá, bụi bật theo hướng cào
    public void Rake(Vector3 at, Vector3 way)
    {
        at.y = ground + 0.08f;
        for (int i = 0; i < 3; i++) Spark(at, way * Random.Range(5f, 13f) + Vector3.up * Random.Range(1f, 6f) + Random.insideUnitSphere * 3f, Random.Range(0.012f, 0.03f), Random.Range(0.2f, 0.6f));
        Grit(at, way * Random.Range(2f, 7f) + Vector3.up * Random.Range(2f, 5f) + Random.insideUnitSphere * 2f, Random.Range(0.05f, 0.14f));
        Puff(at + Vector3.up * 0.4f, way * Random.Range(1.5f, 4f) + Vector3.up * 0.6f, Random.Range(1f, 1.7f), Random.Range(0.7f, 1.3f), 0.36f);
    }

    // Luồng gió ép xuống sàn hoặc tiếng gầm: bụi bị thổi dạt ra
    public void Blow(Vector3 center, float radius, float speed, int count, float solid)
    {
        for (int i = 0; i < count; i++)
        {
            float turn = (i + Random.value) / count * Mathf.PI * 2f;
            Vector3 way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
            Puff(new Vector3(center.x, ground + 0.5f, center.z) + way * (radius * Random.Range(0.7f, 1.1f)), way * (speed * Random.Range(0.6f, 1.1f)) + Vector3.up * 0.5f, Random.Range(1.5f, 2.8f), Random.Range(1f, 1.9f), solid);
        }
    }
}
