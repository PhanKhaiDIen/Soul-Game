using System.Collections.Generic;
using UnityEngine;

// Tiếng đánh, combo và kỹ năng của trùm; tiếng họng và vỏ trứng nằm ở DragonVoice. Gọi theo tên: Play("slam") tự rút một bản slam_1, slam_2... khác bản vừa phát.
// Tiếng nhỏ tự lùi khi đòn lớn nổ, và tiếng vung được canh để đỉnh gió rơi đúng lúc chạm
[RequireComponent(typeof(Monster))]
public class BossSound : MonoBehaviour
{
    public AudioClip[] clips;           // Cả thư mục Assets/Audio/BossAttack, menu Tools/Boss/Link Sounds điền vào
    [Range(0f, 1f)] public float volume = 0.9f;

    const float Lead = 0.2f;            // Đỉnh gió nằm ở giây này trong file, trùng với LEAD trong boss.py
    const int Voices = 20;

    class Voice { public AudioSource source; public string name; public float level, fade, fall, at; public bool big; }

    private readonly Dictionary<string, List<AudioClip>> bank = new Dictionary<string, List<AudioClip>>();
    private readonly Dictionary<string, AudioClip> lastClip = new Dictionary<string, AudioClip>();
    private readonly Dictionary<string, float> lastTime = new Dictionary<string, float>();
    private readonly List<Voice> voices = new List<Voice>();
    public static BossSound Current { get; private set; }
    private Monster boss;
    private float clock, duck = 1f, duckTo = 1f, duckHold;
    private float swingAt = float.MaxValue;
    private Step swing;

    void Awake()
    {
        boss = GetComponent<Monster>();
        foreach (AudioClip clip in clips)
        {
            if (clip == null) continue;
            string name = Group(clip.name);
            if (!bank.TryGetValue(name, out List<AudioClip> list)) bank[name] = list = new List<AudioClip>();
            list.Add(clip);
        }
        for (int i = 0; i < Voices; i++)
        {
            var source = new GameObject("Tiếng " + i).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false;
            voices.Add(new Voice { source = source });
        }
    }

    void OnEnable()
    {
        Current = this;
        boss.Swung += Swing;
        boss.Stepped += Tread;
        boss.Clashed += Clang;
    }

    void OnDisable()
    {
        if (Current == this) Current = null;
        boss.Swung -= Swing;
        boss.Stepped -= Tread;
        boss.Clashed -= Clang;
        swingAt = float.MaxValue;
        foreach (Voice voice in voices) if (voice.source != null) voice.source.Stop();
    }

    void Start()
    {
        // Sét, đá, gầm cùng nổ thì tổng vượt mức tối đa của loa và vỡ tiếng, nên hãm ở đầu ra
        AudioListener ear = FindFirstObjectByType<AudioListener>();
        if (ear != null && !ear.TryGetComponent(out MixLimiter _)) ear.gameObject.AddComponent<MixLimiter>();
    }

    // slam_heavy_2 -> slam_heavy
    public static string Group(string clip)
    {
        int cut = clip.LastIndexOf('_');
        return cut > 0 && cut < clip.Length - 1 && char.IsDigit(clip[cut + 1]) ? clip.Substring(0, cut) : clip;
    }

    // gap: cùng một nhóm tiếng thì phải cách nhau chừng này giây. duckOthers: các tiếng khác lùi còn bao nhiêu
    public void Play(string name, float loudness = 1f, Vector3? at = null, float pitch = 1f, float gap = 0.05f, float delay = 0f, float duckOthers = 1f)
    {
        if (!isActiveAndEnabled || !bank.TryGetValue(name, out List<AudioClip> list)) return;
        if (gap > 0f && lastTime.TryGetValue(name, out float before) && clock - before < gap) return;
        lastTime[name] = clock;

        AudioClip clip = list[Random.Range(0, list.Count)];
        if (list.Count > 1 && lastClip.TryGetValue(name, out AudioClip old) && clip == old) clip = list[(list.IndexOf(clip) + 1) % list.Count];
        lastClip[name] = clip;

        float side = 0f, near = 1f;
        Camera view = Camera.main;
        if (at.HasValue && view != null)
        {
            Vector3 to = at.Value - view.transform.position;
            side = Vector3.Dot(to.normalized, view.transform.right) * 0.6f;
            near = 1f / (1f + Mathf.Max(0f, to.magnitude - 9f) * 0.035f);       // Máy quay vốn cách trùm chừng 9 mét
        }
        Voice voice = Free();
        voice.name = name;
        voice.level = loudness * near * volume;
        voice.fade = 1f;
        voice.fall = 0f;
        voice.at = clock + delay;
        voice.big = duckOthers < 1f;
        voice.source.clip = clip;
        voice.source.panStereo = side;
        voice.source.pitch = pitch * Random.Range(0.96f, 1.04f);
        voice.source.volume = voice.level * (voice.big ? 1f : duck);
        voice.source.PlayDelayed(delay);
        if (duckOthers >= 1f) return;
        duckTo = Mathf.Min(duckTo, duckOthers);
        duckHold = Mathf.Max(duckHold, delay + Mathf.Min(0.25f * clip.length, 0.8f));
    }

    // Tắt dần một nhóm tiếng: tuyệt kỹ cần một nhịp lặng ngay trước lúc chạm
    public void Stop(string name, float seconds)
    {
        foreach (Voice voice in voices)
            if (voice.name == name) voice.fall = 1f / seconds;
    }

    // Hết chỗ thì cắt tiếng cũ nhất, giữ lại những cú lớn
    Voice Free()
    {
        Voice pick = null;
        foreach (Voice voice in voices)
        {
            if (!voice.source.isPlaying) return voice;
            if (pick == null || (voice.big ? 100f : 0f) + voice.at < (pick.big ? 100f : 0f) + pick.at) pick = voice;
        }
        return pick;
    }

    // Hai cú lao từ xa có tiếng dài hơn, đỉnh nằm muộn hơn
    public static float LeadOf(Move move) => move == Move.Dive ? 0.56f : move == Move.Swoop ? 0.61f : Lead;

    // Vừa vào thế một đòn, wait giây nữa thì chạm: hẹn giờ để đỉnh gió rơi đúng lúc đó
    void Swing(Step move, float wait)
    {
        swing = move;
        swingAt = move.damage <= 0f || move.move == Move.Rain ? float.MaxValue : Time.time + wait - LeadOf(move.move);
    }

    void Whoosh()
    {
        Vector3 at = transform.position + transform.forward * 3f + Vector3.up * 2.5f;
        float heavy = swing.Power >= 1.6f ? 1f : 0.85f;
        if (swing.move == Move.Spin) Play("swing_tail", 1f, at);
        else if (swing.move == Move.Swoop) Play("swoop");
        else if (swing.move == Move.Dive) Play("ult_meteor", 0.75f, at, 1.3f);
        else if (swing.state.StartsWith("Claw") || swing.state == "Lunge" || swing.state == "Pounce" || boss.Phase == 2 && swing.move == Move.Swing && swing.state != "Sweep") Play("swing_claw", heavy, at, swing.Power >= 1f ? 0.94f : 1.02f);
        else Play(swing.Power >= 1.6f ? "swing_giant" : "swing_heavy", 1f, at);
    }

    void Update()
    {
        if (Time.time >= swingAt)
        {
            swingAt = float.MaxValue;
            if (boss.ComboName != "") Whoosh();         // Chuỗi đòn bị cắt ngang thì không còn cú vung nào
        }

        // Giây thật, không phải giây game, vì lúc chậm hình tiếng vẫn chạy bình thường
        float dt = Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        clock += dt;
        duckHold -= dt;
        duck = Mathf.MoveTowards(duck, duckHold > 0f ? duckTo : 1f, dt * (duckHold > 0f ? 25f : 1.6f));
        if (duckHold <= 0f) duckTo = 1f;
        foreach (Voice voice in voices)
        {
            if (!voice.source.isPlaying) continue;
            voice.fade -= voice.fall * dt;
            voice.source.volume = voice.level * voice.fade * (voice.big ? 1f : duck);
            if (voice.fade <= 0f) voice.source.Stop();
        }
    }

    // ---- Các khoảnh khắc trong trận
    // Nắm đấm, bàn chân hay cả thân nện xuống sàn. power như Step.Power
    public void Slam(Vector3 at, float power) => Play(power >= 2.2f ? "slam_giant" : power >= 1.5f ? "slam_heavy" : "slam", power < 0.8f ? 0.8f : 1f, at, 1f, 0.08f, 0f, power >= 2.2f ? 0.25f : power >= 1.5f ? 0.4f : 0.65f);
    void Tread(Vector3 at, float strength) => Play(boss.Phase == 2 ? "step_claw" : "step_iron", Mathf.Clamp(0.45f + 0.45f * strength, 0.4f, 1f), at, strength > 1.2f ? 0.86f : 1f, 0.07f);
    void Clang(bool broken) => Play(broken ? "clang_break" : "clang", 1f, transform.position, 1f, 0.05f, 0f, broken ? 0.4f : 0.7f);
    // Vuốt, nắm đấm chạm vào người chơi, dù có đỡ hay không
    public void Maul(Vector3 at, float damage) => Play(damage >= 22f ? "maul_heavy" : "maul", 1f, at, 1f, 0.08f, 0f, 0.6f);
    // Sét đánh gần thì xé tai, xa thì chỉ còn tiếng rền
    public void Bolt(Vector3 at, float strength)
    {
        float far = Camera.main != null ? Vector3.Distance(Camera.main.transform.position, at) : 10f;
        Play("strike", Mathf.Clamp(0.55f + 0.4f * strength, 0.5f, 1f), at, strength > 1f ? 0.92f : 1.04f, 0.09f, Mathf.Max(0f, far - 8f) / 343f, 0.45f);
    }
}
