using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public class DragonCombosTest
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
    private Monster monster;
    private PlayerStats player;

    [SetUp]
    public void SetUp()
    {
        monster = new GameObject("Trùm").AddComponent<Monster>();
        player = new GameObject("Người chơi").AddComponent<PlayerStats>();
        // Awake và Start không chạy ở EditMode
        typeof(Monster).GetField("player", Hidden).SetValue(monster, player);
        monster.currentHealth = monster.maxHealth;
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(monster.gameObject);
        Object.DestroyImmediate(player.gameObject);
    }

    string Next(float distance)
    {
        typeof(Monster).GetMethod("ChooseCombo", Hidden).Invoke(monster, new object[] { distance });
        string name = monster.ComboName;
        monster.CancelAttack();
        return name;
    }

    void SetPhase(int phase) => typeof(Monster).GetProperty("Phase").SetValue(monster, phase);

    static string[] Names(int phase, bool ultimate = false) =>
        DragonCombos.All.Where(c => c.phase == phase && c.ultimate == ultimate && c.cue == Cue.None).Select(c => c.name).ToArray();

    // Mọi cách một chuỗi có thể diễn ra: phần chung nối với từng nhánh kết
    static IEnumerable<Step[]> Plans(Combo combo) =>
        combo.ends == null ? new[] { combo.steps } : combo.ends.Select(end => combo.steps.Concat(end).ToArray());

    [Test]
    public void EveryPhaseHasGroundFastAndAreaCombos()
    {
        for (int phase = 1; phase <= 2; phase++)
        {
            var own = DragonCombos.All.Where(c => c.phase == phase).SelectMany(Plans).ToArray();
            Assert.IsTrue(own.Any(p => p.Count(s => s.move == Move.Swing) >= 3), "thiếu đòn nhanh");
            Assert.IsTrue(own.Any(p => p.Any(s => s.wave > 0f)), "thiếu đòn diện rộng");
            Assert.IsTrue(own.Any(p => p.Any(s => s.move == Move.Crash)), "thiếu đòn nhảy");
        }
        Assert.IsTrue(DragonCombos.All.Any(c => c.phase == 1 && Plans(c).Any(p => p.Any(s => s.move == Move.Fissure))));
        Assert.IsTrue(DragonCombos.All.Any(c => c.steps.Any(s => s.move == Move.Rain)));
        foreach (Cue cue in new[] { Cue.Behind, Cue.Swung, Cue.Pressed, Cue.Crowded })
            for (int phase = 1; phase <= 2; phase++)
                Assert.IsTrue(DragonCombos.All.Any(c => (c.phase == 0 || c.phase == phase) && c.cue == cue), "giai đoạn " + phase + " không có đòn phản " + cue);
    }

    // Animator không báo lỗi khi gọi state không có, trùm chỉ đứng yên mà vẫn gây sát thương
    [Test]
    public void EveryMoveHasAnAnimationThatReachesItsHit()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animator Controller/Monster Controller.controller");
        var clips = controller.layers[0].stateMachine.states.ToDictionary(s => s.state.name, s => s.state.motion as AnimationClip);
        foreach (string state in new[] { "Hit", "Stagger", "Die", "Roar" }) Assert.IsNotNull(clips[state], state);
        foreach (string state in new[] { "Movement", "Feral" }) Assert.IsInstanceOf<BlendTree>(controller.layers[0].stateMachine.states.Single(s => s.state.name == state).state.motion, state);
        foreach (Combo combo in DragonCombos.All)
            foreach (Step step in Plans(combo).SelectMany(p => p))
            {
                Assert.IsTrue(clips.ContainsKey(step.state) && clips[step.state] != null, combo.name + " thiếu động tác " + step.state);
                Assert.Greater(clips[step.state].length, DragonCombos.Strike(step.state), step.state + " hết trước khi trúng đòn");
            }
    }

    [Test]
    public void EveryFlightLandsAndEveryComboLeavesAnOpening()
    {
        foreach (Combo combo in DragonCombos.All)
        {
            foreach (Step[] plan in Plans(combo))
            {
                bool flying = false;
                foreach (Step step in plan)
                {
                    if (step.move == Move.Rise) flying = true;
                    else if (step.move == Move.Dive) { Assert.IsTrue(flying, combo.name); flying = false; }
                    // Đang bay mà đánh cận chiến thì không bao giờ trúng
                    else if (flying) Assert.IsTrue(step.move == Move.Blast || step.move == Move.Rain || step.move == Move.Roar, combo.name);
                }
                Assert.IsFalse(flying, combo.name + " bay lên mà không đáp xuống");
            }
            Assert.GreaterOrEqual(combo.rest, 1f, combo.name);
        }
    }

    // Sét phải né được bằng chân: thấy vệt báo sau 0,35 giây rồi chạy thẳng ra là thoát, đứng yên thì trúng
    [Test]
    public void LightningCanBeOutrun()
    {
        const float run = 7f, react = 0.35f, spool = 0.12f, margin = 0.3f;
        for (int volley = 1; volley <= 8; volley++)
            for (int go = 0; go < 100; go++)
            {
                Vector3 running = go % 2 == 0 ? Vector3.zero : Quaternion.Euler(0f, go * 37f, 0f) * Vector3.forward * run;
                var aims = Monster.Volley(volley, 8, Vector3.zero, running);
                foreach (var aim in aims.Skip(aims.Count - 4))
                    Assert.Greater(aim.at.magnitude - aim.radius, 6.5f, "tia phá sân rơi vào đường chạy");
                Assert.AreEqual(volley % 2 == 0 ? 5 : 4, aims.Count);
                if (aims.Count == 4) continue;
                Assert.Greater((aims[0].warning - react - spool) * run, aims[0].radius - aims[0].at.magnitude + margin, "không kịp chạy khỏi tia của đợt " + volley);
                if (running == Vector3.zero) Assert.Less(aims[0].at.magnitude, aims[0].radius);
            }
        // Tia cuối đánh xong rồi trùm mới lao tới, hở ra đủ một cú né
        foreach (Combo combo in DragonCombos.All)
            for (int i = 0; i + 1 < combo.steps.Length; i++)
            {
                Step rain = combo.steps[i];
                if (rain.move != Move.Rain) continue;
                float last = Monster.Volley(rain.hits, rain.hits, Vector3.zero, Vector3.zero)[0].warning;
                Assert.Greater((rain.after + combo.steps[i + 1].hit) / 1.2f - last, 0.2f, combo.name);
            }
    }

    // Bỏ dở chuỗi khi người chơi chạy xa: đứng gần thì luôn có đòn kết, đang bay thì không bao giờ bị bỏ dở giữa trời
    [Test]
    public void ChainsStopOnlyWhenNothingCanReach()
    {
        foreach (Combo combo in DragonCombos.All)
        {
            if (combo.ends != null) Assert.IsTrue(combo.ends.Any(end => end[0].move != Move.Crash && end[0].Reaches(4f)), combo.name + " đứng gần mà không có đòn kết");
            bool flying = false;
            foreach (Step step in combo.steps)
            {
                if (flying) Assert.IsTrue(step.Reaches(100f), combo.name + " bỏ dở giữa trời ở " + step.state);
                flying = step.move == Move.Rise || flying && step.move != Move.Dive;
            }
        }
        Assert.IsFalse(DragonCombos.All.First(c => c.name == "Toàn Phong").steps[1].Reaches(17f));
    }

    // Đánh nhanh nhưng vẫn đọc được: càng đau thì lấy đà càng lâu, đòn kết phải đứng thu người đủ để bị đánh trả
    [Test]
    public void EveryAttackHasTheWindUpAndRecoveryItsWeightNeeds()
    {
        foreach (Combo combo in DragonCombos.All)
            foreach (Step[] plan in Plans(combo))
            {
                for (int i = 0; i < plan.Length; i++)
                {
                    Step step = plan[i];
                    if (step.damage <= 0f || step.move == Move.Blast || step.move == Move.Rain) continue;
                    float least = step.Power >= 1.6f ? 0.65f : step.Power >= 1f ? 0.42f : 0.36f;
                    Assert.GreaterOrEqual(step.hit, i == 0 ? Mathf.Max(0.6f, least) : least, combo.name + " " + step.state);
                    if (i > 0) Assert.GreaterOrEqual(plan[i - 1].after + step.hit, 0.5f, combo.name + " nối vào " + step.state + " quá gấp");
                }
                Assert.GreaterOrEqual(plan[plan.Length - 1].after, 0.45f, combo.name + " thu đòn quá nhanh");
            }
    }

    // Hộp trúng đòn phải khớp với hình: ở giây Strike của clip, vuốt phải ở phía trước, trong tầm và đang vung nhanh
    [TestCase("Slash")] [TestCase("ClawR")] [TestCase("ClawL")] [TestCase("Lunge")] [TestCase("BackR")] [TestCase("BackL")]
    [TestCase("UpperR")] [TestCase("UpperL")] [TestCase("Sweep")] [TestCase("Smash")] [TestCase("PoundR")] [TestCase("PoundL")]
    [TestCase("Crash")] [TestCase("Pounce")] [TestCase("Dive")] [TestCase("Ground")] [TestCase("StompR")] [TestCase("StompL")]
    public void ClipReachesThePlayerAtItsStrike(string state)
    {
        var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Boss/Dragon.moves").OfType<AnimationClip>().Single(c => c.name == state);
        var body = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Boss/body1.prefab"), monster.transform);
        body.transform.localScale = Vector3.one * 8f;
        bool stomp = state.StartsWith("Stomp"), slam = stomp || new[] { "Smash", "PoundR", "PoundL", "Crash", "Pounce", "Dive", "Ground" }.Contains(state);
        Transform[] tips = body.GetComponentsInChildren<Transform>().Where(t => t.name == (stomp ? "LeftFoot" : "LeftMiddle3") || t.name == (stomp ? "RightFoot" : "RightMiddle3")).ToArray();
        Assert.AreEqual(2, tips.Length);
        Vector3[] At(float time)
        {
            clip.SampleAnimation(body, time);
            return tips.Select(t => t.position).ToArray();
        }
        float strike = DragonCombos.Strike(state), fastest = 0f;
        for (float time = strike - 0.3f; time < strike + 0.3f; time += 0.02f)
        {
            Vector3[] a = At(time), b = At(time + 0.02f);
            fastest = Mathf.Max(fastest, a.Zip(b, (p, q) => (q - p).magnitude).Max() / 0.02f);
        }
        Vector3[] before = At(strike - 0.1f), now = At(strike);
        int lead = (before[0] - now[0]).sqrMagnitude > (before[1] - now[1]).sqrMagnitude ? 0 : 1;
        Assert.Greater((before[lead] - now[lead]).magnitude / 0.1f, fastest * 0.35f, "lúc trúng đòn tay gần như đứng yên");
        Assert.Greater(now[lead].z, slam && !stomp ? 2.5f : stomp ? 0.8f : 3f, "tay chưa ra tới phía trước");
        Assert.Less(now[lead].z, 6.5f, "tay vươn quá tầm trúng đòn");
        if (slam) Assert.Less(now[lead].y, stomp ? 0.9f : 1.6f, "chưa chạm sàn");
        else Assert.Less(now[lead].y, 3.6f, "vung cao hơn đầu người chơi");
    }

    [Test]
    public void EachComboIsUsedOnceBeforeAnyRepeats()
    {
        for (int phase = 1; phase <= 2; phase++)
        {
            SetPhase(phase);
            typeof(Monster).GetField("used", Hidden).SetValue(monster, 0);
            string[] all = Names(phase);
            string previous = null;
            for (int round = 0; round < 4; round++)
            {
                var drawn = new List<string>();
                for (int i = 0; i < all.Length; i++)
                {
                    drawn.Add(Next(5f));
                    Assert.AreNotEqual(previous, drawn[i], "lặp ngay chuỗi vừa đánh");
                    previous = drawn[i];
                }
                CollectionAssert.AreEquivalent(all, drawn);
            }
        }
    }

    [Test]
    public void UltimateNeedsLowHealthThenWaitsForItsCooldown()
    {
        SetPhase(2);
        string ultimate = Names(2, true).Single();
        monster.currentHealth = monster.maxHealth * (monster.ultimateHealth + 0.02f);
        for (int i = 0; i < 12; i++) Assert.AreNotEqual(ultimate, Next(5f));
        monster.currentHealth = monster.maxHealth * monster.ultimateHealth;
        Assert.AreEqual(ultimate, Next(5f));
        for (int i = 0; i < 12; i++) Assert.AreNotEqual(ultimate, Next(5f));
        typeof(Monster).GetField("ultimateReady", Hidden).SetValue(monster, Time.time - 1f);    // Hết thời gian chờ
        Assert.AreEqual(ultimate, Next(5f));
        Assert.That(monster.ultimateCooldown, Is.InRange(45f, 60f));
    }

    [Test]
    public void FarPlayerOnlyDrawsLongReachCombos()
    {
        SetPhase(2);
        for (int i = 0; i < 12; i++)
        {
            string name = Next(20f);
            if (name != "") Assert.GreaterOrEqual(DragonCombos.All.Single(c => c.name == name).range, 20f);
        }
    }

    [Test]
    public void FarPlayerDoesNotSeeTheSameComboTwiceInARow()
    {
        string only = DragonCombos.All.Single(c => c.phase == 1 && c.range >= 20f).name;
        Assert.AreEqual(only, Next(20f));
        for (int i = 0; i < 5; i++) Assert.AreEqual("", Next(20f));
        Assert.AreNotEqual(only, Next(5f));
    }

    // Hai giai đoạn phải là hai lối đánh: chiến tướng đứng trên đất ra đòn nặng, dã thú bay nhảy ra đòn nhanh
    [Test]
    public void EachPhaseFightsInItsOwnStyle()
    {
        Step[] Own(int phase) => DragonCombos.All.Where(c => c.phase == phase && !c.ultimate).SelectMany(Plans).SelectMany(p => p).ToArray();
        Step[] warrior = Own(1), beast = Own(2);
        var wild = new[] { Move.Swoop, Move.Rise, Move.Rain, Move.Dive, Move.Hop };
        Assert.IsFalse(warrior.Any(s => wild.Contains(s.move) || s.state.StartsWith("Claw") || s.state == "Pounce"), "chiến tướng mà đánh như thú");
        Assert.IsFalse(beast.Any(s => s.move == Move.Guard || s.state.StartsWith("Pound") || s.state.StartsWith("Stomp") || s.state == "Smash" || s.state == "Tackle"), "dã thú mà đấm đá như người");
        Assert.IsTrue(warrior.Any(s => s.move == Move.Guard) && beast.Any(s => s.move == Move.Swoop) && beast.Any(s => s.state == "Pounce"));
        float Weight(Step[] steps) => steps.Where(s => s.damage > 0f && s.move != Move.Rain).Average(s => s.damage);
        float Beat(Step[] steps) => steps.Where(s => s.damage > 0f && s.move != Move.Rain).Average(s => s.hit);
        Assert.Greater(Weight(warrior), Weight(beast) + 2f);
        Assert.Greater(Beat(warrior), Beat(beast) + 0.08f);
        Assert.Greater(DragonMind.Spacing(2, 0f, 0f), DragonMind.Spacing(1, 0f, 1f), "dã thú phải vòng xa hơn chiến tướng");
    }

    [Test]
    public void GuardShrugsOffLightHitsButNotHeavyOnesOrTheBack()
    {
        Combo combo = DragonCombos.All.Single(c => c.steps[0].move == Move.Guard);
        float Cut(float amount, Vector3 from)
        {
            monster.CancelAttack();
            var state = typeof(Monster).GetField("state", Hidden);
            state.SetValue(monster, System.Enum.ToObject(state.FieldType, 2));
            typeof(Monster).GetMethod("Launch", Hidden).Invoke(monster, new object[] { combo });
            typeof(Monster).GetField("started", Hidden).SetValue(monster, Time.time - 0.5f);
            Assert.IsTrue(monster.IsGuarding);
            player.transform.position = from;
            monster.currentHealth = monster.maxHealth;
            monster.TakeDamage(amount);
            return monster.maxHealth - monster.currentHealth;
        }
        Assert.AreEqual(3f, Cut(20f, Vector3.forward * 4f), 0.01f);
        Assert.IsFalse(monster.IsGuarding, "đỡ xong phải phản đòn ngay");
        Assert.AreEqual(combo.name, monster.ComboName);
        Assert.AreEqual(24f, Cut(40f, Vector3.forward * 4f), 0.01f);
        Assert.Greater(monster.Posture, monster.parryPosture);
        Assert.AreEqual(20f, Cut(20f, Vector3.back * 4f), 0.01f);
    }

    [Test]
    public void MindLearnsHabitsThenForgetsThem()
    {
        Combo claws = DragonCombos.All.Single(c => c.name == "Truy Phong Trảo"), slams = DragonCombos.All.Single(c => c.name == "Chấn Thiên");
        float Lean(DragonMind m) => m.Weight(slams, 8f) / m.Weight(claws, 8f);
        var mind = new DragonMind();
        float calm = Lean(mind), patient = mind.DelayChance;
        for (int i = 0; i < 6; i++) mind.Saw(HitResult.Blocked);
        Assert.Greater(Lean(mind), calm * 1.8f, "hay đỡ thì phải ăn đòn không đỡ được nhiều hơn");
        Assert.Greater(mind.DelayChance, patient);
        for (int i = 0; i < 12; i++) mind.Saw(HitResult.PerfectDodge);
        Assert.Less(Lean(mind), calm, "hay né thì phải ăn chuỗi vuốt dài");
        mind.Pass(120f);
        Assert.AreEqual(calm, Lean(mind), calm * 0.05f);
        for (int phase = 1; phase <= 2; phase++)
            Assert.Greater(DragonMind.Spacing(phase, 0f, 0f), DragonMind.SwordReach + 2f, "đứng rình mà vẫn trong tầm kiếm");
        Assert.Greater(DragonMind.Spacing(1, 0.7f, 0f), DragonMind.Spacing(1, 0f, 1f), "sắp choáng thì phải giữ xa hơn");
    }

    // Hai cú vung liền nhau là hai vệt rời, không có mảnh nào nối đuôi vệt cũ với đầu vệt mới
    [Test]
    public void ClawTrailsDoNotBridgeTwoSwings()
    {
        ClawTrail trail = ClawTrail.Create(null, 1);
        try
        {
            for (int i = 0; i < 3; i++) trail.Add(0, Vector3.right * i, Vector3.up, Time.time);
            trail.Cut(0);
            Assert.IsFalse(trail.Joined(0));
            for (int i = 0; i < 2; i++) trail.Add(0, new Vector3(i, 5f, 0f), Vector3.up, Time.time);
            trail.Draw(Vector3.back * 10f);
            Assert.AreEqual((2 + 1) * 6, trail.GetComponent<MeshFilter>().sharedMesh.triangles.Length);
        }
        finally { Object.DestroyImmediate(trail.gameObject); }
    }
}
