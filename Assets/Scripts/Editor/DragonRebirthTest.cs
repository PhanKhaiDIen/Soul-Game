using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class DragonRebirthTest
{
    [Test]
    public void CracksOnlySpreadAndCoverTheWholeShellBeforeItBursts()
    {
        float last = 0f;
        for (float t = 0f; t < DragonRebirth.Burst; t += 0.02f)
        {
            float now = DragonRebirth.Cracked(t);
            Assert.GreaterOrEqual(now, last - 0.0001f, "vết nứt tự lành");
            last = now;
        }
        Assert.AreEqual(0f, DragonRebirth.Cracked(DragonRebirth.Beats[0] - 0.1f), 0.001f);
        Assert.Greater(last, 1.35f, "nổ mà vỏ chưa nứt hết");
        for (int i = 1; i < DragonRebirth.Beats.Length - 1; i++)
            Assert.Less(DragonRebirth.Beats[i + 1] - DragonRebirth.Beats[i], DragonRebirth.Beats[i] - DragonRebirth.Beats[i - 1] + 0.001f, "nhịp tim phải dồn dần");
    }

    [Test]
    public void FlightIsUnbrokenAndEndsOnTheFloor()
    {
        Assert.AreEqual(0f, DragonRebirth.Up(DragonRebirth.Burst));
        Assert.Greater(DragonRebirth.Up(DragonRebirth.Open), DragonRebirth.Height * 0.95f, "xoè cánh khi chưa lên tới đỉnh");
        Assert.AreEqual(0f, DragonRebirth.Up(DragonRebirth.Land), 0.01f);
        Assert.AreEqual(1f, DragonRebirth.Grown(DragonRebirth.Burst), 0.001f);
        Assert.AreEqual(1f, DragonRebirth.Grown(DragonRebirth.Land), 0.03f, "chạm đất mà thân chưa về đúng cỡ");
        for (float t = DragonRebirth.Burst; t < DragonRebirth.Land; t += 0.01f)
        {
            Assert.Less(Mathf.Abs(DragonRebirth.Up(t + 0.01f) - DragonRebirth.Up(t)), 0.65f, "nhảy cóc lúc " + t);
            Assert.GreaterOrEqual(DragonRebirth.Up(t), -0.01f);
        }
    }

    [Test]
    public void ClipsShellAndSoundsAreWired()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath("Assets/Boss/Dragon.moves").OfType<AnimationClip>().ToDictionary(c => c.name);
        Assert.GreaterOrEqual(clips["Cocoon"].length, DragonRebirth.Burst);
        Assert.GreaterOrEqual(clips["Rebirth"].length, DragonRebirth.End - DragonRebirth.Burst);
        var boss = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Boss" }).Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)))
            .Select(g => g.GetComponent<Monster>()).Concat(Object.FindObjectsByType<Monster>(FindObjectsInactive.Include, FindObjectsSortMode.None)).Where(m => m != null && m.feralBody != null).ToArray();
        foreach (Monster one in boss)
        {
            foreach (Component part in new Component[] { one.GetComponent<DragonRebirth>(), one.GetComponent<DragonVoice>() })
            {
                Assert.IsNotNull(part, one.name);
                foreach (var field in part.GetType().GetFields().Where(f => !f.IsStatic))
                {
                    object value = field.GetValue(part);
                    if (value is AudioClip[] many) Assert.IsTrue(many.Length > 0 && many.All(c => c != null), field.Name);
                    else if (field.FieldType.IsValueType) continue;
                    else Assert.IsTrue(value is Object && (Object)value != null, field.Name + " chưa gắn");
                }
            }
        }
        var shell = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Boss/shell.asset");
        Assert.IsTrue(shell.isReadable, "vỏ phải đọc được để tính tâm mảnh");
        Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Boss/body1.asset").bindposes.Length, shell.bindposes.Length);
    }

    // Mỗi đỉnh phải biết tâm của đúng mảnh mình, sai thì mảnh vỏ bị xé dài ra lúc bay
    [Test]
    public void EveryPlateKnowsItsOwnMiddle()
    {
        var mesh = new Mesh { vertices = new[] { Vector3.zero, Vector3.right * 2f, Vector3.up * 5f, new Vector3(4f, 5f, 0f) } };
        mesh.SetUVs(1, new[] { new Vector4(0, 0, 0, 0), new Vector4(0, 0, 0, 0), new Vector4(1, 0, 0, 0), new Vector4(1, 0, 0, 0) });
        try
        {
            DragonRebirth.Centers(mesh, Matrix4x4.Translate(Vector3.forward));
            var center = new System.Collections.Generic.List<Vector4>();
            mesh.GetUVs(2, center);
            Assert.AreEqual(new Vector4(1f, 0f, 1f, 1f), center[1]);
            Assert.AreEqual(new Vector4(2f, 5f, 1f, 2f), center[2]);
        }
        finally { Object.DestroyImmediate(mesh); }
    }
}
