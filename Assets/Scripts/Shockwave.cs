using UnityEngine;

// Sóng chấn động chạy trên mặt sàn
public class Shockwave : MonoBehaviour
{
    public float speed = 14f;

    private Monster boss;
    private PlayerStats player;
    private PlayerMovement movement;
    private float radius, damage, front, owed;
    private bool passed;

    public void Init(Monster owner, PlayerStats target, float range, float amount)
    {
        boss = owner;
        player = target;
        movement = target.GetComponent<PlayerMovement>();
        radius = range;
        damage = amount;
        // Vừa lộn né đúng cú giáng mà sóng tới khi chưa lộn xong thì không cách nào nhảy kịp, nên coi như đã qua. Sóng tuyệt kỹ thì không tha
        passed = range < 18f && movement != null && movement.IsDodging && Vector3.Distance(transform.position, target.transform.position) < speed * movement.dodgeDuration;
        if (damage > 0f || Arena.Current == null) return;
        // Không gây sát thương là báo trước chỗ đáp: luồng gió ép bụi dạt ra khỏi vùng nguy hiểm
        Arena.Current.Blow(transform.position, range * 0.85f, 1.6f, Mathf.RoundToInt(range * 4f), 0.34f);
    }

    void Update()
    {
        float before = front;
        front = Mathf.Min(front + speed * Time.deltaTime, radius);
        if (Arena.Current != null && damage > 0f)
        {
            // Sóng của tuyệt kỹ xô đổ cả cột, và chấn động trong đất chạy trước bức tường bụi nên tới được cột ở mép sân
            bool huge = radius >= 18f;
            float ahead = huge ? 1.7f : 1f;
            Arena.Current.Ripple(transform.position, before * ahead, front * ahead, huge ? 1.3f : 0.75f);
            Roll(front - before);
        }
        if (!passed && damage > 0f && boss != null && player != null)
        {
            Vector3 offset = boss.PlayerPoint - transform.position;
            offset.y = 0f;
            if (offset.magnitude <= front)
            {
                // Nhảy qua mép sóng thì tiếp đất vẫn an toàn.
                passed = true;
                if (movement == null || !movement.IsAirborne) boss.HitPlayer(damage, transform.position, false);
            }
        }
        if (front >= radius) Destroy(gameObject);
    }

    // Bức tường bụi lăn sát đất, sỏi bị hất lên ngay mép sóng. Càng xa càng thưa và thấp
    void Roll(float step)
    {
        float left = 1f - front / (radius * 1.25f);
        owed += step * front * 2.1f;
        for (; owed >= 1f; owed--)
        {
            float turn = Random.value * Mathf.PI * 2f;
            Vector3 way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)), at = transform.position + way * (front + Random.Range(-0.5f, 0.2f));
            Arena.Current.Puff(at + Vector3.up * 0.55f, way * (speed * 0.42f) + Vector3.up * Random.Range(0.3f, 1.4f), Random.Range(1.5f, 2.5f) * (0.6f + 0.6f * left), Random.Range(0.8f, 1.5f), 0.55f * (0.35f + 0.65f * left));
            if (Random.value < 0.8f) Arena.Current.Grit(at + Vector3.up * 0.1f, way * Random.Range(2f, 6f) + Vector3.up * Random.Range(2.5f, 6f) * (0.5f + 0.5f * left), Random.Range(0.05f, 0.15f));
        }
    }
}
