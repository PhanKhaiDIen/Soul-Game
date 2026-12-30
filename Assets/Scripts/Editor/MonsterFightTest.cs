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
        Assert.AreEqual(monster.maxHealth / 2f, monster.currentHealth);
        Assert.AreEqual(2, monster.Phase);
        Assert.IsTrue(monster.IsInvulnerable);
        monster.TakeDamage(999f);
        Assert.AreEqual(300f, monster.currentHealth);
        EndRoar();
        Assert.IsFalse(monster.IsInvulnerable);
        monster.TakeDamage(20f);
        Assert.AreEqual(280f, monster.currentHealth);
        Assert.AreEqual(1, changes);
    }

    [Test]
    public void MonsterDiesOnlyOnce()
    {
        CharacterController controller = monster.GetComponent<CharacterController>();
        int deaths = 0;
        monster.Died += () => deaths++;
        monster.TakeDamage(300f);
        Assert.AreEqual(2, monster.Phase);
        EndRoar();
        monster.TakeDamage(300f);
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
    public void ThirdParryStaggersAndEmptiesPosture()
    {
        monster.AddPosture(35f);
        monster.AddPosture(35f);
        Assert.AreEqual(70f, monster.Posture);
        monster.AddPosture(35f);
        Assert.AreEqual(0f, monster.Posture);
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
