using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public class PlayerMovesTests
{
    [TestCase(0f, 1f, true, "Roll")]
    [TestCase(1f, 0f, true, "StepR")]
    [TestCase(-1f, 0f, true, "StepL")]
    [TestCase(0f, -1f, true, "StepB")]
    [TestCase(0.707f, 0.707f, true, "Roll")]
    [TestCase(-0.707f, -0.707f, true, "StepB")]
    [TestCase(0f, -1f, false, "Roll")]      // Không khóa mục tiêu thì quay người lại rồi lộn
    public void DodgeState(float x, float z, bool facing, string expected) =>
        Assert.AreEqual(expected, PlayerMovement.DodgeState(new Vector3(x, 0f, z), facing));

    [Test]
    public void TrailCurveMeetsItsSamples()
    {
        Vector3 a = new Vector3(0f, 3f, 1f), b = new Vector3(1f, 1f, 2f), c = new Vector3(3f, -1f, 0f), d = new Vector3(4f, 2f, 5f);
        Assert.Less(Vector3.Distance(b, SwordTrail.Curve(a, b, c, d, 0f)), 1e-4f);
        Assert.Less(Vector3.Distance(c, SwordTrail.Curve(a, b, c, d, 1f)), 1e-4f);
    }

    [Test]
    public void EveryStrikeRunsInOrder()
    {
        var set = AssetDatabase.LoadAssetAtPath<PlayerMoveSet>("Assets/Player/Player.hmoves");
        foreach (string name in new[] { "Attack1", "Attack2", "Attack3", "Attack4", "Attack5", "Attack6", "Attack7", "Attack8", "Attack9", "Attack10", "Skill1", "Skill3", "Deathblow" })
        {
            PlayerMoveSet.Move m = set.Find(name);
            float[] times = { 0.03f, m.from, m.hit, m.to, m.next, m.end, m.length };
            CollectionAssert.IsOrdered(times, name);
            Assert.Greater(m.Travel(m.hit).z, 0f, name + " phải lao tới");
        }
    }

    // Nhát mở màn và nhát hất phải chạm địch trước 0,25 giây, nhanh hơn phản xạ của mắt; nhát hai xoay trọn vòng nên được 0,3
    [Test]
    public void QuickStrikesLandBeforeTheEyeReacts()
    {
        var set = AssetDatabase.LoadAssetAtPath<PlayerMoveSet>("Assets/Player/Player.hmoves");
        foreach (string name in new[] { "Attack1", "Attack2", "Attack3" }) Assert.Less(set.Find(name).hit, name == "Attack2" ? 0.3f : 0.25f, name);
    }

    // Chuỗi đòn phải bay nhảy: ít nhất năm nhát rời hẳn mặt đất, và có nhát lộn cả người qua đầu
    [Test]
    public void ComboLeavesTheGround()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath("Assets/Player/Player.hmoves").OfType<AnimationClip>().ToDictionary(c => c.name);
        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab"));
        try
        {
            GameObject body = player.GetComponentInChildren<Animator>().gameObject;
            var bones = body.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            int flying = 0, flips = 0;
            for (int i = 1; i <= PlayerCombat.Wave; i++)
            {
                AnimationClip clip = clips["Attack" + i];
                float feet = 0f, upright = 1f;
                for (float t = 0f; t < clip.length; t += 1f / 60f)
                {
                    clip.SampleAnimation(body, t);
                    feet = Mathf.Max(feet, Mathf.Min(bones["foot_l"].position.y, bones["foot_r"].position.y) - body.transform.position.y);
                    upright = Mathf.Min(upright, (bones["head"].position - bones["pelvis"].position).normalized.y);
                }
                if (feet > 0.35f) flying++;
                if (upright < -0.8f) flips++;
            }
            Assert.GreaterOrEqual(flying, 5);
            Assert.GreaterOrEqual(flips, 2);
        }
        finally { Object.DestroyImmediate(player); }
    }

    // Đỡ và phản đều bằng khiên: lúc đòn địch chạm tới, khiên ở trước ngực và quay mặt về phía địch
    [Test]
    public void ShieldMeetsTheBlow()
    {
        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab"));
        try
        {
            GameObject body = player.GetComponentInChildren<Animator>().gameObject;
            Renderer shield = player.GetComponent<PlayerFx>().shield;
            Assert.IsTrue(shield.enabled);
            Assert.AreEqual("hand_l", shield.transform.parent.name);
            foreach (AnimationClip clip in AssetDatabase.LoadAllAssetsAtPath("Assets/Player/Player.hmoves").OfType<AnimationClip>().Where(c => c.name.StartsWith("Guard") || c.name.StartsWith("Parry")))
            {
                clip.SampleAnimation(body, 0.05f);
                Vector3 at = player.transform.InverseTransformPoint(shield.bounds.center);
                Assert.That(at.z, Is.GreaterThan(0.2f), clip.name);
                Assert.That(Mathf.Abs(at.x), Is.LessThan(0.35f), clip.name);
                Assert.Greater(Vector3.Dot(-shield.transform.parent.right, player.transform.forward), 0.7f, clip.name);     // Mặt khiên theo mu bàn tay
                if (clip.name != "GuardHit") continue;
                clip.SampleAnimation(body, 0.23f);      // Đỡ xong hất văng khiên sang trái
                Assert.Less(player.transform.InverseTransformPoint(shield.bounds.center).x, at.x - 0.5f, clip.name);
            }
        }
        finally { Object.DestroyImmediate(player); }
    }

    // Bấm liền tay thì chuỗi mười nhát không có nhịp chết: nhát sau chạm địch ngay sau nhát trước, và vào bài đúng tư thế nhát trước để lại
    [Test]
    public void ComboFlowsWithoutStopping()
    {
        const string path = "Assets/Player/Player.hmoves";
        var set = AssetDatabase.LoadAssetAtPath<PlayerMoveSet>(path);
        var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToDictionary(c => c.name);
        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab"));
        try
        {
            GameObject body = player.GetComponentInChildren<Animator>().gameObject;
            var trail = player.GetComponentInChildren<SwordTrail>();
            for (int i = 1; i < 10; i++)
            {
                PlayerMoveSet.Move a = set.Find("Attack" + i), b = set.Find("Attack" + (i + 1));
                Assert.Less(a.next - a.hit + b.hit, i < 9 ? 0.56f : 1f, b.name);     // Đòn cuối múa một vòng kiếm rồi mới bay thật cao
                clips[a.name].SampleAnimation(body, a.next);
                Vector3 blade = trail.bladeTip.position - trail.bladeBase.position;
                clips[b.name].SampleAnimation(body, 0f);
                Assert.Less(Vector3.Angle(blade, trail.bladeTip.position - trail.bladeBase.position), 12f, b.name);
            }
        }
        finally { Object.DestroyImmediate(player); }
    }

    [TestCase(12f)]
    [TestCase(20f)]
    [TestCase(30f)]
    public void HeroStandsOnTheLeftThird(float apart)
    {
        const float halfWidth = 1.026f;     // Góc nhìn dọc 60 độ, màn hình 16:9
        float foe = LockOn.FoeX(apart, 0.15f, halfWidth);
        float axis = apart - Mathf.Atan(foe * 2f * halfWidth) * Mathf.Rad2Deg;      // Trục ống kính so với hướng nhìn người chơi
        Assert.AreEqual(-0.15f, Mathf.Tan(-axis * Mathf.Deg2Rad) / (2f * halfWidth), 1e-3f);
    }

    // Địch cao tới đâu thì bàn chân người chơi vẫn còn trong khung, trừ khi địch bay quá cao
    [TestCase(20f, 20f)]
    [TestCase(35f, 25f)]
    public void FeetStayInTheFrame(float above, float expected)
    {
        const float halfHeight = 0.577f;
        float foe = LockOn.FoeY(above, 25f, halfHeight);
        Assert.AreEqual(expected, above + Mathf.Atan(foe * 2f * halfHeight) * Mathf.Rad2Deg, 0.1f);
        Assert.AreEqual(-0.32f, LockOn.FoeY(80f, 25f, halfHeight), 1e-4f);
    }

    [Test]
    public void FoeNeverLeavesTheFrame()
    {
        for (float apart = -180f; apart <= 180f; apart += 5f) Assert.That(LockOn.FoeX(apart, 0.15f, 1.026f), Is.InRange(-0.22f, 0.28f));
    }

    // Giữa hai khung hình mũi kiếm phải đi trên cung trơn, không văng ra xa vì cổ tay lật cả vòng
    [Test]
    public void SwordNeverJumpsBetweenFrames()
    {
        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab"));
        try
        {
            GameObject body = player.GetComponentInChildren<Animator>().gameObject;
            Transform tip = player.GetComponentInChildren<SwordTrail>().bladeTip;
            foreach (AnimationClip clip in AssetDatabase.LoadAllAssetsAtPath("Assets/Player/Player.hmoves").OfType<AnimationClip>())
                for (float t = 0f; t < clip.length - 0.017f; t += 1f / 60f)
                {
                    Vector3[] at = { Vector3.zero, Vector3.zero, Vector3.zero };
                    for (int i = 0; i < 3; i++)
                    {
                        clip.SampleAnimation(body, t + i / 120f);
                        at[i] = tip.position;
                    }
                    Assert.Less(Vector3.Distance(at[1], (at[0] + at[2]) / 2f), 0.15f, clip.name + " giây " + t);
                }
        }
        finally { Object.DestroyImmediate(player); }
    }

    // Nắm tay phải ôm kín chuôi ở mọi động tác: đốt giữa và đốt ngoài của bốn ngón luôn sát trục chuôi kiếm
    [Test]
    public void FingersHoldTheHandle()
    {
        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab"));
        try
        {
            GameObject body = player.GetComponentInChildren<Animator>().gameObject;
            SwordTrail trail = player.GetComponentInChildren<SwordTrail>();
            Transform[] fingers = body.GetComponentsInChildren<Transform>().Where(t => t.name.EndsWith("_02_r") || t.name.EndsWith("_03_r"))
                .Where(t => new[] { "index", "middle", "ring", "pinky" }.Any(t.name.StartsWith)).ToArray();
            Assert.AreEqual(8, fingers.Length);
            foreach (AnimationClip clip in AssetDatabase.LoadAllAssetsAtPath("Assets/Player/Player.hmoves").OfType<AnimationClip>())
                for (float t = 0f; t < clip.length; t += 0.1f)
                {
                    clip.SampleAnimation(body, t);
                    Vector3 from = trail.bladeBase.position, way = (trail.bladeTip.position - from).normalized;
                    foreach (Transform finger in fingers)
                        Assert.Less(Vector3.Cross(finger.position - from, way).magnitude, 0.045f, clip.name + " giây " + t + " " + finger.name);
                }
        }
        finally { Object.DestroyImmediate(player); }
    }

    // Đòn phản phải có ở cả hai lớp, thiếu lớp dưới thì chân đứng im
    [Test]
    public void ParryMovesTheWholeBody()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animator Controller/My Player Controller.controller");
        foreach (AnimatorControllerLayer layer in controller.layers.Take(2))
            CollectionAssert.IsSubsetOf(new[] { "Parry1", "Parry2" }, layer.stateMachine.states.Select(s => s.state.name), layer.name);
    }

    [Test]
    public void AnimatorHasEveryMove()
    {
        var set = AssetDatabase.LoadAssetAtPath<PlayerMoveSet>("Assets/Player/Player.hmoves");
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animator Controller/My Player Controller.controller");
        string[] used = controller.animationClips.Select(c => c.name).ToArray();
        CollectionAssert.IsSubsetOf(set.moves.Select(m => m.name), used);
    }

    // Khí chỉ mất khi đủ để tung chiêu, và không bao giờ vượt quá mức đầy
    [Test]
    public void KiPaysForSkills()
    {
        var stats = new GameObject().AddComponent<PlayerStats>();
        try
        {
            stats.currentKi = 40f;
            Assert.IsFalse(stats.UseKi(50f));
            Assert.AreEqual(40f, stats.currentKi);
            Assert.IsTrue(stats.UseKi(30f));
            Assert.AreEqual(10f, stats.currentKi);
            stats.GainKi(500f);
            Assert.AreEqual(stats.maxKi, stats.currentKi);
        }
        finally { Object.DestroyImmediate(stats.gameObject); }
    }

    // Thiếu một mục nối là chiêu tung ra không có lửa, không có tiếng hoặc lỗi giữa trận
    [Test]
    public void SkillsAreWired()
    {
        var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
        var combat = player.GetComponent<PlayerCombat>();
        var fx = player.GetComponent<PlayerFx>();
        Assert.AreEqual(3, combat.skillKi.Length);
        Assert.IsTrue(combat.skillKi.All(cost => cost <= player.GetComponent<PlayerStats>().maxKi));
        Assert.IsTrue(combat.wave && fx.quake && fx.sun && fx.burst && fx.bladeFire && fx.bladeLight && fx.blaze);
        Assert.IsTrue(player.GetComponent<SwordTrail>().flame);
        Assert.AreEqual(4, fx.casts.Count(c => c));     // Ba chiêu và đòn kết liễu
        Assert.AreEqual(4, fx.releases.Count(c => c));
        Assert.IsTrue(fx.stab && fx.rip);
        Assert.AreEqual(PlayerCombat.Wave, fx.swings.Count(c => c));
    }

    [Test]
    public void BossKeepsItsSlowMotion()
    {
        var focus = new GameObject().AddComponent<CombatFocus>();
        var update = typeof(CombatFocus).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
        float before = Time.timeScale;
        try
        {
            Time.timeScale = 1f;
            focus.Stop(0.05f);
            update.Invoke(focus, null);
            Assert.Less(Time.timeScale, 0.1f, "trúng đòn phải khựng");

            Time.timeScale = 0.3f;      // Nhát đó kết liễu boss, MonsterFx làm chậm game
            update.Invoke(focus, null);
            focus.Stop(0.05f);
            update.Invoke(focus, null);
            Assert.AreEqual(0.3f, Time.timeScale, 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(focus.gameObject);
            Time.timeScale = before;
        }
    }
}
