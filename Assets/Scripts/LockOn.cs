using Unity.Cinemachine;
using UnityEngine;

// Khóa mục tiêu kiểu Sekiro: bấm một lần để khóa, bấm lần nữa để bỏ khóa
public class LockOn : MonoBehaviour
{
    public KeyCode lockKey = KeyCode.Mouse2;    // Chuột giữa
    public float range = 20f;                   // Tầm khóa (mét)
    public float cameraPitch = 20f;             // Góc camera nhìn xuống khi khóa
    public float cameraSmoothTime = 0.15f;      // Càng nhỏ camera xoay càng gắt

    public LockOnTarget Target { get; private set; }

    private bool isLocked;
    private Camera cam;
    private CinemachineCamera vcam;
    private CinemachineOrbitalFollow orbit;
    private CinemachineInputAxisController lookInput;
    private float yawVelocity;
    private float pitchVelocity;

    void Start()
    {
        useGUILayout = false;
        cam = Camera.main;
        vcam = FindFirstObjectByType<CinemachineCamera>();
        orbit = vcam.GetComponent<CinemachineOrbitalFollow>();
        lookInput = vcam.GetComponent<CinemachineInputAxisController>();
    }

    void Update()
    {
        if (Input.GetKeyDown(lockKey)) SetTarget(isLocked ? null : FindTarget());

        // Địch chết, bị tắt hoặc chạy quá xa thì tự bỏ khóa
        if (isLocked && (Target == null || !Target.isActiveAndEnabled
            || Vector3.Distance(transform.position, Target.transform.position) > range * 1.25f))
        {
            SetTarget(null);
        }

        if (isLocked) AimCamera();
    }

    void SetTarget(LockOnTarget target)
    {
        Target = target;
        isLocked = target != null;
        lookInput.enabled = !isLocked;
        vcam.LookAt = isLocked ? target.transform : vcam.Follow;
        yawVelocity = pitchVelocity = 0f;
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
            if (distance > range) continue;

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

    // Giữ camera sau lưng nhân vật, trên đường thẳng tới mục tiêu
    void AimCamera()
    {
        Vector3 toTarget = Target.transform.position - transform.position;
        float yaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;

        orbit.HorizontalAxis.Value = orbit.HorizontalAxis.ClampValue(
            Mathf.SmoothDampAngle(orbit.HorizontalAxis.Value, yaw, ref yawVelocity, cameraSmoothTime));
        orbit.VerticalAxis.Value =
            Mathf.SmoothDamp(orbit.VerticalAxis.Value, cameraPitch, ref pitchVelocity, cameraSmoothTime);
    }

    // shortcut: chấm đỏ vẽ bằng IMGUI, chuyển sang Canvas khi có hình UI riêng
    void OnGUI()
    {
        if (Target == null) return;

        Vector3 point = cam.WorldToScreenPoint(Target.Point);
        if (point.z < 0f) return;

        float size = Screen.height * 0.015f;
        Rect rect = new Rect(point.x - size / 2f, Screen.height - point.y - size / 2f, size, size);
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Color.red, 0f, size / 2f);
    }
}
