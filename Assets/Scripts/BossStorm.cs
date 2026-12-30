using System.Collections.Generic;
using UnityEngine;

// Sét của giai đoạn hai: tia đánh từ trời, hồ quang bò trên sàn, tia nhỏ chạy trên thân. Dùng lại lưới sét của tuyệt kỹ
[RequireComponent(typeof(CosmicLightning))]
public class BossStorm : MonoBehaviour
{
    struct Arc { public Vector3 a, b; public float wide, end, power, born, life, jag; public int forks, seed; }

    private readonly List<Arc> arcs = new List<Arc>();
    private CosmicLightning bolts;
    private Renderer line;
    private Transform view;
    private Transform[] nodes;
    private float next, clock;
    private int count;

    void Awake()
    {
        bolts = GetComponent<CosmicLightning>();
        line = GetComponent<Renderer>();
    }

    // Các xương để tia điện chạy qua
    public void Ride(Transform[] bones) => nodes = bones;

    public void Bolt(Vector3 a, Vector3 b, float wide, float end, float life, int forks, float power = 1f, float jag = 0.12f, float delay = 0f) =>
        arcs.Add(new Arc { a = a, b = b, wide = wide, end = end, life = life, forks = forks, power = power, jag = jag, born = Time.time + delay, seed = ++count * 389 });

    // Sét trời đánh xuống một điểm rồi toé ra sàn
    public void Strike(Vector3 point, float strength)
    {
        // Tia ngả về phía người xem, không thì thân trùm che mất đoạn chạm đất và tia trông như đứt giữa trời
        Vector3 near = view != null ? Vector3.ProjectOnPlane(view.position - point, Vector3.up).normalized : Vector3.zero;
        Vector3 lean = new Vector3(Random.Range(-7f, 7f), 48f, Random.Range(-7f, 7f)) + near * 4f, foot = point + near * 1.1f;
        Bolt(foot + lean, foot, 1.25f * strength, 0.8f * strength, 0.24f, 9, 1.7f, 0.06f);
        Bolt(foot + lean * 0.8f + Random.insideUnitSphere * 5f, foot + Random.insideUnitSphere * 0.4f, 0.6f * strength, 0.3f * strength, 0.17f, 4, 1.2f, 0.07f);
        Crawl(point, 2.6f * strength, 3);
    }

    public void Crawl(Vector3 point, float reach, int many)
    {
        for (int i = 0; i < many; i++)
        {
            Vector3 way = Quaternion.Euler(0f, 360f * (i + Random.value) / many, 0f) * Vector3.forward;
            Bolt(point + Vector3.up * 0.15f, point + way * (reach * Random.Range(0.55f, 1.1f)) + Vector3.up * 0.06f, 0.42f, 0.1f, Random.Range(0.16f, 0.42f), 2, 0.9f, 0.16f);
        }
    }

    void LateUpdate()
    {
        if (view == null)
        {
            if (Camera.main == null) return;
            view = Camera.main.transform;
        }
        if (nodes != null && nodes.Length > 1 && Time.time >= next)
        {
            next = Time.time + Random.Range(0.05f, 0.34f);
            int from = Random.Range(0, nodes.Length);
            Transform a = nodes[from], b = nodes[(from + Random.Range(1, 3)) % nodes.Length];
            if (a.gameObject.activeInHierarchy && (a.position - b.position).sqrMagnitude < 16f) Bolt(a.position, b.position, 0.24f, 0.1f, Random.Range(0.07f, 0.17f), 1, 0.8f, 0.2f);
        }
        // Tia đổi dáng theo giây thật, để lúc khựng hình sét vẫn giật chứ không đứng im
        clock += Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;
        line.enabled = arcs.Count > 0;
        if (arcs.Count == 0) return;
        bolts.Begin(view.position);
        for (int i = arcs.Count - 1; i >= 0; i--)
        {
            Arc arc = arcs[i];
            float u = (Time.time - arc.born) / arc.life;
            if (u >= 1f)
            {
                arcs.RemoveAt(i);
                continue;
            }
            if (u < 0f) continue;
            // Sét thật đánh lặp mấy nhịp trên cùng một đường, nên giữ dáng, chỉ chớp sáng tối và thỉnh thoảng đổi nhánh
            int beat = (int)(clock * 26f);
            float flick = CosmicTimeline.Hash(arc.seed + beat * 13) > 0.3f ? 1f : 0.25f;
            bolts.Bolt(arc.a, arc.b, arc.wide * (1f - 0.5f * u), arc.end * (1f - 0.5f * u), arc.power * flick * (1f - u * u), arc.forks, arc.seed + beat / 2 * 7, arc.jag);
        }
        bolts.End();
    }

    void OnDisable()
    {
        arcs.Clear();
        if (line != null) line.enabled = false;
    }
}
