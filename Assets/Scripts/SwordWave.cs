using UnityEngine;

// Kiếm khí lửa: bay thẳng, sượt sàn, trúng địch thì nổ, chẻ đôi cột đá trên đường đi
public class SwordWave : MonoBehaviour
{
    public float speed = 26f;
    public float life = 1f;
    public float halfWidth = 1.5f;
    public float thickness = 0.7f;

    private PlayerCombat owner;
    private float power, age;

    public void Launch(PlayerCombat from, float strength)
    {
        owner = from;
        power = strength;
        Touch(0f);          // Địch đứng sát mũi kiếm thì trúng ngay
    }

    void Update()
    {
        age += Time.deltaTime;
        float step = speed * Time.deltaTime;
        transform.position += transform.forward * step;
        if (owner != null && age < life) Touch(step);       // Hết tầm thì lửa trôi thêm chút rồi tàn, thân tự hủy theo hạt
    }

    // step: quãng vừa bay, quét cả đoạn đó để máy yếu cũng không xuyên qua địch
    void Touch(float step)
    {
        Vector3 at = transform.position - transform.forward * (step * 0.5f);
        Collider[] near = Physics.OverlapBox(at, new Vector3(halfWidth, thickness, thickness + step * 0.5f), transform.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        foreach (Collider other in near)
            if (other.TryGetComponent(out RuinColumn column)) column.Break(transform.position - transform.forward, 1f);
        Collider[] foes = System.Array.FindAll(near, c => (LayerMask.GetMask("Enemy") & 1 << c.gameObject.layer) != 0);
        if (foes.Length == 0) return;
        owner.Strike(foes, transform.position, power);
        Destroy(gameObject);
    }
}
