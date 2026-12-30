using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;

// Khoảnh khắc quyết định: khựng hình, chậm lại, camera lao sát vào chỗ hai lưỡi kiếm chạm nhau rồi trả về.
// Mọi mốc thời gian đều là giây thật, không bị chậm theo game
public class CombatFocus : MonoBehaviour
{
    public Volume volume;               // Tối góc, tách màu; mạnh theo độ zoom
    [Range(0f, 0.8f)] public float dolly = 0.6f;    // Camera tiến bao nhiêu phần quãng đường tới tâm điểm
    [Range(0.5f, 1f)] public float lens = 0.84f;    // Góc nhìn hẹp lại
    public float roll = 3.5f;           // Nghiêng khung hình (độ)
    public float swing = 50f;           // Lượn sang bên phải quanh tâm điểm (độ): từ đó vai không che khiên ở tay trái

    const float Stopped = 0.02f, Nearest = 2.6f, Clip = 0.9f, Roomy = 1.3f;

    float stopLeft, slowLeft, zoomLeft, slowScale, back, set, peak, weight, turn = -1f;
    Vector3 point;
    bool warping;
    LockOn lockOn;

    void Awake() => lockOn = GetComponent<LockOn>();

    void OnEnable() => CinemachineCore.CameraUpdatedEvent.AddListener(Frame);

    void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(Frame);
        weight = peak = stopLeft = slowLeft = zoomLeft = 0f;
        if (volume != null) volume.weight = 0f;
        if (warping) Time.timeScale = 1f;
        warping = false;
    }

    // Chỉ khựng hình
    public void Stop(float seconds) => Slow(seconds, 1f, 0f);

    public void Slow(float stop, float scale, float seconds)
    {
        if (!warping && Time.timeScale != 1f) return;       // Nơi khác đang chỉnh thời gian, như lúc boss gục
        stopLeft = Mathf.Max(stopLeft, stop);
        if (!warping)
        {
            set = 1f;
            back = 0.09f;       // Chỉ khựng thì trở lại ngay cho dứt khoát, chậm hình thì trả tốc độ từ từ
        }
        if (seconds > 0f) back = 0.28f;
        if (seconds > 0f && (slowLeft <= 0f || scale < slowScale))
        {
            slowScale = scale;
            slowLeft = seconds;
        }
        warping = true;
    }

    // strength 0..1. Đang zoom mạnh thì cú nhẹ hơn không chen vào
    public void Zoom(Vector3 at, float strength, float seconds)
    {
        if (zoomLeft > 0f && strength < peak) return;
        point = weight > 0.05f ? Vector3.Lerp(point, at, 0.7f) : at;
        if (weight < 0.05f) turn = Clearest();
        peak = strength;
        zoomLeft = seconds;
    }

    // Góc lượn mà tay chân mục tiêu ít chắn hiệp sĩ và tâm điểm nhất: ưu tiên bên phải để thấy cả khiên lẫn kiếm, vướng thì nhìn thẳng từ sau lưng, lắm nữa mới sang bên kia
    float Clearest()
    {
        float best = -swing, room = 0f;
        if (lockOn == null || lockOn.Target == null || Camera.main == null) return best;
        Vector3 away = Camera.main.transform.position - point, self = transform.position + Vector3.up * 1.1f - point;
        SkinnedMeshRenderer[] bodies = lockOn.Target.GetComponentsInChildren<SkinnedMeshRenderer>();
        foreach (float angle in new[] { -swing, swing * -1.3f, swing * -0.7f, 0f, swing })
        {
            // Bỏ quãng sát đích: vuốt vừa bị đỡ luôn nằm ở đó, đo cả vào thì góc nào cũng như nhau
            Vector3 eye = Shift(away, angle, 1f), knight = Vector3.Lerp(self, eye, 0.15f), clash = eye * 0.25f;
            float gap = float.MaxValue;
            foreach (SkinnedMeshRenderer body in bodies)
                foreach (Transform bone in body.bones)
                    if (bone != null) gap = Mathf.Min(gap, Gap(bone.position - point - knight, eye - knight), Gap(bone.position - point - clash, eye - clash));
            if (gap < room + 0.25f) continue;
            best = angle;
            room = gap;
            if (room > Roomy) break;
        }
        return best;
    }

    // Khoảng cách từ p tới đoạn thẳng nối gốc với to
    static float Gap(Vector3 p, Vector3 to) => Vector3.Distance(p, to * Mathf.Clamp01(Vector3.Dot(p, to) / Mathf.Max(to.sqrMagnitude, 1e-4f)));

    // Chỗ đứng của camera so với tâm điểm khi zoom tới mức w
    Vector3 Shift(Vector3 away, float angle, float w) =>
        Quaternion.AngleAxis(angle * w, Vector3.up) * away * (1f - Mathf.Clamp(dolly * w, 0f, Mathf.Max(0f, 1f - Nearest / away.magnitude)));

    void Update()
    {
        // Đang quay video thì mỗi khung hình là một bước cố định, giây thật trôi nhanh hơn thế
        float dt = Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        bool closing = zoomLeft > 0f;
        zoomLeft -= dt;
        weight = Mathf.Lerp(weight, closing ? peak : 0f, 1f - Mathf.Exp(-(closing ? 22f : 6.5f) * dt));
        if (volume != null) volume.weight = weight;

        if (!warping) return;
        if (Time.timeScale != set)      // Vừa bị nơi khác giành thì nhường luôn
        {
            stopLeft = slowLeft = 0f;
            warping = false;
            return;
        }
        if (stopLeft > 0f)
        {
            Time.timeScale = Stopped;
            stopLeft -= dt;
        }
        else if (slowLeft > 0f)
        {
            Time.timeScale = slowScale;
            slowLeft -= dt;
        }
        else
        {
            Time.timeScale = Mathf.MoveTowards(Mathf.Max(Time.timeScale, 0.1f), 1f, dt / back);
            warping = Time.timeScale < 1f;
        }
        set = Time.timeScale;
    }

    // Cinemachine vừa đặt camera xong thì đẩy thêm; khung hình sau nó tự đặt lại từ đầu nên không bị cộng dồn
    void Frame(CinemachineBrain brain)
    {
        if (weight < 0.002f || brain.OutputCamera == null) return;
        Camera cam = brain.OutputCamera;
        Transform t = cam.transform;
        Vector3 away = t.position - point;
        if (away.magnitude < 0.1f) return;
        away = Shift(away, turn, weight);
        t.position = point + away;
        t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(-away), 0.85f * weight) * Quaternion.Euler(0f, 0f, roll * Mathf.Sign(turn) * weight);
        cam.fieldOfView *= Mathf.Lerp(1f, lens, weight);
        cam.nearClipPlane = Mathf.Lerp(cam.nearClipPlane, Clip, weight);      // Tay quái quét sát ống kính thì cắt đi, không che cả màn hình
    }
}
