using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static CosmicTimeline;

public class CosmicUltimateTest
{
    static readonly Vector3 start = new Vector3(0f, 0f, 22f), hover = new Vector3(0f, 25f, 25f), landing = new Vector3(-1f, 0f, 3.4f);

    [Test]
    public void ClockOnlyRunsForwardAndEndsOnTime()
    {
        foreach (bool brief in new[] { false, true })
        {
            float last = -1f;
            for (float real = 0f; real < 16f; real += 0.02f)
            {
                float story = Story(real, brief, 15f);
                Assert.GreaterOrEqual(story, last);
                last = story;
            }
            Assert.AreEqual(Length, last, 0.001f);
        }
        Assert.Less(Story(8f, false, 15f), Length);
        Assert.AreEqual(Length, Story(10.5f, true, 15f), 0.01f, "bản ngắn phải ngắn hơn hẳn");
        CollectionAssert.IsOrdered(StageStarts);
        Assert.AreEqual(Stages.Length, StageStarts.Length);
    }

    // Boss không được giật cục: mỗi phần trăm giây đi không quá một quãng hợp lý, và rơi đúng chỗ đã báo
    [Test]
    public void FlightIsUnbrokenAndLandsWhereItWasMarked()
    {
        Vector3 last = Path(0f, start, hover, landing);
        for (float t = 0f; t < Length; t += 0.01f)
        {
            Vector3 now = Path(t, start, hover, landing);
            Assert.Less(Vector3.Distance(last, now), 1.6f, "nhảy cóc ở giây " + t);
            last = now;
        }
        Assert.AreEqual(landing, Path(Impact, start, hover, landing));
        Assert.Less(Vector3.Distance(landing, last), 0.001f);
        Assert.AreEqual(1f, Grown(Impact), 0.001f, "phải về đúng cỡ trước khi nắm đấm chạm sàn");
        Assert.AreEqual(1f, Grown(0f), 0.001f);
    }

    [Test]
    public void SkyTearsOnlyWhileTheArmsPull()
    {
        Assert.AreEqual(0f, Tear(5.3f));
        Assert.AreEqual(1f, Tear(Torn));
        for (float t = 5f; t < 7f; t += 0.02f) Assert.GreaterOrEqual(Tear(t + 0.02f), Tear(t));
    }

    // Từ lúc chốt mục tiêu tới lúc nổ phải đủ để chạy hoặc lướt ra khỏi vùng chết
    [Test]
    public void PlayerCanLeaveTheImpactZoneInTime()
    {
        var profile = AssetDatabase.LoadAssetAtPath<CosmicProfile>("Assets/Boss/CosmicProfile.asset");
        var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab").GetComponentInChildren<PlayerMovement>(true);
        foreach (bool brief in new[] { false, true })
        {
            float locked = 0f, hit = 0f;
            for (float real = 0f; real < 16f; real += 0.01f)
            {
                float story = Story(real, brief, profile.duration);
                if (story < Lock) locked = real;
                if (story < Impact) hit = real;
            }
            Assert.Greater((hit - locked - 0.35f) * player.runSpeed, profile.impactRadius, "không kịp nhìn thấy rồi chạy thoát, bản ngắn " + brief);
        }
    }

    [Test]
    public void HoverStaysOverTheArena()
    {
        var floor = new Bounds(Vector3.zero, new Vector3(80f, 0f, 80f));
        foreach (Vector3 feet in new[] { Vector3.zero, new Vector3(38f, 0f, 38f), new Vector3(-39f, 0f, 0f), new Vector3(0f, 0f, -36f) })
            foreach (Vector3 side in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                Vector3 at = CosmicUltimate.Hovering(feet, feet + side * 5f, floor, 27f);
                Assert.IsTrue(floor.Contains(at), feet + " " + side);
                Assert.Greater(Vector3.Distance(at, feet), 18f, "đứng ngay trên đầu người chơi");
            }
    }

    [Test]
    public void SkyComesBackExactlyAsItWas()
    {
        Material before = RenderSettings.skybox;
        Color ambient = RenderSettings.ambientLight, fog = RenderSettings.fogColor;
        AmbientMode mode = RenderSettings.ambientMode;
        bool foggy = RenderSettings.fog;
        float density = RenderSettings.fogDensity;
        var sun = new GameObject("Nắng").AddComponent<Light>();
        sun.intensity = 0.7f;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        Quaternion turn = sun.transform.rotation;
        var sky = new GameObject("Trời").AddComponent<CosmicSky>();
        try
        {
            sky.material = AssetDatabase.LoadAssetAtPath<Material>("Assets/VFX/Cosmic/CosmicSky.mat");
            sky.Open(sun, Vector3.zero, new Vector3(0f, 500f, 700f));
            sky.Show(new SkyLook { storm = 1f, wide = 0.6f, tall = 0.7f, hot = 1f, dim = 1f, back = 1f }, Vector3.up, 2);
            Assert.AreNotEqual(before, RenderSettings.skybox);
            Assert.AreNotEqual(turn, sun.transform.rotation);
            sky.Open(sun, Vector3.zero, Vector3.up);        // Tung lần hai khi trời còn rách: không được nhớ nhầm trời rách thành trời gốc
            sky.Restore();
            Assert.AreEqual(before, RenderSettings.skybox);
            Assert.AreEqual(ambient, RenderSettings.ambientLight);
            Assert.AreEqual(mode, RenderSettings.ambientMode);
            Assert.AreEqual(foggy, RenderSettings.fog);
            Assert.AreEqual(fog, RenderSettings.fogColor);
            Assert.AreEqual(density, RenderSettings.fogDensity);
            Assert.AreEqual(0.7f, sun.intensity);
            Assert.AreEqual(turn, sun.transform.rotation);
        }
        finally
        {
            sky.Restore();
            Object.DestroyImmediate(sky.gameObject);
            Object.DestroyImmediate(sun.gameObject);
        }
    }

    // Lần tung sau vết rách phải sang tới sau lưng boss, và luôn ở trên chân trời suốt lúc xoay
    [Test]
    public void OldRiftSwingsBehindTheBossOnLaterCasts()
    {
        var sky = new GameObject("Trời").AddComponent<CosmicSky>();
        try
        {
            sky.material = AssetDatabase.LoadAssetAtPath<Material>("Assets/VFX/Cosmic/CosmicSky.mat");
            Vector3 first = new Vector3(0f, 500f, 700f), second = new Vector3(20f, 500f, -690f);
            sky.Open(null, Vector3.zero, first);
            Assert.Less(Vector3.Distance(first, sky.Center), 0.1f);
            sky.Open(null, Vector3.zero, second);
            Assert.Less(Vector3.Distance(first, sky.Center), 0.1f, "trời không được nhảy ngay khi vừa tung");
            for (float u = 0f; u <= 1f; u += 0.1f)
            {
                sky.Turn(u);
                Assert.Greater(sky.Center.y, 400f);
                Assert.Greater(Vector3.ProjectOnPlane(sky.Center, Vector3.up).magnitude, 600f);
            }
            sky.Turn(1f);
            Assert.Less(Vector3.Distance(second, sky.Center), 0.1f);
        }
        finally
        {
            sky.Restore();
            Object.DestroyImmediate(sky.gameObject);
        }
    }

    // Prefab thiếu một mảnh thì chỉ lộ ra giữa trận, nên soát trước ở đây
    [Test]
    public void StageAndBossAreFullyWired()
    {
        var stage = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Boss/CosmicStage.prefab").GetComponent<CosmicStage>();
        foreach (var field in typeof(CosmicStage).GetFields())
            if (typeof(Object).IsAssignableFrom(field.FieldType)) Assert.IsTrue((Object)field.GetValue(stage) != null, field.Name);
        Assert.IsTrue(stage.eyes.Length == 2 && stage.cones.All(c => c != null) && stage.bursts.All(b => b.effect != null));
        Assert.IsTrue(stage.debris.rocks.Concat(stage.debris.slabs).All(m => m != null) && stage.debris.material.enableInstancing);
        foreach (var renderer in stage.GetComponentsInChildren<Renderer>(true)) Assert.IsTrue(renderer.sharedMaterials.All(m => m != null), renderer.name);
        foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/VFX/Cosmic" }))
            Assert.IsFalse(ShaderUtil.ShaderHasError(AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid))), guid);
    }
}
