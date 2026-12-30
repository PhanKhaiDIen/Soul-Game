using UnityEngine;

// Cột đá quanh sân. Trùm quét trúng, húc trúng hoặc sóng chấn động đủ mạnh thì vỡ thành từng khối rơi thật
public class RuinColumn : MonoBehaviour
{
    public Mesh[] wedges;               // Mỗi khoanh cột vỡ thành ba khối
    public Material rock;
    public int drums = 5;
    public float drumHeight = 0.95f;

    public bool Broken { get; private set; }

    public void Break(Vector3 from, float power)
    {
        if (Broken) return;
        Broken = true;
        BossSound.Current?.Play("column", 1f, transform.position, 1f, 0.12f);
        GetComponent<Collider>().enabled = false;
        GetComponent<Renderer>().enabled = false;
        Vector3 away = Vector3.ProjectOnPlane(transform.position - from, Vector3.up).normalized;
        for (int i = 0; i < drums; i++)
            for (int k = 0; k < wedges.Length; k++)
            {
                var piece = new GameObject("Khối đá") { layer = Arena.Loose };
                piece.transform.SetParent(transform, false);
                piece.transform.localPosition = Vector3.up * (drumHeight * i);
                piece.transform.localRotation = Turn(i);
                piece.AddComponent<MeshFilter>().sharedMesh = wedges[k];
                piece.AddComponent<MeshRenderer>().sharedMaterial = rock;
                var box = piece.AddComponent<BoxCollider>();
                box.size *= 0.8f;
                var body = piece.AddComponent<Rigidbody>();
                body.mass = 60f;
                body.maxDepenetrationVelocity = 3f;     // Các khối nằm sát nhau, không cho nổ bung vì chen chúc
                // Chỗ bị đánh văng mạnh nhất, phần trên mất chân thì đổ theo
                float hit = Mathf.Exp(-Mathf.Abs(drumHeight * (i + 0.5f) - 2.2f) * 0.55f) * power;
                Vector3 side = piece.transform.TransformDirection(box.center).normalized;
                body.linearVelocity = away * (2f + 6.5f * hit * Random.Range(0.6f, 1.2f)) + side * (1.6f * hit) + Vector3.up * (2.6f * hit * Random.value);
                body.angularVelocity = Vector3.Cross(Vector3.up, away) * Random.Range(0.5f, 2.5f) + Random.insideUnitSphere * (2.4f * hit);
                if (Arena.Current != null) Arena.Current.Free(box);
            }
        if (Arena.Current == null) return;
        for (int i = 0; i < 9; i++)
            Arena.Current.Puff(transform.position + Vector3.up * Random.Range(0.3f, drums * drumHeight) + Random.insideUnitSphere * 0.6f,
                away * Random.Range(0.5f, 4f) + Random.insideUnitSphere, Random.Range(1.8f, 3.2f), Random.Range(1.4f, 2.6f), 0.6f);
        Arena.Current.Throw(transform.position + Vector3.up * 1.8f, 5, power, 0.8f);
    }

    // Mỗi khoanh cột xoay một góc riêng, để mạch vỡ không thẳng hàng
    public static Quaternion Turn(int drum) => Quaternion.Euler(0f, drum * 47f, 0f);
}
