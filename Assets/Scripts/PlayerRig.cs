using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Phần chuyển động mà clip không có: vạt áo đung đưa theo người, giáp vai đi theo cánh tay, cẳng tay xoắn đều từ khuỷu tới cổ tay.
// Chạy sau SwordTrail vì lúc vung kiếm SwordTrail mới là nơi cập nhật animation
[DefaultExecutionOrder(100)]
public class PlayerRig : MonoBehaviour
{
    public float gravity = 14f;
    public float drag = 2.4f;               // Càng lớn vải càng mau dừng
    public float stiffness = 9f;            // Kéo vải về dáng gốc, giảm dần xuống gấu áo
    public float legRadius = 0.105f;

    const float Step = 1f / 90f;
    // Các dải vải theo đúng thứ tự vòng quanh hông
    static readonly string[] Strips = { "front_{0}_l", "front_side_{0}_l", "back_side_{0}_l", "back_{0}_l", "back_{0}_r", "back_side_{0}_r", "front_side_{0}_r", "front_{0}_r" };

    class Strip
    {
        public Transform[] bones;
        public Quaternion[] rest;
        public float[] length;
        public Vector3[] target, lastTarget, at, speed;     // Phần tử 0 là chỗ may vào thắt lưng
    }

    class Twist
    {
        public Transform bone, driver;
        public Quaternion rest, driverRest;
        public float share;
        public bool forearm;
    }

    class Plate
    {
        public Transform bone, arm;
        public Quaternion rest, armRest;
    }

    readonly List<Strip> strips = new List<Strip>();
    readonly List<Twist> twists = new List<Twist>();
    readonly List<Plate> plates = new List<Plate>();
    Transform pelvis;
    Transform[] legs;       // đùi, gối, cổ chân của từng bên
    Vector3[] leg, lastLeg;
    float[,] gap;           // Khoảng cách gốc giữa hai dải kề nhau ở từng nấc

    void Awake() => Setup();

    public void Setup()
    {
        strips.Clear();
        twists.Clear();
        plates.Clear();
        Dictionary<string, Transform> bones = GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
        pelvis = bones["pelvis"];
        legs = new[] { "thigh_l", "calf_l", "foot_l", "thigh_r", "calf_r", "foot_r" }.Select(n => bones[n]).ToArray();
        leg = new Vector3[legs.Length];
        lastLeg = new Vector3[legs.Length];
        foreach (string name in Strips)
        {
            var strip = new Strip { bones = Enumerable.Range(1, 4).Select(i => bones["dyn_jacket_" + string.Format(name, "0" + i)]).ToArray() };
            strip.rest = strip.bones.Select(b => b.localRotation).ToArray();
            // Mẩu cuối không có xương con nên lấy dài bằng mẩu trước
            strip.length = new[] { 1, 2, 3, 3 }.Select(i => strip.bones[i].localPosition.magnitude).ToArray();
            strip.target = new Vector3[5];
            strip.lastTarget = new Vector3[5];
            strip.at = new Vector3[5];
            strip.speed = new Vector3[5];
            strips.Add(strip);
        }
        gap = new float[strips.Count, 5];
        Aim();
        for (int s = 0; s < strips.Count; s++)
            for (int i = 1; i < 5; i++) gap[s, i] = Vector3.Distance(strips[s].target[i], strips[(s + 1) % strips.Count].target[i]);
        Settle();

        foreach (string side in new[] { "_l", "_r" })
        {
            Transform hand = bones["hand" + side], arm = bones["upperarm" + side];
            foreach (string n in new[] { "_twist_01", "_twist_02" })
            {
                Transform low = bones["lowerarm" + n + side], up = bones["upperarm" + n + side];
                twists.Add(new Twist { bone = low, driver = hand, rest = low.localRotation, driverRest = hand.localRotation, forearm = true, share = low.localPosition.y / hand.localPosition.y });
                twists.Add(new Twist { bone = up, driver = arm, rest = up.localRotation, driverRest = arm.localRotation, share = up.localPosition.y / bones["lowerarm" + side].localPosition.y - 1f });
            }
            Transform plate = bones[side == "_l" ? "dyn_shoulderarmor_master_l" : "dyn_shoulderarmor_offset_01_r"];
            plates.Add(new Plate { bone = plate, arm = arm, rest = plate.localRotation, armRest = arm.localRotation });
        }
    }

    // Vị trí từng nấc vải nếu vải cứng và dính chặt vào hông
    void Aim()
    {
        for (int i = 0; i < legs.Length; i++)
        {
            lastLeg[i] = leg[i];
            leg[i] = legs[i].position;
        }
        foreach (Strip s in strips)
        {
            for (int i = 0; i < 4; i++) s.bones[i].localRotation = s.rest[i];
            for (int i = 0; i < 5; i++)
            {
                s.lastTarget[i] = s.target[i];
                s.target[i] = i < 4 ? s.bones[i].position : s.bones[3].position + s.bones[3].up * s.length[3];
            }
        }
    }

    void Settle()
    {
        System.Array.Copy(leg, lastLeg, leg.Length);
        foreach (Strip s in strips)
            for (int i = 0; i < 5; i++)
            {
                s.at[i] = s.lastTarget[i] = s.target[i];
                s.speed[i] = Vector3.zero;
            }
    }

    void LateUpdate() => Simulate(Time.deltaTime);

    public void Simulate(float time)
    {
        Follow();
        Aim();
        if ((strips[0].target[0] - strips[0].lastTarget[0]).sqrMagnitude > 1f) Settle();    // Bị dịch chuyển tức thời
        int steps = Mathf.Clamp(Mathf.CeilToInt(time / Step), 1, 5);
        for (int n = 1; n <= steps && time > 0f; n++) Move((float)n / steps, time / steps);

        foreach (Strip s in strips)
            for (int i = 0; i < 4; i++)
            {
                Transform bone = s.bones[i];
                Vector3 along = i < 3 ? bone.TransformDirection(s.bones[i + 1].localPosition) : bone.up;
                bone.rotation = Quaternion.FromToRotation(along, s.at[i + 1] - bone.position) * bone.rotation;
            }
    }

    void Move(float blend, float dt)
    {
        float floor = transform.position.y - 0.05f, keep = Mathf.Exp(-drag * dt);
        foreach (Strip s in strips)
        {
            s.at[0] = Vector3.Lerp(s.lastTarget[0], s.target[0], blend);
            for (int i = 1; i < 5; i++)
            {
                Vector3 from = s.at[i], p = from + s.speed[i] * dt + Vector3.down * (gravity * dt * dt);
                p = Vector3.Lerp(p, Vector3.Lerp(s.lastTarget[i], s.target[i], blend), 1f - Mathf.Exp(-stiffness / i * dt));
                p = Outside(p, 0, blend);
                p = Outside(p, 3, blend);
                p.y = Mathf.Max(p.y, floor);
                p = s.at[i - 1] + (p - s.at[i - 1]).normalized * s.length[i - 1];
                s.speed[i] = Vector3.ClampMagnitude((p - from) / dt, 14f) * keep;
                s.at[i] = p;
            }
        }
        // Hai dải kề nhau không được hở hoặc chồng lên nhau quá nhiều
        for (int s = 0; s < strips.Count; s++)
        {
            Strip a = strips[s], b = strips[(s + 1) % strips.Count];
            for (int i = 1; i < 5; i++)
            {
                Vector3 across = b.at[i] - a.at[i];
                float now = across.magnitude, wanted = Mathf.Clamp(now, gap[s, i] * 0.6f, gap[s, i] * 1.5f);
                if (now < 1e-4f || now == wanted) continue;
                Vector3 fix = across * ((now - wanted) / now * 0.5f);
                a.at[i] += fix;
                b.at[i] -= fix;
            }
        }
    }

    // Đẩy vải ra khỏi đùi và cẳng chân
    Vector3 Outside(Vector3 p, int side, float blend)
    {
        for (int i = side; i < side + 2; i++)
        {
            Vector3 a = Vector3.Lerp(lastLeg[i], leg[i], blend), b = Vector3.Lerp(lastLeg[i + 1], leg[i + 1], blend), axis = b - a;
            Vector3 near = a + axis * Mathf.Clamp01(Vector3.Dot(p - a, axis) / axis.sqrMagnitude), away = p - near;
            float radius = i == side ? legRadius : legRadius * 0.75f, distance = away.magnitude;
            if (distance < radius && distance > 1e-4f) p = near + away * (radius / distance);
        }
        return p;
    }

    void Follow()
    {
        foreach (Twist t in twists)
        {
            Quaternion q = t.forearm ? t.driver.localRotation * Quaternion.Inverse(t.driverRest) : Quaternion.Inverse(t.driverRest) * t.driver.localRotation;
            float angle = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(q.y, q.w) * Mathf.Rad2Deg);
            t.bone.localRotation = Quaternion.AngleAxis(angle * t.share, Vector3.up) * t.rest;
        }
        foreach (Plate p in plates)
            p.bone.localRotation = Quaternion.Slerp(Quaternion.identity, p.arm.localRotation * Quaternion.Inverse(p.armRest), 0.4f) * p.rest;
    }
}
