using Unity.Cinemachine;
using UnityEngine;
using static CosmicTimeline;

// Thiên Long Diệt Thế: chạy đồng hồ, đưa boss bay lên và giáng xuống, dẫn máy quay, gây sát thương đúng lúc.
// Monster gọi Begin rồi Tick mỗi khung hình, phần hình nằm trong CosmicStage
[RequireComponent(typeof(Monster))]
public class CosmicUltimate : MonoBehaviour
{
    public CosmicProfile profile;
    public CosmicStage stagePrefab;

    public bool Running { get; private set; }
    public float Story { get; private set; }
    public CosmicStage Stage { get; private set; }
    public bool IsFraming => summoning || gazing || raised > 0f;      // Đang giữ khung hình ngước lên trời cho chiêu gọi sét
    public bool Seen { get; set; }              // Đã diễn trọn một lần, từ sau chỉ tung bản ngắn

    private Monster boss;
    private MonsterFx fx;
    private Animator anim;
    private CharacterController controller;
    private LockOnTarget target;
    private CinemachineCamera vcam;
    private Transform player;
    private Vector3 restPoint, restSize;
    private float restFov, restDistance, real, clock, before, swing;
    private bool brief, summoning, gazing;
    private float raised, near;
    private float usual = 0.016f;       // Giây mỗi khung hình lúc đánh thường, để biết tuyệt kỹ nặng thêm bao nhiêu
    private CosmicMoment moment;
    private Bounds floor;

    const float FistForward = 3.45f, FistSide = 1.08f;      // Nắm đấm phải chạm sàn ở đâu so với chân, đo từ clip

    void Awake()
    {
        boss = GetComponent<Monster>();
        fx = GetComponent<MonsterFx>();
        controller = GetComponent<CharacterController>();
        target = GetComponent<LockOnTarget>();
        vcam = FindFirstObjectByType<CinemachineCamera>();
        if (vcam != null) restFov = vcam.Lens.FieldOfView;
        if (target != null) restDistance = target.cameraDistance;
        if (target != null && target.cameraPoint != null) restPoint = target.cameraPoint.localPosition;
        boss.Died += Release;
        boss.PhaseChanged += Prepare;
    }

    // Dựng sẵn lúc boss gầm chuyển giai đoạn, để giây đầu tuyệt kỹ không bị khựng
    void Prepare()
    {
        if (Stage != null || stagePrefab == null) return;
        Stage = Instantiate(stagePrefab);
        Stage.profile = profile;
    }

    // Boss bị tắt hoặc xoá giữa chừng: trả trời, máy quay về như cũ ngay
    void OnDisable()
    {
        if (Running) Finish();
        summoning = gazing = false;
        raised = 0f;
        Look(0f, 0f);
        if (Stage != null) Destroy(Stage.gameObject);
        Stage = null;
    }

    void Release()
    {
        Stop();
        if (Stage != null && Stage.Active) Stage.Release();
    }

    public void Begin(Animator body, Transform prey)
    {
        anim = body;
        player = prey;
        restSize = anim.transform.localScale;
        brief = Seen;
        Running = true;
        real = before = 0f;

        Vector3 feet = Ground(player.position), stand = Ground(transform.position);       // Bảng xem thử có thể bấm đúng lúc boss đang nhảy
        floor = Ringside(stand);
        raised = 0f;
        moment = new CosmicMoment { start = stand, hover = Hovering(feet, stand, floor, profile.hoverDistance) + Vector3.up * profile.hoverHeight, impact = feet, landing = stand, position = stand, again = Stage != null && Stage.Torn, clock = clock };
        Land(feet);
        if (target != null && player.TryGetComponent(out LockOn look)) look.Focus(target);

        Prepare();
        // Vết rách ở rất xa, ngay sau lưng chỗ boss sẽ treo, nhìn từ chỗ người chơi thì ngước lên 38 độ
        Vector3 away = Vector3.ProjectOnPlane(moment.hover - feet, Vector3.up).normalized;
        Vector3 rift = feet + (away * Mathf.Cos(38f * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(38f * Mathf.Deg2Rad)) * 900f;
        Stage.Open(boss, fx, anim.transform, floor, feet, rift, usual);
        Story = Told(0f);
        moment.t = Story;
        Stage.Set(moment);
        anim.speed = 1f;
        anim.CrossFadeInFixedTime("HeavensEnd", 0.3f, 0, Story);
    }

    float Told(float seconds) => CosmicTimeline.Story(seconds, brief, profile.duration);

    // Chỗ treo giữa trời: cách người chơi vừa đủ để ngước lên mà vẫn thấy sân, luôn ở trong sân
    public static Vector3 Hovering(Vector3 feet, Vector3 stand, Bounds floor, float distance)
    {
        Vector3 away = Vector3.ProjectOnPlane(stand - feet, Vector3.up), middle = Vector3.ProjectOnPlane(floor.center - feet, Vector3.up);
        if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
        Vector3 Inside(Vector3 way)
        {
            Vector3 p = feet + way.normalized * distance;
            p.x = Mathf.Clamp(p.x, floor.min.x + 6f, floor.max.x - 6f);
            p.z = Mathf.Clamp(p.z, floor.min.z + 6f, floor.max.z - 6f);
            return p;
        }
        Vector3 best = Inside(away);
        // Boss đang quay lưng ra mép sân thì bay vòng qua phía giữa sân
        if (Vector3.ProjectOnPlane(best - feet, Vector3.up).magnitude < distance * 0.75f && middle.sqrMagnitude > 1f) best = Inside(middle);
        best.y = feet.y;
        return best;
    }

    static Bounds Ringside(Vector3 stand) => Physics.Raycast(stand + Vector3.up, Vector3.down, out RaycastHit hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
        ? hit.collider.bounds : new Bounds(stand, Vector3.one * 60f);

    static Vector3 Ground(Vector3 feet) => Physics.Raycast(feet + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point : feet;

    // Chốt tâm va chạm, suy ra chỗ boss đáp để nắm đấm rơi đúng tâm
    void Land(Vector3 center)
    {
        Vector3 way = Vector3.ProjectOnPlane(center - moment.hover, Vector3.up).normalized;
        if (way == Vector3.zero) way = transform.forward;
        moment.impact = center;
        moment.landing = center - way * FistForward - Vector3.Cross(Vector3.up, way) * FistSide;
        moment.landing.y = center.y;
    }

    bool Passed(float at) => before < at && Story >= at;

    // Trả về false khi đã xong
    public bool Tick()
    {
        if (!Running) return false;
        real += Time.deltaTime;
        before = Story;
        // Chạm đất thì cả cảnh khựng lại một nhịp ngắn
        if (Story >= Impact && real - swing < 0.07f) real -= Time.deltaTime * 0.9f;
        Story = Mathf.Max(before, Told(real));
        if (Passed(Impact)) swing = real;

        Vector3 feet = Ground(player.position);
        if (Story < Lock) Land(Story < Mark ? feet : Vector3.MoveTowards(moment.impact, feet, 9f * Time.deltaTime));
        Place(Story);
        Happen(feet);
        if (Story < Length) return true;
        Finish();
        return false;
    }

    // Đặt boss, động tác, máy quay đúng theo giây truyện t
    void Place(float t)
    {
        clock += Time.deltaTime;
        moment.t = t;
        moment.clock = clock;
        moment.position = Path(t, moment.start, moment.hover, moment.landing);
        moment.marked = t >= Mark && t < Impact;
        transform.position = moment.position;
        anim.transform.localScale = restSize * Grown(t);
        Vector3 to = Vector3.ProjectOnPlane((t < Lock ? player.position : moment.impact) - moment.position, Vector3.up);
        if (t < Dive + 0.3f && to.sqrMagnitude > 1f)
            transform.rotation = Stage.scrubbing ? Quaternion.LookRotation(to) : Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), (t < Lock ? 110f : 400f) * Time.deltaTime);
        if (t > Impact && Stage.scrubbing) transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(moment.impact - moment.hover, Vector3.up));
        if (Stage.scrubbing)
        {
            anim.speed = 0f;
            anim.Play("HeavensEnd", 0, Mathf.Clamp(t / Length, 0f, 0.9999f));
        }
        else
        {
            // Animator tự chạy với đúng tốc độ của giây truyện (để lớp giật mình vẫn sống), lệch thì kéo về
            anim.speed = Time.deltaTime > 0f ? (t - before) / Time.deltaTime : 0f;
            AnimatorStateInfo now = anim.GetCurrentAnimatorStateInfo(0);
            if (real > 0.35f && (!now.IsName("HeavensEnd") || Mathf.Abs(now.normalizedTime * Length - before) > 0.04f)) anim.Play("HeavensEnd", 0, before / Length);
        }
        Stage.Set(moment);

        float up = Bell(t, 1.7f, Hover, Dive, Impact), wide = 4f * Ramp(t, 0.2f, 1.5f) + 12f * Ramp(t, Launch - 0.1f, Hover) + 6f * Bell(t, 5.3f, 6.9f, 7.6f, 8.8f) + 4f * Bell(t, Dive, Impact, Impact + 0.5f, 12f);
        Look(up, wide * (1f - Ramp(t, 11.2f, 14.2f)), 3f * Ramp(t, 0.2f, 1.6f) + 2f * up - 3f * Ramp(t, 12f, 14.5f));
    }

    // up: 0 khung hình đánh nhau thường, 1 ngước lên trời mà vẫn giữ người chơi ở đáy khung
    // pitch, highest: máy nhìn xuống bao nhiêu độ và tâm khung ngước cao nhất bao nhiêu độ
    void Look(float up, float wide, float back = 0f, float pitch = 8f, float highest = 17f)
    {
        if (vcam != null) vcam.Lens.FieldOfView = restFov + wide;
        if (target == null || target.cameraPoint == null) return;
        target.lift = up;
        target.liftPitch = pitch;
        if (restDistance > 0f) target.cameraDistance = restDistance + back;
        Transform point = target.cameraPoint;
        point.localPosition = restPoint;
        if (up <= 0f || Camera.main == null) return;
        Vector3 eye = Camera.main.transform.position, to = transform.position + Vector3.up * 4f - eye, flat = Vector3.ProjectOnPlane(to, Vector3.up);
        float far = Mathf.Max(6f, flat.magnitude), angle = Mathf.Min(Mathf.Atan2(to.y, far) * 0.78f, highest * Mathf.Deg2Rad);
        point.position = Vector3.Lerp(point.position, eye + flat.normalized * far + Vector3.up * (Mathf.Tan(angle) * far), up);
    }

    void Rumble(float strength)
    {
        if (fx != null && fx.impulse != null && Camera.main != null) fx.impulse.GenerateImpulseAtPositionWithVelocity(Camera.main.transform.position, Vector3.down * (strength * profile.shake));
    }

    // Những gì chỉ xảy ra một lần khi đồng hồ đi qua: rung, tiếng, sát thương
    void Happen(Vector3 feet)
    {
        BossSound sound = BossSound.Current;
        float quick = brief ? 1.35f : 1f;       // Lần tung sau truyện chạy nhanh hơn, tiếng cũng phải ngắn lại theo
        void Say(string name, float duck, float pitch = 1f) => sound?.Play(name, 1f, null, pitch, 0f, 0f, duck);
        if (Passed(0.55f)) { Rumble(0.12f); Say("ult_omen", 1f, quick); }
        if (Passed(1.25f)) Rumble(0.2f);
        if (Passed(Launch))
        {
            boss.Shake(moment.start, 2.1f * profile.shake);
            boss.Wave(moment.start, 15f, 10f);
            Say("ult_launch", 0.35f);
        }
        if (Passed(3.6f)) { Say("ult_heave", 0.7f); Rumble(0.35f); }
        // Ba nhịp hai tay kéo rách trời, mỗi nhịp một tiếng xé to hơn, trùng với bảng tear trong CosmicTimeline
        if (Passed(5.4f)) { Say("ult_tear_a", 0.6f, quick); Rumble(0.5f); }
        if (Passed(5.75f)) Rumble(0.5f);
        if (Passed(6f)) Say("ult_tear_b", 0.5f, quick);
        if (Passed(6.35f)) Rumble(0.8f);
        if (Passed(6.55f)) Say("ult_tear_c", 0.4f, quick);
        if (Passed(Torn)) { Seen = true; Rumble(1.1f); if (fx != null) fx.Quake(1.5f, 1.8f); Say("ult_open", 0.2f); }
        if (Passed(7.7f)) Say("ult_soul", 0.6f);
        if (Passed(7.55f)) Say("ult_gather", 1f, quick);
        if (Passed(8.4f)) Rumble(0.45f);
        if (Passed(9.75f)) sound?.Play("roar_reborn", 0.55f, null, 0.8f);
        if (Passed(Dive))
        {
            Rumble(0.6f);
            // Bầu trời câm bặt, chỉ còn tiếng gầm và tiếng rơi, để cú chạm đất nổ ra từ chỗ lặng
            foreach (string name in new[] { "ult_open", "ult_soul", "ult_gather", "ult_heave", "strike" }) sound?.Stop(name, 0.45f);
            sound?.Play("ult_meteor", 0.8f, null, 1.3f, 0f, 0f, 0.15f);
        }
        if (Passed(Impact - 0.17f)) foreach (string name in new[] { "roar_reborn", "flap", "far" }) sound?.Stop(name, 0.1f);       // Im hẳn một phần mười giây rồi mới nổ

        // Sấm đánh quanh người chơi trong lúc boss ở ngoài tầm: có vòng báo trước, đi khỏi vòng là an toàn
        foreach (float at in strikesAt) if (Passed(at)) Strike(feet, 2.2f, 1.15f);
        if (Passed(Impact)) Crush();
        // Các đợt sét nổ dọc vết nứt, chừa đường đi giữa hai nan
        for (int ring = 0; ring < 3; ring++)
            if (Passed(11.0f + 0.32f * ring))
                for (int i = 0; i < 5; i++)
                    Strike(moment.impact + Quaternion.Euler(0f, i * 72f + ring * 30f, 0f) * transform.forward * (7.5f + ring * 4.5f), 1.7f, 0.95f);
        if (Passed(11.15f)) { Say("ult_after", 0.6f); boss.Wave(moment.impact, 20f, profile.waveDamage); Rumble(0.9f); if (fx != null) fx.Quake(2.2f, 1.6f); }
        if (Passed(11.8f)) Rumble(0.5f);
        if (Passed(12.6f)) Rumble(0.3f);
        if (Passed(Rise)) boss.Footfall(moment.impact, 1.4f);
    }

    static readonly float[] strikesAt = { 4.1f, 5f, 5.9f, 7.1f, 7.9f };

    void Strike(Vector3 point, float radius, float warning)
    {
        if (point.x < floor.min.x || point.x > floor.max.x || point.z < floor.min.z || point.z > floor.max.z) return;
        boss.Pillar(point, profile.strikeDamage, radius, 14f, warning);
        Stage.Strike(point, warning);
    }

    void Crush()
    {
        BossSound.Current?.Play("ult_doom", 1f, null, 1f, 0f, 0f, 0.1f);
        boss.Shake(moment.impact, 3.4f * profile.shake);
        Rumble(1.4f);
        if (fx != null) fx.Quake(3.8f, 3f);
        if (fx != null) fx.Explode(moment.impact, 1.5f);
        Vector3 offset = Vector3.ProjectOnPlane(boss.PlayerPoint - moment.impact, Vector3.up);
        if (offset.magnitude <= profile.impactRadius) boss.HitPlayer(profile.impactDamage, moment.impact, false);
        boss.Wave(moment.impact, 30f, profile.waveDamage);
    }

    // Chiêu gọi sét: mượn bầu trời, tia sét và rồng linh hồn của tuyệt kỹ. hover là chỗ trùm sẽ treo giữa trời
    public void Summon(Animator body, Transform prey, Vector3 hover)
    {
        Prepare();
        if (Stage == null) return;
        anim = body;
        player = prey;
        Vector3 feet = Ground(prey.position), stand = Ground(transform.position);
        floor = Ringside(stand);
        if (!Stage.Active) moment = new CosmicMoment { start = stand, hover = stand, landing = stand, impact = feet, position = stand, clock = clock };
        Vector3 away = Vector3.ProjectOnPlane(hover - feet, Vector3.up).normalized;
        Stage.Summon(boss, fx, anim.transform, floor, feet, feet + (away * Mathf.Cos(26f * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(26f * Mathf.Deg2Rad)) * 900f, usual);
        Stage.Set(moment);
        summoning = true;
        BossSound.Current?.Play("ult_heave", 0.9f, null, 1.05f, 0f, 0.15f, 0.7f);
        BossSound.Current?.Play("ult_soul", 0.85f, null, 1.08f, 0f, 1.5f);       // Rồng trắng gầm ở giây 1,6 của cảnh gọi sét
    }

    public void Aim(Vector3 point, float seconds, float radius)
    {
        if (summoning) Stage.Strike(point, seconds, radius / 2f);
    }

    public void Dismiss()
    {
        if (!summoning) return;
        summoning = false;
        BossSound.Current?.Stop("ult_soul", 0.6f);
        if (Stage != null) Stage.Dismiss();
    }

    // Khung hình ngước theo trùm lúc nó bay lên lột xác, không đổi trời
    public void Gaze(bool on)
    {
        gazing = on;
        if (on) floor = Ringside(Ground(transform.position));
    }

    // Trùm càng lên cao thì khung hình càng ngước lên
    void Frame()
    {
        float want = summoning || gazing ? Mathf.Clamp01((transform.position.y - floor.max.y) / 11f) : 0f;
        if (raised <= 0f && want <= 0f) return;
        raised = Mathf.MoveTowards(raised, want, Time.deltaTime * 1.5f);
        float up = Mathf.SmoothStep(0f, 1f, raised);
        near = gazing ? 1f : summoning ? 0f : near;        // Lột xác thì đứng gần nhìn lên, gọi sét thì lùi ra lấy trọn bầu trời
        // Gọi sét thì máy nâng cao nhìn xuống sân, người chơi phải thấy đất quanh chân mình mới né được
        Look(up, Mathf.Lerp(13f, 6f, near) * up, 0f, Mathf.Lerp(19f, 8f, near), Mathf.Lerp(-2.5f, 17f, near));
    }

    // Bị cắt ngang: boss chết, người chơi chết, trận dừng
    public void Stop()
    {
        if (!Running) return;
        Finish();
        if (Stage != null) Stage.Release();
    }

    void Finish()
    {
        Running = false;
        Look(0f, 0f);
        if (anim != null)
        {
            anim.speed = 1f;
            anim.transform.localScale = restSize;
        }
        // Xong thì sân vẫn nứt, trời vẫn hở: CosmicStage đứng lại ở giây cuối
        moment.marked = false;
        if (Stage != null) Stage.Set(moment);
    }

    void Update()
    {
        if (Stage != null && Stage.scrubbing)
        {
            Place(Story);
            return;
        }
        if (Running) return;
        Frame();
        if (Stage == null || !Stage.Active)
        {
            usual = Mathf.Lerp(usual, Time.unscaledDeltaTime, 0.03f);
            return;
        }
        clock += Time.deltaTime;
        moment.clock = clock;
        Stage.Set(moment);
    }

    // ---- Xem thử: đứng ở giây truyện bất kỳ. Người gọi phải tắt Monster trước để AI không giành quyền
    public void Preview(float t, Animator body, Transform prey)
    {
        if (Stage == null || !Stage.scrubbing)
        {
            EndPreview();
            Begin(body, prey);
            Stage.scrubbing = true;
            controller.enabled = false;
        }
        real = 1f;
        before = Story = t;
    }

    public void EndPreview()
    {
        if (Stage == null) return;
        bool moved = Stage.scrubbing;
        Finish();
        Destroy(Stage.gameObject);
        Stage = null;
        Seen = false;
        if (!moved) return;
        transform.position = moment.start;
        controller.enabled = true;
    }
}
