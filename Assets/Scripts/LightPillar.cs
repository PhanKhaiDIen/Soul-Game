using UnityEngine;

// Chỗ sắp phụt lên: khe nứt đỏ rực dần để báo trước, rồi đất đá và lửa phụt lên, hoặc sét trời đánh xuống
public class LightPillar : MonoBehaviour
{
    public ParticleSystem telegraph, firePillar, fissureBurst;
    internal Vector3 run;
    public float radius = 1.6f;
    public float height = 18f;          // Từ 10 trở lên là sét trời
    public float warning = 0.9f;        // Vòng sáng báo trước bao nhiêu giây

    private Monster boss;
    private PlayerStats player;
    private ParticleSystem steam;
    private float damage, age, crackle;
    private bool fired;

    public void Init(Monster owner, PlayerStats target, float amount)
    {
        boss = owner;
        player = target;
        damage = amount;
        // Vùng nứt nóng dần đúng bằng vùng trúng đòn. Vết chạy theo hàng thì chỉ vừa kịp nứt
        if (Arena.Current != null) Arena.Current.Scar(transform.position, radius * (run != Vector3.zero ? 1.7f : 1.25f), 1.25f, 0.25f, warning * 0.95f, warning + 4f);
        if (telegraph == null || warning < 0.5f) return;
        steam = Instantiate(telegraph, transform.position + Vector3.up * 0.065f, Quaternion.identity);
        steam.transform.localScale = Vector3.one * radius;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age < warning)
        {
            if (run == Vector3.zero && height >= 10f && age >= crackle && boss != null && boss.TryGetComponent(out MonsterFx sparks))
            {
                crackle = age + 0.05f;
                sparks.Gather(transform.position, radius, age / warning);
            }
            return;
        }
        if (!fired)
        {
            fired = true;
            if (steam != null) steam.Stop(true);
            var eruption = run != Vector3.zero ? fissureBurst : firePillar;
            if (eruption != null)
                Instantiate(eruption, transform.position, Quaternion.identity).transform.localScale = Vector3.one * (run != Vector3.zero ? 1f : Mathf.Min(radius / 1.4f, 1.6f));
            bool sky = run == Vector3.zero && height >= 10f;
            if (Arena.Current != null)
            {
                Arena.Current.Throw(transform.position, run != Vector3.zero ? 1 : sky ? 4 : 2, sky ? 0.75f + 0.1f * radius : 0.8f, 0.5f);
                Arena.Current.Ripple(transform.position, 0f, radius * (sky ? 2.4f : 1.8f), sky ? 1.1f : 0.9f);
                if (sky) Arena.Current.Scar(transform.position, radius * 1.9f, 1.5f, 0.55f, 0.07f, 3.5f);
            }
            if (sky && boss != null && boss.TryGetComponent(out MonsterFx fx))
            {
                fx.Lightning(transform.position, 0.45f + 0.18f * radius);
                if (radius > 3.5f) fx.Explode(transform.position, 1.15f);       // Tia khổng lồ kết thúc chiêu gọi sét
                // Sét đánh sát bên thì khung hình lắc nhẹ, càng xa càng êm
                if (player != null) fx.Quake((0.55f + 0.2f * radius) * Mathf.Clamp01(1f - Vector3.Distance(player.transform.position, transform.position) / 14f), 0.45f);
            }
            if (boss != null && player != null)
            {
                Vector3 offset = boss.PlayerPoint - transform.position;
                offset.y = 0f;
                if (offset.magnitude <= radius) boss.HitPlayer(damage, transform.position, false);
            }
        }
        Destroy(gameObject);
    }
}
