using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

// Phát âm thanh và hiệu ứng theo sự kiện của nhân vật
public class PlayerFx : MonoBehaviour
{
    [Header("Sound")]
    public AudioSource source;
    public AudioClip[] swings;          // Mỗi đòn trong chuỗi một tiếng, đỉnh gió rơi đúng lúc chạm
    public AudioClip[] hits;
    public AudioClip heavyHit, flick;   // Nhát kết liễu chuỗi đòn, vẩy máu khỏi lưỡi kiếm
    public AudioClip[] blocks, parries;
    public AudioClip[] footsteps;
    public AudioClip[] casts, releases; // Ba chiêu và đòn kết liễu: tiếng vận lửa lúc vào thế, tiếng lúc kiếm chạm
    public AudioClip blaze;             // Lửa nổ trên người địch
    public AudioClip stab, rip;         // Đòn kết liễu: kiếm đâm ngập, kiếm giật ra
    public AudioClip dodge, jump, land, lockOn, lockOff;

    [Header("Effects")]
    public SwordTrail trail;
    public Renderer shield;
    public ParticleSystem dust;
    public ParticleSystem hit, parry, block, slam, thrust;     // Prefab trong Assets/VFX/Player, tự hủy khi tắt
    public ParticleSystem quake, sun, burst;    // Chấn địa, vầng mặt trời sau lưng, cụm lửa nổ
    public ParticleSystem bladeFire;            // Lửa cháy dọc lưỡi kiếm, gắn sẵn trên kiếm: lúc thường liu riu, vung thì bùng, vận chiêu thì phừng phừng
    public Light bladeLight;
    public float bladeGlow = 15f;
    public CombatFocus focus;
    public CinemachineImpulseSource impulse;
    public float hitStop = 0.05f;       // Giây thật, nhân với lực của đòn
    public float hitShake = 0.15f;

    private PlayerMovement movement;
    private PlayerCombat combat;
    private Animator anim;
    private int lastStep;
    private Renderer blade;
    private Color heat;                 // Độ nóng gốc của dung nham trên lưỡi kiếm
    private MaterialPropertyBlock hot;
    private (ParticleSystem, float, ParticleSystem.MinMaxCurve)[] flames;    // Mỗi lớp lửa: số hạt mỗi giây và cỡ hạt lúc cháy to nhất
    static readonly int Emission = Shader.PropertyToID("_EmissionColor");

    void Start()
    {
        movement = GetComponent<PlayerMovement>();
        anim = GetComponentInChildren<Animator>();

        movement.Dodged += () => { Play(dodge, 0.6f); Dust(8); };
        movement.Jumped += () => { Play(jump, 0.5f); Dust(4); };
        movement.Landed += () => { Play(land, 0.7f); Dust(10); };

        hot = new MaterialPropertyBlock();
        blade = trail.bladeTip.GetComponentInParent<Renderer>();
        heat = blade.sharedMaterial.GetColor(Emission);
        flames = System.Array.ConvertAll(bladeFire.GetComponentsInChildren<ParticleSystem>(), f => (f, f.emission.rateOverTime.constant, f.main.startSize));
        bladeFire.Play();

        combat = GetComponent<PlayerCombat>();
        combat.Cast += step =>
        {
            Play(casts[step - PlayerCombat.Wave], 0.9f);
            if (step == PlayerCombat.Cleave) StartCoroutine(DrawSun());
        };
        float trailLifetime = trail.lifetime;
        combat.Swung += step =>
        {
            bool cast = combat.IsCasting;
            Play(cast ? releases[step - PlayerCombat.Wave] : swings[step], cast ? 1f : 0.6f);
            float strong = Mathf.Min(Mathf.Sqrt(combat.Power), 1.6f);
            trail.lifetime = trailLifetime * strong * (cast ? 2f : 1.5f);
            trail.Burn = cast ? 1.5f : 0.75f;
            trail.Length = step == PlayerCombat.Cleave ? 3.4f : cast ? 1.5f : 1.1f;
            trail.Emitting = true;
        };
        combat.SwingEnded += () => trail.Emitting = false;
        combat.Reached += Reach;
        combat.Hit += (point, power) =>
        {
            bool skill = power >= SkillPower;
            Play(power > 2f ? heavyHit : hits[Random.Range(0, hits.Length)], 0.9f);
            if (skill) Play(blaze, 1f);
            if (combat.Prey != null) Play(rip, 1f);
            if (skill) Spawn(burst, point, trail.Sweep, Mathf.Sqrt(power / SkillPower) * 1.3f);
            Spawn(hit, point, trail.Sweep, 1.6f * Mathf.Sqrt(Mathf.Min(power, SkillPower)));
            Impact(Mathf.Min(power, 3f));
            if (combat.Prey != null) focus.Slow(0.12f, 0.35f, 0.25f);
            focus.Zoom(point, 0.18f * Mathf.Min(power, 1.5f), 0.05f);
        };

        PlayerDefense defense = GetComponent<PlayerDefense>();
        defense.Parried += toEnemy =>
        {
            Vector3 clash = Clash;
            Play(parries[Random.Range(0, parries.Length)], 1f);
            Spawn(parry, clash, toEnemy, 1f);
            Dust(12);
            impulse.GenerateImpulseWithForce(hitShake * 1.6f);
            focus.Slow(0.08f, 0.14f, 0.42f);
            focus.Zoom(clash, 1f, 0.46f);
        };
        defense.Struck += (force, blocked) =>
        {
            AudioClip[] sounds = blocked ? blocks : hits;
            Play(sounds[Random.Range(0, sounds.Length)], 1f);
            Vector3 point = blocked ? Clash : transform.position + Vector3.up * 1.2f;
            Spawn(blocked ? block : hit, point, transform.forward, (blocked ? 1.6f : 1f) * Mathf.Sqrt(force));
            Dust(Mathf.RoundToInt(6 * force));
            Impact(force * (blocked ? 1f : 2f));
            if (blocked) focus.Slow(0.1f, 0.25f, 0.12f);
            if (blocked) Invoke(nameof(Fling), FlingDelay);
            focus.Zoom(point, blocked ? 0.8f : 0.3f, blocked ? 0.65f : 0.14f);      // Đỡ xong còn hất khiên ra, giữ cận cảnh cho hết cú hất
        };
        defense.PerfectDodged += () =>
        {
            focus.Slow(0f, 0.22f, 0.5f);
            focus.Zoom(transform.position + Vector3.up * 1.1f, 0.75f, 0.5f);
        };

        GetComponent<LockOn>().LockChanged += locked => Play(locked ? lockOn : lockOff, 0.5f);
    }

    // Mỗi vòng chạy có 2 lần chạm đất, ở khoảng 10% và 60% của clip
    void Update()
    {
        // Lửa trên kiếm hắt sáng ra người và mặt đất, bập bùng như lửa thật
        float lit = combat.IsCasting ? 1f : combat.IsAttacking && trail.Emitting ? 0.7f : 0.35f;
        glow = Mathf.MoveTowards(glow, lit, (lit > glow ? 9f : 2f) * Time.deltaTime);
        float flicker = Mathf.Lerp(0.7f, 1.15f, Mathf.PerlinNoise1D(Time.time * 14f));
        bladeLight.enabled = true;
        bladeLight.intensity = bladeGlow * glow * flicker;
        hot.SetColor(Emission, heat * ((0.55f + glow) * flicker));
        blade.SetPropertyBlock(hot, 0);
        foreach (var (flame, rate, size) in flames)
        {
            var emission = flame.emission;
            emission.rateOverTime = rate * Mathf.Lerp(0.6f, 1f, glow);     // Lúc liu riu ngọn lửa nhỏ nhưng vẫn phải dày, để bọc kín lưỡi
            var main = flame.main;
            float scale = Mathf.Lerp(0.35f, 1f, glow);
            main.startSize = new ParticleSystem.MinMaxCurve(size.constantMin * scale, size.constantMax * scale);
        }

        AnimatorStateInfo state = anim.GetCurrentAnimatorStateInfo(0);
        int step = Mathf.FloorToInt((state.normalizedTime - 0.1f) * 2f);
        if (step == lastStep) return;

        lastStep = step;
        if (!state.IsName("Movement") || movement.Speed < 1.5f || movement.IsAirborne) return;

        Play(footsteps[Random.Range(0, footsteps.Length)], 0.35f);
        if (movement.Speed > movement.walkSpeed + 0.5f) Dust(2);
    }

    // Đòn địch chạm vào giữa mặt khiên
    Vector3 Clash => shield.bounds.center + transform.forward * 0.15f;

    const float FlingDelay = 0.06f;     // Từ lúc đỡ trúng đòn tới lúc hất khiên ra

    void Fling() => Play(dodge, 0.6f);

    const float FlickDelay = 0.505f;    // Từ lúc bổ xuống tới lúc đứng dậy vẩy kiếm

    void Flick()
    {
        if (anim.GetCurrentAnimatorStateInfo(0).IsName("Attack10")) Play(flick, 0.6f);   // Đã né hay nối đòn thì thôi
    }

    const float SkillPower = 2.5f;      // Từ lực này trở lên là đòn của chiêu
    float glow;

    // Vung kiếm vẽ một vòng lửa bên người, kiếm lên tới đỉnh thì vầng mặt trời bùng ra sau lưng
    IEnumerator DrawSun()
    {
        trail.lifetime = 0.5f;
        trail.Power = 1f;
        trail.Burn = 1.2f;
        trail.Length = 1.25f;
        yield return new WaitForSeconds(0.14f);
        if (!combat.IsCasting) yield break;
        trail.Emitting = true;
        for (float end = Time.time + 0.56f; Time.time < end && combat.IsCasting;) yield return null;
        if (combat.IsAttacking && !combat.IsCasting) yield break;      // Đã nối sang đòn khác, đòn đó tự lo vệt kiếm
        trail.Emitting = false;
        if (!combat.IsCasting) yield break;
        Vector3 chest = transform.position + Vector3.up * 1.35f;
        // Luôn quay mặt về máy quay và nằm phía sau người, nhìn từ đâu cũng thành vầng hào quang
        Vector3 view = Vector3.ProjectOnPlane(chest - Camera.main.transform.position, Vector3.up).normalized;
        Spawn(sun, chest + view * 0.45f, view, 1f);
        focus.Zoom(chest, 0.35f, 0.4f);
    }

    // Lửa phụt lên lần lượt dọc theo đường chém, mặt đất nứt rực theo
    IEnumerator Erupt(Vector3 from, Vector3 way)
    {
        const int Count = 5;
        float gap = combat.cleaveLength / Count;
        if (Arena.Current != null) Arena.Current.Gouge(from, from + way * combat.cleaveLength, 2.4f);
        for (int i = 0; i < Count; i++)
        {
            Vector3 at = from + way * (gap * (i + 0.5f));
            Spawn(burst, at + Vector3.up * 0.5f, Vector3.up, 0.85f + 0.16f * i);
            if (Arena.Current != null)
            {
                Arena.Current.Scar(at, 1.7f + 0.2f * i, 1.7f, 0.5f);
                Arena.Current.Throw(at, 4, 1f);
                Arena.Current.Sweep(at, 1.6f, 1.2f);
            }
            impulse.GenerateImpulseWithForce(hitShake * 1.6f);
            yield return new WaitForSeconds(0.035f);
        }
    }

    // Nhát đâm xé không khí, nhát bổ cuối chuỗi nứt mặt đất, dù có trúng địch hay không
    void Reach(int step)
    {
        if (step == PlayerCombat.Deathblow)
        {
            Stab(combat.Prey.Brow);
            return;
        }
        Vector3 tip = trail.bladeTip.position;
        if (step == PlayerCombat.Thrust) Spawn(thrust, tip - transform.forward * 0.9f, transform.forward, 1f);
        if (PlayerCombat.Lands(step)) Dust(8);
        if (step != PlayerCombat.Finisher && step != PlayerCombat.Quake && step != PlayerCombat.Cleave) return;

        if (step == PlayerCombat.Finisher) Invoke(nameof(Flick), FlickDelay);
        Vector3 above = new Vector3(tip.x, transform.position.y + 1.5f, tip.z);
        if (!Physics.Raycast(above, Vector3.down, out RaycastHit ground, 4f, ~LayerMask.GetMask("Enemy"), QueryTriggerInteraction.Ignore)) return;
        bool skill = step != PlayerCombat.Finisher;
        Spawn(slam, ground.point + ground.normal * 0.03f, transform.forward, skill ? 1f : 0.7f);
        if (step == PlayerCombat.Quake)
        {
            Spawn(quake, ground.point + ground.normal * 0.05f, transform.forward, 1f);
            if (Arena.Current != null)
            {
                Arena.Current.Scar(ground.point, combat.quakeRadius * 0.62f, 1.9f, 0.6f);
                Arena.Current.Throw(ground.point, 14, 1.2f, 2.2f);
                Arena.Current.Sweep(ground.point, combat.quakeRadius, 1.2f);
            }
        }
        if (step == PlayerCombat.Cleave) StartCoroutine(Erupt(ground.point, transform.forward));
        Play(land, 0.6f);
        impulse.GenerateImpulseWithForce(hitShake * (skill ? 5f : 3f));
        focus.Stop(skill ? 0.09f : 0.05f);
        focus.Zoom(ground.point + Vector3.up * 0.6f, 0.35f, 0.12f);
    }

    // Kiếm ngập vào trán: cả hai khựng lại rồi trôi thật chậm, máy lao sát vào
    void Stab(Vector3 point)
    {
        Play(stab, 1f);
        Spawn(thrust, point + transform.up * 0.4f - transform.forward, transform.forward, 1.6f);
        Spawn(hit, point, Vector3.up - transform.forward, 2.6f);
        Spawn(burst, point, Vector3.up - transform.forward, 0.9f);
        impulse.GenerateImpulseWithForce(hitShake * 4f);
        focus.Slow(0.14f, 0.3f, 0.5f);
        focus.Zoom(point, 0.8f, 1f);
    }

    static void Spawn(ParticleSystem prefab, Vector3 point, Vector3 direction, float scale) =>
        Instantiate(prefab, point, Quaternion.LookRotation(direction)).transform.localScale = Vector3.one * scale;

    void Impact(float power)
    {
        impulse.GenerateImpulseWithForce(hitShake * power);
        focus.Stop(hitStop * power);
    }

    void Play(AudioClip clip, float volume) => source.PlayOneShot(clip, volume);

    void Dust(int amount) => dust.Emit(new ParticleSystem.EmitParams { position = transform.position, applyShapeToPosition = true }, amount);
}
