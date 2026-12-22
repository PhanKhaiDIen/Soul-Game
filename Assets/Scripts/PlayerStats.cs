using UnityEngine;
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

    void Start()
    {
        currentStamina = maxStamina;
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