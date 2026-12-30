using System;
using UnityEngine;

public enum HitResult { PerfectDodge, Dodged, Parried, Blocked, Damaged }

// Phòng thủ kiểu Sekiro: giữ chuột phải để đỡ, bấm sát lúc trúng đòn để parry, né sát lúc trúng đòn để lại bóng mờ
public class PlayerDefense : MonoBehaviour
{
    const int UpperBody = 1;                    // Lớp trong Animator

    [Header("Guard & Parry")]
    public float parryWindow = 0.2f;            // Bấm trước khi trúng đòn chừng này giây là parry
    public float guardStamina = 20f;            // Stamina mất khi đỡ một đòn

    [Header("Dodge")]
    public float dodgeInvulnerable = 0.3f;      // Miễn đòn chừng này giây đầu cú né
    public float perfectDodgeWindow = 0.15f;    // Đòn tới trong chừng này giây đầu là né hoàn hảo
    public float perfectDodgeStamina = 20f;     // Trả lại stamina của cú né

    [Header("Ki")]
    public float parryKi = 12f;
    public float perfectDodgeKi = 15f;

    [Header("Knockback")]
    public float knockback = 0.85f;             // Nhân với lực đẩy lùi của mọi đòn

    public event Action PerfectDodged;
    public event Action<Vector3> Parried;       // Hướng từ người chơi tới địch
    public event Action<float, bool> Struck;    // Lực của đòn trúng người, có đỡ được không

    // Né hoàn hảo tính theo chỗ bắt đầu né: đòn của địch chém trúng cái bóng
    public Vector3 HitPoint => DodgeTime <= perfectDodgeWindow ? dodgeStart : transform.position;

    // Đã né được bao lâu, không né thì là vô cực
    private float DodgeTime => movement.IsDodging ? Time.time - dodgeStartTime : Mathf.Infinity;

    private PlayerStats stats;
    private PlayerMovement movement;
    private PlayerCombat combat;
    private AfterImage afterImage;
    private Animator anim;
    private Vector3 dodgeStart;
    private float dodgeStartTime;
    private float guardPressTime = -Mathf.Infinity;
    private bool guarding;
    private int parries;
    private float safeUntil;                    // Đang ngã và mới đứng dậy thì không trúng thêm đòn nào

    void Start()
    {
        stats = GetComponent<PlayerStats>();
        movement = GetComponent<PlayerMovement>();
        combat = GetComponent<PlayerCombat>();
        afterImage = GetComponent<AfterImage>();
        anim = GetComponentInChildren<Animator>();
        movement.Dodged += OnDodged;
    }

    void Update()
    {
        bool canGuard = !stats.IsDead && !combat.IsExecuting && !movement.IsDodging && (guarding || !movement.IsStunned || movement.IsBraced);
        if (canGuard && Input.GetMouseButtonDown(1))
        {
            guardPressTime = Time.time;
            if (combat.IsAttacking)
            {
                combat.Cancel();
                anim.CrossFadeInFixedTime("Movement", 0.1f);
            }
        }

        guarding = canGuard && !combat.IsAttacking && Input.GetMouseButton(1);
        anim.SetBool("Guard", guarding);
    }

    void OnDodged()
    {
        dodgeStart = transform.position;
        dodgeStartTime = Time.time;
        afterImage.Capture();
    }

    // Địch gọi hàm này đúng lúc đòn chạm người chơi. Đòn có canGuard = false thì chỉ né được
    public HitResult ReceiveHit(Vector3 attacker, float damage, bool canGuard)
    {
        if (Time.time < safeUntil || combat.IsExecuting) return HitResult.Dodged;
        canGuard &= Vector3.Dot(transform.forward, attacker - transform.position) > 0f;
        HitResult result = Judge(DodgeTime, canGuard ? Time.time - guardPressTime : Mathf.Infinity, canGuard && guarding);

        // Hết stamina thì vỡ thế đỡ
        if (result == HitResult.Blocked && !stats.UseStamina(guardStamina)) result = HitResult.Damaged;

        switch (result)
        {
            case HitResult.PerfectDodge:
                afterImage.Show();
                stats.RestoreStamina(perfectDodgeStamina);
                stats.GainKi(perfectDodgeKi);
                PerfectDodged?.Invoke();
                break;
            case HitResult.Parried:
                movement.Brace(Away(attacker) * 2.4f, 0.14f, 0.8f, parries++ % 2 == 0 ? "Parry1" : "Parry2");   // Hất lên bên phải rồi ép xuống bên trái
                stats.GainKi(parryKi);
                Parried?.Invoke(-Away(attacker));
                break;
            case HitResult.Damaged:
                stats.TakeDamage(damage);
                Reel(attacker, damage / 20f);
                break;
            case HitResult.Blocked:
                anim.CrossFadeInFixedTime("GuardHit", 0.03f, UpperBody);
                movement.Knock(Away(attacker) * (knockback * 4f * damage / 20f), 0.15f);
                Struck?.Invoke(damage / 20f, true);
                break;
        }
        return result;
    }

    Vector3 Away(Vector3 attacker) => Vector3.ProjectOnPlane(transform.position - attacker, Vector3.up).normalized;

    // Đòn nhẹ chỉ giật vai, đòn vừa bật ngửa, đòn nặng hất ngã
    void Reel(Vector3 attacker, float force)
    {
        Struck?.Invoke(force, false);
        if (stats.IsDead || combat.IsCasting) return;       // Đang tung chiêu thì vẫn mất máu nhưng không bị ngắt
        if (force < 0.65f)
        {
            anim.CrossFadeInFixedTime("Hit", 0.04f, UpperBody);
            return;
        }
        bool heavy = force >= 1.2f;
        combat.Cancel();
        guarding = false;
        movement.Knock(Away(attacker) * (knockback * (heavy ? 5f + 3f * force : 6f)), heavy ? 1.7f : 0.5f, heavy ? "Knockdown" : "Hurt");
        safeUntil = Time.time + (heavy ? 2f : 0.6f);
    }

    // shortcut: bấm chuột phải liên tục vẫn parry được, thêm thời gian phạt khi thấy quá dễ
    public HitResult Judge(float dodgeTime, float guardTime, bool isGuarding)
    {
        if (dodgeTime <= perfectDodgeWindow) return HitResult.PerfectDodge;
        if (dodgeTime <= dodgeInvulnerable) return HitResult.Dodged;
        if (guardTime <= parryWindow) return HitResult.Parried;
        return isGuarding ? HitResult.Blocked : HitResult.Damaged;
    }
}
