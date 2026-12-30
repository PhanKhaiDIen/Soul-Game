using System;
using System.Collections;
using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    // Tốc độ mặt đất (m/s) mà bàn chân trong clip khớp, đo lúc chân đang chạm đất
    const float RunClipSpeed = 4.12f, SprintClipSpeed = 6f, StrafeClipSpeed = 3.05f;

    [Header("Movement")]
    public float walkSpeed = 4.5f;
    public float runSpeed = 7f;
    public float acceleration = 30f;    // Càng lớn thì xuất phát và dừng càng gắt
    public float turnSharpness = 14f;   // Càng lớn thì xoay người càng nhanh

    [Header("Dodge Settings")]
    public float dodgeForce = 7.5f;     // Lực lướt
    public float dodgeDuration = 0.65f; // Thời gian diễn ra cú lướt
    public float dodgeCooldown = 0.2f;  // Thời gian nghỉ giữa 2 lần né
    public float dodgeBuffer = 0.3f;    // Bấm né sớm giữa nhát chém vẫn được tính
    private float lastDodgeTime;
    private float dodgePressedAt = -Mathf.Infinity;

    [Header("Jump & Gravity")]
    public float jumpHeight = 2.5f;
    public float gravity = -35f;        // Trọng lực mạnh để chân bám đất tốt

    public event Action Dodged, Jumped, Landed;

    public bool IsDodging { get; private set; }
    public bool IsStunned => Time.time < stunEnd;   // Đang bị đòn đánh bật, chưa điều khiển được
    public bool IsBraced => reeling && Time.time < poseEnd;     // Đang trong đòn phản, thoát ra lúc nào cũng được
    public bool IsAirborne => airTime > 0.15f;      // Bỏ qua lúc hụt chân ngắn trên dốc
    public float Speed => planarVelocity.magnitude;
    public bool WantsDodge => Time.time - dodgePressedAt <= dodgeBuffer;

    private CharacterController controller;
    private PlayerStats stats;          // Yêu cầu phải có script PlayerStats trên cùng Object
    private PlayerCombat combat;
    private Vector3 velocity;           // Chỉ dùng trục Y: rơi và nhảy
    private Vector3 planarVelocity;     // Vận tốc trên mặt đất, tăng giảm dần cho mượt
    private Vector3 moveDirection;
    private bool isGrounded;
    private float airTime;
    private float stunEnd;
    private float poseEnd;
    private bool reeling, down;         // Đang trong động tác trúng đòn, đang ngã
    private Animator anim;
    private Transform cam;
    private LockOn lockOn;

    void Start()
    {
        cam = Camera.main.transform;
        controller = GetComponent<CharacterController>();
        stats = GetComponent<PlayerStats>();
        combat = GetComponent<PlayerCombat>();
        anim = GetComponentInChildren<Animator>();
        lockOn = GetComponent<LockOn>();

        // Khóa chuột
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.C)) dodgePressedAt = Time.time;

        // 1. Kiểm tra mặt đất
        CheckGround();

        // 2. Nếu đang né (Dodge) thì DodgeRoutine tự di chuyển nhân vật
        if (IsDodging) return;

        if (Reel()) return;

        // 3. Lấy Input di chuyển
        float inputX = Input.GetAxisRaw("Horizontal");
        float inputY = Input.GetAxisRaw("Vertical");

        // Tính hướng di chuyển theo hướng camera, hoặc theo hướng tới mục tiêu khi đang khóa
        Transform foe = combat != null && combat.Prey != null ? combat.Prey.transform : lockOn != null && lockOn.Target != null ? lockOn.Target.transform : null;
        bool locked = foe != null;
        Vector3 forward = locked ? foe.position - transform.position : cam.forward;
        forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        moveDirection = (forward * inputY + Vector3.Cross(Vector3.up, forward) * inputX).normalized;

        // Đang khóa thì luôn nhìn vào mục tiêu, trừ lúc chạy nhanh. Không khóa thì nhìn theo hướng chạy
        bool attacking = combat != null && combat.IsAttacking;
        bool sprinting = !attacking && Input.GetKey(KeyCode.LeftShift) && moveDirection != Vector3.zero;
        bool strafing = locked && !sprinting;
        TurnTowards(strafing ? forward : moveDirection, attacking && !locked ? turnSharpness * 0.3f : turnSharpness);

        // 4. Gọi các hàm xử lý
        HandleMovement(sprinting, attacking);
        UpdateAnimator(strafing);
        if (!attacking) HandleJump();
        if (!attacking || combat.CanCancel) HandleDodge();
        ApplyMotion();
    }

    // Bị đánh bật ra: trượt theo lực rồi chậm dần. state là động tác cả thân, để trống thì giữ nguyên tư thế
    public void Knock(Vector3 push, float stun, string state = null)
    {
        StopAllCoroutines();            // Trúng đòn giữa cú né thì cú né dừng luôn
        IsDodging = false;
        planarVelocity = push;
        stunEnd = Time.time + stun;
        poseEnd = 0f;
        if (state == null || anim == null) return;
        reeling = true;
        down = state == "Knockdown";
        moveDirection = push.normalized;
        anim.CrossFadeInFixedTime(state, 0.05f, 0, 0f);
    }

    // Phản đòn: cả thân ghì lại một nhịp, sau đó diễn nốt động tác cho tới khi người chơi bấm gì khác
    public void Brace(Vector3 push, float stun, float length, string state)
    {
        Knock(push, stun);
        reeling = true;
        down = false;
        poseEnd = Time.time + length;
        moveDirection = push.normalized;
        for (int layer = 0; layer < 2; layer++) anim.CrossFadeInFixedTime(state, 0.03f, layer, 0f);
    }

    bool WantsOut => combat.IsAttacking || Input.GetAxisRaw("Horizontal") != 0f || Input.GetAxisRaw("Vertical") != 0f
        || Input.GetKeyDown(KeyCode.C) || Input.GetButtonDown("Jump");

    const float GetUpTime = 0.8f;

    bool Reel()
    {
        if (IsStunned || IsBraced && !WantsOut)
        {
            planarVelocity = Vector3.MoveTowards(planarVelocity, Vector3.zero, 16f * Time.deltaTime);
            // Bị đánh văng thì dừng ở mép sàn, không rơi khỏi sân
            Vector3 ahead = transform.position + planarVelocity.normalized * 0.8f + Vector3.up;
            if (!Physics.Raycast(ahead, Vector3.down, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) planarVelocity = Vector3.zero;
            if (reeling) TurnTowards(-moveDirection, 20f);      // Ngửa mặt về phía đòn đánh tới
            ApplyMotion();
            if (down && stunEnd - Time.time < GetUpTime)
            {
                down = false;
                anim.CrossFadeInFixedTime("GetUp", 0.05f);
            }
            return true;
        }
        if (reeling && !combat.IsAttacking) anim.CrossFadeInFixedTime("Movement", 0.2f);
        reeling = false;
        return false;
    }

    void CheckGround()
    {
        isGrounded = controller.isGrounded;
        if (!isGrounded)
        {
            airTime += Time.deltaTime;
            return;
        }

        if (velocity.y < 0) velocity.y = -2f;
        if (IsAirborne) Landed?.Invoke();
        airTime = 0f;
    }

    void TurnTowards(Vector3 direction, float sharpness)
    {
        if (direction == Vector3.zero) return;

        transform.rotation = Quaternion.Slerp(transform.rotation,
            Quaternion.LookRotation(direction), 1f - Mathf.Exp(-sharpness * Time.deltaTime));
    }

    void HandleMovement(bool sprinting, bool attacking)
    {
        float speed = walkSpeed;

        // Nhấn Shift trái để chạy nhanh (tốn Stamina)
        if (sprinting && stats != null && stats.currentStamina > 0)
        {
            speed = runSpeed;
            stats.UseStamina(stats.staminaDrainRate * Time.deltaTime);
        }

        // Đang đánh thì bước đúng theo động tác của nhát chém
        planarVelocity = attacking ? transform.rotation * combat.Stride
            : Vector3.MoveTowards(planarVelocity, moveDirection * speed, acceleration * Time.deltaTime);
    }

    // Lấy theo vận tốc thật để chân luôn khớp với mặt đất
    void UpdateAnimator(bool strafing)
    {
        if (anim == null) return;

        // Trên 1 là chạy nhanh: MoveY = 2 ứng với động tác chạy nước rút
        float sprint = strafing ? 0f : Mathf.InverseLerp(walkSpeed, runSpeed, Speed);
        float amount = Mathf.Clamp01(Speed / walkSpeed) + sprint;
        Vector3 local = strafing ? transform.InverseTransformDirection(planarVelocity).normalized : Vector3.forward;
        anim.SetFloat("MoveX", local.x * amount, 0.08f, Time.deltaTime);
        anim.SetFloat("MoveY", local.z * amount, 0.08f, Time.deltaTime);
        float clipSpeed = Mathf.Lerp(Mathf.Lerp(RunClipSpeed, SprintClipSpeed, sprint), StrafeClipSpeed, Mathf.Abs(local.x));
        anim.SetFloat("MoveSpeed", Mathf.Clamp(Speed / clipSpeed, 1f, 2f), 0.08f, Time.deltaTime);
        anim.SetBool("Airborne", IsAirborne);
    }

    void HandleDodge()
    {
        // Bấm C để né (Chỉ khi chạm đất, không đang né, và hết Cooldown)
        if (WantsDodge && isGrounded && Time.time > lastDodgeTime + dodgeCooldown)
        {
            dodgePressedAt = -Mathf.Infinity;
            bool canDodge = (stats == null) || stats.UseStamina(20f);

            if (canDodge)
            {
                if (combat != null) combat.Cancel();
                StartCoroutine(DodgeRoutine());
            }
        }
    }

    IEnumerator DodgeRoutine()
    {
        IsDodging = true;
        Dodged?.Invoke();

        // Đang khóa mục tiêu thì lướt ngang, lướt lùi mà mắt vẫn nhìn địch. Còn lại thì lộn theo hướng chạy
        bool locked = lockOn != null && lockOn.Target != null;
        Vector3 facing = locked ? Vector3.ProjectOnPlane(lockOn.Target.transform.position - transform.position, Vector3.up).normalized : transform.forward;
        Vector3 finalDodgeDir = moveDirection != Vector3.zero ? moveDirection : -facing;
        string state = DodgeState(Quaternion.Inverse(Quaternion.LookRotation(facing)) * finalDodgeDir, locked || moveDirection == Vector3.zero);
        bool roll = state == "Roll";
        float duration = roll ? dodgeDuration : dodgeDuration * 0.68f;
        if (anim != null)
        {
            anim.CrossFadeInFixedTime(state, 0.04f);
            anim.CrossFadeInFixedTime("Empty", 0.04f, 1);      // Tay không còn diễn dở đòn phản
        }

        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            TurnTowards(roll ? finalDodgeDir : facing, turnSharpness * 2f);

            // Lộn thì chậm dần về đúng tốc độ chạy để không khựng lại. Lướt thì bật thật nhanh rồi hãm
            float speedMultiplier = roll ? Mathf.Lerp(1.3f, 0.5f, time / duration) : Mathf.Lerp(1.9f, 0.1f, time / duration);
            planarVelocity = finalDodgeDir * dodgeForce * speedMultiplier;
            ApplyMotion();
            yield return null;
        }

        if (anim != null) anim.CrossFadeInFixedTime("Movement", 0.15f);
        IsDodging = false;
        lastDodgeTime = Time.time;
    }

    // local là hướng né so với hướng nhìn: z là tới, x là sang phải
    public static string DodgeState(Vector3 local, bool facing)
    {
        if (!facing || local.z > 0.5f) return "Roll";
        if (local.z < -0.5f) return "StepB";
        return local.x > 0f ? "StepR" : "StepL";
    }

    void HandleJump()
    {
        if (Input.GetButtonDown("Jump") && isGrounded)
        {
            bool canJump = (stats == null) || stats.UseStamina(15f);

            if (canJump)
            {
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                airTime = 0.2f;     // Vào animation nhảy ngay, không đợi rời đất
                Jumped?.Invoke();
            }
        }
    }

    void ApplyMotion()
    {
        velocity.y += gravity * Time.deltaTime;
        controller.Move((planarVelocity + velocity) * Time.deltaTime);
    }
}
