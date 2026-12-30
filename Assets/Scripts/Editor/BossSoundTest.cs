using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class BossSoundTest
{
    // Gọi sai tên thì trùm im lặng mà không báo lỗi, nên dò mọi tên tiếng viết trong mã
    [Test]
    public void EverySoundNameInCodeHasAFile()
    {
        var bank = new HashSet<string>(BossSoundBuilder.Paths.Select(p => BossSound.Group(Path.GetFileNameWithoutExtension(p))));
        var used = new HashSet<string>();
        foreach (string file in new[] { "BossSound", "Monster", "MonsterFx", "CosmicUltimate", "CosmicStage", "RuinColumn", "DragonVoice", "DragonRebirth" })
            foreach (Match call in Regex.Matches(File.ReadAllText("Assets/Scripts/" + file + ".cs"), @"(?:Play|Say|Stop)\(([^;]*);"))
                foreach (Match name in Regex.Matches(call.Groups[1].Value, "\"([a-z]+(?:_[a-z]+)*)\"")) used.Add(name.Groups[1].Value);
        Assert.Greater(used.Count, 25);
        CollectionAssert.IsEmpty(used.Except(bank), "gọi mà không có file");
        CollectionAssert.IsEmpty(bank.Except(used), "có file mà không ai gọi");
    }

    [Test]
    public void GroupDropsOnlyTheVariantNumber()
    {
        Assert.AreEqual("slam_heavy", BossSound.Group("slam_heavy_2"));
        Assert.AreEqual("ult_tear_a", BossSound.Group("ult_tear_a"));
        Assert.AreEqual("fissure", BossSound.Group("fissure"));
    }

    // Đỉnh gió không nằm ở đầu file: đòn nào chạm nhanh hơn thế thì tiếng vung tới muộn
    [Test]
    public void EveryStrikeLeavesTimeForItsWhoosh()
    {
        foreach (Combo combo in DragonCombos.All)
            foreach (Step step in combo.steps.Concat((combo.ends ?? new Step[0][]).SelectMany(e => e)).Where(s => s.damage > 0f))
                Assert.Greater(step.hit / 1.2f, BossSound.LeadOf(step.move), combo.name + " " + step.state);
    }

    [Test]
    public void LimiterKeepsLoudMixUnderTheCeilingAndLeavesQuietSoundAlone()
    {
        var limiter = new GameObject().AddComponent<MixLimiter>();
        try
        {
            var quiet = new float[2048];
            for (int i = 0; i < quiet.Length; i++) quiet[i] = 0.5f * Mathf.Sin(i / 2 * 0.05f);
            var kept = (float[])quiet.Clone();
            limiter.Limit(kept, 2);
            for (int i = 288; i < kept.Length; i++) Assert.AreEqual(quiet[i - 288], kept[i], 1e-4f);       // 3 phần nghìn giây ở 48 kHz, hai kênh

            for (int block = 0; block < 20; block++)
            {
                var loud = new float[2048];
                for (int i = 0; i < loud.Length; i++) loud[i] = 3f * Mathf.Sin((block * 1024 + i / 2) * 0.05f);
                limiter.Limit(loud, 2);
                Assert.LessOrEqual(loud.Max(v => Mathf.Abs(v)), 1f);
                if (block > 2) Assert.Greater(loud.Max(v => Mathf.Abs(v)), 0.8f);
            }
        }
        finally { Object.DestroyImmediate(limiter.gameObject); }
    }
}
