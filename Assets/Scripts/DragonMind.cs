using UnityEngine;

// Trí nhớ của trùm về người chơi: hay đỡ hay né, có đang đuối không. Từ đó chọn đòn khắc chế, chỉnh nhịp và chỗ đứng
public class DragonMind
{
    public const float SwordReach = 5f;         // Đứng ngoài tầm này thì kiếm người chơi không với tới thân trùm

    const float Forget = 25f;                   // Giây để quên đi khoảng hai phần ba thói quen cũ

    public float Guards { get; private set; }   // 0 không bao giờ, 1 gần như lúc nào cũng vậy
    public float Dodges { get; private set; }

    public void Saw(HitResult result)
    {
        bool dodged = result == HitResult.Dodged || result == HitResult.PerfectDodge, guarded = result == HitResult.Parried || result == HitResult.Blocked;
        Guards = Mathf.Lerp(Guards, guarded ? 1f : 0f, guarded ? 0.3f : 0.12f);
        Dodges = Mathf.Lerp(Dodges, dodged ? 1f : 0f, dodged ? 0.3f : 0.12f);
    }

    public void Pass(float seconds)
    {
        float left = Mathf.Exp(-seconds / Forget);
        Guards *= left;
        Dodges *= left;
    }

    // Chỗ đứng ưa thích giữa hai chuỗi đòn, luôn ngoài tầm kiếm. Chiến tướng đứng gần mà lấn, dã thú vòng ngoài chờ vồ.
    // Sắp choáng thì giữ xa hẳn để hồi thế
    public static float Spacing(int phase, float posture, float roll) =>
        (phase == 1 ? Mathf.Lerp(7.2f, 9f, roll) : Mathf.Lerp(10f, 14f, roll)) + (posture > 0.6f ? 4f : 0f);

    // Người chơi hay đỡ thì ra đòn không đỡ được, hay né thì ra chuỗi dài và đòn quét rộng để bắt cú né đầu tiên
    public float Weight(Combo combo, float distance)
    {
        // Chuỗi có tầm sát với khoảng cách hiện tại thì dễ được chọn hơn: đứng xa ăn đòn lao tới, đứng gần ăn đòn sát thân
        float weight = 1f / (2f + Mathf.Max(0f, combo.range - distance)), heavy = 0f, wide = 0f;
        foreach (Step step in combo.steps)
        {
            if (step.move == Move.Slam || step.move == Move.Crash || step.move == Move.Rain || step.move == Move.Fissure) heavy++;
            if (step.move == Move.Spin || step.move == Move.Swing || step.move == Move.Swoop) wide++;
        }
        return weight * (1f + 2f * Guards * Mathf.Min(1f, heavy)) * (1f + 0.5f * Dodges * Mathf.Min(3f, wide));
    }

    // Người chơi né sớm theo thói quen thì ghì thế lấy đà lâu hơn để bắt hụt
    public float DelayChance => Mathf.Lerp(0.4f, 0.85f, Mathf.Max(Dodges, Guards));

    // Người chơi vừa ngã hoặc cạn sức thì ra đòn ngay, không cho thở
    public static bool ShouldPress(PlayerStats player, PlayerMovement legs) =>
        player.currentStamina < player.maxStamina * 0.2f || legs != null && legs.IsStunned && !legs.IsBraced;
}
