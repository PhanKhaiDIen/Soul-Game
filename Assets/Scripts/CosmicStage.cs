using System.Collections.Generic;
using UnityEngine;
using static CosmicTimeline;

// Một khoảnh khắc của tuyệt kỹ: đủ để dựng lại toàn bộ hình ảnh, dù đang đánh thật hay đang tua thử
public struct CosmicMoment
{
    public float t;                     // Giây truyện
    public float clock;                 // Giây thật, để sét và mây vẫn sống khi giây truyện đứng yên
    public bool again;                  // Lần tung sau: bầu trời vốn đã rách
    public Vector3 start, hover, landing, impact, position;
    public bool marked;                 // Đang hiện vòng báo chỗ giáng xuống
}

// Toàn bộ phần hình của tuyệt kỹ. Không quyết định gì về lối chơi
[DefaultExecutionOrder(200)]
public class CosmicStage : MonoBehaviour
{
    public enum Anchor { Start, Boss, Impact, Player }

    [System.Serializable]
    public class Burst
    {
        public ParticleSystem effect;
        public float from, to;          // Giây truyện. to quá 15 là còn lại tới hết trận
        public Anchor at;
    }

    [Header("Parts")]
    public CosmicSky sky;
    public CosmicLightning bolts;
    public CosmicDebris debris;
    public Renderer takeoffGround, impactGround, oldGround, marker;
    public Renderer orb, corona, trail, column, dome, takeoffDome, warp;
    public Renderer[] cones;
    public Animator spirit, ghost;
    public Renderer[] eyes;
    public Burst[] bursts;

    internal CosmicProfile profile;
    internal bool scrubbing;            // Đang tua thử: hạt cũng phải nhảy theo giây truyện

    private Monster boss;
    private MonsterFx fx;
    private Transform handL, handR, chest, spiritHead;
    private Transform[] tips, wingL, wingR, all;
    private ParticleSystem[] flames;
    private Renderer[] spiritSkins, ghostSkins, bodySkins;
    private CosmicMoment now;
    private bool shown, releasing, hasOld;
    private bool staged;                // Tuyệt kỹ đã diễn, không chỉ mượn trời cho chiêu gọi sét
    private bool calling, turned;
    private float call, called;         // Chiêu gọi sét: trời giông hiện bao nhiêu phần, đã gọi bao nhiêu giây
    private Transform spiritL, spiritR;
    private float scrubbed = -1f;
    private Vector3 oldImpact, floorPoint;
    private float fade, frame, budget, slowFor, auraPower;
    private int level = 2;
    private Bounds floor;
    private MaterialPropertyBlock props;
    private Camera view;
    private struct Hit { public Vector3 at; public float when, size; public int id; }
    private readonly List<Hit> strikes = new List<Hit>();
    private readonly int[] lastFlash = new int[3];

    static readonly int Power = Shader.PropertyToID("_Power"), Life = Shader.PropertyToID("_Life"), Grow = Shader.PropertyToID("_Grow"), Heat = Shader.PropertyToID("_Heat"),
        Scorch = Shader.PropertyToID("_Scorch"), SpiralId = Shader.PropertyToID("_Spiral"), MarkId = Shader.PropertyToID("_Mark"), MarkSize = Shader.PropertyToID("_MarkSize"),
        Pulse = Shader.PropertyToID("_Pulse"), Reveal = Shader.PropertyToID("_Reveal"), White = Shader.PropertyToID("_White"), Emission = Shader.PropertyToID("_EmissionColor"), Clock = Shader.PropertyToID("_CosmicTime"), Melt = Shader.PropertyToID("_Melt"), FloorId = Shader.PropertyToID("_CosmicFloor");

    const float MarkerSpan = 22f, GroundSpan = 30f;

    public bool Active => shown;
    public bool Torn => shown && !releasing && now.t >= CosmicTimeline.Torn;       // Trời đang rách sẵn
    public int Level => level;
    public float Fade => fade;

    void Awake()
    {
        props = new MaterialPropertyBlock();
        spiritSkins = spirit.GetComponentsInChildren<Renderer>(true);
        ghostSkins = ghost.GetComponentsInChildren<Renderer>(true);
        Transform Bone(string name) => System.Array.Find(spirit.GetComponentsInChildren<Transform>(true), b => b.name == name);
        spiritHead = Bone("Head");
        spiritL = Bone("LeftHand");
        spiritR = Bone("RightHand");
        Hide();
    }

    void Bind(Monster owner, MonsterFx effects, Transform body, Bounds ground, float usual)
    {
        frame = usual;
        budget = Mathf.Max(1f / 42f, usual * 1.4f);     // Máy vốn đã chậm thì chỉ hạ khi tuyệt kỹ nặng hơn hẳn lúc đánh thường
        boss = owner;
        fx = effects;
        floor = ground;
        view = Camera.main;
        all = body.GetComponentsInChildren<Transform>();
        handL = Find("LeftHand");
        handR = Find("RightHand");
        chest = Find("Chest");
        tips = new[] { Find("LeftIndex3"), Find("LeftMiddle3"), Find("LeftRing3"), Find("RightIndex3"), Find("RightMiddle3"), Find("RightRing3") };
        var parts = body.GetComponent<DragonParts>();
        wingL = parts != null ? parts.leftWing : new Transform[0];
        wingR = parts != null ? parts.rightWing : new Transform[0];
        bodySkins = body.GetComponentsInChildren<SkinnedMeshRenderer>();
        flames = body.GetComponentsInChildren<ParticleSystem>();
        if (!shown)
        {
            auraPower = fx != null && fx.auraLight != null ? fx.auraLight.intensity : 0f;
            strikes.Clear();
            staged = false;
            fade = 1f;
        }
        if (profile.quality != CosmicQuality.Auto) level = 3 - (int)profile.quality;
    }

    // Mượn trời, sét và rồng linh hồn cho chiêu gọi sét. Trời đang rách sẵn từ tuyệt kỹ thì vết rách xoay ra sau lưng trùm
    public void Summon(Monster owner, MonsterFx effects, Transform body, Bounds ground, Vector3 viewer, Vector3 rift, float usual)
    {
        Bind(owner, effects, body, ground, usual);
        shown = calling = turned = true;
        releasing = false;
        if (call <= 0f) called = 0f;
        sky.Open(fx != null ? fx.sun : null, viewer, rift);
    }

    public void Dismiss() => calling = false;

    public void Open(Monster owner, MonsterFx effects, Transform body, Bounds ground, Vector3 viewer, Vector3 rift, float usual)
    {
        // Hố của lần trước vẫn nằm đó. shortcut: chỉ giữ một hố cũ, muốn nhiều hơn thì đổi thành danh sách
        if (shown && !releasing && now.t >= Impact)
        {
            hasOld = true;
            oldImpact = now.impact;
        }
        Bind(owner, effects, body, ground, usual);
        strikes.Clear();
        shown = staged = true;
        releasing = turned = false;
        fade = 1f;
        sky.Open(fx != null ? fx.sun : null, viewer, rift);
    }

    Transform Find(string name) => System.Array.Find(all, b => b.name == name);

    public void Set(in CosmicMoment moment) => now = moment;

    // Báo trước một tia sét sẽ đánh xuống đúng chỗ cột sáng, sau seconds giây
    public void Strike(Vector3 point, float seconds, float size = 1f) =>
        strikes.Add(new Hit { at = point, when = now.clock + seconds, size = size, id = Mathf.FloorToInt(point.x * 37f + point.z * 91f + now.clock * 13f) & 0xffff });

    // Boss chết hoặc bị cắt ngang: tan dần rồi trả lại bầu trời cũ
    public void Release() => releasing = true;

    void OnDisable()
    {
        if (shown) Finish();
    }

    void Finish()
    {
        shown = hasOld = staged = calling = turned = false;
        call = 0f;
        sky.Restore();
        Hide();
        if (fx != null && fx.auraLight != null) fx.auraLight.intensity = auraPower;
        Glow(1f);
    }

    void Hide()
    {
        foreach (var part in new[] { takeoffGround, impactGround, oldGround, marker, orb, corona, trail, column, dome, takeoffDome, warp }) if (part != null) part.enabled = false;
        foreach (var cone in cones) if (cone != null) cone.enabled = false;
        foreach (var eye in eyes) if (eye != null) eye.enabled = false;
        if (spirit != null) spirit.gameObject.SetActive(false);
        if (ghost != null) ghost.gameObject.SetActive(false);
        foreach (var burst in bursts) if (burst.effect != null) burst.effect.gameObject.SetActive(false);
        bolts.GetComponent<Renderer>().enabled = false;
    }

    void LateUpdate()
    {
        if (!shown || view == null) return;
        if (releasing)
        {
            now.clock += Time.deltaTime;
            fade -= Time.deltaTime / 3.5f;
            if (fade <= 0f)
            {
                Finish();
                return;
            }
        }
        if (calling || call > 0f)
        {
            called += Time.deltaTime;
            call = Mathf.MoveTowards(call, calling && !releasing ? 1f : 0f, Time.deltaTime / (calling ? 1.1f : 2.4f));
            if (!calling && call <= 0f && !staged)
            {
                Finish();
                return;
            }
        }
        Tune();
        Draw();
    }

    // Máy yếu thì hạ dần: bớt lớp nhiễu trên trời, bớt sét, bớt đá
    void Tune()
    {
        if (profile.quality != CosmicQuality.Auto)
        {
            level = 3 - (int)profile.quality;
            return;
        }
        if (scrubbing) return;
        frame = Mathf.Lerp(frame, Time.unscaledDeltaTime, 0.08f);
        slowFor = frame > budget ? slowFor + Time.unscaledDeltaTime : 0f;
        if (slowFor < 1.2f || level == 0) return;
        level--;
        slowFor = 0f;
    }

    void Put(Renderer part, bool on, Vector3 at, Vector3 size, float power, float life = 0f)
    {
        if (part.enabled != on) part.enabled = on;
        if (!on) return;
        part.transform.position = at;
        part.transform.localScale = size;
        props.Clear();
        props.SetFloat(Power, power);
        props.SetFloat(Life, life);
        part.SetPropertyBlock(props);
    }

    void Glow(float amount)
    {
        if (fx == null || bodySkins == null) return;
        foreach (var skin in bodySkins)
        {
            if (skin == null) continue;
            skin.GetPropertyBlock(props);
            props.SetColor(Emission, fx.phaseTwoGlow * amount);
            skin.SetPropertyBlock(props);
        }
    }

    void Draw()
    {
        float t = now.t, clock = now.clock;
        Shader.SetGlobalFloat(Clock, clock);
        Shader.SetGlobalVector(FloorId, new Vector4(floor.min.x, floor.min.z, floor.max.x, floor.max.z));
        Vector3 eye = view.transform.position;
        Heavens(t, clock, eye);
        Ground(t);
        Shapes(t, clock);
        Dragons(t);
        Lightning(t, clock, eye);
        float share = profile.debris * (level == 2 ? 1f : level == 1 ? 0.6f : 0.35f);
        debris.Begin(floor);
        debris.Loose(t, clock, Mathf.RoundToInt(150 * share), now.start, now.hover, now.landing, fade);
        debris.Burst(t - Launch, Mathf.RoundToInt(70 * share), now.start, 0.75f, 5000, fade);
        debris.Crater(t - Launch, Ramp(t, 3.4f, 5.2f) * 1.6f, now.start, 0.55f, 7000, fade);
        debris.Burst(t - Impact, Mathf.RoundToInt(230 * share), now.impact, 1.15f, 9000, fade);
        debris.Crater(t - Impact, Ramp(t, 12.4f, 14.8f), now.impact, 1f, 11000, fade);
        if (hasOld) debris.Crater(10f, 1f, oldImpact, 1f, 11000, fade);
        debris.End();
        Particles(t, clock);
    }

    void Heavens(float t, float clock, Vector3 eye)
    {
        float before = now.again ? 1f : 0f, torn = Tear(t), slit = Mathf.Max(before, Ramp(t, Pierce, 5.4f)), calm = Ramp(t, 11.4f, 14.6f), size = profile.ruptureSize;
        float open = Mathf.Lerp(Mathf.Max(torn, before * profile.residue), profile.residue, calm);
        float hush = Bell(t, 9.15f, 9.4f, 9.6f, 9.95f), hit = Flash(t, Impact, 2.2f), strain = Bell(t, 5.3f, 5.6f, 6.9f, 7.4f);
        var look = new SkyLook
        {
            storm = Mathf.Max(before, Ramp(t, 1.1f, 4f)) * fade,
            eye = Mathf.Max(before * 0.8f, Ramp(t, 3.3f, 4.9f)) * fade,
            wide = (0.022f * slit + 0.66f * open) * size * fade,
            tall = (0.30f * slit + 0.50f * Mathf.Pow(open, 0.6f)) * size * Mathf.Lerp(0.4f, 1f, fade),
            hot = (0.75f + 0.65f * strain + 0.9f * hit - 0.25f * calm) * (1f - 0.5f * hush),
            crack = Mathf.Max(before * 1.15f, Ramp(t, 4.1f, 6.9f) * 2f - 0.85f * calm) * fade,
            cosmos = profile.cosmos * (1f - 0.62f * hush + 0.5f * hit),
            shafts = (Ramp(t, 3.6f, 5f) * 0.45f + open * 0.55f) * fade,
            dim = Mathf.Max(before * 0.7f, 0.62f * Ramp(t, 0.1f, 1.5f) + 0.38f * Ramp(t, 3f, 4.6f)) * (1f - 0.35f * calm) * fade,
            bare = Ramp(t, 6.45f, 8.2f) * (1f - Ramp(t, 12.9f, 14.9f)) * fade,
            back = Mathf.Max(torn, before * 0.5f) * (1f - 0.45f * calm) * (1f - 0.6f * hush) * fade
        };
        float gale = Mathf.SmoothStep(0f, 1f, call) * fade, struck = 0f;
        if (gale > 0f)
        {
            foreach (Hit strike in strikes) struck = Mathf.Max(struck, Flash(clock, strike.when, 6f) * Mathf.Min(strike.size, 1.6f));
            look.call = gale;
            look.called = called;
            look.storm = Mathf.Max(look.storm, gale);
            look.dim = Mathf.Max(look.dim, 0.8f * gale);
            look.back = Mathf.Max(look.back, 0.55f * gale);
            look.glare = struck * gale;
            look.crack *= 1f - gale;
        }
        if (calling && called > 1.4f) sky.Follow(boss.transform.position - eye);
        sky.Turn(turned ? Ramp(called, 0f, 1.4f) : Ramp(t, 1.5f, Pierce));
        sky.Show(look, eye, level);

        for (int i = 0; i < 3; i++)
        {
            float beat = clock * (0.55f + 0.17f * i) * (gale > 0f ? 2.6f : 1f) + i * 0.37f;
            int id = Mathf.FloorToInt(beat);
            float life = beat - id, chance = Hash(id * 5 + i * 977), angle = Hash(id * 5 + i * 977 + 1) * 6.2832f, far = 0.5f + 0.9f * Hash(id * 5 + i * 977 + 2);
            float power = chance < 0.3f ? 0f : (Mathf.Exp(-life * 9f) + 0.7f * Flash(life, 0.16f, 11f)) * chance;
            sky.Flash(i, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.7f) * far, 0.22f + 0.3f * chance, power * 1.5f * profile.lightning * look.storm * (1f - 0.7f * look.bare) * (1f + 0.5f * gale) + hit * 0.7f + struck * gale * 0.45f);
            if (id != lastFlash[i] && power > 0.5f && look.storm > 0.4f && !scrubbing) BossSound.Current?.Play("far", 0.9f * chance, null, 0.8f + 0.3f * chance, 0.4f);
            lastFlash[i] = id;
        }
    }

    void Ground(float t)
    {
        Crack(takeoffGround, t > 0.25f, now.start, 15f, t < Launch ? 0.16f * Ramp(t, 0.3f, 1.7f) : Mathf.Lerp(0.16f, 1f, 1f - Mathf.Exp((Launch - t) * 9f)),
            t < Launch ? 1.3f : 0.22f + 1.7f * Flash(t, Launch, 0.75f), Ramp(t, Launch, Launch + 0.2f) * 0.8f, 0f, t < Launch ? -1f : (t - Launch) * 1.6f);
        float since = t - Impact, beat = since < 1f ? since * 1.25f : since < 2.6f ? Mathf.Repeat(since, 0.75f) * 1.6f : -1f;
        Crack(impactGround, since > 0f, now.impact, GroundSpan, 1f - Mathf.Exp(-since * 7f), 0.55f + 2f * Mathf.Exp(-Mathf.Max(0f, since) * 0.8f), Ramp(since, 0f, 0.2f),
            Bell(since, 0f, 0.25f, 1.6f, 4f) * 1.3f, since > 0f ? beat : -1f);
        Crack(oldGround, hasOld, oldImpact, GroundSpan, 1f, 0.45f, 1f, 0f, -1f);

        bool on = now.marked;
        if (marker.enabled != on) marker.enabled = on;
        if (!on) return;
        marker.transform.position = now.impact + Vector3.up * 0.05f;
        marker.transform.localScale = Vector3.one * (MarkerSpan * 2f);
        props.Clear();
        props.SetFloat(Grow, 0f);
        props.SetFloat(MarkId, Mathf.Max(0.02f, Mathf.InverseLerp(Mark, Impact, t)));
        props.SetFloat(MarkSize, profile.impactRadius / MarkerSpan);
        marker.SetPropertyBlock(props);
    }

    void Crack(Renderer part, bool on, Vector3 at, float span, float grow, float heat, float scorch, float spiral, float pulse)
    {
        if (part.enabled != on) part.enabled = on;
        if (!on) return;
        part.transform.position = at + Vector3.up * (part == impactGround ? 0.04f : part == oldGround ? 0.03f : 0.02f);
        part.transform.localScale = Vector3.one * (span * 2f);
        props.Clear();
        props.SetFloat(Grow, grow * fade);
        props.SetFloat(Heat, heat * fade);
        props.SetFloat(Scorch, scorch * fade);
        props.SetFloat(SpiralId, spiral);
        props.SetFloat(Pulse, pulse);
        part.SetPropertyBlock(props);
    }

    void Shapes(float t, float clock)
    {
        float gather = Ramp(t, 8f, 9.4f), hush = Bell(t, 9.15f, 9.35f, 9.55f, 9.8f), beat = 0.5f + 0.5f * Mathf.Sin(clock * (5f + 9f * gather));
        Vector3 body = now.position + Vector3.up * 4.6f, hand = handR != null ? handR.position : body;

        // Quả cầu năng lượng trong tay phải: càng dồn càng nhỏ, càng chói
        float holding = Bell(t, 8.7f, 9.35f, Impact, Impact + 0.12f);
        Put(orb, holding > 0.01f, hand, Vector3.one * ((3f + 3.4f * holding + 0.6f * beat + 5f * Ramp(t, Dive, Impact)) * fade), holding * (1.1f + 0.7f * beat + 1.6f * hush) * fade);
        // Hào quang quanh thân co giãn lúc hút sấm
        float halo = Bell(t, 7.9f, 8.6f, 9.2f, 9.5f);
        Put(corona, halo > 0.01f, body, Vector3.one * (19f + 7f * beat), halo * 0.42f * fade);

        // Đuôi sao băng và vòng ngưng tụ lúc rơi
        bool falling = t > Dive && t < Impact + 0.35f;
        Vector3 before = Path(Mathf.Min(t, Impact) - 0.05f, now.start, now.hover, now.landing), way = (Path(Mathf.Min(t, Impact), now.start, now.hover, now.landing) - before).normalized;
        float speed = Ramp(t, Dive + 0.05f, Impact - 0.1f);
        trail.transform.rotation = way == Vector3.zero ? Quaternion.identity : Quaternion.FromToRotation(Vector3.up, -way);
        Put(trail, falling, body + way * 4.5f, new Vector3(3.6f, 8f + 40f * speed, 3.6f), 0.8f * (0.2f + speed) * (1f - Ramp(t, Impact, Impact + 0.35f)) * fade);
        for (int i = 0; i < cones.Length; i++)
        {
            float at = Dive + 0.33f + 0.11f * i, life = (t - at) / 0.55f;
            cones[i].transform.rotation = Quaternion.FromToRotation(Vector3.up, -(now.landing - now.hover).normalized);
            Put(cones[i], life > 0f && life < 1f, Path(at, now.start, now.hover, now.landing) + Vector3.up * 4f, Vector3.one * (3.5f + 13f * Mathf.Sqrt(Mathf.Clamp01(life))), 1.6f * fade, Mathf.Clamp01(life));
        }

        // Cột sét trời nối vết rách với nắm đấm
        float pillar = (0.84f * Flash(t, Impact - 0.03f, 9f) + 0.16f * Flash(t, Impact - 0.03f, 1.6f)) * (1f - Ramp(t, 11.5f, 12.2f));
        Vector3 top = now.impact + Vector3.up * 200f + Vector3.ProjectOnPlane(sky.Center - now.impact, Vector3.up).normalized * 45f;
        column.transform.rotation = Quaternion.FromToRotation(Vector3.up, top - now.impact);
        Put(column, pillar > 0.01f, now.impact, new Vector3(0.7f + 2.7f * pillar, 200f, 0.7f + 2.7f * pillar), pillar * (1f + 0.4f * beat) * fade);

        // Vỏ áp lực bung ra: cất cánh nhỏ, va chạm lớn
        float a = (t - Launch) / 0.75f, b = (t - Impact - 0.05f) / 1.25f;
        Put(takeoffDome, a > 0f && a < 1f, now.start, Vector3.one * (2f + 34f * Mathf.Pow(Mathf.Clamp01(a), 0.5f)), 0.55f, Mathf.Clamp01(a));
        Put(dome, b > 0f && b < 1f, now.impact, Vector3.one * (4f + 92f * Mathf.Pow(Mathf.Clamp01(b), 0.55f)), 0.3f, Mathf.Clamp01(b));

        // Không khí méo theo sóng nén lúc cất cánh và lúc nổ. Không dùng giữa trời: lớp méo chỉ thấy vật đặc nên sẽ xoá mất rồng linh hồn
        bool wave = b > 0f && b < 0.8f, bend = level > 0 && (wave || a > 0f && a < 1f);
        float wide = wave ? 4f + 84f * Mathf.Pow(b, 0.55f) : 2f + 30f * Mathf.Sqrt(Mathf.Clamp01(a));
        Put(warp, bend, wave ? now.impact : now.start, Vector3.one * wide, wave ? 0.10f * (1f - b) : 0.07f * (1f - Mathf.Clamp01(a)));

        // Trước khi bùng nổ, lửa trên thân cũng đứng yên
        float still = 1f - 0.96f * Bell(t, 0.5f, 0.8f, 1.35f, 1.6f);
        foreach (var flame in flames)
        {
            if (flame == null) continue;
            var main = flame.main;
            main.simulationSpeed = still;
        }

        // Mắt, vết nứt trên thân và đèn ngực
        float charge = 0.55f * Ramp(t, 0.4f, 1.5f) + gather * (0.9f + 0.8f * beat) + 0.5f * Bell(t, 5.2f, 5.6f, 6.9f, 7.6f);
        charge *= 1f - Ramp(t, 11f, 14f);
        // Trên trời boss phải là một bóng đen ngược sáng, chỉ khe nứt trên giáp rực lên theo nhịp nạp
        Glow(Mathf.Lerp(1f, 0.05f + 0.6f * charge, Bell(t, 1.9f, 3.2f, 13.6f, Length) * fade));
        if (fx != null && fx.auraLight != null) fx.auraLight.intensity = auraPower * (Mathf.Lerp(1f, 0.08f + 0.8f * charge, Bell(t, 1.9f, 3.2f, 13.6f, Length) * fade) + 14f * Flash(t, Impact, 3.5f) * fade);
    }

    // Rồng linh hồn ở rất xa phía sau vết rách, và một bóng ma đuổi theo boss lúc rơi
    void Dragons(float t)
    {
        float seen = Ramp(t, 6.7f, 8.1f) * (1f - Ramp(t, 12.2f, 14.4f)) * fade, white = 0f, clock = now.clock;
        float near = Mathf.Lerp(265f, 182f, Ramp(t, 6.7f, 8.9f)) - 34f * Ramp(t, 9.5f, 10.6f) + 90f * Ramp(t, 12f, 14.5f);
        float lift = Mathf.Lerp(32f, 49f, Ramp(t, 6.7f, 8.4f)) - 7f * Ramp(t, 9.6f, 10.6f) - 10f * Ramp(t, 12f, 14.5f);
        float power = 1f + 0.5f * Bell(t, 8f, 8.6f, 9.1f, 9.4f) + 0.9f * Bell(t, 9.6f, 9.9f, 10.8f, 11.8f);
        float gaze = Ramp(t, 7.35f, 8f) + 1.6f * Bell(t, 9.6f, 9.9f, 10.8f, 11.6f);
        if (call > 0f && seen < 0.01f)
        {
            // Rồng trắng của chiêu gọi sét: trồi lên khỏi mây, gầm một tiếng rồi cúi nhìn xuống sân, loé lên theo từng tia sét
            float roar = Bell(called, 1.6f, 1.85f, 2.7f, 3.2f), bright = 0f;
            foreach (Hit strike in strikes) bright = Mathf.Max(bright, Flash(clock, strike.when, 5f));
            seen = Ramp(called, 0.25f, 1.3f) * Mathf.SmoothStep(0f, 1f, call) * fade;
            white = 1f;
            near = Mathf.Lerp(250f, 190f, Ramp(called, 0f, 1.9f)) - 12f * roar;
            lift = Mathf.Lerp(8f, 16.5f, Ramp(called, 0.2f, 1.5f));
            power = 1.2f + 0.15f * roar + 0.5f * bright;
            gaze = Ramp(called, 1.1f, 1.7f) * (0.35f + 0.35f * roar + 0.2f * bright);
        }
        bool on = seen > 0.01f;
        if (spirit.gameObject.activeSelf != on) spirit.gameObject.SetActive(on);
        if (on)
        {
            // Đặt theo góc ngước của cái đầu: phải nhô hẳn lên trên boss, vì boss luôn che phần ngực nó
            float Tall = white > 0f ? 205f : 185f;
            Vector3 from = sky.Viewer, way = Vector3.ProjectOnPlane(sky.Center - from, Vector3.up).normalized;
            spirit.transform.SetPositionAndRotation(from + way * near + Vector3.up * (near * Mathf.Tan(lift * Mathf.Deg2Rad) - Tall * 0.9f), Quaternion.LookRotation(-way));
            spirit.transform.localScale = Vector3.one * Tall;
            // Nửa sau của clip Loom nối được vào chính nó, chiêu dài mấy cũng không đứng hình
            if (white > 0f) Pose(spirit, "Loom", (called < 8.5f ? called : 5.5f + Mathf.Repeat(called - 5.5f, 3f)) / 9f * Length);
            else Pose(spirit, "Spirit", t);
            Tint(spiritSkins, 0.42f, seen, power, white);
        }
        // Mắt mở từ từ rồi rực lên lúc gầm
        gaze *= seen;
        for (int i = 0; i < eyes.Length; i++)
            Put(eyes[i], on && gaze > 0.01f, spiritHead.TransformPoint(new Vector3(i == 0 ? -0.031f : 0.031f, 0.045f, 0.094f)), Vector3.one * (17f + 8f * gaze), gaze * 1.3f);
        bool chasing = t > Dive + 0.08f && t < Impact + 0.10f;
        if (ghost.gameObject.activeSelf != chasing) ghost.gameObject.SetActive(chasing);
        if (!chasing) return;
        ghost.transform.SetPositionAndRotation(Path(t - 0.10f, now.start, now.hover, now.landing), boss.transform.rotation);
        ghost.transform.localScale = Vector3.one * (8.3f * Grown(t - 0.1f));
        Pose(ghost, "HeavensEnd", t - 0.10f);
        Tint(ghostSkins, -0.4f, 0.85f * fade, 1.6f);
    }

    static void Pose(Animator body, string clip, float t)
    {
        body.speed = 0f;
        body.Play(clip, 0, Mathf.Clamp(t / Length, 0f, 0.9999f));
    }

    void Tint(Renderer[] skins, float melt, float reveal, float power, float white = 0f)
    {
        props.Clear();
        props.SetFloat(White, white);
        props.SetFloat(Melt, melt);
        props.SetFloat(Reveal, reveal);
        props.SetFloat(Power, power);
        foreach (var skin in skins) skin.SetPropertyBlock(props);
    }

    static int Slot(float clock, float rate, int id) => Mathf.FloorToInt(clock * rate + id * 0.618f) * 197 + id * 7919;

    void Lightning(float t, float clock, Vector3 eye)
    {
        var line = bolts.GetComponent<Renderer>();
        if (!line.enabled) line.enabled = true;
        bolts.Begin(eye);
        float power = profile.lightning * fade, many = level == 2 ? 1f : level == 1 ? 0.65f : 0.4f;
        if (power > 0.01f && handL != null)
        {
            Vector3 left = handL.position, right = handR.position, heart = chest.position, body = now.position + Vector3.up * 4f;
            // Điện chạy dọc xương cánh
            float wings = Mathf.Max(Bell(t, 1.2f, 1.9f, 3.2f, 3.9f), Bell(t, 7.8f, 8.4f, 9.5f, 9.9f), 0.35f * Bell(t, 3.4f, 4f, 9f, 9.9f));
            for (int i = 0; i < 12 * many && wings > 0.02f; i++)
            {
                var wing = i % 2 == 0 ? wingL : wingR;
                if (wing.Length == 0) break;
                int seed = Slot(clock, 11f, i);
                Transform tip = wing[1 + (int)(Hash(seed) * (wing.Length - 1.01f))];
                bolts.Bolt(i % 4 < 2 ? wing[0].position : wing[Mathf.Min(3, wing.Length - 1)].position, tip.position, 0.7f, 0.3f, wings * power * (0.4f + 0.7f * Hash(seed + 1)), 2, seed, 0.10f);
            }
            // Sét từ mặt đất đuổi theo lúc cất cánh
            float launch = Bell(t, Launch, 2.1f, 3f, 3.9f);
            for (int i = 0; i < 3 && launch > 0.02f; i++)
                bolts.Bolt(Vector3.Lerp(now.start + Quaternion.Euler(0f, i * 120f + 50f * Hash(Slot(clock, 5f, i)), 0f) * Vector3.forward * 6f, body, 0.85f * Ramp(t, 2.3f, 3.5f)), body, 1.5f, 1f, launch * power * (0.35f + 0.8f * Hash(Slot(clock, 16f, i + 9))), 4, Slot(clock, 12f, i), 0.09f);
            // Sét khổng lồ rạch ngang trời
            float storm = Mathf.Max(Bell(t, 3.1f, 3.8f, 7f, 8f), 0.75f * Bell(t, 10.4f, 10.6f, 12f, 13f), t > 12.5f || now.again ? 0.4f : 0f);
            for (int i = 0; i < 6 && storm > 0.02f; i++)
            {
                float beat = clock * 0.85f + i * 0.31f;
                int id = Mathf.FloorToInt(beat) * 31 + i * 613;
                float life = beat - Mathf.Floor(beat);
                if (life > 0.34f || Hash(id) > storm) continue;
                float turn = Hash(id + 1) * 6.2832f, flicker = Hash(Mathf.FloorToInt(clock * 24f) + id) > 0.25f ? 1f : 0.35f;
                Vector2 a = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn) * 0.6f + 0.15f) * (0.45f + 0.4f * Hash(id + 2)), b = a * (1.7f + 0.8f * Hash(id + 3)) + new Vector2(0f, -0.25f);
                bolts.Bolt(sky.Point(a, eye, 330f), sky.Point(b, eye, 330f), 13f, 5f, flicker * power * (1f - life * 2.4f) * 1.1f, (int)(7 * many) + 2, id, 0.15f);
            }
            // Đầu vuốt chọc thủng không gian, sét nối tay với hai mép rách
            float claw = Bell(t, 4.95f, 5.2f, 6.9f, 7.4f), torn = Tear(t);
            if (claw > 0.02f)
            {
                for (int i = 0; i < tips.Length; i++)
                {
                    int seed = Slot(clock, 13f, i + 40);
                    Vector3 out1 = Quaternion.AngleAxis(Hash(seed) * 360f, eye - tips[i].position) * Vector3.up;
                    bolts.Bolt(tips[i].position, tips[i].position + out1 * (1f + 1.6f * Hash(seed + 1)), 0.55f, 0.1f, claw * power, 1, seed, 0.2f);
                }
                for (int i = 0; i < 6 * many; i++)
                {
                    int seed = Slot(clock, 10f, i + 60);
                    bool l = i % 2 == 0;        // Boss quay mặt về người chơi nên tay trái nằm bên phải màn hình
                    var edge = new Vector2((l ? 1f : -1f) * (0.03f + 0.62f * torn) * profile.ruptureSize, (Hash(seed) - 0.4f) * 0.7f * (0.3f + torn));
                    bolts.Bolt(l ? left : right, sky.Point(edge, eye, 230f), 0.8f, 7f, claw * power * (0.35f + 0.5f * Hash(seed + 1)), 3, seed, 0.08f);
                }
            }
            // Sấm từ vũ trụ đổ vào thân: năm luồng chính, nhiều nhánh phụ
            float drink = Bell(t, 7.8f, 8.3f, 9.25f, 9.5f);
            if (drink > 0.02f)
            {
                Vector3 tipL = wingL.Length > 3 ? wingL[3].position : left, tipR = wingR.Length > 3 ? wingR[3].position : right;
                for (int i = 0; i < 5 + 9 * many; i++)
                {
                    bool main = i < 5;
                    int seed = Slot(clock, main ? 8f : 12f, i + 100);
                    Vector3 end = (i % 5) == 0 ? heart : (i % 5) == 1 ? left : (i % 5) == 2 ? right : (i % 5) == 3 ? tipL : tipR;
                    var from = new Vector2((Hash(i * 17 + 3) - 0.5f) * 0.9f, 0.05f + 0.5f * Hash(i * 17 + 4)) * profile.ruptureSize;
                    bolts.Bolt(sky.Point(from, eye, 200f), end, main ? 9f : 3.5f, main ? 1.6f : 0.5f, drink * power * (main ? 0.95f : 0.45f) * (0.6f + 0.6f * Hash(seed)), main ? 5 : 1, seed, 0.10f);
                }
                for (int i = 0; i < 4; i++) bolts.Bolt(i % 2 == 0 ? left : right, i < 2 ? heart : i == 2 ? right : left, 0.9f, 0.7f, drink * power * 0.8f, 2, Slot(clock, 14f, i + 160), 0.14f);
            }
            // Tia lửa nhỏ quanh nắm tay, lúc im lặng thì tắt gần hết
            float fist = Bell(t, 8.8f, 9.3f, 10.5f, 10.7f) * (1f - 0.8f * Bell(t, 9.3f, 9.42f, 9.6f, 9.8f));
            for (int i = 0; i < 8 * many && fist > 0.02f; i++)
            {
                int seed = Slot(clock, 16f, i + 200);
                var away = new Vector3(Hash(seed) - 0.5f, Hash(seed + 1) - 0.5f, Hash(seed + 2) - 0.5f).normalized;
                bolts.Bolt(right, right + away * (1.2f + 2.2f * Hash(seed + 3)), 0.6f, 0.1f, fist * power, 1, seed, 0.2f);
            }
            // Lúc rơi: sét vẫn nối về vết rách, xoắn quanh đuôi sao băng
            float fall = Bell(t, Dive, Dive + 0.15f, Impact, Impact + 0.1f);
            if (fall > 0.02f)
            {
                for (int i = 0; i < 3; i++) bolts.Bolt(sky.Point(new Vector2((i - 1) * 0.2f, 0.15f), eye, 200f), heart, 7f, 1.4f, fall * power * 0.8f, 4, Slot(clock, 14f, i + 230), 0.05f);
                for (int i = 0; i < 2; i++) bolts.Bolt(body, now.hover + new Vector3(i * 9f - 4.5f, 6f, 0f), 1.4f, 1.8f, fall * power, 3, Slot(clock, 12f, i + 240), 0.08f);
            }
            // Va chạm: trụ sét trời, sét bò toé ra khắp sân, sét phụ đánh lẻ
            float hit = Flash(t, Impact - 0.02f, 1.5f) * (1f - Ramp(t, 11.6f, 12.3f));
            if (hit > 0.03f)
            {
                for (int i = 0; i < 4; i++) bolts.Bolt(now.impact + new Vector3((i - 1.5f) * 22f, 170f, 0f) + Vector3.ProjectOnPlane(sky.Center - now.impact, Vector3.up).normalized * 60f, now.impact, 6.5f * (0.35f + 0.65f * hit), 2.4f * (0.35f + 0.65f * hit), hit * power * 1.2f, (int)(6 * many) + 1, Slot(clock, 15f, i + 260), 0.05f);
                for (int i = 0; i < 14 * many + 3; i++)
                {
                    int seed = Slot(clock, 9f, i + 280);
                    Vector3 way = Quaternion.Euler(0f, i * 137.5f + 40f * Hash(seed), 0f) * Vector3.forward, from = now.impact + way * (1f + 3f * Hash(seed + 1)) + Vector3.up * 0.3f;
                    bolts.Bolt(from, from + way * (5f + 17f * Hash(seed + 2)) + Vector3.up * (0.5f * Hash(seed + 3)), 1.3f, 0.35f, hit * power * (0.5f + 0.6f * Hash(seed + 4)), 3, seed, 0.09f);
                }
                for (int i = 0; i < 6; i++)
                {
                    float at = Impact + 0.25f + 0.21f * i, life = (t - at) / 0.26f;
                    if (life < 0f || life > 1f) continue;
                    Vector3 spot = now.impact + Quaternion.Euler(0f, i * 97f + 30f, 0f) * Vector3.forward * (12f + 13f * Hash(i * 9 + 2));
                    bolts.Bolt(spot + Vector3.up * 95f + (now.impact - spot) * 0.5f, spot, 2.4f, 1.1f, (1f - life) * power * 1.2f, 6, 400 + i * 13, 0.10f);
                }
            }
            // Tàn dư: hồ quang bò quanh hố và trên thân boss
            if (t > 11.6f)
                for (int i = 0; i < 6; i++)
                {
                    int seed = Slot(clock, 5f, i + 330);
                    if (Hash(seed) > (t < Length ? 0.6f : 0.22f)) continue;
                    Vector3 way = Quaternion.Euler(0f, 360f * Hash(seed + 1), 0f) * Vector3.forward, from = now.impact + way * (1.5f + 7f * Hash(seed + 2)) + Vector3.up * 0.25f;
                    bolts.Bolt(from, from + Quaternion.Euler(0f, 70f, 0f) * way * (1f + 2.5f * Hash(seed + 3)) + Vector3.up * 0.4f, 0.5f, 0.15f, 0.75f * power, 1, seed, 0.16f);
                }
            if (t > 11f && t < Length)
                for (int i = 0; i < 4; i++)
                {
                    int seed = Slot(clock, 8f, i + 350);
                    if (Hash(seed) < 0.55f) bolts.Bolt(tips[i % 6].position, i < 2 ? heart : all[(int)(Hash(seed + 1) * all.Length * 0.99f)].position, 0.45f, 0.2f, 0.7f * power * (1f - Ramp(t, 14f, 15f)), 1, seed, 0.16f);
                }
            if (call > 0f) Gale(clock, eye, power * call, many);
            // Sét đánh đúng lúc cột sáng nổ. Lúc gọi sét thì tia lao xuống từ phía con rồng
            Vector3 dragon = call > 0f ? Vector3.ProjectOnPlane(sky.Center - sky.Viewer, Vector3.up).normalized * 46f : Vector3.forward * 10f;
            for (int i = strikes.Count - 1; i >= 0; i--)
            {
                Hit strike = strikes[i];
                float life = (clock - strike.when) / (0.24f + 0.06f * strike.size);
                if (life > 1f) strikes.RemoveAt(i);
                else if (life >= 0f)
                    bolts.Bolt(strike.at + dragon + new Vector3(24f * (Hash(strike.id) - 0.5f), 85f, 0f), strike.at, 2.6f * strike.size, 1.1f * strike.size, (1f - life) * power * 1.4f, 5, Slot(clock, 14f, strike.id), 0.06f);
            }
        }
        bolts.End();
    }

    // Giông của chiêu gọi sét: tia rạch giữa các tầng mây, tia đánh xuống chân trời quanh sân, tia nối tay rồng với tay trùm
    void Gale(float clock, Vector3 eye, float power, float many)
    {
        for (int i = 0; i < 5; i++)
        {
            float beat = clock * 1.15f + i * 0.37f, life = beat - Mathf.Floor(beat);
            int id = Mathf.FloorToInt(beat) * 31 + i * 733;
            if (life > 0.36f || Hash(id) > 0.72f) continue;
            float turn = Hash(id + 1) * 6.2832f, flicker = Hash(Mathf.FloorToInt(clock * 26f) + id) > 0.25f ? 1f : 0.3f;
            Vector2 a = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn) * 0.45f + 0.2f) * (0.35f + 0.4f * Hash(id + 2)), b = a * (1.7f + 0.9f * Hash(id + 3)) + new Vector2(0f, -0.12f);
            bolts.Bolt(sky.Point(a, eye, 330f), sky.Point(b, eye, 330f), 9f, 2.5f, flicker * power * (1f - life * 2.3f) * 1.2f, (int)(8 * many) + 2, id, 0.13f);
        }
        Vector3 ahead = Vector3.ProjectOnPlane(sky.Center - sky.Viewer, Vector3.up).normalized;
        for (int i = 0; i < 6 * many; i++)
        {
            float beat = clock * 1.5f + i * 0.29f, life = beat - Mathf.Floor(beat);
            int id = Mathf.FloorToInt(beat) * 47 + i * 911;
            if (life > 0.3f || Hash(id) > 0.8f) continue;
            Vector3 foot = floor.center + Quaternion.Euler(0f, (Hash(id + 1) - 0.5f) * 150f, 0f) * ahead * (75f + 150f * Hash(id + 2));
            foot.y = floor.min.y - 4f;
            bolts.Bolt(foot + new Vector3(50f * (Hash(id + 3) - 0.5f), 135f, 50f * (Hash(id + 4) - 0.5f)), foot, 5.5f, 2.6f, power * (1f - life / 0.3f) * 1.1f, (int)(6 * many) + 1, id + Mathf.FloorToInt(clock * 18f), 0.08f);
        }
        if (call < 0.6f || handL == null || spiritL == null) return;
        for (int i = 0; i < 2; i++)
        {
            int seed = Slot(clock, 6f, i + 640);
            if (Hash(seed) < 0.55f) bolts.Bolt(i == 0 ? spiritR.position : spiritL.position, i == 0 ? handL.position : handR.position, 6f, 0.8f, power * 0.8f, 3, seed, 0.03f);
        }
    }

    void Particles(float t, float clock)
    {
        foreach (var burst in bursts)
        {
            bool on = t >= burst.from && t < burst.to && fade > 0.35f;
            var go = burst.effect.gameObject;
            if (go.activeSelf != on)
            {
                go.SetActive(on);
                if (on) burst.effect.Clear(true);
                if (on) burst.effect.Play(true);
            }
            if (!on) continue;
            Transform at = burst.effect.transform;
            at.position = burst.at == Anchor.Start ? now.start : burst.at == Anchor.Impact ? now.impact
                : burst.at == Anchor.Boss ? now.position + Vector3.up * 4.5f : new Vector3(view.transform.position.x, now.start.y, view.transform.position.z) + Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized * 14f;
            if (scrubbing && t != scrubbed) burst.effect.Simulate(Mathf.Min(t - burst.from, 5f), true, true, true);
        }
        scrubbed = t;
    }
}
