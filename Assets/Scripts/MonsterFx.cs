using Unity.Cinemachine;
using UnityEngine;

[RequireComponent(typeof(Monster))]
public class MonsterFx : MonoBehaviour
{
    [Header("Sound")]
    public AudioSource source;
    public AudioClip phaseOneMusic, phaseTwoMusic;      // Tiếng của chính con trùm nằm ở DragonVoice

    [Header("Effects")]
    public CinemachineImpulseSource impulse;
    public ParticleSystem aura;
    public ParticleSystem explosion, smash, slash, charge, bodyFire, step;
    public ParticleSystem clash, claw;  // Kiếm dội khỏi tay giáp, vuốt bấu sàn
    public Material clawFire, bolt;     // Vệt vuốt, tia sét
    public Light auraLight;
    [ColorUsage(true, true)] public Color phaseTwoGlow = new Color(0.9f, 1.7f, 3f);

    [Header("Phase 2")]
    public Light sun;
    public Color sunColor = new Color(0.66f, 0.74f, 0.9f);
    public float sunIntensity = 0.8f;
    public Color ambient = new Color(0.17f, 0.19f, 0.235f);
    public Color fog = new Color(0.105f, 0.125f, 0.16f);
    public float fogDensity = 0.025f;
    public float skyExposure = 0.35f;

    private Monster boss;
    private Color lightColor;
    private DragonParts[] bodies;
    private Color oldSun, oldAmbient, oldFog;
    private float oldIntensity, oldDensity, oldExposure, blend, slow;
    private Material sky;
    private BossFlash flash;
    private BossStorm storm;
    private CameraQuake quake;
    private bool charging;
    private float gust, nextShed, nextWake;

    void OnEnable()
    {
        boss = GetComponent<Monster>();
        if (flash == null) flash = new GameObject("Chớp sáng").AddComponent<BossFlash>();
        if (quake == null && !TryGetComponent(out quake)) quake = gameObject.AddComponent<CameraQuake>();
        bodies = GetComponentsInChildren<DragonParts>(true);
        Palette();
        foreach (var body in bodies) body.Trails(clawFire, this);
        boss.Awoke += Wake;
        boss.PhaseChanged += Change;
        boss.Impact += Slam;
        boss.Died += Die;
        boss.Stepped += Tread;
    }

    void OnDisable()
    {
        Charge(false);
        boss.Awoke -= Wake;
        boss.PhaseChanged -= Change;
        boss.Impact -= Slam;
        boss.Died -= Die;
        boss.Stepped -= Tread;
        if (slow > 0f) Time.timeScale = 1f;
        slow = 0f;
    }

    void OnDestroy()
    {
        if (flash != null) Destroy(flash.gameObject);
        if (storm != null) Destroy(storm.gameObject);
    }

    void Music(AudioClip clip)
    {
        if (source == null) return;
        source.Stop();
        if (clip == null) return;
        source.clip = clip;
        source.loop = true;
        source.Play();
    }

    void Slam(Vector3 point, float strength)
    {
        if (impulse != null) impulse.GenerateImpulseAtPositionWithVelocity(point, Vector3.down * Mathf.Min(strength, 1.5f));      // Mạnh hơn nữa thì máy quay chui xuống dưới sàn
        Quake(Mathf.Min(strength * 0.55f, 1.3f), 0.35f + 0.25f * Mathf.Min(strength, 2f));
    }

    internal void Quake(float strength, float seconds)
    {
        if (quake != null) quake.Add(strength, seconds);
    }

    // Mỗi bước chân hất bụi và làm rung nhẹ màn hình
    void Tread(Vector3 point, float strength)
    {
        if (step != null) Instantiate(step, point + Vector3.up * 0.05f, Quaternion.identity).transform.localScale = Vector3.one * (0.6f + 0.5f * strength);
        if (Arena.Current != null)
        {
            Arena.Current.Ripple(point, 0f, 2.6f, 0.3f * strength);
            if (strength > 1.25f) Arena.Current.Scar(point, 1.5f * strength, 0f);
        }
        if (impulse != null) impulse.GenerateImpulseAtPositionWithVelocity(point, Vector3.down * (0.16f * strength));
    }

    void Wake()
    {
        Music(boss.Phase == 1 ? phaseOneMusic : phaseTwoMusic);
        if (Arena.Current != null) Arena.Current.Blow(transform.position, 3f, 9f, 22, 0.42f);
        if (impulse != null) impulse.GenerateImpulseWithForce(1f);
    }

    void Change()
    {
        Palette();
        Music(phaseTwoMusic);
        if (impulse != null) impulse.GenerateImpulseWithForce(1f);
        if (bodyFire == null && aura != null)
        {
            aura.gameObject.SetActive(true);
            aura.Play();
        }
        if (auraLight != null)
        {
            auraLight.gameObject.SetActive(true);
            auraLight.enabled = true;
        }

        var props = new MaterialPropertyBlock();
        foreach (Renderer part in GetComponentsInChildren<Renderer>())
        {
            if (!(part is SkinnedMeshRenderer || part is MeshRenderer)) continue;
            part.GetPropertyBlock(props);
            props.SetColor("_EmissionColor", phaseTwoGlow);
            part.SetPropertyBlock(props);
        }
        if (sun != null)
        {
            oldSun = sun.color;
            oldIntensity = sun.intensity;
        }
        // Ánh sáng nền lấy từ bầu trời thì không đổi màu được, chuyển sang một màu cố định
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        oldAmbient = RenderSettings.ambientLight;
        if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure"))
        {
            // Bản sao, để không sửa vào material bầu trời gốc
            RenderSettings.skybox = sky = new Material(RenderSettings.skybox);
            oldExposure = sky.GetFloat("_Exposure");
        }
        if (!RenderSettings.fog)
        {
            RenderSettings.fog = true;
            RenderSettings.fogDensity = 0f;
        }
        oldFog = RenderSettings.fogColor;
        oldDensity = RenderSettings.fogDensity;
        blend = 2.5f;
    }

    void Die()
    {
        foreach (var body in bodies) body.Extinguish();
        if (source != null) source.Stop();
        slow = 1.5f;
        Time.timeScale = 0.3f;
    }

    void Palette()
    {
        bool blue = boss.Phase == 2;
        // Lửa thật ở giai đoạn một, hồ quang điện ở giai đoạn hai: lõi gần trắng, chỉ rìa mới ngả màu
        lightColor = blue ? new Color(0.46f, 0.69f, 1f) : new Color(1f, 0.5f, 0.2f);
        Shader.SetGlobalFloat("_BossArc", blue ? 1f : 0f);
        Shader.SetGlobalVector("_BossCool", blue ? new Vector4(0.012f, 0.03f, 0.1f) : new Vector4(0.11f, 0.014f, 0.003f));
        Shader.SetGlobalVector("_BossMid", blue ? new Vector4(0.13f, 0.42f, 1.5f) : new Vector4(1.55f, 0.5f, 0.075f));
        Shader.SetGlobalVector("_BossHot", blue ? new Vector4(2.7f, 4.1f, 6.2f) : new Vector4(5.6f, 3.1f, 1.05f));
        if (auraLight != null) auraLight.color = lightColor;
    }

    internal void Charge(bool active)
    {
        if (active && !charging) BossSound.Current?.Play("gather", 1f, transform.position);
        charging = active;
        foreach (var body in bodies)
            if (body != null) body.Charge(active && body.isActiveAndEnabled ? charge : null);
    }

    // Một nhịp tim của quả trứng: ánh sáng phập phồng, vụn vỏ bong ra, sàn quanh nó rạn thêm một vòng, điện bò ra theo khe
    internal void Pulse(Vector3 middle, float power)
    {
        Kindle();
        Vector3 foot = new Vector3(middle.x, transform.position.y, middle.z);
        Flash(Lamp(foot), 18f * power, 15f, 0.34f);
        Quake(0.35f + 0.75f * power, 0.3f + 0.2f * power);
        if (storm != null) storm.Crawl(foot, 2.4f + 3.4f * power, 2 + Mathf.RoundToInt(5f * power));
        Arena arena = Arena.Current;
        if (arena == null) return;
        arena.Ripple(foot, 0f, 4f + 6f * power, 0.35f + 0.3f * power);
        arena.Scar(foot, 2.6f + 3.2f * power, 0.7f + 0.9f * power, 0.2f, 0.12f, 2.6f);
        for (int i = 0; i < 10 + 16 * power; i++)
        {
            Vector3 way = Random.onUnitSphere;
            way.y = Mathf.Abs(way.y);
            arena.Grit(middle + Vector3.Scale(way, new Vector3(2.1f, 1.7f, 2.1f)), way * Random.Range(1.5f, 7f) + Vector3.up * 1.5f, Random.Range(0.04f, 0.16f));
        }
        for (int i = 0; i < 5; i++)
        {
            Vector3 way = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward;
            arena.Puff(foot + way * 2.2f + Vector3.up * Random.Range(0.3f, 2.4f), way * Random.Range(1f, 3f) + Vector3.up * 0.4f, Random.Range(1f, 1.9f), Random.Range(0.7f, 1.3f), 0.3f);
        }
    }

    // Ánh sáng rò qua kẽ nứt: tia lửa điện nhỏ và bụi vỏ bay lên
    internal void Leak(Vector3 middle, float radius)
    {
        Vector3 way = Random.onUnitSphere;
        way.y = Mathf.Abs(way.y) * 0.9f + 0.1f;
        Vector3 at = middle + way * radius;
        if (storm != null) storm.Bolt(at, at + Vector3.Cross(way, Random.onUnitSphere).normalized * Random.Range(0.8f, 2f) + way * 0.3f, 0.2f, 0.06f, Random.Range(0.08f, 0.2f), 2, 1f, 0.22f);
        if (Arena.Current == null) return;
        for (int i = 0; i < 3; i++) Arena.Current.Spark(at, way * Random.Range(2f, 8f) + Random.insideUnitSphere * 2f + Vector3.up * 2f, Random.Range(0.012f, 0.032f), Random.Range(0.4f, 1.2f));
    }

    // Cánh xé toang giữa trời: chớp lớn, gió ép xuống sàn thành vòng, ba tia sét đánh quanh
    internal void Unfold(Vector3 body, float height)
    {
        Vector3 foot = new Vector3(body.x, transform.position.y - height, body.z);
        Flash(body + Vector3.up * 1.5f, 260f, 34f, 0.16f);
        Flash(body, 90f, 30f, 0.9f);
        Quake(2.2f, 0.9f);
        if (Arena.Current != null)
        {
            Arena.Current.Blow(foot, 4f, 17f, 34, 0.5f);
            Arena.Current.Ripple(foot, 0f, 16f, 0.7f);
        }
        for (int i = 0; i < 3; i++) Lightning(foot + Quaternion.Euler(0f, 40f + i * 120f, 0f) * transform.forward * 9f, 0.8f);
    }

    internal void Feral()
    {
        Kindle();
        Explode(transform.position, 1.45f);
        foreach (var body in bodies)
            if (body.isActiveAndEnabled) body.Ignite(bodyFire);
        if (storm == null) return;
        foreach (var body in bodies)
            if (body.isActiveAndEnabled) storm.Ride(body.Conductors());
    }

    // Lưới sét của giai đoạn hai, dựng từ lúc trứng bắt đầu nứt
    void Kindle()
    {
        if (bolt == null || storm != null) return;
        var line = new GameObject("Sét quanh trùm", typeof(MeshFilter), typeof(MeshRenderer));
        line.GetComponent<MeshRenderer>().sharedMaterial = bolt;
        line.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.AddComponent<CosmicLightning>();
        storm = line.AddComponent<BossStorm>();
    }

    // Sét sắp đánh: điện bò quanh đúng mép vùng trúng đòn, càng sát lúc đánh càng dày và sáng, rồi tia mồi vươn từ đất lên
    internal void Gather(Vector3 point, float radius, float ready)
    {
        if (storm == null) return;
        for (int i = 0; i < 2; i++)
        {
            float from = Random.value * 360f;
            Vector3 a = Quaternion.Euler(0f, from, 0f) * Vector3.forward * radius, b = Quaternion.Euler(0f, from + Random.Range(50f, 80f), 0f) * Vector3.forward * radius;
            storm.Bolt(point + a + Vector3.up * 0.12f, point + b + Vector3.up * 0.12f, 0.26f + 0.2f * ready, 0.26f + 0.2f * ready, 0.3f, 0, 0.8f + 0.9f * ready, 0.05f);
        }
        if (Random.value > ready) return;
        Vector3 root = point + Vector3.ProjectOnPlane(Random.insideUnitSphere, Vector3.up) * (radius * 0.5f);
        storm.Bolt(root, root + Vector3.up * Random.Range(0.8f, 1f + 2.5f * ready), 0.35f, 0.06f, 0.12f, 0, 1.1f, 0.18f);
    }

    // Tia sét trời đánh xuống, dùng cho cột sét và cú nện nặng của giai đoạn hai
    internal void Lightning(Vector3 point, float strength)
    {
        if (storm != null) storm.Strike(point, strength);
        BossSound.Current?.Bolt(point, strength);
        Flash(Lamp(point) + Vector3.up * 1.5f, 95f * strength, 24f, 0.3f);
    }

    // Dựng thế thủ: bàn chân nghiến xuống sàn, bụi ép ra quanh gót, than hồng rơi khỏi khe giáp
    internal void Brace()
    {
        BossSound.Current?.Play("brace", 1f, transform.position);
        if (Arena.Current == null) return;
        Arena.Current.Blow(transform.position, 1.6f, 4.5f, 12, 0.34f);
        Arena.Current.Ripple(transform.position, 0f, 4f, 0.35f);
        foreach (var body in bodies)
            if (body.isActiveAndEnabled && body.Palms(out Vector3 a, out Vector3 b))
                for (int i = 0; i < 26; i++)
                    Arena.Current.Spark(Vector3.Lerp(a, b, Random.value) + Random.insideUnitSphere * 0.7f, Vector3.down * Random.Range(0.4f, 2.5f) + Random.insideUnitSphere * 2.2f, Random.Range(0.01f, 0.028f), Random.Range(0.4f, 1.1f));
        Quake(0.35f, 0.3f);
    }

    // Lưỡi kiếm dội khỏi tay giáp: chùm tia mảnh toé ngược theo hướng chém, mảnh nóng rơi cong, chớp trắng cực ngắn.
    // broken: thế thủ vỡ, tia toé cả vòng và giáp văng vụn
    internal void Clash(Vector3 from, bool broken)
    {
        Vector3 out01 = Vector3.ProjectOnPlane(from - transform.position, Vector3.up).normalized, at = transform.position + out01 * 2.6f + Vector3.up * 2.4f;
        Flash(at + out01 * 1.4f, broken ? 120f : 70f, broken ? 16f : 11f, 0.07f);
        Flash(at + out01 * 1.4f, broken ? 40f : 22f, broken ? 18f : 12f, broken ? 0.5f : 0.3f);
        Quake(broken ? 1.5f : 0.7f, broken ? 0.7f : 0.35f);
        Arena arena = Arena.Current;
        if (arena == null) return;
        if (clash != null)
        {
            // Vỡ thế thủ thì toé về nhiều phía, đỡ gọn thì một chùm dội thẳng về phía lưỡi kiếm
            for (int i = 0; i < (broken ? 4 : 1); i++)
                Instantiate(clash, at, Quaternion.LookRotation((out01 + Vector3.up * 0.35f + Random.insideUnitSphere * (broken ? 1.1f : 0.25f)).normalized)).transform.localScale = Vector3.one * (broken ? 1.35f : 1f);
        }
        for (int i = 0; i < (broken ? 14 : 5); i++) arena.Grit(at, (out01 + Random.insideUnitSphere).normalized * Random.Range(3f, 9f) + Vector3.up * 2f, Random.Range(0.05f, broken ? 0.2f : 0.11f));
        for (int i = 0; i < 4; i++) arena.Puff(at + Random.insideUnitSphere * 0.5f, out01 * Random.Range(0.6f, 2f) + Vector3.up * 0.4f, Random.Range(0.8f, 1.5f), Random.Range(0.5f, 1f), 0.24f);
        if (boss.Phase == 2 && storm != null) storm.Crawl(at, 1.6f, 4);
    }

    // Bốn vuốt bấu sàn trượt đi: hai rãnh cào song song, đất đá và tia lửa bật theo chiều trượt
    internal void Skid(Vector3 from, Vector3 way)
    {
        BossSound.Current?.Play("skid", 1f, from);
        Arena arena = Arena.Current;
        if (arena == null) return;
        Vector3 side = Vector3.Cross(Vector3.up, way);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 a = from + side * (s * 1.1f), b = a + way * Random.Range(3.2f, 4.6f);
            arena.Gouge(a, b, 1.7f);
            if (claw != null)
                for (int i = 0; i < 2; i++)
                    Instantiate(claw, Vector3.Lerp(a, b, 0.15f + 0.6f * i) + Vector3.up * 0.04f, Quaternion.LookRotation(way + Vector3.up * 0.4f)).transform.localScale = Vector3.one * (1.25f - 0.35f * i);
            for (int i = 0; i < 7; i++) arena.Rake(Vector3.Lerp(a, b, i / 6f), way);
        }
        for (int i = 0; i < 9; i++)
            arena.Puff(from + way * Random.Range(0f, 4f) + side * Random.Range(-1.8f, 1.8f) + Vector3.up * 0.5f, way * Random.Range(1f, 5f) + side * Random.Range(-2f, 2f) + Vector3.up * Random.Range(0.4f, 1.6f), Random.Range(1.3f, 2.6f), Random.Range(0.8f, 1.7f), 0.42f);
        if (boss.Phase == 2 && storm != null) storm.Crawl(from, 2.6f, 5);
    }

    // Luồng gió dưới cánh lúc lướt sát sàn: rẽ bụi sang hai bên thành hình chữ V, cuốn sỏi chạy theo
    internal void Wake(Vector3 body, Vector3 way, float high)
    {
        Arena arena = Arena.Current;
        if (arena == null || Time.time < nextWake) return;
        nextWake = Time.time + 0.022f;
        Vector3 side = Vector3.Cross(Vector3.up, way), low = new Vector3(body.x, body.y - high, body.z);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 edge = low + side * (s * Random.Range(2.2f, 4.2f)) + Vector3.up * 0.45f;
            arena.Puff(edge, side * (s * Random.Range(4f, 8f)) + way * Random.Range(1f, 4f) + Vector3.up * Random.Range(0.5f, 1.8f), Random.Range(1.2f, 2.3f), Random.Range(0.7f, 1.4f), 0.34f);
            for (int i = 0; i < 3; i++) arena.Grit(edge + Random.insideUnitSphere * 0.6f, side * (s * Random.Range(3f, 7f)) + way * Random.Range(2f, 9f) + Vector3.up * Random.Range(1f, 4f), Random.Range(0.03f, 0.1f));
        }
        arena.Ripple(low, 0f, 4.5f, 0.3f);
    }

    // Tia điện nhỏ quấn quanh một quả chưởng đang bay
    internal void Crackle(Vector3 center, float radius)
    {
        if (storm == null || boss.Phase < 2) return;
        Vector3 way = Random.onUnitSphere * radius;
        storm.Bolt(center + way, center - way * 0.7f + Random.insideUnitSphere * (radius * 0.6f), 0.22f, 0.08f, 0.08f, 1, 0.9f, 0.26f);
    }

    // Vuốt đang xé gió: tàn lửa văng theo chiều vung, giai đoạn hai thêm điện phóng dọc đường vuốt
    internal void Shed(Vector3 from, Vector3 to, bool middle)
    {
        if (Arena.Current == null || Time.deltaTime <= 0f) return;
        Vector3 speed = (to - from) / Time.deltaTime;
        int many = Mathf.Min(4, Mathf.CeilToInt((to - from).magnitude * 2.2f));
        for (int k = 0; k < many; k++)
            Arena.Current.Spark(Vector3.Lerp(from, to, Random.value) + Random.insideUnitSphere * 0.12f, speed * Random.Range(0.12f, 0.5f) + Random.insideUnitSphere * 2.6f, Random.Range(0.012f, 0.036f), Random.Range(0.16f, 0.62f));
        if (!middle || Time.time < nextShed) return;
        nextShed = Time.time + 0.03f;
        // Ánh sáng tắt trước, bụi mỏng còn vương lại theo đúng đường vung
        Arena.Current.Puff(to, speed * 0.05f + Vector3.up * 0.3f, Random.Range(0.8f, 1.5f), Random.Range(0.5f, 0.95f), 0.2f);
        if (storm == null || boss.Phase < 2) return;
        Vector3 along = (to - from).normalized;
        storm.Bolt(from - along * 0.7f + Random.insideUnitSphere * 0.35f, to + along * 0.5f + Random.insideUnitSphere * 0.35f, 0.3f, 0.1f, 0.15f, 2, 1.1f, 0.2f);
        // Vệt tắt rồi điện vẫn còn lách tách dọc đường vuốt, mỗi tia tắt một lúc
        storm.Bolt(from + Random.insideUnitSphere * 0.3f, to + Random.insideUnitSphere * 0.3f, 0.17f, 0.07f, Random.Range(0.1f, 0.34f), 1, 0.95f, 0.22f, Random.Range(0.12f, 0.26f));
    }

    // Đèn chớp đặt lệch về phía người xem, sát nắm đấm quá thì cánh tay cháy trắng thành một cục
    static Vector3 Lamp(Vector3 point)
    {
        Vector3 toward = Camera.main != null ? Vector3.ProjectOnPlane(Camera.main.transform.position - point, Vector3.up).normalized : Vector3.zero;
        return point + Vector3.up * 1.8f + toward * 2.6f;
    }

    internal void Flash(Vector3 at, float power, float range, float life)
    {
        if (flash != null) flash.Add(at, lightColor, power, range, life);
    }

    internal void Cut(Step move)
    {
        if (slash == null) return;
        if (impulse != null) impulse.GenerateImpulseAtPositionWithVelocity(transform.position, transform.forward * (0.3f * move.Power));
        // Húc vai và hai tay khép không để lại một vệt chém chéo
        if (move.state == "Tackle") return;
        bool tail = move.move == Move.Spin, flat = tail || move.state == "Sweep" || move.state.StartsWith("Back");
        bool reverse = tail || move.state == "ClawL" || move.state == "BackR" || move.state == "UpperR";
        // Đang xoay thì mặt trùm không hướng về người chơi, luồng gió phải bám theo chóp đuôi
        Vector3 front = transform.forward;
        if (tail)
            foreach (var body in bodies)
                if (body.isActiveAndEnabled) front = Vector3.ProjectOnPlane(body.tail[body.tail.Length - 1].position - transform.position, Vector3.up).normalized;
        if (Arena.Current != null)
        {
            Arena.Current.Sweep(transform.position + front * (move.reach * 0.6f), move.reach * 0.42f, 0.7f + 0.3f * move.Power);
            Arena.Current.Ripple(transform.position + front * (move.reach * 0.6f), 0f, move.reach * 0.55f, 0.45f + 0.2f * move.Power);
        }
        Flash(transform.position + front * (move.reach * 0.55f) + Vector3.up * 2f, 26f * move.Power, 11f, 0.22f);
        // Vuốt đi ngang mặt sàn thì cuốn bụi theo chiều vung
        Quaternion way = Quaternion.LookRotation(front) * Quaternion.Euler(0f, 0f, flat || !move.state.StartsWith("Upper") ? 0f : 60f);
        var wind = Instantiate(slash, transform.position + front * (move.reach * 0.62f) + Vector3.up * 0.35f, way);
        wind.transform.localScale = new Vector3(reverse ? -1f : 1f, 1f, 1f) * (move.reach / 6.5f);
    }

    internal void Smash(Step move)
    {
        if (smash == null) return;
        Vector3 point = transform.position + transform.forward * 3.5f;
        foreach (var body in bodies)
            if (body.isActiveAndEnabled) point = body.Contact(move.state) ?? point;
        point.y = transform.position.y;
        Hit = point;
        float power = move.Power;
        if (move.move == Move.Fissure) BossSound.Current?.Play("fissure", 1f, point, 1f, 0f, 0f, 0.35f);
        else BossSound.Current?.Slam(point, power);
        Impact(smash, point, 0.55f + 0.32f * power);
        Break(point, 1.9f + 1.5f * power, power);
        if (boss.Phase == 2 && storm != null)
        {
            if (power >= 1f && move.state != "Pounce") Lightning(point, 0.5f + 0.32f * power);      // Cú nện nào của giai đoạn hai cũng kéo sét trời xuống, càng nặng tia càng to
            storm.Crawl(point, 2.5f + 2f * power, 7);
        }
    }

    internal Vector3 Hit { get; private set; }      // Chỗ nắm đấm vừa nện xuống

    // Sàn nứt, đá văng, cột gần đó đổ
    void Break(Vector3 point, float size, float power)
    {
        if (Arena.Current == null) return;
        Arena.Current.Ripple(point, 0f, size * 1.5f, 0.5f + 0.4f * power);
        Arena.Current.Scar(point, size * 1.3f, 1.3f + 0.15f * power, 0.35f, 0.09f, 3.2f);     // Lòng khe rực lên rồi nguội trong vài giây
        Arena.Current.Throw(point, Mathf.RoundToInt(3f + 4f * power), 0.55f + 0.45f * power);
    }

    internal void Explode(Vector3 point, float scale)
    {
        if (explosion != null) Impact(explosion, point, scale);
        if (!boss.IsCosmic) BossSound.Current?.Slam(point, 2.3f);       // Tuyệt kỹ có tiếng riêng, to hơn nữa
        Break(point, 2.6f * scale, 1.5f * scale);
        if (boss.Phase == 2 && storm != null) storm.Crawl(point, 3.6f * scale, 8);
    }

    // Đáp xuống sau khi tái sinh: nặng nhưng gọn, không để khói che mất thân mới
    internal void Touchdown(Vector3 point)
    {
        BossSound.Current?.Slam(point, 2.3f);
        if (smash != null) Impact(smash, point, 0.95f);
        Break(point, 4.2f, 1.6f);
        if (Arena.Current != null) Arena.Current.Blow(point, 3f, 13f, 26, 0.45f);
        if (storm != null) storm.Crawl(point, 6f, 9);
    }

    void Impact(ParticleSystem prefab, Vector3 point, float scale)
    {
        Instantiate(prefab, point + Vector3.up * 0.045f, Quaternion.identity).transform.localScale = Vector3.one * scale;
        Vector3 lamp = Lamp(point);
        // Chớp trắng cực ngắn đúng lúc chạm, rồi tới ánh lửa tắt dần
        Flash(lamp, (prefab == smash ? 70f : 170f) * scale, 9f + 6f * scale, 0.09f);
        Flash(lamp, (prefab == smash ? 38f : 110f) * scale, 12f + 9f * scale, prefab == smash ? 0.4f : 0.75f);
    }

    // Cánh quạt lúc bay ép gió xuống sàn, tay tụ lực thì điện nhảy giữa hai lòng bàn tay
    void Breathe()
    {
        gust -= Time.deltaTime;
        if (gust > 0f) return;
        if (boss.IsLeaping && !boss.IsCosmic && Arena.Current != null)
        {
            gust = 0.2f;
            Arena.Current.Blow(transform.position, 2.2f, 7f, 5, 0.3f);
        }
        else if (charging && storm != null)
        {
            gust = 0.06f;
            foreach (var body in bodies)
                if (body.isActiveAndEnabled && body.Palms(out Vector3 a, out Vector3 b)) storm.Bolt(a, b, 0.5f, 0.35f, 0.12f, 2, 1.1f, 0.2f);
        }
    }

    void Update()
    {
        if (slow > 0f)
        {
            slow -= Time.unscaledDeltaTime;
            if (slow <= 0f) Time.timeScale = 1f;
        }
        Breathe();
        if (blend <= 0f) return;
        blend -= Time.deltaTime;
        float t = 1f - blend / 2.5f;
        if (sun != null)
        {
            sun.color = Color.Lerp(oldSun, sunColor, t);
            sun.intensity = Mathf.Lerp(oldIntensity, sunIntensity, t);
        }
        if (sky != null) sky.SetFloat("_Exposure", Mathf.Lerp(oldExposure, skyExposure, t));
        RenderSettings.ambientLight = Color.Lerp(oldAmbient, ambient, t);
        RenderSettings.fogColor = Color.Lerp(oldFog, fog, t);
        RenderSettings.fogDensity = Mathf.Lerp(oldDensity, fogDensity, t);
    }
}
