using UnityEngine;
using UnityEngine.Rendering;

public struct SkyLook
{
    public float storm, eye;            // Mây bão, khoảng rỗng ở tâm
    public float wide, tall, hot;       // Vết rách: nửa rộng, nửa cao, độ sáng mép
    public float crack;                 // Vết nứt trắng lan xa tới đâu
    public float cosmos, shafts;
    public float bare;                  // Mây cháy rụi, cả vòm trời thành vũ trụ
    public float call, called, glare;   // Trời giông của chiêu gọi sét: hiện bao nhiêu, đã bao nhiêu giây, sân loé theo chớp bao nhiêu
    public float dim, back;             // Sân tối đi, ánh sáng chuyển sang hắt từ vết rách
}

// Thay bầu trời, nắng, sương lúc tuyệt kỹ diễn ra và trả lại y nguyên khi xong
public class CosmicSky : MonoBehaviour
{
    public Material material;

    public Vector3 Center { get; private set; }     // Tâm vết rách, đặt rất xa để không trôi theo người chơi
    public Vector3 Viewer { get; private set; }     // Chỗ người chơi đứng lúc tuyệt kỹ bắt đầu
    private Vector3 oldWay, newWay;                 // Lần tung sau: cả bầu trời xoay từ chỗ rách cũ sang sau lưng boss
    private Material sky, oldSky;
    private Light sun;
    private Color oldSun, oldAmbient, oldFog;
    private float oldIntensity, oldDensity;
    private Quaternion oldTurn;
    private bool oldFogOn;
    private AmbientMode oldMode;
    private Quaternion frame = Quaternion.identity;

    static readonly int Rift = Shader.PropertyToID("_Rift"), RightId = Shader.PropertyToID("_RiftRight"), UpId = Shader.PropertyToID("_RiftUp"),
        ForwardId = Shader.PropertyToID("_RiftForward"), Storm = Shader.PropertyToID("_Storm"), Eye = Shader.PropertyToID("_Eye"), Cosmos = Shader.PropertyToID("_Cosmos"),
        Shafts = Shader.PropertyToID("_Shafts"), Detail = Shader.PropertyToID("_Detail"), Bare = Shader.PropertyToID("_Bare"), Parallax = Shader.PropertyToID("_Parallax"),
        CallId = Shader.PropertyToID("_Call"), Called = Shader.PropertyToID("_Called");
    static readonly int[] Flashes = { Shader.PropertyToID("_Flash0"), Shader.PropertyToID("_Flash1"), Shader.PropertyToID("_Flash2") };

    public void Open(Light light, Vector3 viewer, Vector3 center)
    {
        newWay = center - viewer;
        oldWay = sky != null ? Center - viewer : newWay;
        Viewer = viewer;
        Turn(0f);
        if (sky != null) return;            // Lần tung sau: bầu trời vẫn đang rách, giữ bản gốc đã nhớ
        sun = light;
        oldSky = RenderSettings.skybox;
        oldMode = RenderSettings.ambientMode;
        oldAmbient = RenderSettings.ambientLight;
        oldFogOn = RenderSettings.fog;
        oldFog = RenderSettings.fogColor;
        oldDensity = RenderSettings.fogDensity;
        if (sun != null)
        {
            oldSun = sun.color;
            oldIntensity = sun.intensity;
            oldTurn = sun.transform.rotation;
        }
        RenderSettings.skybox = sky = new Material(material);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.fog = true;
    }

    // Xoay quanh trục đứng, không bao giờ kéo vết rách chui xuống dưới chân trời
    public void Turn(float amount)
    {
        Vector3 a = Vector3.ProjectOnPlane(oldWay, Vector3.up), b = Vector3.ProjectOnPlane(newWay, Vector3.up);
        Vector3 flat = Quaternion.AngleAxis(Vector3.SignedAngle(a, b, Vector3.up) * amount, Vector3.up) * a.normalized * Mathf.Lerp(a.magnitude, b.magnitude, amount);
        Center = Viewer + flat + Vector3.up * Mathf.Lerp(oldWay.y, newWay.y, amount);
    }

    // Người chơi chạy vòng quanh sân thì cả trời giông và rồng trắng từ từ trôi theo, để luôn nằm sau lưng trùm
    public void Follow(Vector3 way)
    {
        float off = Vector3.SignedAngle(Vector3.ProjectOnPlane(newWay, Vector3.up), Vector3.ProjectOnPlane(way, Vector3.up), Vector3.up);
        newWay = Quaternion.AngleAxis(off * (1f - Mathf.Exp(-1.6f * Time.deltaTime)), Vector3.up) * newWay;
    }

    public void Show(in SkyLook look, Vector3 camera, int detail)
    {
        if (sky == null) return;
        frame = Quaternion.LookRotation(Center - camera);
        Vector3 right = frame * Vector3.right, up = frame * Vector3.up, forward = frame * Vector3.forward, moved = (camera - Viewer) * 0.004f;
        Shader.SetGlobalVector(RightId, right);
        Shader.SetGlobalVector(UpId, up);
        Shader.SetGlobalVector(ForwardId, forward);
        Shader.SetGlobalVector(Rift, new Vector4(look.wide, look.tall, look.hot, look.crack));
        sky.SetVector(Parallax, new Vector4(Vector3.Dot(moved, right), Vector3.Dot(moved, up)));
        sky.SetFloat(Storm, look.storm);
        sky.SetFloat(Eye, look.eye);
        sky.SetFloat(Cosmos, look.cosmos);
        sky.SetFloat(Shafts, look.shafts);
        sky.SetFloat(Detail, detail);
        sky.SetFloat(Bare, look.bare);
        sky.SetFloat(CallId, look.call);
        sky.SetFloat(Called, look.called);

        RenderSettings.ambientLight = Color.Lerp(oldAmbient, Color.Lerp(new Color(0.062f, 0.068f, 0.09f), new Color(0.075f, 0.1f, 0.18f), look.bare), look.dim) + new Color(0.10f, 0.13f, 0.20f) * look.glare;
        RenderSettings.fogColor = Color.Lerp(oldFog, Color.Lerp(new Color(0.03f, 0.033f, 0.045f), new Color(0.028f, 0.045f, 0.095f), look.bare), look.storm);
        RenderSettings.fogDensity = Mathf.Lerp(oldFogOn ? oldDensity : 0f, 0.0095f, look.storm);
        if (sun == null) return;
        sun.color = Color.Lerp(oldSun, new Color(0.74f, 0.81f, 1f), look.back);
        sun.intensity = Mathf.Lerp(oldIntensity * (1f - 0.72f * look.dim), 1.75f, look.back) * (1f + 0.9f * look.glare);
        // Nắng hắt từ vết rách xuống sân: boss và người chơi thành bóng ngược sáng, bóng đổ dài về phía máy quay
        Vector3 from = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        sun.transform.rotation = Quaternion.Slerp(oldTurn, Quaternion.LookRotation(-from - Vector3.up * 0.62f), look.back);
    }

    public void Flash(int slot, Vector2 at, float size, float power)
    {
        if (sky != null) sky.SetVector(Flashes[slot], new Vector4(at.x, at.y, size, power));
    }

    // Từ toạ độ trên trời (cùng hệ với shader) ra một điểm trong thế giới, cách máy quay chừng distance mét
    public Vector3 Point(Vector2 at, Vector3 camera, float distance)
    {
        float r = at.magnitude, angle = 2f * Mathf.Atan(r * 0.5f);
        Vector2 side = r > 0.0001f ? at / r : Vector2.zero;
        return camera + frame * new Vector3(side.x * Mathf.Sin(angle), side.y * Mathf.Sin(angle), Mathf.Cos(angle)) * distance;
    }

    public void Restore()
    {
        if (sky == null) return;
        RenderSettings.skybox = oldSky;
        RenderSettings.ambientMode = oldMode;
        RenderSettings.ambientLight = oldAmbient;
        RenderSettings.fog = oldFogOn;
        RenderSettings.fogColor = oldFog;
        RenderSettings.fogDensity = oldDensity;
        Shader.SetGlobalVector(Rift, Vector4.zero);
        if (sun != null)
        {
            sun.color = oldSun;
            sun.intensity = oldIntensity;
            sun.transform.rotation = oldTurn;
        }
        DestroyImmediate(sky);      // Bản sao tạo lúc chạy, bài test ở EditMode cũng gọi tới
        sky = null;
    }

    void OnDisable() => Restore();
}
