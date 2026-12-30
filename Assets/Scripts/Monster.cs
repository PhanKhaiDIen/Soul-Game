using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class Monster : MonoBehaviour
{
    enum State { Asleep, Intro, Fighting, Changing, Dead }

    [Header("Health")]
    public float maxHealth = 600f;      // Mỗi giai đoạn một thanh đầy chừng này
    public float currentHealth;
    public float roarDuration = 2.4f;

    [Header("Movement")]
    public float moveSpeed = 5f;
    public float walkSpeed = 2f;        // Lượn vòng, lùi, rình
    public float feralSpeed = 10f;      // Giai đoạn hai: phi bốn chi, và bò rình
    public float prowlSpeed = 3.2f;
    public float acceleration = 16f;    // Mét mỗi giây bình phương: bật đi và hãm lại đều gấp
    public float turnSpeed = 360f;
    public float sightRange = 18f;
    public float loseRange = 35f;
    public float gravity = -35f;
    public Animator feralBody;          // Thân hoang dã, thay vào giữa tiếng gầm chuyển giai đoạn

    [Header("Attacks")]
    public Shockwave shockwave;
    public LightPillar lightPillar;
    public DragonBlast blast;
    public float waveDamage = 15f;
    public float hoverHeight = 6f;      // Cú nhảy bổ cao tới 60% số này
    public float stormHeight = 9.5f;     // Treo cao bao nhiêu mét lúc gọi sét
    public float arenaRadius = 34f;     // Không bay ra ngoài sàn đấu, tính từ chỗ trùm đứng lúc đầu
    [Range(0f, 1f)] public float ultimateHealth = 0.8f;     // Thanh máu thứ hai còn chừng này thì bắt đầu tung tuyệt kỹ
    public float ultimateCooldown = 55f;

    [Header("Posture")]
    public float maxPosture = 100f;
    public float parryPosture = 17f;        // Thanh thế tăng mỗi lần bị parry, đầy thì choáng: sáu lần
    public float postureRegenDelay = 3f;
    public float postureRegenRate = 10f;
    public float staggerDuration = 2f;
    public float deathblowRange = 7f;       // Người chơi đứng trước mặt trong khoảng này thì ra được đòn kết liễu

    public int Phase { get; private set; } = 1;
    public bool IsInvulnerable => state == State.Intro || state == State.Changing;
    public bool IsAwake => state != State.Asleep && state != State.Dead;
    public bool IsLeaping { get; private set; }     // Đang ở trên không, trọng lực không kéo xuống
    public bool IsCosmic => combo != null && plan[step].move == Move.Cosmic;      // Đang trong Thiên Long Diệt Thế, CosmicUltimate cầm lái
    // Đang ở đoạn vung nhanh nhất của vuốt hoặc đuôi
    public bool IsStriking => combo != null && (plan[step].move == Move.Swing || plan[step].move == Move.Spin || plan[step].move == Move.Swoop || plan[step].state == "Pounce")
        && Mathf.Abs((Time.time - started) * Rate - plan[step].hit) < (plan[step].move == Move.Spin || plan[step].move == Move.Swoop ? 0.28f : 0.15f);
    // Đang dựng hai cẳng tay đỡ đòn, và đang lướt cánh qua đầu người chơi
    public bool IsGuarding => combo != null && plan[step].move == Move.Guard && (Time.time - started) * Rate > 0.18f;
    public bool IsSwooping => IsLeaping && combo != null && plan[step].move == Move.Swoop;
    public bool IsGrounded => !IsLeaping && controller.isGrounded;
    // Đang tỉnh táo dõi theo người chơi, để đầu ngoái theo
    public bool IsWatching => state == State.Fighting && flinchEnd == 0f && (combo == null || plan[step].move != Move.Spin);
    // Đang choáng và chưa ăn đòn kết liễu. Mỗi lần choáng chỉ một đòn
    public bool IsBroken => state == State.Fighting && Time.time < brokenUntil;
    public bool IsOpenTo(Vector3 attacker)
    {
        Vector3 way = Vector3.ProjectOnPlane(attacker - transform.position, Vector3.up);
        return IsBroken && way.magnitude <= deathblowRange && Vector3.Angle(transform.forward, way) < 100f;
    }
    // Giữa trán lúc đang gục, chỗ mũi kiếm đâm vào
    public Vector3 Brow => transform.position + transform.rotation * new Vector3(-0.2f, 3.6f, 2.1f);
    public string ComboName => combo == null ? "" : combo.name;
    public Vector3 PlayerPoint => defense.HitPoint;     // Vị trí dùng để xét đòn có chạm người chơi không
    public float Posture { get; private set; }
    public event System.Action Awoke, PhaseChanged, Died, Staggered;
    public event System.Action<Step, float> Swung;  // Đòn vừa vào thế, và còn bao nhiêu giây thì trúng
    public event System.Action<Vector3, float> Impact;
    public event System.Action<bool> Clashed;       // Kiếm người chơi chạm thế thủ. true là thế thủ vừa vỡ

    private State state;
    private PlayerStats player;
    private PlayerDefense defense;
    private CharacterController controller;
    private Animator anim;
    private MonsterFx fx;
    private CosmicUltimate cosmic;
    private DragonRebirth rebirth;
    private float ultimateReady;
    private float verticalSpeed, started, readyAt, flinchAt, flinchEnd, brokenUntil, parriedAt;
    private Combo combo, last;
    private Step[] plan;                // Các bước sẽ đánh: steps cộng nhánh kết đã chọn
    private int step, landed, used, branch = -1;
    private bool hitPending, reaching, branched;
    private Vector3 home, takeoff, landing, lookRest, planar, along;
    private bool restless;
    private float widen, hatch;
    private Cue noticed;
    private float noticedAt = float.NegativeInfinity;
    private float passed;               // Lướt được bao nhiêu mét thì ngang người chơi
    private float held, windup, turning, wantedTurn, openUntil, rethinkAt, counterAt, side = 1f;
    private float recentHits, spacing = 9f, crowded, retreatAt;     // crowded: người chơi đã bám sát thân bao nhiêu giây
    private readonly DragonMind mind = new DragonMind();
    private PlayerMovement legs;
    private PlayerCombat fighter;
    private bool wasSwinging;
    private LockOnTarget target;
    private float lookDistance;
    private float Rate => Phase == 1 ? 1f : 1.2f;
    // Hai giai đoạn đi đứng khác nhau: chiến tướng đi hai chân, dã thú bò bốn chi
    private string Stance => Phase == 2 && anim != null && anim == feralBody ? "Feral" : "Movement";
    private float Pursuit => Phase == 1 ? moveSpeed : feralSpeed;

    void Awake()
    {
        currentHealth = maxHealth;
        fx = GetComponent<MonsterFx>();
        cosmic = GetComponent<CosmicUltimate>();
        rebirth = GetComponent<DragonRebirth>();
        controller = GetComponent<CharacterController>();
        anim = GetComponentInChildren<Animator>();
        if (anim != null) anim.applyRootMotion = false;
        home = transform.position;
        target = GetComponent<LockOnTarget>();
        if (target == null) return;
        lookDistance = target.cameraDistance;
        if (target.cameraPoint != null) lookRest = target.cameraPoint.localPosition;
    }

    void Start()
    {
        player = FindFirstObjectByType<PlayerStats>();
        defense = FindFirstObjectByType<PlayerDefense>();
        if (player == null) return;
        fighter = player.GetComponent<PlayerCombat>();
        legs = player.GetComponent<PlayerMovement>();
        if (fighter != null) fighter.Cast += Notice;
    }

    void OnDestroy()
    {
        if (fighter != null) fighter.Cast -= Notice;
    }

    // Người chơi vừa vào thế của một chiêu lửa. Không phải lần nào cũng kịp phản ứng, để chiêu vẫn đáng dùng
    void Notice(int skill)
    {
        if (skill == PlayerCombat.Deathblow || Random.value > 0.6f) return;
        noticed = Phase == 1 ? Cue.Swung : skill == PlayerCombat.Wave ? Cue.Restless : Cue.Crowded;
        noticedAt = Time.time;
    }

    void Play(string clip, float speed = 1f, float fade = 0.15f, float from = 0f)
    {
        if (anim == null) return;
        anim.speed = IsInvulnerable ? 1f : Rate * speed;
        // Unity đếm điểm bắt đầu theo giây thật chứ không theo giây của clip, nên phải chia cho tốc độ.
        // Animator chỉ chạy tiếp từ khung sau, bù trước một khung để cú vung không trễ hơn lúc trúng đòn
        anim.CrossFadeInFixedTime(clip, fade, 0, from / anim.speed + Time.deltaTime);
    }

    void Update()
    {
        if (state == State.Dead)
        {
            // Chết giữa trời thì xác rơi xuống sàn
            Vector3 body = transform.position;
            body.y = Mathf.MoveTowards(body.y, home.y, 14f * Time.deltaTime);
            transform.position = body;
            return;
        }

        // Vuốt cắn vào đích hoặc nắm đấm chạm sàn: cả thân khựng lại một nhịp rồi mới đi tiếp
        if (held > 0f)
        {
            held -= Time.deltaTime;
            started += Time.deltaTime;
            if (anim != null) anim.speed = 0.04f;
            return;
        }

        mind.Pass(Time.deltaTime);
        recentHits = Mathf.MoveTowards(recentHits, 0f, 0.5f * Time.deltaTime);
        if (Time.time > parriedAt + postureRegenDelay)
            Posture = Mathf.MoveTowards(Posture, 0f, postureRegenRate * Time.deltaTime);

        Vector3 velocity = Vector3.zero;
        if (state == State.Changing) Rebirth(Time.time - started);
        else if (player == null || player.IsDead)
        {
            if (state != State.Asleep) Sleep();
        }
        else
        {
            Vector3 direction = player.transform.position - transform.position;
            direction.y = 0f;
            float distance = direction.magnitude;
            if (state == State.Asleep && distance <= sightRange) Roar(false);
            if (IsInvulnerable)
            {
                if (Time.time - started >= roarDuration) EndRoar();
            }
            else if (state == State.Fighting)
            {
                if (distance > loseRange && !IsCosmic) Sleep();
                else
                {
                    Vector3 wanted = Fight(direction, distance);
                    planar = combo != null && wanted != Vector3.zero ? wanted
                        : Vector3.MoveTowards(planar, wanted, (combo != null ? 16f : acceleration) * Rate * Time.deltaTime);
                    velocity = planar;
                }
                // Thân trùm to, đứng gần hơn mức này là người chơi lọt vào trong bụng nó, trượt ra cho tới khi thoát
                if (distance < 2.6f && state == State.Fighting && !IsLeaping)
                    velocity = (distance > 0.01f ? -direction.normalized : -transform.forward) * 6f;
            }
        }

        Steer();
        AimCamera();
        if (IsLeaping) return;
        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += gravity * Time.deltaTime;
        if (!HasFloor(velocity)) velocity = planar = Vector3.zero;
        velocity.y = verticalSpeed;
        controller.Move(velocity * Time.deltaTime);
    }

    // Thân nặng mấy tấn húc vào cột thì cột đổ chứ trùm không dừng lại
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.collider.TryGetComponent(out RuinColumn column)) column.Break(transform.position, 1.2f);
    }

    // Phía trước còn sàn không. Boss nhảy lùi và lượn vòng nên có lúc ra tới mép sân, bước hụt là rơi mãi
    bool HasFloor(Vector3 way)
    {
        way.y = 0f;
        if (way.sqrMagnitude < 0.01f) return true;
        return IsFloor(transform.position + way.normalized * Mathf.Max(2f, way.magnitude * 0.1f));
    }

    static bool IsFloor(Vector3 point) =>
        Physics.Raycast(point + Vector3.up, Vector3.down, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

    // Xoay có đà, rồi báo cho Animator biết đang đi hướng nào, xoay nhanh chậm ra sao
    void Steer()
    {
        turning = Mathf.MoveTowards(turning, wantedTurn, 1100f * Rate * Time.deltaTime);
        wantedTurn = 0f;
        transform.Rotate(0f, turning * Time.deltaTime, 0f);
        if (state != State.Fighting || IsLeaping) planar = Vector3.zero;
        if (anim == null) return;
        Vector3 local = transform.InverseTransformDirection(planar) / Rate;
        // Lùi hoặc đi ngang nhanh hơn bước chân trong clip thì phát clip nhanh lên, để chân không trượt trên sàn
        float pace = combo == null && state == State.Fighting && flinchEnd == 0f ? Mathf.Max(1f, local.magnitude / (Phase == 1 ? 1.9f : 3.1f)) : 1f;
        if (pace > 1f && local.z < 1f)
        {
            local /= pace;
            anim.speed = Rate * pace;
        }
        else if (combo == null && state == State.Fighting && flinchEnd == 0f) anim.speed = Rate;
        anim.SetFloat("MoveX", local.x, 0.12f, Time.deltaTime);
        anim.SetFloat("MoveZ", local.z, 0.12f, Time.deltaTime);
        anim.SetFloat("Turn", Mathf.Clamp(turning / 80f, -1f, 1f) * (1f - Mathf.Clamp01(planar.magnitude)), 0.12f, Time.deltaTime);
    }

    void Sleep()
    {
        state = State.Asleep;
        StopCombo();
        flinchEnd = 0f;
        Play(Stance);
    }

    void Roar(bool changing)
    {
        bool wake = state == State.Asleep;
        state = changing ? State.Changing : State.Intro;
        if (changing) Phase = 2;
        StopCombo();
        flinchEnd = readyAt = Posture = 0f;
        hitPending = changing;
        started = Time.time;
        Play(changing ? "Cocoon" : "Roar", 1f, changing ? 0.08f : 0.15f);
        if (changing && rebirth != null && anim != null) rebirth.Begin(anim);
        if (wake) Awoke?.Invoke();
        if (changing) ultimateReady = Time.time + DragonRebirth.End + 3f;       // Đợi trời tối hẳn, vì tuyệt kỹ nhớ bầu trời lúc đó để trả lại
        if (changing) PhaseChanged?.Invoke();
    }

    // Lột xác: cuộn thành trứng, vỏ nứt rồi nổ, bay vút lên xoè cánh gầm, giáng xuống bằng bốn chi. Bất tử suốt đoạn này
    void Rebirth(float elapsed)
    {
        if (rebirth != null) rebirth.Tick(elapsed);
        if (hitPending)
        {
            if (elapsed < DragonRebirth.Burst) return;
            hitPending = false;
            if (rebirth != null) rebirth.Shatter();
            TurnFeral();
            if (rebirth != null) rebirth.Born(anim);
            if (fx != null) fx.Feral();
            Wave(transform.position, 18f, 0f);
            // Luồng nổ hất người đứng gần văng ra, không gây sát thương
            Vector3 away = player == null ? Vector3.zero : Vector3.ProjectOnPlane(player.transform.position - transform.position, Vector3.up);
            if (legs != null && !player.IsDead && away.magnitude < 9f) legs.Knock((away.sqrMagnitude > 0.01f ? away.normalized : transform.forward) * 11f, 0.55f);
            IsLeaping = true;
            verticalSpeed = 0f;
            takeoff = landing = transform.position;
            controller.enabled = false;
            if (cosmic != null) cosmic.Gaze(true);
            return;
        }
        if (IsLeaping)
        {
            Vector3 toward = player == null ? transform.forward : Vector3.ProjectOnPlane(player.transform.position - transform.position, Vector3.up);
            // Người chơi chạy vào đứng ngay dưới chân thì đáp lùi ra trước mặt họ
            if (elapsed < DragonRebirth.Dive)
            {
                landing = takeoff;
                Vector3 clear = player == null ? Vector3.zero : Vector3.ProjectOnPlane(takeoff - player.transform.position, Vector3.up);
                if (player != null && clear.magnitude < 6f)
                {
                    Vector3 spot = player.transform.position + (clear.sqrMagnitude > 0.01f ? clear.normalized : -transform.forward) * 6f;
                    if (IsFloor(spot)) landing = new Vector3(spot.x, takeoff.y, spot.z);
                }
            }
            float down = Mathf.Clamp01((elapsed - DragonRebirth.Dive) / (DragonRebirth.Land - DragonRebirth.Dive));
            transform.position = Vector3.Lerp(takeoff, landing, down) + Vector3.up * DragonRebirth.Up(elapsed);
            // Vừa vọt lên vừa xoay trọn một vòng, dừng lại thì mặt đúng về phía người chơi
            float spin = 360f * (1f - Mathf.Pow(1f - Mathf.Clamp01((elapsed - DragonRebirth.Burst - 0.1f) / 1f), 2.4f));
            if (toward.sqrMagnitude > 0.5f) transform.rotation = Quaternion.LookRotation(toward) * Quaternion.Euler(0f, spin, 0f);
            if (elapsed >= DragonRebirth.Land)
            {
                transform.position = landing;
                IsLeaping = false;
                controller.enabled = true;
                if (cosmic != null) cosmic.Gaze(false);
                if (fx != null) fx.Touchdown(landing + transform.forward * 3f);
                Footfall(landing, 1.6f);
                Shake(landing, 1.8f);
            }
        }
        if (elapsed >= DragonRebirth.End) EndRoar();
    }

    void TurnFeral()
    {
        if (feralBody == null || anim == null || anim == feralBody) return;
        anim.gameObject.SetActive(false);
        anim = feralBody;
        anim.gameObject.SetActive(true);
        anim.applyRootMotion = false;
        anim.speed = 1f;
        anim.Play("Rebirth", 0, 0f);
    }

    void EndRoar()
    {
        hitPending = false;
        state = State.Fighting;
        Play(Stance);
    }

    Vector3 Fight(Vector3 direction, float distance)
    {
        if (flinchEnd > 0f)
        {
            if (Time.time < flinchEnd) return Vector3.zero;
            flinchEnd = 0f;
            Play(Stance);
        }
        if (combo == null)
        {
            crowded = distance < DragonMind.SwordReach ? crowded + Time.deltaTime : 0f;
            // Hết cửa đánh trả mà người chơi đuối sức hay còn đang ngã thì dồn tiếp luôn
            if (Time.time >= openUntil && legs != null && DragonMind.ShouldPress(player, legs)) readyAt = Mathf.Min(readyAt, Time.time + 0.2f);
            Counter(direction, distance);
        }
        if (combo == null && Time.time >= readyAt) ChooseCombo(distance);
        if (combo != null) return Advance(plan[step], direction, distance);

        Turn(direction, turnSpeed * 0.35f);
        return Roam(direction.normalized, distance);
    }

    // Giữa hai chuỗi đòn: đứng thở trước để người chơi có cửa đánh, sau đó tự giữ khoảng cách. Mặt luôn hướng về người chơi:
    // bị áp sát thì vừa lùi vừa vòng, ở đúng tầm thì lượn vòng rình, bị bỏ xa thì đuổi theo
    Vector3 Roam(Vector3 toward, float distance)
    {
        if (Time.time < openUntil) return Vector3.zero;
        if (Time.time >= rethinkAt)
        {
            rethinkAt = Time.time + Random.Range(1.2f, 2.4f) / Rate;
            if (Random.value < 0.4f) side = -side;
            spacing = DragonMind.Spacing(Phase, Posture / maxPosture, Random.value);
            restless = Phase == 2 && Random.value < 0.2f;
        }

        // shortcut: đi thẳng tới người chơi, không tránh vật cản, đổi sang NavMeshAgent khi có map
        if (Time.time >= readyAt && distance > 5f) return toward * Pursuit * Rate;
        if (distance > spacing + 4f) return toward * Pursuit * Rate;
        float gap = Mathf.Clamp((distance - spacing) * 0.6f, -2f, 1.5f);
        Vector3 around = Vector3.Cross(Vector3.up, toward) * side;
        Vector3 outward = Vector3.ProjectOnPlane(transform.position - home, Vector3.up);
        // Sát mép sân thì vòng về phía giữa sân chứ không lùi tiếp
        if (outward.magnitude > arenaRadius - 6f || !HasFloor(-toward * 60f))
        {
            if (Vector3.Dot(around, outward) > 0f) { side = -side; around = -around; }
            gap = Mathf.Max(gap, -0.3f);
        }
        float pace = Phase == 1 ? walkSpeed : prowlSpeed;
        // Chiến tướng đi thẳng tới lui, chỉ lệch bước một chút. Dã thú lượn vòng quanh con mồi
        Vector3 wanted = around * (Phase == 1 ? 0.45f : 1f) + toward * (Phase == 1 && Mathf.Abs(gap) < 0.25f ? 0f : gap);
        if (!HasFloor(wanted)) wanted = -outward;
        return wanted.normalized * (Mathf.Lerp(pace, pace * (Phase == 1 ? 1.5f : 1.25f), Mathf.Clamp01(-gap)) * Rate);
    }

    // Đòn đáp trả theo tình huống. Không cắt ngang cửa đánh trả của người chơi, và phải nghỉ một lúc mới lặp lại
    void Counter(Vector3 direction, float distance)
    {
        bool swinging = fighter != null && fighter.IsAttacking, swung = swinging && !wasSwinging;
        wasSwinging = swinging;
        if (Time.time < openUntil) return;

        Cue cue = Cue.None;
        // Phản đòn thì phải nghỉ mới lặp lại, còn nhảy giãn ra có nhịp nghỉ riêng
        if (Time.time - noticedAt < 0.35f) cue = noticed;
        else if (Time.time < counterAt) { }
        else if (recentHits >= 3f) cue = Cue.Pressed;
        else if (distance < 9f && Vector3.Angle(transform.forward, direction) > 115f) cue = Cue.Behind;
        else if (swung && distance < 7f && (Phase == 1 || HasFloor(-direction.normalized * 80f)) && Random.value < (Phase == 1 ? 0.45f : 0.6f)) cue = Cue.Swung;
        else if (restless && distance > 6f && Time.time < readyAt) cue = Cue.Restless;
        // Bị bám sát quá lâu, hoặc sắp choáng: nhảy giãn ra lấy lại khoảng cách
        if (cue == Cue.None && Time.time >= retreatAt && (crowded > (Phase == 1 ? 1.8f : 0.35f) || Posture > maxPosture * 0.6f && distance < DragonMind.SwordReach + 1f)) cue = Cue.Crowded;
        if (cue == Cue.None) return;

        Combo pick = null;
        float best = float.NegativeInfinity;
        foreach (Combo move in DragonCombos.All)
        {
            if (move.cue != cue || move.phase != Phase && move.phase != 0 || distance > move.range || !Landable(move.steps[0], direction.normalized, out Vector3 spot)) continue;
            // Nhảy giãn ra thì ưa chỗ gần giữa sân, để không tự dồn mình vào mép
            float score = cue == Cue.Crowded ? 5f * Random.value - Vector3.ProjectOnPlane(spot - home, Vector3.up).magnitude : Random.value;
            if (score <= best) continue;
            best = score;
            pick = move;
        }
        if (pick == null) return;
        recentHits = crowded = 0f;
        restless = false;
        noticedAt = float.NegativeInfinity;
        if (cue == Cue.Restless) { }
        else if (cue == Cue.Crowded) retreatAt = Time.time + (Phase == 1 ? Random.Range(7f, 10f) : Random.Range(3f, 5f));
        else counterAt = Time.time + (Phase == 1 ? 8f : 5f);
        Launch(pick);
    }

    // Nhảy né thì chỗ đáp phải còn sàn. Nhảy ngang mà một bên hết sàn thì đổi sang bên kia
    bool Landable(Step step, Vector3 toward, out Vector3 spot)
    {
        spot = transform.position;
        if (step.move != Move.Hop) return true;
        Vector3 Spot(float angle) => transform.position + Quaternion.Euler(0f, angle, 0f) * toward * step.dash;
        bool Clear(float angle) => IsFloor(transform.position + Quaternion.Euler(0f, angle, 0f) * toward * (step.dash + 2.5f));
        float turn = step.angle;
        if (step.state == "HopR")
        {
            // Bên nào còn sàn và gần giữa sân hơn thì sang bên đó
            bool left = Clear(-turn) && (!Clear(turn) || (Spot(-turn) - home).sqrMagnitude < (Spot(turn) - home).sqrMagnitude);
            side = left ? -1f : 1f;
            if (left) turn = -turn;
        }
        spot = Spot(turn);
        return Clear(turn);
    }

    void Turn(Vector3 direction, float speed)
    {
        if (direction == Vector3.zero) return;
        float angle = Vector3.SignedAngle(transform.forward, direction, Vector3.up);
        wantedTurn = Mathf.Clamp(angle * 5f, -speed, speed) * Rate;
    }

    // Rút bài: đủ một vòng mọi chuỗi đòn rồi mới lặp lại. Bài còn lại ngoài tầm thì áp sát chứ không lặp chuỗi cũ
    void ChooseCombo(float distance)
    {
        Combo[] all = DragonCombos.All;
        int deck = 0;
        for (int i = 0; i < all.Length; i++) if (all[i].phase == Phase && !all[i].ultimate && all[i].cue == Cue.None) deck |= 1 << i;
        if ((used & deck) == deck) used = 0;

        Combo pick = null;
        float total = 0f;
        for (int i = 0; i < all.Length; i++)
        {
            Combo move = all[i];
            if (move.phase != Phase || distance > move.range || move.cue != Cue.None) continue;
            if (move.ultimate)
            {
                if (Time.time < ultimateReady || currentHealth > maxHealth * ultimateHealth) continue;
                pick = move;
                break;
            }
            if ((used & 1 << i) != 0 || used == 0 && move == last) continue;
            float weight = mind.Weight(move, distance);
            total += weight;
            if (Random.value * total <= weight) pick = move;
        }
        if (pick == null) return;

        if (pick.ultimate) ultimateReady = Time.time + ultimateCooldown;
        used |= 1 << System.Array.IndexOf(all, pick);
        last = pick;
        Launch(pick);
    }

    void Launch(Combo move)
    {
        combo = move;
        plan = (Step[])move.steps.Clone();      // Bản riêng, vì độ trễ của từng bước thay đổi mỗi lần đánh
        if (move.ultimate)
        {
            // Đang giáp mặt thì lùi ra trước rồi mới tung, đứng xa hoặc sau lưng hết sàn thì tung luôn
            Vector3 toward = player.transform.position - transform.position;
            if (toward.magnitude > 9f || !HasFloor(-toward.normalized * 90f)) plan = new[] { plan[plan.Length - 1] };
        }
        branched = move.ends == null;
        Begin(0);
    }

    // Đánh hết phần chung thì chọn nhánh kết với tới được người chơi, tránh nhánh vừa dùng
    bool Branch(float distance)
    {
        if (branched) return false;
        branched = true;
        int pick = -1, count = 0;
        for (int pass = 0; pass < 2 && pick < 0; pass++)     // Lượt hai mới cho lặp lại nhánh lần trước
            for (int i = 0; i < combo.ends.Length; i++)
            {
                Step first = combo.ends[i][0];
                bool fits = first.Reaches(distance) && (distance > 4f || first.move != Move.Crash);
                if (fits && (pass == 1 || i != branch) && Random.Range(0, ++count) == 0) pick = i;
            }
        if (pick < 0) return false;
        branch = pick;
        int length = plan.Length;
        System.Array.Resize(ref plan, length + combo.ends[pick].Length);
        combo.ends[pick].CopyTo(plan, length);
        return true;
    }

    const float GuardBreak = 34f;       // Nhát chém mạnh từ mức này phá được thế thủ
    const float Burst = 0.15f;           // Giây cuối trước khi chạm đích luôn phát đúng tốc độ clip, lấy đà dài ngắn thì cú vung vẫn bung như nhau

    void Begin(int index)
    {
        step = index;
        if (plan[index].delay > 0f && Random.value < mind.DelayChance) plan[index].hit += plan[index].delay * Random.Range(0.5f, 1f);
        if (plan[index].state == "HopR" && side < 0f)
        {
            plan[index].state = "HopL";
            plan[index].angle = -plan[index].angle;
        }
        Step move = plan[index];
        if (move.move == Move.Cosmic && cosmic != null)
        {
            IsLeaping = true;           // Từ đây CosmicUltimate đặt boss ở đâu là ở đó, trọng lực không xen vào
            verticalSpeed = 0f;
            hitPending = false;
            started = Time.time;
            cosmic.Begin(anim, this.player.transform);
            return;
        }
        if (fx != null) fx.Charge(move.move == Move.Roar && move.state.StartsWith("Cast")
            || move.move == Move.Blast && move.wave > 0f);
        started = Time.time;
        hitPending = true;
        landed = 0;
        reaching = false;
        takeoff = transform.position;
        // Chỉ co giãn đoạn lấy đà. Nối đòn thì vào thẳng thế đã vặn người, để đà của đòn trước chảy sang đòn sau
        float lead = DragonCombos.Strike(move.state) - Burst, time = Mathf.Max(0.1f, move.hit - Burst);
        float from = Mathf.Max(index > 0 ? lead * 0.3f : 0f, lead - time * 1.5f);
        windup = (lead - from) / time;
        Play(move.state, windup, Mathf.Min(0.16f, time * 0.45f), from);

        Vector3 player = PlayerGround();
        along = Quaternion.Euler(0f, move.angle, 0f) * Vector3.ProjectOnPlane(player - takeoff, Vector3.up).normalized;
        Vector3 aside = Vector3.ProjectOnPlane(takeoff - player, Vector3.up).normalized;
        if (move.move == Move.Rise)
        {
            IsLeaping = true;
            verticalSpeed = 0f;
            Vector3 hover = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(player + aside * 20f - home, Vector3.up), arenaRadius);
            landing = new Vector3(home.x + hover.x, player.y + stormHeight, home.z + hover.z);
            if (cosmic != null) cosmic.Summon(anim, this.player.transform, landing);
        }
        else if (move.move == Move.Dive)
        {
            // Đáp xuống trước mặt người chơi, không đáp lên đầu
            landing = player + aside * 3.8f;
            if (!IsFloor(landing)) landing = player - aside * 3.8f;     // Người chơi đứng sát mép, trùm đang bay ở phía ngoài sàn
            Wave(landing, move.reach, 0f);
            Swung?.Invoke(move, move.hit / Rate);
        }
        else if (move.move == Move.Guard)
        {
            if (fx != null) fx.Brace();
        }
        else if (move.move != Move.Hop && move.move != Move.Blast) Swung?.Invoke(move, move.hit / Rate);
    }

    Vector3 PlayerGround()
    {
        Vector3 feet = player.transform.position;
        // Người chơi có thể đang nhảy khi bị chọn làm mục tiêu.
        return Physics.Raycast(feet + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit,
            10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point : feet;
    }

    // Mốc này để đuôi, vốn trễ hơn thân, quét qua phía trước đúng lúc trúng đòn
    static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Pow(Mathf.Clamp01(t), 1.6f));

    // Chạy bước hiện tại, trả về vận tốc lao tới
    Vector3 Advance(Step move, Vector3 direction, float distance)
    {
        if (move.move == Move.Cosmic && cosmic != null)
        {
            if (cosmic.Tick()) return Vector3.zero;
            started = float.NegativeInfinity;       // Xong tuyệt kỹ, đi thẳng xuống phần kết chuỗi đòn bên dưới
        }
        float elapsed = (Time.time - started) * Rate;
        float t = Mathf.Clamp01(elapsed / move.hit);
        Vector3 velocity = Vector3.zero;

        if (move.move == Move.Spin)
        {
            // Lấy đà chậm, xoay nhanh dần rồi hãm lại, đủ đúng một vòng
            float spin = move.hit * 1.4f;
            transform.Rotate(0f, 360f * (Ease(elapsed / spin) - Ease(elapsed / spin - Rate * Time.deltaTime / spin)), 0f);
        }
        // Vung ra rồi thì không ngoái theo người chơi nữa, né đúng lúc là thoát
        else if (move.move == Move.Hop || move.move == Move.Rise || hitPending && elapsed < move.hit - Burst || IsLeaping && !hitPending && move.move != Move.Swoop)
            Turn(direction, turnSpeed * (IsLeaping ? 0.7f : move.dash > 5f ? 0.6f : 0.5f));
        if (anim != null) anim.speed = Rate * (elapsed < move.hit - Burst ? windup : 1f);

        if (move.move == Move.Rise && hitPending)
            controller.Move(Vector3.Lerp(takeoff, landing, Mathf.SmoothStep(0f, 1f, t)) - transform.position);
        else if (move.move == Move.Dive && hitPending)
            controller.Move(Vector3.Lerp(takeoff, landing, t * t * t) - transform.position);   // Khựng lại rồi giáng thật nhanh
        else if (move.move == Move.Swoop) Glide(move, elapsed, direction);
        else if (move.move == Move.Crash && hitPending) Leap(move, t, direction, distance);
        else if (move.dash > 0f && move.move != Move.Crash)
        {
            // Bật đi rồi hãm dần, còn trượt thêm một đoạn sau khi chạm đích chứ không dừng khựng
            float s = Mathf.InverseLerp(move.move == Move.Hop ? 0.3f : 0.48f, move.move == Move.Hop ? 1f : 1.12f, elapsed / move.hit);
            float speed = move.dash / ((move.move == Move.Hop ? 0.7f : 0.64f) * move.hit) * 6f * s * (1f - s) * Rate;
            if (move.move != Move.Hop) speed = Mathf.Min(speed, (distance - 3.9f) / Mathf.Max(Time.deltaTime, 0.001f));
            if (speed > 0f) velocity = (move.move == Move.Hop ? along : direction.normalized) * speed;
        }

        while (combo != null && hitPending && elapsed >= move.hit + landed * move.gap)
        {
            landed++;
            hitPending = landed < move.hits;
            if (move.hits <= 1) held = 0.06f * move.Power;
            Strike(move);
        }
        // Vuốt còn đang quét: bước hụt vào tầm trong một phần mười giây sau đó vẫn trúng
        if (combo != null && reaching)
        {
            if (elapsed > move.hit + 0.1f) reaching = false;
            else Melee(move);
        }
        // Đòn có thể bị parry tới choáng ngay trong Strike
        if (combo == null || hitPending || elapsed < move.hit + Mathf.Max(0, move.hits - 1) * move.gap + move.after) return velocity;

        // Người chơi đã chạy khỏi tầm thì nối sang nhánh còn với tới, không có thì bỏ dở chứ không vung vào không khí
        if (step + 1 < plan.Length && !plan[step + 1].Reaches(distance)) System.Array.Resize(ref plan, step + 1);
        if (step + 1 < plan.Length || Branch(distance))
        {
            Begin(step + 1);
            return velocity;
        }
        // Đứng thở hết hai phần ba quãng nghỉ rồi mới đi lại, nghỉ thêm một lúc dài ngắn khác nhau để không đoán được nhịp
        // Vừa giãn ra thì không hở sườn, lượn vòng rình thêm rồi mới vào lại. Lách bóng là động tác giả, xong là vồ vào ngay
        bool left = combo.cue == Cue.Crowded, feint = combo.cue == Cue.Restless;
        openUntil = Time.time + combo.rest * (feint ? 0f : left ? 0.15f : 0.65f);
        readyAt = feint ? Time.time + Random.Range(0.1f, 0.6f) : Time.time + combo.rest + (left ? Random.Range(0.6f, 1.8f) : Phase == 1 ? Random.Range(0.3f, 1.5f) : Random.Range(0f, 0.8f));
        rethinkAt = 0f;
        StopCombo();
        Play(Stance, 1f, 0.3f);
        return velocity;
    }

    // Lướt cánh: đập một nhịp rời đất, lao sát mặt sàn xuyên qua chỗ người chơi, xé một nhát lúc ngang đầu rồi ngửa cánh đáp ở phía bên kia
    void Glide(Step move, float elapsed, Vector3 direction)
    {
        const float Hands = 3.2f;       // Vuốt ở trước chân bao nhiêu mét lúc xé
        float lift = move.hit * 0.36f, end = move.hit * 1.68f;
        if (elapsed < lift) return;
        if (elapsed >= end)
        {
            if (IsLeaping)
            {
                IsLeaping = false;
                controller.enabled = true;
                transform.position = landing;
                Footfall(landing, 1.5f);
                Shake(landing, 0.5f);
                if (fx != null) fx.Skid(landing, along);
            }
            Turn(direction, turnSpeed * 1.5f);
            return;
        }
        if (!IsLeaping)
        {
            IsLeaping = true;
            verticalSpeed = 0f;
            controller.enabled = false;     // Bay sát đầu người chơi, không để hai thân đẩy nhau
            takeoff = transform.position;
            Vector3 feet = PlayerGround();
            along = Vector3.ProjectOnPlane(feet - takeoff, Vector3.up).normalized;
            if (along == Vector3.zero) along = transform.forward;
            float past = 11f;
            while (past > 1f && !IsFloor(feet + along * past)) past -= 1.5f;
            // Lệch sang trái một chút để người chơi nằm dưới vuốt phải chứ không dưới bụng, máy quay thấy trọn cú xé
            Vector3 aside = Vector3.Cross(Vector3.up, along) * -1.3f;
            landing = feet + along * past + (IsFloor(feet + along * past + aside) ? aside : Vector3.zero);
            along = Vector3.ProjectOnPlane(landing - takeoff, Vector3.up).normalized;
            Stepped?.Invoke(takeoff, 1.7f);
            if (fx != null) fx.Skid(takeoff, -along);
        }
        float whole = Vector3.Dot(landing - takeoff, along), at = Mathf.Clamp(whole - Vector3.Dot(landing - PlayerGround(), along) - Hands, whole * 0.2f, whole * 0.85f);
        if (hitPending) passed = at; else at = passed;
        float mid = (move.hit - lift) / (end - lift), u = (elapsed - lift) / (end - lift), gone, high;
        if (u < mid)
        {
            float x = u / mid;
            gone = at * Mathf.Pow(x, 1.4f);
            high = 0.25f + 1.5f * Mathf.Sin(x * Mathf.PI) * (1f - 0.3f * x);
        }
        else
        {
            float x = (u - mid) / (1f - mid), power = Mathf.Clamp(1.4f * at / mid * (1f - mid) / Mathf.Max(whole - at, 0.1f), 1.2f, 3f);
            gone = at + (whole - at) * (1f - Mathf.Pow(1f - x, power));
            high = 0.25f * (1f - x) + 0.9f * Mathf.Sin(x * Mathf.PI);
        }
        transform.position = takeoff + along * gone + Vector3.up * (Mathf.Lerp(0f, landing.y - takeoff.y, u) + high);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(along), 720f * Time.deltaTime);
        if (fx != null) fx.Wake(transform.position, along, high);
    }

    // Nhún xuống, rời đất ở 40% thời gian, treo ở đỉnh rồi giáng xuống chỗ đã chốt lúc bật lên
    void Leap(Step move, float t, Vector3 direction, float distance)
    {
        const float Takeoff = 0.4f;
        if (t < Takeoff) return;
        if (!IsLeaping)
        {
            IsLeaping = true;
            verticalSpeed = 0f;
            takeoff = transform.position;
            landing = takeoff + direction.normalized * Mathf.Clamp(distance - (move.state == "Pounce" ? 4.2f : 3.6f), 0f, move.dash);
            landing.y = PlayerGround().y;
            Wave(landing, move.reach, 0f);
            Stepped?.Invoke(takeoff, 1.6f);
        }
        float s = Mathf.InverseLerp(Takeoff, 1f, t);
        float height = (move.state == "Pounce" ? 1.4f : hoverHeight * 0.6f) * (1f - Mathf.Pow(Mathf.Abs(2f * s - 1f), 2.6f));
        controller.Move(Vector3.Lerp(takeoff, landing, Mathf.SmoothStep(0f, 1f, s)) + Vector3.up * height - transform.position);
    }

    // Bàn chân hoặc cả thân nện xuống sàn, DragonParts báo theo xương chân thật
    public event System.Action<Vector3, float> Stepped;
    public void Footfall(Vector3 point, float strength) => Stepped?.Invoke(point, strength);

    void Strike(Step move)
    {
        Vector3 point = transform.position;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        switch (move.move)
        {
            case Move.Swing:
            case Move.Swoop:
                if (fx != null) fx.Cut(move);
                reaching = true;
                Melee(move);
                break;
            case Move.Spin:
                if (fx != null) fx.Cut(move);
                reaching = true;
                Melee(move);
                if (move.wave > 0f) Wave(point, move.wave, waveDamage);
                break;
            case Move.Slam:
            case Move.Fissure:
                // Parry được cú đập thì không có sóng chấn động, nếu không đỡ đúng vẫn mất máu
                if (Melee(move)) break;
                if (fx != null) fx.Smash(move);
                Shake(point, 0.8f * move.Power);
                if (move.move == Move.Slam) Wave(point, move.wave, waveDamage);
                else
                    for (int line = -1; line <= 1; line++)
                        for (int i = 0; i < 9; i++)
                        {
                            Vector3 run = Quaternion.Euler(0f, line * 22f, 0f) * forward;
                            Pillar(point + run * (3.5f + i * 2f), 16f, 0.95f, 5f, 0.25f + i * 0.07f, run);
                        }
                break;
            case Move.Rings:
                if (fx != null) fx.Smash(move);
                Shake(point, 0.8f);
                for (int ring = 0; ring < 3; ring++)
                    for (int i = 0, count = 6 + ring * 5; i < count; i++)
                        Pillar(point + Quaternion.Euler(0f, 360f * i / count, 0f) * forward * (4f + ring * 4f), move.damage, 1.4f, 14f, 0.8f + ring * 0.5f);
                for (int ring = 0; ring < 3; ring++) BossSound.Current?.Play("erupt", 1f, null, 1f - 0.07f * ring, 0f, 0.8f + ring * 0.5f, 0.5f);
                break;
            case Move.Roar:
                Shake(point, 1.2f);
                break;
            case Move.Blast:
                if (fx != null) fx.Charge(false);
                if (blast != null)
                    Instantiate(blast, point + Vector3.up * 5.5f + forward * 4.5f + transform.right *
                        (move.state == "PalmR" ? 1.6f : move.state == "PalmL" ? -1.6f : 0f), Quaternion.identity)
                        .Init(this, player, move.damage, move.wave, PlayerGround().y);
                break;
            case Move.Rain:
                Vector3 running = player.TryGetComponent(out CharacterController body) ? Vector3.ProjectOnPlane(body.velocity, Vector3.up) : Vector3.zero;
                foreach (Aim aim in Volley(landed, move.hits, PlayerGround(), running)) Bolt(aim.at, move.damage * (aim.radius > 3f ? 1.7f : 1f), aim.radius, aim.warning);
                Shake(transform.position, 0.35f);
                break;
            case Move.Dive:
                IsLeaping = false;
                if (fx != null) fx.Explode(point, 1.25f);
                Melee(move);
                Shake(point, 2f);
                Wave(point, move.wave, waveDamage);
                break;
            case Move.Crash:
                IsLeaping = false;
                if (fx != null) fx.Smash(move);
                if (fx != null && move.state == "Pounce") fx.Skid(point + forward * 4.5f, -forward);
                Melee(move);
                Shake(point, move.Power);
                if (move.wave > 0f) Wave(point, move.wave, waveDamage);
                break;
            case Move.Hop:
                Footfall(point, 1.3f);
                break;
        }
    }

    public struct Aim { public Vector3 at; public float radius, warning; }

    // Một đợt sét. Đợt nào tay cũng giật sét xuống sân ở xa, nhưng cứ hai đợt mới có một tia nhắm người chơi, lần thì đúng chỗ đứng,
    // lần thì đón đầu, để chạy thoát tia này rồi mới phải lo tia sau. Tia phá sân rơi ngoài quãng chạy kịp trong lúc báo.
    // Đợt cuối là một tia khổng lồ
    public static List<Aim> Volley(int volley, int volleys, Vector3 feet, Vector3 running)
    {
        var aims = new List<Aim>();
        int left = volleys - volley;
        bool final = left == 0 && volleys > 3;
        if (left % 2 == 0)
            aims.Add(new Aim { at = feet + (left % 4 == 2 ? Vector3.ClampMagnitude(running * 0.5f, 4f) : Vector3.zero), radius = final ? 3.8f : 2f, warning = final ? 1.2f : 1f });
        float turn = Random.value * 360f;
        for (int i = 0; i < 4; i++)
            aims.Add(new Aim
            {
                at = feet + Quaternion.Euler(0f, turn + i * 90f + Random.Range(-20f, 20f), 0f) * Vector3.forward * (i % 2 == 0 ? Random.Range(9f, 13f) : Random.Range(14f, 24f)),
                radius = i % 2 == 0 ? 1.9f : 2.6f, warning = Random.Range(1f, 1.3f)
            });
        return aims;
    }

    void Bolt(Vector3 point, float damage, float radius, float warning)
    {
        if (!IsFloor(point)) return;
        Pillar(point, damage, radius, 18f, warning);
        if (cosmic != null) cosmic.Aim(point, warning, radius);
    }

    // Trả về true nếu bị parry
    bool Melee(Step move)
    {
        Vector3 offset = PlayerPoint - transform.position;
        offset.y = 0f;
        if (offset.magnitude > move.reach || Vector3.Angle(transform.forward, offset) > move.angle) return false;
        reaching = false;
        if (!HitPlayer(move.damage, transform.position, true)) return false;
        // Bị gạt đòn: tay khựng lại, người giật ra sau. Gạt tới choáng thì combo đã bị huỷ
        if (combo != null)
        {
            held = 0.14f;
            Flinch();
        }
        return true;
    }

    // Lớp cộng thêm, chồng lên động tác đang chạy chứ không cắt ngang nó
    void Flinch()
    {
        if (anim != null && anim.layerCount > 1) anim.Play("Flinch", 1, 0f);
    }

    internal void Pillar(Vector3 point, float damage, float radius, float height, float warning, Vector3 run = default)
    {
        if (lightPillar == null) return;
        LightPillar pillar = Instantiate(lightPillar, point, Quaternion.identity);
        pillar.radius = radius;
        pillar.height = height;
        pillar.warning = warning;
        pillar.run = run;
        pillar.Init(this, player, damage);
    }

    public void Wave(Vector3 point, float radius, float damage)
    {
        if (shockwave != null)
            Instantiate(shockwave, point, Quaternion.identity).Init(this, player, radius, damage);
        if (damage > 0f) BossSound.Current?.Play("wave", Mathf.Clamp01(radius / 14f), point, radius > 15f ? 0.8f : 1f);
    }

    public void Shake(Vector3 point, float strength) => Impact?.Invoke(point, strength);

    // Trùm bay lên thì camera chỉ ngước theo một phần và lùi ra, để vẫn thấy chỗ đứng mà né
    void AimCamera()
    {
        if (target == null || target.cameraPoint == null || IsCosmic || cosmic != null && cosmic.IsFraming) return;
        float height = Mathf.Max(0f, transform.position.y - home.y);
        target.cameraPoint.localPosition = lookRest + Vector3.down * (height * 0.75f);
        // Lướt sát đầu hoặc cào sát người thì máy quay lùi thêm, không thì thân trùm lấp kín khung hình
        widen = Mathf.MoveTowards(widen, combo != null && (plan[step].move == Move.Swoop || Phase == 2 && plan[step].move == Move.Swing) ? 1f : 0f, 2.5f * Time.deltaTime);
        hatch = Mathf.MoveTowards(hatch, state == State.Changing && !IsLeaping ? 1f : 0f, 0.7f * Time.deltaTime);      // Lại gần quả trứng mà nhìn vỏ nứt
        target.cameraDistance = lookDistance - 3f * Mathf.SmoothStep(0f, 1f, hatch) + Mathf.Min(height, 7f) + 2.4f * Mathf.SmoothStep(0f, 1f, widen);
    }

    void StopCombo()
    {
        if (fx != null) fx.Charge(false);
        if (cosmic != null)
        {
            cosmic.Stop();
            cosmic.Dismiss();
        }
        combo = null;
        if (IsLeaping && controller != null) controller.enabled = true;     // Bị ngắt giữa cú lướt cánh
        hitPending = IsLeaping = reaching = false;
        held = 0f;
    }

    // Ngắt đòn đang đánh. Đang nhảy bổ thì trọng lực kéo trùm rơi xuống
    public void CancelAttack()
    {
        if (combo == null) return;
        StopCombo();
        Play(Stance);
    }

    // canGuard: đòn đỡ hoặc parry được. Sóng chấn động và cột sáng thì không. Trả về true nếu bị parry
    public bool HitPlayer(float damage, Vector3 from, bool canGuard)
    {
        if (state != State.Fighting || player == null || player.IsDead || damage <= 0f) return false;
        HitResult result = defense.ReceiveHit(from, damage, canGuard);
        if (canGuard) mind.Saw(result);
        if (canGuard && (result == HitResult.Damaged || result == HitResult.Blocked)) BossSound.Current?.Maul(PlayerPoint, damage);
        if (result != HitResult.Parried) return false;
        AddPosture(parryPosture);
        return true;
    }

    public void AddPosture(float amount)
    {
        parriedAt = Time.time;
        Posture += amount;
        if (Posture < maxPosture) return;

        Posture = 0f;
        CancelAttack();
        brokenUntil = Time.time + staggerDuration;
        Reel(staggerDuration);
    }

    void Reel(float seconds)
    {
        flinchEnd = flinchAt = Time.time + seconds;     // Bị chém lúc choáng cũng không tỉnh sớm
        Play("Stagger");
        Staggered?.Invoke();
        if (anim != null) anim.speed = 2f / seconds;    // State Stagger dài 2 giây, kéo cho vừa lúc choáng
    }

    // Đòn kết liễu bắt đầu: ghìm trùm ở thế gục cho tới khi kiếm rút ra. Trả về chỗ người chơi phải bay tới
    public Vector3 Pin(float seconds, float reach)
    {
        brokenUntil = 0f;
        flinchEnd = flinchAt = Time.time + seconds;
        Play("Stagger", 0.4f / Rate, 0.25f, 0.7f);
        Vector3 spot = Brow + transform.forward * (reach - 2.1f);
        return new Vector3(spot.x, transform.position.y, spot.z);
    }

    // Kiếm rút ra: mất máu, chưa chết và chưa sang giai đoạn hai thì ngửa ra choáng thêm một nhịp
    public void Rip(float damage)
    {
        TakeDamage(damage);
        if (state == State.Fighting) Reel(1.6f);
    }

    // Cho cửa sổ xem thử: đưa boss vào đúng điều kiện rồi để AI tự tung tuyệt kỹ
    public Animator Body => anim;
    public void Unleash()
    {
        CancelAttack();     // Đang thủ thì đòn dưới đây bị giảm, không cạn nổi thanh máu
        if (Phase == 1) TakeDamage(maxHealth);
        else ultimateReady = 0f;
        currentHealth = Mathf.Min(currentHealth, maxHealth * ultimateHealth);
        readyAt = openUntil = 0f;
    }

    public void TakeDamage(float amount)
    {
        if (currentHealth <= 0f || IsInvulnerable || amount <= 0f) return;
        bool blocked = IsGuarding && player != null && Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(player.transform.position - transform.position, Vector3.up)) < 80f;
        if (blocked)
        {
            bool broken = amount >= GuardBreak;
            if (fx != null) fx.Clash(player.transform.position, broken);
            Clashed?.Invoke(broken);
            amount *= broken ? 0.6f : 0.15f;
            if (broken) AddPosture(parryPosture * 1.3f);
            blocked = !broken;
        }
        currentHealth = Mathf.Max(currentHealth - amount, 0f);
        if (Phase == 1 && currentHealth <= 0f)
        {
            currentHealth = maxHealth;
            Roar(true);
        }
        else if (currentHealth <= 0f)
        {
            state = State.Dead;
            StopCombo();
            Play("Die");
            if (TryGetComponent(out LockOnTarget target)) target.enabled = false;
            GetComponent<CharacterController>().enabled = false;
            Died?.Invoke();
            if (Application.isPlaying) Destroy(gameObject, 8f);
        }
        else if (state == State.Asleep) Roar(false);
        else if (blocked)
        {
            // Lưỡi kiếm vừa dội khỏi tay giáp là đòn phản ra luôn, không đợi hết thế thủ
            held = 0f;
            Begin(step + 1);
            Flinch();
        }
        else if (combo != null || Time.time < flinchAt)
        {
            recentHits++;
            Flinch();
        }
        else
        {
            flinchAt = Time.time + 4f;
            flinchEnd = Time.time + 0.4f / Rate;
            recentHits++;
            Play("Hit");
        }
    }
}
