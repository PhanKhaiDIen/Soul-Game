using System;
using UnityEngine;

// Bảng động tác của người chơi, sinh ra khi nhập Assets/Player/Player.hmoves
public class PlayerMoveSet : ScriptableObject
{
    [Serializable]
    public class Move
    {
        public string name;
        public float length;
        public float hit;               // Lúc lưỡi kiếm nhanh nhất
        public float next;              // Từ đây được nối đòn hoặc né
        public float end;               // Hết đòn, trở lại di chuyển
        public float from, to;          // Khoảng lưỡi kiếm đang vung, để vẽ vệt chém
        public float power;             // Nhân vào sát thương, độ khựng hình, rung camera và tia lửa
        public float reach;             // Tâm vùng trúng đòn cách người bao xa
        public AnimationCurve x, z;     // Quãng đường người phải đi để chân bám đúng mặt đất

        public Vector3 Travel(float time) => new Vector3(x.Evaluate(time), 0f, z.Evaluate(time));
    }

    public Move[] moves;

    public Move Find(string move) => Array.Find(moves, m => m.name == move);
}
