using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerCombat : MonoBehaviour
{
    // Chuỗi mười nhát như một bài múa kiếm liền mạch: lướt chém chéo, bật xoay vòng, phóng lên hất, nằm sấp xoay ngang trên không, xoay đáp chém,
    // quét sát đất, lộn ngược hất kiếm, bánh xe trên không rồi đáp một chân, bay xuyên thẳng người, lộn xoắn thật cao bổ sập.
    // Sau đó là ba chiêu: kiếm khí, chấn địa, trảm thiên, rồi đòn kết liễu dành cho kẻ đang choáng. Nhịp của từng đòn nằm trong bảng động tác
    static readonly string[] Strikes = { "Attack1", "Attack2", "Attack3", "Attack4", "Attack5", "Attack6", "Attack7", "Attack8", "Attack9", "Attack10", "Skill1", "Skill2", "Skill3", "Deathblow" };
    static readonly KeyCode[] SkillKeys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3 };
    public const int Thrust = 8, Finisher = 9, Wave = 10, Quake = 11, Cleave = 12, Deathblow = 13;

    // Những nhát vừa chém vừa đáp xuống từ trên không
    public static bool Lands(int step) => step == 1 || step == 4 || step == 6 || step == 7;

    [Header("References")]
    public PlayerStats stats;
    public PlayerMoveSet moves;

    [Header("Attack Settings")]
    public float attackStamina = 5f;
    public float inputBuffer = 0.3f;    // Bấm sớm trong khoảng này vẫn được tính
    public float attackDamage = 20f;
    public float hitRadius = 1.1f;

    [Header("Skills")]
    public float[] skillKi = { 30f, 50f, 100f };
    public float hitKi = 8f;            // Khí nhận được khi chém thường trúng, nhân với lực của đòn
    public SwordWave wave;
    public float quakeRadius = 6f;
    public float cleaveLength = 9f;

    public event Action<int> Cast;              // Vừa vào thế của một chiêu
    public event Action<int> Swung;
    public event Action SwingEnded;
    public event Action<int> Reached;           // Lúc lưỡi kiếm nhanh nhất, trúng hay trượt cũng gọi
    public event Action<Vector3, float> Hit;    // Điểm chạm, lực của đòn

    public bool IsAttacking => step >= 0;
    public bool IsCasting => step >= Wave;
    public bool CanCancel => IsAttacking && Elapsed >= strike.next;
    public float Power => IsAttacking ? strike.power : 0f;
    public Monster Prey => step == Deathblow ? prey : null;             // Kẻ đang ăn đòn kết liễu
    public bool IsExecuting => step == Deathblow && !CanCancel;         // Suốt đòn kết liễu không ai đụng tới được

    // Vận tốc bước theo đúng động tác, trong hệ của nhân vật, nhờ vậy chân không trượt trên sàn
    public Vector3 Stride
    {
        get
        {
            if (!IsAttacking || Time.deltaTime <= 0f) return Vector3.zero;
            float before = Elapsed - Time.deltaTime;
            Vector3 moved = strike.Travel(Mathf.Min(Elapsed, leaping ? strike.hit : Elapsed)) - strike.Travel(before);
            // Đòn kết liễu: quãng bay tới kéo giãn cho vừa chỗ con quái đứng
            if (leaping) moved = transform.InverseTransformDirection(leap) * (moved.z / strike.Travel(strike.hit).z);
            return moved / Time.deltaTime;
        }
    }

    private bool leaping => step == Deathblow && Elapsed - Time.deltaTime < strike.hit;

    private Animator anim;
    private PlayerMovement movement;
    private PlayerMoveSet.Move strike;
    private Monster prey;
    private Vector3 leap;
    private int step = -1;
    private int phase;                  // 0: lấy đà, 1: đang vung, 2: đã chém, 3: thu kiếm
    private float startTime;
    private float pressedAt = -Mathf.Infinity;
    private int wanted = -1;            // Chiêu vừa bấm, -1 là chém thường

    private float Elapsed => Time.time - startTime;

    void Start()
    {
        anim = GetComponentInChildren<Animator>();
        movement = GetComponent<PlayerMovement>();
    }

    void Update()
    {
        if (IsAttacking) Advance();

        // Giữ chuột thì chém tiếp cả chuỗi, không phải bấm từng nhát, nhưng không đè lên chiêu vừa bấm
        if (Input.GetMouseButtonDown(0) || IsAttacking && !IsCasting && Time.time - pressedAt > inputBuffer && Input.GetMouseButton(0)) Press(-1);
        for (int i = 0; i < SkillKeys.Length; i++)
            if (Input.GetKeyDown(SkillKeys[i])) Press(Wave + i);

        bool ready = !movement.IsStunned && (!IsAttacking || CanCancel && !movement.WantsDodge);
        if (ready && !movement.IsDodging && Time.time - pressedAt <= inputBuffer) TryAttack();
    }

    void Press(int skill)
    {
        wanted = skill;
        pressedAt = Time.time;
    }

    void TryAttack()
    {
        if (wanted >= Wave && movement.IsAirborne) return;      // Đợi chạm đất rồi mới tung chiêu
        pressedAt = -Mathf.Infinity;
        Monster broken = wanted < Wave && !movement.IsAirborne ? FindBroken() : null;
        if (broken == null && stats != null && !(wanted >= Wave ? stats.UseKi(skillKi[wanted - Wave]) : stats.UseStamina(attackStamina))) return;

        int next = broken != null ? Deathblow : wanted >= Wave ? wanted : IsCasting ? 0 : (step + 1) % Wave;
        // Nối đúng nhịp thì hai động tác trùng tư thế, hoà nhanh để không mất đà của lưỡi kiếm
        float blend = IsAttacking && next == step + 1 && Elapsed < strike.next + 0.05f ? 0.03f : 0.08f;
        Cancel();
        step = next;
        strike = moves.Find(Strikes[step]);
        startTime = Time.time;
        prey = broken;
        if (prey != null) leap = prey.Pin(strike.to + 0.3f, strike.reach) - transform.position;
        if (IsCasting) Cast?.Invoke(step);
        if (anim == null) return;
        anim.CrossFadeInFixedTime(strike.name, blend);
        anim.CrossFadeInFixedTime("Empty", 0.07f, 1);          // Chém ngay giữa đòn phản thì tay phải theo nhát chém
    }

    // Kẻ đang choáng đứng trong tầm kết liễu
    Monster FindBroken()
    {
        foreach (LockOnTarget target in LockOnTarget.All)
            if (target.TryGetComponent(out Monster monster) && monster.IsOpenTo(transform.position)) return monster;
        return null;
    }

    void Advance()
    {
        if (phase == 0 && Elapsed >= strike.from)
        {
            phase = 1;
            Swung?.Invoke(step);
        }
        if (phase == 1 && Elapsed >= strike.hit)
        {
            phase = 2;
            Reached?.Invoke(step);
            CheckHit();
        }
        if (phase == 2 && Elapsed >= strike.to)
        {
            phase = 3;
            // Lúc đâm chưa mất máu, giật kiếm ra mới mất
            if (Prey != null)
            {
                Hit?.Invoke(prey.Brow, Power);
                prey.Rip(attackDamage * Power);
            }
            SwingEnded?.Invoke();
        }
        if (Elapsed >= strike.end)
        {
            Cancel();
            if (anim != null) anim.CrossFadeInFixedTime("Movement", 0.2f);
        }
    }

    // Ngắt đòn đang đánh, dùng khi né hoặc nối đòn
    public void Cancel()
    {
        if (phase == 1 || phase == 2) SwingEnded?.Invoke();
        step = -1;
        phase = 0;
        pressedAt = -Mathf.Infinity;    // Đỡ hoặc né rồi thì lần bấm chém cũ không còn tính
    }

    void OnDisable() => Cancel();

    void CheckHit()
    {
        Vector3 chest = transform.position + Vector3.up * 1.1f;
        int enemy = LayerMask.GetMask("Enemy");
        if (step == Deathblow) return;
        if (step == Wave) Instantiate(wave, chest + transform.forward * 0.8f, transform.rotation).Launch(this, Power);
        else if (step == Quake) Strike(Physics.OverlapSphere(chest, quakeRadius, enemy), chest, Power);
        else if (step == Cleave) Strike(Physics.OverlapCapsule(chest, chest + transform.forward * cleaveLength, 1.5f, enemy), chest, Power);
        else if (Strike(Physics.OverlapSphere(chest + transform.forward * strike.reach, hitRadius, enemy), chest, Power)) stats.GainKi(hitKi * Power);
    }

    // from: chỗ nhát chém đi ra, để tia lửa nằm trên da địch chứ không chìm vào trong. Trả về có trúng ai không
    public bool Strike(Collider[] others, Vector3 from, float power)
    {
        var damaged = new HashSet<Monster>();
        foreach (Collider other in others)
        {
            Monster monster = other.GetComponentInParent<Monster>();
            if (monster != null && !damaged.Add(monster)) continue;
            Hit?.Invoke(other.ClosestPoint(from), power);
            if (monster != null) monster.TakeDamage(attackDamage * power);
        }
        return others.Length > 0;
    }
}
