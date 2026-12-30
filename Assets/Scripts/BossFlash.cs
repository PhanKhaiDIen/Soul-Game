using UnityEngine;

// Chớp sáng của trùm: bốn đèn điểm dùng chung, soi sàn, soi người, và báo cho shader khói biết để khói cũng sáng theo
public class BossFlash : MonoBehaviour
{
    const int Max = 4;
    static readonly int Place = Shader.PropertyToID("_FlashPlace"), Tone = Shader.PropertyToID("_FlashColor");
    private readonly Light[] lights = new Light[Max];
    private readonly float[] age = new float[Max], life = new float[Max], power = new float[Max];
    private readonly Vector4[] places = new Vector4[Max], colors = new Vector4[Max];
    private bool lit;

    void Awake()
    {
        for (int i = 0; i < Max; i++)
        {
            lights[i] = new GameObject("Chớp " + i).AddComponent<Light>();
            lights[i].transform.SetParent(transform, false);
            lights[i].type = LightType.Point;
            lights[i].shadows = LightShadows.None;
            lights[i].enabled = false;
        }
    }

    public void Add(Vector3 at, Color color, float strength, float range, float seconds)
    {
        int pick = 0;
        for (int i = 1; i < Max; i++) if (Left(i) < Left(pick)) pick = i;      // Đèn nào tắt gần hết thì lấy đèn đó
        lights[pick].transform.position = at;
        lights[pick].color = color;
        lights[pick].range = range;
        age[pick] = 0f;
        life[pick] = seconds;
        power[pick] = strength;
        lit = true;
    }

    float Left(int i) => age[i] >= life[i] ? 0f : power[i] * (1f - age[i] / life[i]);

    void LateUpdate()
    {
        if (!lit) return;
        lit = false;
        for (int i = 0; i < Max; i++)
        {
            float u = life[i] > 0f ? age[i] / life[i] : 1f;
            age[i] += Time.deltaTime;
            bool on = u < 1f;
            lights[i].enabled = on;
            colors[i] = Vector4.zero;
            if (!on) continue;
            lit = true;
            // Bùng lên tức thì, tụt nhanh rồi lịm dần, lập loè như lửa thật
            float now = power[i] * (0.75f * Mathf.Exp(-u * 9f) + 0.25f * (1f - u)) * (0.86f + 0.28f * Mathf.PerlinNoise(Time.time * 23f, i * 7f));
            lights[i].intensity = now;
            Vector3 at = lights[i].transform.position;
            places[i] = new Vector4(at.x, at.y, at.z, lights[i].range);
            colors[i] = lights[i].color.linear * (now * 0.05f);
        }
        Shader.SetGlobalVectorArray(Place, places);
        Shader.SetGlobalVectorArray(Tone, colors);
    }

    void OnDisable()
    {
        for (int i = 0; i < Max; i++)
        {
            colors[i] = Vector4.zero;
            life[i] = 0f;
            if (lights[i] != null) lights[i].enabled = false;
        }
        Shader.SetGlobalVectorArray(Tone, colors);
    }
}
