using Unity.Cinemachine;
using UnityEngine;

// Khóa mục tiêu kiểu Sekiro: bấm một lần để khóa, bấm lần nữa để bỏ khóa
public class LockOn : MonoBehaviour
{
    public KeyCode lockKey = KeyCode.Mouse2;    // Chuột giữa
    public float range = 20f;                   // Tầm khóa (mét)
    public float cameraPitch = 9f;              // Góc camera nhìn xuống khi khóa
    public float cameraSmoothTime = 0.28f;      // Càng nhỏ camera xoay càng gắt

    // Khung hình kiểu Ghost of Tsushima: người chơi đứng lệch trái, địch chiếm phần còn lại; mỗi nhát chém máy lia thêm một quãng sang sườn
    [Header("Duel Framing")]
    [Range(0f, 0.3f)] public float heroLeft = 0.15f;    // Người chơi cách giữa khung bao nhiêu phần bề ngang
    public float side = 13f;                    // Máy đứng lệch về sườn phải (độ)
    public float panPerStrike = 2.5f, panLimit = 24f;     // Mỗi nhát lia thêm, tối đa (độ)
    [Range(0.4f, 1f)] public float near = 0.9f;         // Khoảng cách của mục tiêu nhân với số này, cho người chơi to rõ trong khung
    [Range(0f, 0.5f)] public float closeIn = 0.2f;      // Đang đánh thì máy tiến sát thêm bao nhiêu phần
    public float feetBelow = 27f;               // Bàn chân người chơi nằm dưới tâm khung nhiều nhất bấy nhiêu độ

    public LockOnTarget Target { get; private set; }
    public event System.Action<bool> LockChanged;

    private bool isLocked;
    private Camera cam;
    private CinemachineCamera vcam;
    private CinemachineOrbitalFollow orbit;
    private CinemachineInputAxisController lookInput;
    private CinemachineRotationComposer composer;
    private PlayerCombat combat;
    private float normalRadius, radius;
    private float yawVelocity;
    private float pitchVelocity;
    private float pan, panGoal, panVelocity;
    private float close, closeVelocity;

    void Start()
    {
        useGUILayout = false;
        cam = Camera.main;
        vcam = FindFirstObjectByType<CinemachineCamera>();
        orbit = vcam.GetComponent<CinemachineOrbitalFollow>();
        lookInput = vcam.GetComponent<CinemachineInputAxisController>();
        composer = vcam.GetComponent<CinemachineRotationComposer>();
        normalRadius = radius = orbit.Radius;
        combat = GetComponent<PlayerCombat>();
        combat.Reached += step => panGoal = Mathf.Min(panGoal + panPerStrike, panLimit);
    }

    void Update()
    {
        if (Input.GetKeyDown(lockKey)) SetTarget(isLocked ? null : FindTarget());

        // Địch chết, bị tắt hoặc chạy quá xa thì tự bỏ khóa
        if (isLocked && (Target == null || !Target.isActiveAndEnabled
            || Target.lift <= 0f && Vector3.Distance(transform.position, Target.transform.position) > range * 1.25f))
        {
            SetTarget(null);
        }

        // Vào đòn thì lia và áp sát nhanh, đánh xong mới từ từ trả lại
        bool attacking = combat.IsAttacking;
        if (!attacking) panGoal = 0f;
        pan = Mathf.SmoothDamp(pan, panGoal, ref panVelocity, attacking ? 0.2f : 0.9f);
        close = Mathf.SmoothDamp(close, attacking ? 1f : 0f, ref closeVelocity, attacking ? 0.18f : 0.5f);

        if (isLocked) AimCamera();

        Vector2 framing = isLocked ? Vector2.Lerp(Framing(), Vector2.zero, Target.lift) : Vector2.zero;
        composer.Composition.ScreenPosition = Vector2.Lerp(composer.Composition.ScreenPosition, framing, 1f - Mathf.Exp(-7f * Time.deltaTime));

        float distance = isLocked && Target.cameraDistance > 0f ? Target.cameraDistance : normalRadius;
        radius = Mathf.MoveTowards(radius, distance, 6f * Time.deltaTime);
        orbit.Radius = radius * (isLocked ? Mathf.Lerp(near * (1f - closeIn * close), 1f, Target.lift) : 1f - closeIn * close);
    }

    // Máy ngắm vào địch, nên muốn người chơi đứng ở 1/3 trái và thấy cả bàn chân thì phải tính xem lúc đó địch nằm chỗ nào trong khung
    Vector2 Framing()
    {
        Vector3 eye = vcam.State.GetFinalPosition();
        Vector3 toFeet = transform.position - eye, toFoe = vcam.LookAt.position + composer.TargetOffset - eye;
        float apart = Mathf.DeltaAngle(Mathf.Atan2(toFeet.x, toFeet.z) * Mathf.Rad2Deg, Mathf.Atan2(toFoe.x, toFoe.z) * Mathf.Rad2Deg);
        float halfHeight = Mathf.Tan(vcam.State.Lens.FieldOfView * 0.5f * Mathf.Deg2Rad);
        return new Vector2(FoeX(apart, heroLeft, halfHeight * cam.aspect), FoeY(Elevation(toFoe) - Elevation(toFeet), feetBelow, halfHeight));
    }

    static float Elevation(Vector3 v) => Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg;

    // above: địch cao hơn bàn chân người chơi bao nhiêu độ nhìn từ máy. Trả về 0 (giữa khung) tới -0.32 (gần mép trên)
    public static float FoeY(float above, float feetBelow, float halfHeight) =>
        -Mathf.Clamp(Mathf.Tan(Mathf.Clamp(above - feetBelow, 0f, 80f) * Mathf.Deg2Rad) / (2f * halfHeight), 0f, 0.32f);

    // apart: địch lệch sang phải người chơi bao nhiêu độ; halfWidth: tan của nửa góc nhìn ngang. Trả về -0.5 (mép trái) tới 0.5
    public static float FoeX(float apart, float heroLeft, float halfWidth)
    {
        float angle = Mathf.Clamp(apart - Mathf.Atan(2f * heroLeft * halfWidth) * Mathf.Rad2Deg, -80f, 80f);
        return Mathf.Clamp(Mathf.Tan(angle * Mathf.Deg2Rad) / (2f * halfWidth), -0.22f, 0.28f);     // Người chơi có lệch khung thì địch vẫn phải còn trong hình
    }

    void OnDisable()
    {
        if (isLocked && vcam != null && lookInput != null) SetTarget(null);
    }

    // Boss tung tuyệt kỹ thì camera tự ngước theo nó. Đang khoá mục tiêu khác thì để yên, người chơi vẫn bấm bỏ khoá được
    public void Focus(LockOnTarget target)
    {
        if (!isLocked && isActiveAndEnabled && vcam != null) SetTarget(target);
    }

    void SetTarget(LockOnTarget target)
    {
        Target = target;
        bool wasLocked = isLocked;
        isLocked = target != null;
        lookInput.enabled = !isLocked;
        Transform look = isLocked && target.cameraPoint != null ? target.cameraPoint : target != null ? target.transform : null;
        vcam.LookAt = isLocked ? look : vcam.Follow;
        yawVelocity = pitchVelocity = 0f;
        if (isLocked != wasLocked) LockChanged?.Invoke(isLocked);
    }

    // Chọn mục tiêu thẳng trước camera nhất và gần nhất, trong tầm, không bị tường che
    LockOnTarget FindTarget()
    {
        LockOnTarget best = null;
        float bestScore = float.MaxValue;
        Vector3 eye = transform.position + Vector3.up * 1.5f;
        Vector3 camForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);

        foreach (LockOnTarget candidate in LockOnTarget.All)
        {
            float distance = Vector3.Distance(transform.position, candidate.transform.position);
            if (distance > range && candidate.lift <= 0f) continue;

            Vector3 view = cam.WorldToViewportPoint(candidate.Point);
            if (view.z < 0f || !new Rect(0f, 0f, 1f, 1f).Contains(view)) continue;

            if (Physics.Linecast(eye, candidate.Point, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<LockOnTarget>() == null) continue;

            // Lệch 1 độ so với hướng camera tính ngang với xa thêm 1 mét
            Vector3 toCandidate = Vector3.ProjectOnPlane(candidate.Point - cam.transform.position, Vector3.up);
            float score = Vector3.Angle(camForward, toCandidate) + distance;
            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    // Giữ camera sau vai phải nhân vật, càng đánh càng lia sang sườn để thấy cả đường kiếm lẫn địch
    void AimCamera()
    {
        Vector3 toTarget = Target.transform.position - transform.position;
        float yaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg - (side + pan) * (1f - Target.lift);

        orbit.HorizontalAxis.Value = orbit.HorizontalAxis.ClampValue(
            Mathf.SmoothDampAngle(orbit.HorizontalAxis.Value, yaw, ref yawVelocity, cameraSmoothTime));
        orbit.VerticalAxis.Value =
            Mathf.SmoothDamp(orbit.VerticalAxis.Value, Mathf.Lerp(cameraPitch - 2f * close, Target.liftPitch, Target.lift), ref pitchVelocity, cameraSmoothTime);
    }

    // shortcut: chấm đỏ vẽ bằng IMGUI, chuyển sang Canvas khi có hình UI riêng
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;

        // Địch choáng: đốm đỏ lớn đập nhịp trên trán, bấm chém lúc này là đòn kết liễu
        foreach (LockOnTarget foe in LockOnTarget.All)
        {
            if (!foe.TryGetComponent(out Monster monster) || !monster.IsBroken) continue;
            float beat = 1f + 0.18f * Mathf.Sin(Time.unscaledTime * 16f);
            Dot(monster.Brow, 0.085f * beat, new Color(1f, 0f, 0f, 0.22f));
            Dot(monster.Brow, 0.05f * beat, new Color(1f, 0.04f, 0.02f, 0.85f));
            Dot(monster.Brow, 0.018f, new Color(1f, 0.85f, 0.75f));
            return;
        }
        if (Target != null) Dot(Target.Point, 0.015f, Color.red);
    }

    void Dot(Vector3 at, float share, Color color)
    {
        Vector3 point = cam.WorldToScreenPoint(at);
        if (point.z < 0f) return;

        float size = Screen.height * share;
        Rect rect = new Rect(point.x - size / 2f, Screen.height - point.y - size / 2f, size, size);
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, size / 2f);
    }
}
