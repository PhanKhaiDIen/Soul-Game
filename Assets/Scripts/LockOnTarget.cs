using System.Collections.Generic;
using UnityEngine;

// Gắn vào kẻ địch để người chơi khóa mục tiêu được
public class LockOnTarget : MonoBehaviour
{
    public static readonly List<LockOnTarget> All = new List<LockOnTarget>();

    public float height = 1.2f;         // Độ cao của chấm khóa, tính từ chân

    public Vector3 Point => transform.position + Vector3.up * height;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);
}
