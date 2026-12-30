using UnityEngine;

// Bóng mờ khi né hoàn hảo: chụp tư thế lúc bắt đầu né, chỉ vẽ ra khi né đúng nhịp
public class AfterImage : MonoBehaviour
{
    public Material material;
    public Color color = new Color(1f, 0.85f, 0.55f, 0.7f);
    public float lifetime = 0.8f;       // Thời gian bóng mờ dần rồi biến mất

    private Renderer[] renderers;
    private Mesh[] meshes;
    private Matrix4x4[] poses;
    private MaterialPropertyBlock props;
    private float remaining;

    void Start()
    {
        renderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(),
            r => r.enabled && (r is SkinnedMeshRenderer || r is MeshRenderer));     // Bỏ qua bụi và tia lửa
        meshes = System.Array.ConvertAll(renderers,
            r => r is SkinnedMeshRenderer ? new Mesh() : r.GetComponent<MeshFilter>().sharedMesh);
        poses = new Matrix4x4[renderers.Length];
        props = new MaterialPropertyBlock();
    }

    void OnDestroy()
    {
        for (int i = 0; i < meshes.Length; i++)
        {
            if (renderers[i] is SkinnedMeshRenderer) Destroy(meshes[i]);
        }
    }

    public void Capture()
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] is SkinnedMeshRenderer skin) skin.BakeMesh(meshes[i], true);
            poses[i] = renderers[i].transform.localToWorldMatrix;
        }
    }

    public void Show()
    {
        remaining = lifetime;
    }

    void Update()
    {
        if (remaining <= 0f) return;
        remaining -= Time.deltaTime;

        Color faded = color;
        faded.a *= Mathf.Clamp01(remaining / lifetime);
        props.SetColor("_BaseColor", faded);

        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] originals = renderers[i].sharedMaterials;
            for (int part = 0; part < meshes[i].subMeshCount; part++)
            {
                props.SetTexture("_BaseMap", originals[part].mainTexture);
                Graphics.RenderMesh(new RenderParams(material) { matProps = props }, meshes[i], part, poses[i]);
            }
        }
    }
}
