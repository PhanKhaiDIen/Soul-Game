using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PlayerStats : MonoBehaviour
{
    [Header("Stamina Settings")]
    public float maxStamina = 100f;
    public float currentStamina;

    public float staminaRegenRate = 10f;
    public float staminaDrainRate = 30f;
    public float staminaRegenDelay = 0.7f;

    private float regenTimer;

    [Header("Stamina UI")]
    public Image staminaFillImage;

    [Header("Health")]
    public float maxHealth = 100f;
    public float currentHealth;
    public Image healthFillImage;

    [Header("Ki")]
    public float maxKi = 100f;
    public float currentKi;             // Đầy lên khi chém trúng, phản đòn, né hoàn hảo; dùng để tung chiêu
    public Image kiFillImage;

    public bool IsDead => currentHealth <= 0f;

    void Start()
    {
        currentStamina = maxStamina;
        currentHealth = maxHealth;
        currentKi = maxKi;
    }

    void Update()
    {
        if (regenTimer > 0f)
        {
            regenTimer -= Time.deltaTime;
        }
        else if (currentStamina < maxStamina)
        {
            currentStamina += staminaRegenRate * Time.deltaTime;
            currentStamina = Mathf.Min(currentStamina, maxStamina);
        }

        if (staminaFillImage != null)
        {
            staminaFillImage.fillAmount = currentStamina / maxStamina;
        }

        if (healthFillImage != null)
        {
            healthFillImage.fillAmount = currentHealth / maxHealth;
        }

        if (kiFillImage != null)
        {
            kiFillImage.fillAmount = currentKi / maxKi;
        }
    }

    public void TakeDamage(float amount)
    {
        if (IsDead) return;
        currentHealth = Mathf.Max(currentHealth - amount, 0f);
        if (!IsDead) return;

        Animator anim = GetComponentInChildren<Animator>();
        if (anim != null) anim.SetTrigger("Die");
        if (TryGetComponent(out PlayerMovement movement)) movement.enabled = false;
        if (TryGetComponent(out PlayerCombat combat)) combat.enabled = false;
        if (TryGetComponent(out LockOn lockOn)) lockOn.enabled = false;
        if (Application.isPlaying) Invoke(nameof(ReloadScene), 3f);
    }

    void ReloadScene()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void RestoreStamina(float amount)
    {
        currentStamina = Mathf.Min(currentStamina + amount, maxStamina);
    }

    public void GainKi(float amount) => currentKi = Mathf.Min(currentKi + amount, maxKi);

    public bool UseKi(float amount)
    {
        if (currentKi < amount) return false;
        currentKi -= amount;
        return true;
    }

    public bool UseStamina(float amount)
    {
        if (currentStamina >= amount)
        {
            currentStamina -= amount;
            regenTimer = staminaRegenDelay;
            return true;
        }

        return false;
    }
}
