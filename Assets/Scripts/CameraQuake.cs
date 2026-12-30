using Unity.Cinemachine;
using UnityEngine;

// Rung máy quay theo góc chứ không dời chỗ, nên mạnh mấy máy quay cũng không chui xuống sàn. Chạy sau khi Cinemachine đặt xong khung hình
public class CameraQuake : MonoBehaviour
{
    private float power, age, life = 1f, clock;

    void OnEnable() => CinemachineCore.CameraUpdatedEvent.AddListener(Frame);

    void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(Frame);
        power = 0f;
    }

    float Left => power * Mathf.Pow(Mathf.Clamp01(1f - age / life), 1.45f);

    // strength 1: lệch chừng một độ rưỡi. Đang rung mạnh hơn thì cú nhẹ không cắt ngang
    public void Add(float strength, float seconds)
    {
        if (strength <= Left) return;
        power = strength;
        life = seconds;
        age = 0f;
    }

    // Đi theo giây thật: lúc khựng hình là lúc cần rung nhất. Đang quay video thì mỗi khung là một bước cố định
    void Update()
    {
        float dt = Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        age += dt;
        clock += dt;
    }

    float Wave(float speed, float seed) => Mathf.PerlinNoise(clock * speed, seed) * 2f - 1f;

    void Frame(CinemachineBrain brain)
    {
        float k = Left;
        if (k < 0.005f || brain.OutputCamera == null) return;
        Transform view = brain.OutputCamera.transform;
        // Nhịp giật nhanh chồng lên nhịp lắc chậm, cú đầu hất hẳn khung hình lên
        float kick = Mathf.Exp(-age * 9f) * Mathf.Cos(age * 34f);
        view.rotation *= Quaternion.Euler((Wave(27f, 1.3f) * 0.9f + Wave(9f, 4.1f) * 0.6f - kick * 0.9f) * k, (Wave(24f, 7.7f) * 0.7f + Wave(8f, 2.9f) * 0.5f) * k, (Wave(19f, 5.2f) * 1.1f + Wave(7f, 9.4f) * 0.7f) * k);
        view.position += (view.right * Wave(25f, 11.9f) + Vector3.up * Mathf.Abs(Wave(22f, 14.6f))) * (0.05f * k);
        brain.OutputCamera.fieldOfView *= 1f + 0.03f * k * kick;
    }
}
