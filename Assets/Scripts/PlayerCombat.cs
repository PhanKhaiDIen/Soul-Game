using UnityEngine;

public class PlayerCombat : MonoBehaviour
{
    [Header("References")]
    public PlayerStats stats;

    [Header("Attack Settings")]
    public float attackStamina = 15f;
    public float attackCooldown = 0.5f;

    private Animator anim;
    private bool isAttacking = false;
    private float lastAttackTime = -Mathf.Infinity;

    void Start()
    {
        anim = GetComponentInChildren<Animator>();
    }

    void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            TryAttack();
        }
    }

    void TryAttack()
    {
        if (isAttacking)
            return;

        if (Time.time < lastAttackTime + attackCooldown)
            return;

        if (stats != null && !stats.UseStamina(attackStamina))
            return;

        Attack();
    }

    void Attack()
    {
        isAttacking = true;
        lastAttackTime = Time.time;

        if (anim != null)
        {
            anim.SetTrigger("Attack");
        }

        Invoke(nameof(EndAttack), 0.8f);
    }

    void EndAttack()
    {
        isAttacking = false;
    }
}