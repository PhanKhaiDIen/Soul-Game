using UnityEngine;

// Chưởng của trùm: bay theo người chơi một chút, nổ khi chạm người hoặc chạm đất
public class DragonBlast : MonoBehaviour
{
    public float speed = 21f;
    public float homing = 30f;              // Độ mỗi giây chưởng bẻ theo người chơi
    public float burstRadius = 2f;
    public ParticleSystem fire, heavyFire;

    private Monster boss;
    private PlayerStats player;
    private float damage, ground, age, radius;
    private bool canGuard;
    private ParticleSystem wake;
    private MonsterFx sparkle;
    private float spark;

    // big: bán kính nổ của chưởng lớn, 0 là chưởng thường
    public void Init(Monster owner, PlayerStats target, float amount, float big, float groundHeight)
    {
        boss = owner;
        player = target;
        damage = amount;
        ground = groundHeight;
        canGuard = big <= 0f;
        radius = canGuard ? burstRadius : big;
        if (!canGuard) speed *= 0.75f;
        transform.rotation = Quaternion.LookRotation(Chest - transform.position);
        var effect = canGuard ? fire : heavyFire;
        if (effect != null) wake = Instantiate(effect, transform.position, Quaternion.identity);
        if (boss != null) sparkle = boss.GetComponent<MonsterFx>();
        var glow = GetComponentInChildren<Light>();
        if (glow != null && boss != null)
            glow.color = boss.Phase == 2 ? new Color(0.46f, 0.69f, 1f) : new Color(1f, 0.5f, 0.2f);
    }

    Vector3 Chest => player.transform.position + Vector3.up;

    void Update()
    {
        if (boss == null || player == null) { Destroy(gameObject); return; }

        age += Time.deltaTime;
        Vector3 toPlayer = Chest - transform.position;
        // Bay qua người chơi rồi thì không quay đầu lại
        if (Vector3.Dot(transform.forward, toPlayer) > 0f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toPlayer), homing * Time.deltaTime);
        transform.position += transform.forward * speed * Time.deltaTime;

        if (wake != null) wake.transform.SetPositionAndRotation(transform.position, transform.rotation);
        if (sparkle != null) sparkle.Crackle(transform.position, canGuard ? 0.85f : 1.6f);
        // Bay sát sàn thì cuốn bụi lên hai bên
        spark -= Time.deltaTime;
        if (spark < 0f && Arena.Current != null && transform.position.y - ground < 3f)
        {
            spark = 0.05f;
            Vector3 aside = transform.right * (Random.value < 0.5f ? -1f : 1f);
            Arena.Current.Puff(new Vector3(transform.position.x, ground + 0.4f, transform.position.z) + aside * 0.6f, aside * 3f + transform.forward * 3f + Vector3.up, Random.Range(1f, 1.8f), 0.9f, 0.4f);
        }
        // Cột đá chắn được chưởng, nhưng chỉ được một lần
        if (Physics.CheckSphere(transform.position, 0.6f, 1, QueryTriggerInteraction.Ignore))
            foreach (Collider wall in Physics.OverlapSphere(transform.position, 0.6f, 1, QueryTriggerInteraction.Ignore))
                if (wall.TryGetComponent(out RuinColumn column))
                {
                    column.Break(transform.position - transform.forward, 1.5f);
                    Burst();
                    return;
                }

        if (toPlayer.magnitude <= 1.2f || transform.position.y <= ground + 0.2f) Burst();
        else if (age > 4f) Destroy(gameObject);
    }

    void Burst()
    {
        Vector3 point = new Vector3(transform.position.x, ground, transform.position.z);
        Vector3 offset = boss.PlayerPoint - point;
        offset.y = 0f;
        boss.Wave(point, radius, 0f);
        if (boss.TryGetComponent(out MonsterFx fx)) fx.Explode(point, canGuard ? 0.5f : 1.3f);
        if (!canGuard) boss.Shake(point, 1f);
        if (offset.magnitude <= radius) boss.HitPlayer(damage, transform.position, canGuard);
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (wake != null) wake.Stop(true);      // Đuôi khói còn lại tự tan
    }
}
