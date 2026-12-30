using UnityEngine;
using UnityEngine.UI;

public class BossBar : MonoBehaviour
{
    [Header("Boss")]
    public Monster boss;
    public string phaseOneName = "Rồng Thần Chiến Tướng";
    public string phaseTwoName = "Rồng Thần Cuồng Nộ";

    [Header("UI")]
    public Text nameLabel, victory;
    public Image back, fill, trail, posture;

    private bool visible;
    private float victoryTime;

    void OnEnable()
    {
        Show(false);
        victory.enabled = false;
        victoryTime = 0f;
        if (boss == null) return;
        boss.Awoke += Wake;
        boss.PhaseChanged += Reborn;
        boss.Died += Win;
    }

    void OnDisable()
    {
        if (boss == null) return;
        boss.Awoke -= Wake;
        boss.PhaseChanged -= Reborn;
        boss.Died -= Win;
    }

    void Show(bool show)
    {
        visible = nameLabel.enabled = back.enabled = fill.enabled = trail.enabled = posture.enabled = show;
    }

    void Wake()
    {
        Show(true);
        Rename();
        trail.fillAmount = 1f;
        fill.fillAmount = boss.currentHealth / boss.maxHealth;
    }

    void Rename() => nameLabel.text = boss.Phase == 1 ? phaseOneName : phaseTwoName;

    void Reborn()
    {
        Rename();
        fill.fillAmount = 0f;
    }

    void Win()
    {
        Show(false);
        victoryTime = 4f;
        victory.canvasRenderer.SetAlpha(0f);
        victory.enabled = true;
    }

    void Update()
    {
        if (visible && boss != null)
        {
            // Thanh thứ hai dâng dần suốt lúc lột xác, đầy đúng lúc trùm hết bất tử
            float health = boss.currentHealth / boss.maxHealth;
            fill.fillAmount = Mathf.Min(health, fill.fillAmount + (boss.IsInvulnerable ? Time.deltaTime / DragonRebirth.End : 1f));
            posture.fillAmount = boss.Posture / boss.maxPosture;
            trail.fillAmount = Mathf.MoveTowards(trail.fillAmount, fill.fillAmount, Time.deltaTime * 0.25f);
        }
        if (victoryTime <= 0f) return;
        victoryTime -= Time.unscaledDeltaTime;
        victory.canvasRenderer.SetAlpha(Mathf.Clamp01(4f - victoryTime));
        if (victoryTime <= 0f) victory.enabled = false;
    }
}
