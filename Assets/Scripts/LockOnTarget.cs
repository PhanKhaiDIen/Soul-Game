using System.Collections.Generic;
using UnityEngine;

// Gắn vào kẻ địch để người chơi khóa mục tiêu được
public class LockOnTarget : MonoBehaviour
{
    public static readonly List<LockOnTarget> All = new List<LockOnTarget>();

    public float height = 1.2f;         // Độ cao của chấm khóa, tính từ chân
    public float cameraDistance;        // Camera lùi ra xa bao nhiêu khi khóa, để 0 thì giữ nguyên
    [System.NonSerialized] public float lift;      // 1: đang bay rất cao, camera hạ xuống sát đất mà ngước lên, và không tự bỏ khoá vì xa
    [System.NonSerialized] public float liftPitch = 8f;     // Lúc lift bằng 1 thì camera nhìn xuống bao nhiêu độ, lớn hơn thì thấy rõ mặt sàn
    public Transform cameraPoint;       // Điểm camera nhìn vào, để trống thì nhìn vào chân

    public Vector3 Point => transform.position + Vector3.up * height;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);
}
