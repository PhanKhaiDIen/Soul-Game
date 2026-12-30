using System.Collections.Generic;
using UnityEngine;

// Tiếng họng và vỏ trứng của trùm: gầm, gằn trước đòn, thở, tim đập, vỏ nứt. Tiếng đánh nằm ở BossSound, hình ở MonsterFx.
// Tiếng được làm bằng rong-than\cong-cu\am-thanh
[RequireComponent(typeof(Monster))]
public class DragonVoice : MonoBehaviour
{
    [Header("Throat")]
    public AudioClip wake;                  // Gầm mở trận
    public AudioClip rage, reborn, muffled, pain, death;
    public AudioClip[] growls, snarls;      // Gằn trước đòn: chiến tướng, dã thú
    public AudioClip[] breaths;

    [Header("Shell")]
    public AudioClip[] cracks;              // Nhẹ tới nặng
    public AudioClip heart, shatter;

    [Range(0f, 1f)] public float level = 0.55f;     // Gầm, nện, vỏ vỡ có lúc chồng lên nhau, để to hơn nữa thì loa bị vỡ tiếng

    // Công cụ quay video ghi lại để ghép tiếng vào đúng khung hình
    public event System.Action<AudioClip, float, float> Played;

    private readonly Dictionary<AudioClip[], int> last = new Dictionary<AudioClip[], int>();
    private Monster boss;
    private AudioSource throat;             // Họng chỉ có một: tiếng mới cắt tiếng cũ. Tiếng va chạm thì chồng lên nhau được
    private readonly AudioSource[] body = new AudioSource[8];       // Mỗi tiếng một cao độ riêng nên không dùng chung một nguồn được
    private int turn;
    private float nextBreath, nextFlap, hush;

    void Awake()
    {
        boss = GetComponent<Monster>();
        throat = Source(0.35f);
        for (int i = 0; i < body.Length; i++) body[i] = Source(0.55f);
    }

    AudioSource Source(float space)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = space;
        source.minDistance = 14f;           // Tiếng con vật tám mét, đứng cách chục mét vẫn to nguyên
        source.maxDistance = 90f;
        source.dopplerLevel = 0f;
        source.priority = 20;
        return source;
    }

    void OnEnable()
    {
        boss.Awoke += Wake;
        boss.Swung += Swing;
        boss.Clashed += Clang;
        boss.Died += Die;
        boss.Staggered += Hurt;
    }

    void OnDisable()
    {
        boss.Awoke -= Wake;
        boss.Swung -= Swing;
        boss.Clashed -= Clang;
        boss.Died -= Die;
        boss.Staggered -= Hurt;
    }

    // Lấy một tiếng khác tiếng vừa phát, cùng một đòn lặp lại vẫn không nghe như băng ghi
    AudioClip Any(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;
        last.TryGetValue(clips, out int old);
        int pick = clips.Length == 1 ? 0 : (old + Random.Range(1, clips.Length)) % clips.Length;
        last[clips] = pick;
        return clips[pick];
    }

    // Tiếng va chạm
    public void Hit(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null) return;
        volume *= level;
        AudioSource free = System.Array.Find(body, s => !s.isPlaying) ?? body[turn = (turn + 1) % body.Length];
        free.clip = clip;
        free.pitch = pitch;
        free.volume = volume;
        free.Play();
        Played?.Invoke(clip, volume, pitch);
    }

    // Tiếng từ họng. Đang gầm lớn thì tiếng gằn nhỏ không chen vào
    public void Say(AudioClip clip, float volume = 1f, float pitch = 1f, bool grand = false)
    {
        if (clip == null || !grand && Time.time < hush) return;
        volume *= level;
        throat.Stop();
        if (!grand) volume *= 0.62f;            // Gằn chỉ để báo trước, cú đánh sau đó mới là thứ nặng nhất
        throat.pitch = pitch;
        throat.PlayOneShot(clip, volume);
        if (grand) hush = Time.time + clip.length / pitch * 0.6f;
        nextBreath = Time.time + clip.length / pitch + Random.Range(1.5f, 3.5f);
        Played?.Invoke(clip, volume, pitch);
    }

    void Wake() => Say(wake, 1f, 1f, true);

    void Hurt() => Say(pain, 1f, Random.Range(0.92f, 1.02f), true);

    void Die() => Say(death, 1f, 1f, true);

    // Gằn lúc lấy đà để người chơi nghe mà đoán
    void Swing(Step move, float wait)
    {
        float power = move.Power;
        if (move.move == Move.Roar || move.move == Move.Rain)
        {
            Say(rage, 1f, boss.Phase == 1 ? 0.92f : 1.1f, true);
            return;
        }
        if (Random.value < 0.35f + 0.4f * power) Say(Any(boss.Phase == 1 ? growls : snarls), 0.7f + 0.15f * power, Random.Range(0.92f, 1.08f));
    }

    void Clang(bool broken)
    {
        if (broken) Say(pain, 0.9f, 1.1f);
    }

    public void Flap(float volume = 0.8f) => BossSound.Current?.Play("flap", volume, transform.position);

    void Update()
    {
        if (boss.IsInvulnerable) return;
        if (boss.IsLeaping && boss.Phase == 2 && Time.time >= nextFlap)
        {
            nextFlap = Time.time + 0.9f;
            Flap(0.55f);
        }
        // Đang rình thì thở khò khè, nghe được nó ở đâu cả khi không nhìn
        if (Time.time < nextBreath || !boss.IsAwake || boss.ComboName != "") return;
        Say(Any(breaths), 0.9f, boss.Phase == 1 ? 0.9f : 1.12f);
    }
}
