using UnityEngine;

public enum CosmicQuality { Auto, High, Medium, Low }

// Mọi con số chỉnh được của tuyệt kỹ Thiên Long Diệt Thế, sửa ở đây là đủ, không phải đụng tới code
[CreateAssetMenu(menuName = "Soul/Cosmic Profile")]
public class CosmicProfile : ScriptableObject
{
    [Header("Look")]
    public CosmicQuality quality;                       // Auto: bắt đầu ở mức cao, máy đuối thì tự hạ
    [Range(0.5f, 1.4f)] public float ruptureSize = 1f;
    [Range(0f, 2f)] public float lightning = 1f;
    [Range(0.3f, 2f)] public float cosmos = 1f;         // Độ sáng của vũ trụ
    [Range(0f, 1.5f)] public float debris = 1f;
    [Range(0f, 2f)] public float shake = 1f;
    [Range(10f, 20f)] public float duration = 15f;
    [Range(0f, 0.8f)] public float residue = 0.34f;     // Vết rách còn hở bao nhiêu sau tuyệt kỹ

    [Header("Fight")]
    public float hoverHeight = 25f;
    public float hoverDistance = 27f;                   // Cách người chơi bao xa lúc treo giữa trời
    public float impactRadius = 6f;
    public float impactDamage = 45f;
    public float waveDamage = 15f;
    public float strikeDamage = 18f;
}
