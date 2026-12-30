using NUnit.Framework;
using UnityEngine;

// Bảng luật khi đòn của địch chạm người chơi, với các mốc thời gian mặc định
public class PlayerDefenseTests
{
    const float Never = float.PositiveInfinity;

    [TestCase(0f, Never, false, HitResult.PerfectDodge)]
    [TestCase(0.14f, Never, false, HitResult.PerfectDodge)]
    [TestCase(0.16f, Never, false, HitResult.Dodged)]
    [TestCase(0.29f, Never, false, HitResult.Dodged)]
    [TestCase(0.31f, Never, false, HitResult.Damaged)]   // Vẫn đang lăn nhưng hết miễn đòn
    [TestCase(Never, 0f, true, HitResult.Parried)]
    [TestCase(Never, 0.19f, false, HitResult.Parried)]   // Bấm nhanh rồi thả vẫn là parry
    [TestCase(Never, 0.21f, true, HitResult.Blocked)]
    [TestCase(Never, 0.21f, false, HitResult.Damaged)]
    [TestCase(Never, Never, false, HitResult.Damaged)]
    [TestCase(0.1f, 0.1f, true, HitResult.PerfectDodge)] // Vừa bấm đỡ vừa né thì tính né
    public void Judge(float dodgeTime, float guardTime, bool guarding, HitResult expected)
    {
        GameObject player = new GameObject();
        try
        {
            Assert.AreEqual(expected, player.AddComponent<PlayerDefense>().Judge(dodgeTime, guardTime, guarding));
        }
        finally
        {
            Object.DestroyImmediate(player);
        }
    }
}
