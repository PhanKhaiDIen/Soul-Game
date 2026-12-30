using NUnit.Framework;
using UnityEngine;

public class MonsterFightTest
{
    private Monster monster;
    private PlayerStats player;

    [SetUp]
    public void SetUp()
    {
        monster = new GameObject().AddComponent<Monster>();
        monster.currentHealth = monster.maxHealth;
        player = new GameObject().AddComponent<PlayerStats>();
        player.currentHealth = player.maxHealth;
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(monster.gameObject);
        Object.DestroyImmediate(player.gameObject);
    }

    // SendMessage bị chặn ở EditMode nên gọi thẳng hàm
    void EndRoar() => typeof(Monster).GetMethod("EndRoar", System.Reflection.BindingFlags.NonPublic |
        System.Reflection.BindingFlags.Instance).Invoke(monster, null);

    [Test]
    public void FirstHitWakesAndProtectsMonster()
    {
        int wakes = 0;
        monster.Awoke += () => wakes++;
        monster.TakeDamage(20f);
        Assert.AreEqual(580f, monster.currentHealth);
        Assert.AreEqual(1, wakes);
        Assert.IsTrue(monster.IsInvulnerable);
        monster.TakeDamage(999f);
        Assert.AreEqual(580f, monster.currentHealth);
    }

    [Test]
    public void HugeHitCannotSkipPhaseChange()
    {
        int changes = 0;
        monster.PhaseChanged += () => changes++;
        monster.TakeDamage(999f);
        Assert.AreEqual(600f, monster.currentHealth);
        Assert.AreEqual(2, monster.Phase);
        Assert.IsTrue(monster.IsInvulnerable);
        monster.TakeDamage(999f);
        Assert.AreEqual(600f, monster.currentHealth);
        EndRoar();
        Assert.IsFalse(monster.IsInvulnerable);
        monster.TakeDamage(20f);
        Assert.AreEqual(580f, monster.currentHealth);
        Assert.AreEqual(1, changes);
    }

    [Test]
    public void PhaseTwoNeedsTheWholeFirstBar()
    {
        monster.TakeDamage(20f);
        EndRoar();
        monster.TakeDamage(579f);
        Assert.AreEqual(1f, monster.currentHealth);
        Assert.AreEqual(1, monster.Phase);
        monster.TakeDamage(1f);
        Assert.AreEqual(600f, monster.currentHealth);
        Assert.AreEqual(2, monster.Phase);
    }

    [Test]
    public void MonsterDiesOnlyOnce()
    {
        CharacterController controller = monster.GetComponent<CharacterController>();
        int deaths = 0;
        monster.Died += () => deaths++;
        monster.TakeDamage(600f);
        Assert.AreEqual(2, monster.Phase);
        EndRoar();
        monster.TakeDamage(600f);
        Assert.AreEqual(0f, monster.currentHealth);
        Assert.IsFalse(controller.enabled);

        // Bật lại để phát hiện nếu lần trúng sau xử lý chết lần nữa.
        controller.enabled = true;
        monster.TakeDamage(20f);
        Assert.IsTrue(controller.enabled);
        Assert.AreEqual(1, deaths);
        Assert.AreEqual(0f, monster.currentHealth);
    }

    [Test]
    public void SixthParryStaggersAndEmptiesPosture()
    {
        EndRoar();
        for (int i = 0; i < 5; i++) monster.AddPosture(monster.parryPosture);
        Assert.Greater(monster.Posture, 0f);
        Assert.IsFalse(monster.IsBroken);
        monster.AddPosture(monster.parryPosture);
        Assert.AreEqual(0f, monster.Posture);
        Assert.IsTrue(monster.IsBroken);
    }

    // Kết liễu: chỉ lúc choáng, chỉ từ phía trước, mỗi lần choáng một đòn, và nặng hơn mọi đòn khác
    [Test]
    public void DeathblowNeedsAStaggerAndHappensOnce()
    {
        EndRoar();
        Vector3 front = monster.transform.position + monster.transform.forward * 4f, back = monster.transform.position - monster.transform.forward * 4f;
        Assert.IsFalse(monster.IsOpenTo(front));
        monster.AddPosture(monster.maxPosture);
        Assert.IsTrue(monster.IsOpenTo(front));
        Assert.IsFalse(monster.IsOpenTo(back));
        Assert.IsFalse(monster.IsOpenTo(monster.transform.position + monster.transform.forward * (monster.deathblowRange + 1f)));
        monster.Pin(1f, 3f);
        Assert.IsFalse(monster.IsOpenTo(front));
        float before = monster.currentHealth;
        monster.Rip(160f);
        Assert.AreEqual(before - 160f, monster.currentHealth);
        Assert.IsFalse(monster.IsBroken);

        var set = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerMoveSet>("Assets/Player/Player.hmoves");
        foreach (PlayerMoveSet.Move move in set.moves)
            if (move.name != "Deathblow") Assert.Less(move.power, set.Find("Deathblow").power, move.name);
    }

    [Test]
    public void DeathblowCanEmptyEitherHealthBar()
    {
        EndRoar();
        monster.currentHealth = 10f;
        monster.Rip(160f);
        Assert.AreEqual(2, monster.Phase);
        Assert.AreEqual(monster.maxHealth, monster.currentHealth);
        EndRoar();
        monster.currentHealth = 10f;
        monster.Rip(160f);
        Assert.AreEqual(0f, monster.currentHealth);
        Assert.IsFalse(monster.IsAwake);
    }

    [Test]
    public void PhaseChangeEmptiesPosture()
    {
        monster.AddPosture(70f);
        monster.TakeDamage(999f);
        Assert.AreEqual(0f, monster.Posture);
    }

    [Test]
    public void PlayerLosesHealth()
    {
        player.TakeDamage(25f);
        Assert.AreEqual(75f, player.currentHealth);
        Assert.IsFalse(player.IsDead);
    }

    [Test]
    public void DeadPlayerIgnoresDamage()
    {
        PlayerCombat combat = player.gameObject.AddComponent<PlayerCombat>();
        player.TakeDamage(125f);
        Assert.IsTrue(player.IsDead);
        Assert.IsFalse(combat.enabled);
        combat.enabled = true;
        player.TakeDamage(25f);
        Assert.IsTrue(combat.enabled);
        Assert.AreEqual(0f, player.currentHealth);
    }
}
