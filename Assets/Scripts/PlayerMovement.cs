using UnityEngine;
using System.Collections;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 6f;
    public float runSpeed = 12f;
    public float turnSpeed = 720f;      // Tốc độ xoay người (độ/giây)

    [Header("Dodge Settings")]
    public float dodgeForce = 20f;      // Lực lướt
    public float dodgeDuration = 0.6f;   // Thời gian diễn ra cú lướt
    public float dodgeCooldown = 0.6f;   // Thời gian nghỉ giữa 2 lần né
    private bool isDodging = false;
    private float lastDodgeTime;

    [Header("Jump & Gravity")]
    public float jumpHeight = 2.5f;
    public float gravity = -35f;        // Trọng lực mạnh để chân bám đất tốt

    private CharacterController controller;
    private PlayerStats stats;          // Yêu cầu phải có script PlayerStats trên cùng Object
    private Vector3 velocity;
    private Vector3 moveDirection;
    private bool isGrounded;
    private Animator anim;
    private Transform cam;
    private LockOn lockOn;

    void Start()
    {
        cam = Camera.main.transform;
        controller = GetComponent<CharacterController>();
        stats = GetComponent<PlayerStats>();
        anim = GetComponentInChildren<Animator>();
        lockOn = GetComponent<LockOn>();

        // Khóa chuột
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        // 1. Kiểm tra mặt đất
        isGrounded = controller.isGrounded;
        if (isGrounded && velocity.y < 0)
        {
            velocity.y = -2f;
        }

        // 2. Nếu đang né (Dodge) thì thoát Update, không cho phép di chuyển hay nhảy
        if (isDodging) return;

        // 3. Lấy Input di chuyển
        float inputX = Input.GetAxis("Horizontal");
        float inputY = Input.GetAxis("Vertical");

        // Tính hướng di chuyển theo hướng camera, hoặc theo hướng tới mục tiêu khi đang khóa
        bool locked = lockOn != null && lockOn.Target != null;
        Vector3 forward = locked ? lockOn.Target.transform.position - transform.position : cam.forward;
        forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        moveDirection = (forward * inputY + Vector3.Cross(Vector3.up, forward) * inputX).normalized;

        // Đang khóa thì luôn nhìn vào mục tiêu, trừ lúc chạy nhanh. Không khóa thì nhìn theo hướng chạy
        bool sprinting = Input.GetKey(KeyCode.LeftShift) && moveDirection != Vector3.zero;
        bool strafing = locked && !sprinting;
        Vector3 faceDirection = strafing ? forward : moveDirection;
        if (faceDirection != Vector3.zero)
        {
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, Quaternion.LookRotation(faceDirection), turnSpeed * Time.deltaTime);
        }

        // 4. Cập nhật Animator: chỉ khi khóa mục tiêu mới cần chạy ngang và lùi
        if (anim != null)
        {
            Vector2 blend = Vector2.ClampMagnitude(new Vector2(inputX, inputY), 1f);
            if (!strafing) blend = new Vector2(0f, blend.magnitude);
            anim.SetFloat("MoveX", blend.x, 0.1f, Time.deltaTime);
            anim.SetFloat("MoveY", blend.y, 0.1f, Time.deltaTime);
        }

        // 5. Gọi các hàm xử lý
        HandleMovement();
        HandleJump();
        HandleDodge();
        ApplyGravity();
    }

    void HandleMovement()
    {
        float speed = walkSpeed;

        // Nhấn Shift trái để chạy nhanh (tốn Stamina)
        if (Input.GetKey(KeyCode.LeftShift) && moveDirection.magnitude > 0.1f)
        {
            if (stats != null && stats.currentStamina > 0)
            {
                speed = runSpeed;

                stats.UseStamina(
                    stats.staminaDrainRate * Time.deltaTime
                );
            }
        }

        controller.Move(moveDirection * speed * Time.deltaTime);
    }

    void HandleDodge()
    {
        // Bấm C để né (Chỉ khi chạm đất, không đang né, và hết Cooldown)
        if (Input.GetKeyDown(KeyCode.C) && isGrounded && !isDodging && Time.time > lastDodgeTime + dodgeCooldown)
        {
            bool canDodge = (stats == null) || stats.UseStamina(20f);

            if (canDodge)
            {
                StartCoroutine(DodgeRoutine());
            }
        }
    }

    IEnumerator DodgeRoutine()
    {
        isDodging = true;
        if (anim != null) anim.SetTrigger("Dodge");

        // Chốt hướng né
        Vector3 finalDodgeDir = moveDirection;
        if (finalDodgeDir == Vector3.zero) finalDodgeDir = -transform.forward;
        else transform.rotation = Quaternion.LookRotation(finalDodgeDir);

        float startTime = Time.time;

        while (Time.time < startTime + dodgeDuration)
        {
            // Tính tỷ lệ thời gian đã trôi qua (từ 0 đến 1)
            float t = (Time.time - startTime) / dodgeDuration;

            // Dùng đường cong nhẹ: lúc đầu nhanh, về sau chậm dần (giống như thực tế)
            float speedMultiplier = Mathf.Lerp(1.5f, 0.2f, t);

            controller.Move(finalDodgeDir * dodgeForce * speedMultiplier * Time.deltaTime);
            yield return null;
        }

        isDodging = false;
        lastDodgeTime = Time.time;
    }

    void HandleJump()
    {
        if (Input.GetButtonDown("Jump") && isGrounded)
        {
            bool canJump = (stats == null) || stats.UseStamina(15f);

            if (canJump)
            {
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
        }
    }

    void ApplyGravity()
    {
        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);
    }
}