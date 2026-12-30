using UnityEngine;

// Phần chuyển động thêm lên trên clip: đuôi trễ khi xoay người, cánh mọc ra và vỗ khi bay. Gắn vào từng thân của trùm
public class DragonParts : MonoBehaviour
{
    [Header("Tail")]
    public Transform[] tail;
    public float drag = 0.02f;          // Độ trễ của mỗi đốt đuôi khi trùm xoay người

    [Header("Claws")]
    public TrailRenderer[] slashes;     // Đánh dấu đầu vuốt và chóp đuôi. Hình vệt do ClawTrail vẽ

    [Header("Wings")]
    public Transform[] leftWing;
    public Transform[] rightWing;
    public float growTime = 1.1f;
    public float flapSpeed = 1.1f;      // Số nhịp vỗ mỗi giây khi đang bay
    public float flapAngle = 22f;

    [Header("Feral")]
    public Transform[] spine;
    public float hunch;                 // Góc gập lưng khi rình mồi ở giai đoạn hai

    [Header("Weight")]
    public float swayStiffness = 55f;   // Thân trên trễ theo quán tính rồi đung đưa về, như lò xo
    public float swayDamping = 8f;
    public float maxLook = 55f;         // Đầu ngoái theo người chơi tối đa bao nhiêu độ

    private float yaw, turn, age, leap, stoop, tuck, look, nod, lookSpeed, nodSpeed;
    private Vector2 sway, swaySpeed;
    private Vector3 place, speed;
    private Transform[] back, neck, arms;
    private readonly Vector2[] swing = new Vector2[2], swingSpeed = new Vector2[2];
    private Vector3 pull;
    private float heft;
    private readonly Transform[] feet = new Transform[4];       // Hai chân, rồi hai bàn tay: giai đoạn hai đi bằng bốn chi
    private readonly bool[] raised = new bool[4];
    private readonly float[] lastHeight = new float[4];
    private Monster boss;
    private MonsterFx fx;
    private ClawTrail trails;
    private Transform[] pivots;                     // Vuốt xoay quanh vai, đuôi quanh hông: dùng để uốn vệt vuốt theo cung tròn
    private Vector3[] lastTip, lastPivot, lastStep, firstLow, lastLow;
    private bool[] low;
    private bool[] struck;
    private Transform[] marks;
    private Transform left, right;
    private ParticleSystem leftCharge, rightCharge;
    private readonly System.Collections.Generic.List<ParticleSystem> fires = new System.Collections.Generic.List<ParticleSystem>();

    // Chỗ chạm đất của cú nện: bàn chân giậm, cả hai nắm tay hoặc nắm tay thấp hơn
    internal Vector3? Contact(string state)
    {
        if (state == "StompL" || state == "StompR") return feet[state == "StompL" ? 0 : 1].position;
        if (left == null || right == null) return null;
        if (state == "Smash" || state == "Crash" || state == "Pounce" || state == "Ground") return (left.position + right.position) * 0.5f;
        return left.position.y < right.position.y ? left.position : right.position;
    }

    void Awake()
    {
        boss = GetComponentInParent<Monster>();
        foreach (Transform bone in GetComponentsInChildren<Transform>(true))
        {
            if (bone.name == "LeftHand") left = bone;
            if (bone.name == "RightHand") right = bone;
            if (bone.name == "LeftMiddle3") feet[2] = bone;
            if (bone.name == "RightMiddle3") feet[3] = bone;
            if (bone.name == "LeftFoot") feet[0] = bone;
            if (bone.name == "RightFoot") feet[1] = bone;
        }
        // Điểm vẽ vệt: đầu sáu vuốt, chóp đuôi, và hai chóp cánh lúc lướt
        var all = new System.Collections.Generic.List<Transform>(System.Array.ConvertAll(slashes, s => s.transform));
        var roots = new System.Collections.Generic.List<Transform>(System.Array.ConvertAll(slashes, s => System.Array.Find(GetComponentsInChildren<Transform>(true),
            b => b.name == (s.transform.IsChildOf(left) ? "LeftUpperArm" : s.transform.IsChildOf(right) ? "RightUpperArm" : "Hips"))));
        foreach (Transform[] wing in new[] { leftWing, rightWing })
        {
            if (wing.Length == 0) continue;
            Transform far = wing[0];
            foreach (Transform bone in wing) if ((bone.position - wing[0].position).sqrMagnitude > (far.position - wing[0].position).sqrMagnitude) far = bone;
            all.Add(far);
            roots.Add(wing[0]);
        }
        marks = all.ToArray();
        pivots = roots.ToArray();
        lastTip = new Vector3[marks.Length];
        lastPivot = new Vector3[marks.Length];
        lastStep = new Vector3[marks.Length];
        firstLow = new Vector3[marks.Length];
        lastLow = new Vector3[marks.Length];
        struck = new bool[marks.Length];
        low = new bool[marks.Length];
        back = Bones("Spine1", "Spine2", "Spine3");
        neck = Bones("Neck1", "Neck2", "Head");
        arms = Bones("LeftUpperArm", "LeftLowerArm", "LeftHand", "RightUpperArm", "RightLowerArm", "RightHand");
    }

    Transform[] Bones(params string[] names) =>
        System.Array.ConvertAll(names, n => System.Array.Find(GetComponentsInChildren<Transform>(true), t => t.name == n));

    internal void Trails(Material fire, MonsterFx owner)
    {
        fx = owner;
        foreach (var mark in slashes) mark.enabled = false;
        if (fire != null && trails == null) trails = ClawTrail.Create(fire, slashes.Length + 2);        // Thân giai đoạn hai còn đang tắt, Awake chưa chạy nên chưa có marks
    }

    void OnDestroy()
    {
        if (trails != null) Destroy(trails.gameObject);
    }

    internal void Charge(ParticleSystem prefab)
    {
        if (prefab != null)
        {
            if (leftCharge == null && left != null) leftCharge = Instantiate(prefab, left, false);
            if (rightCharge == null && right != null) rightCharge = Instantiate(prefab, right, false);
            return;
        }
        if (leftCharge != null) leftCharge.Stop(true);
        if (rightCharge != null) rightCharge.Stop(true);
        leftCharge = rightCharge = null;
    }

    internal void Ignite(ParticleSystem prefab)
    {
        if (prefab == null || fires.Count != 0) return;
        foreach (Transform bone in GetComponentsInChildren<Transform>(true))
            if (bone == left || bone == right || bone.name == "LeftPauldron" || bone.name == "RightPauldron" || bone == tail[tail.Length - 1])
                fires.Add(Instantiate(prefab, bone, false));
    }

    internal bool Palms(out Vector3 a, out Vector3 b)
    {
        a = left != null ? left.position : Vector3.zero;
        b = right != null ? right.position : Vector3.zero;
        return left != null && right != null;
    }

    // Những chỗ để tia điện nhảy qua, xếp theo thứ tự gần nhau
    internal Transform[] Conductors()
    {
        var list = new System.Collections.Generic.List<Transform>();
        foreach (string bone in new[] { "LeftMiddle3", "LeftHand", "LeftLowerArm", "LeftPauldron", "Spine3", "Head", "RightPauldron", "RightLowerArm", "RightHand", "RightMiddle3" })
            foreach (Transform t in Bones(bone)) if (t != null) list.Add(t);
        return list.ToArray();
    }

    internal void Extinguish()
    {
        foreach (var fire in fires) if (fire != null) fire.Stop(true);
        fires.Clear();
    }

    void OnEnable()
    {
        age = turn = leap = stoop = 0f;
        yaw = transform.eulerAngles.y;
        place = transform.position;
        speed = Vector3.zero;
        sway = swaySpeed = Vector2.zero;
        for (int i = 0; i < 2; i++) swing[i] = swingSpeed[i] = Vector2.zero;
        Grow();
    }

    void Grow()
    {
        if (leftWing.Length == 0) return;
        float t = Mathf.Clamp01(age / growTime);
        // Bung quá cỡ một chút rồi co lại
        float size = Mathf.Max(0.001f, t * t * (3f - 2f * t) + 0.35f * Mathf.Sin(t * Mathf.PI) * t);
        leftWing[0].localScale = rightWing[0].localScale = Vector3.one * size;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        age += dt;
        Grow();

        float now = transform.eulerAngles.y;
        turn = Mathf.Lerp(turn, Mathf.DeltaAngle(yaw, now) / dt, 6f * dt);
        yaw = now;
        // Animator ghi lại góc của clip mỗi khung hình, ở đây chỉ cộng thêm
        Quaternion lag = Quaternion.Euler(0f, Mathf.Clamp(-turn * drag, -5f, 5f), 0f);
        foreach (Transform bone in tail) bone.localRotation *= lag;

        // Cánh vỗ khi ở trên không, đầu cánh và nan cánh trễ hơn gốc
        leap = Mathf.MoveTowards(leap, boss != null && boss.IsLeaping && !boss.IsCosmic && !boss.IsInvulnerable ? 1f : 0f, 4f * dt);
        if (leap > 0f)
            for (int i = 0; i < leftWing.Length; i++)
            {
                string bone = leftWing[i].name;
                bool rib = bone[0] == 'R';
                float late = rib ? 1.1f + 0.35f * (bone[4] - '0') : bone == "Wing0" ? 0f : bone == "Wing0b" ? 0.35f : 0.8f;
                float flap = Mathf.Sin(Time.time * flapSpeed * 2f * Mathf.PI - late) * flapAngle * leap * (late == 0f ? 1f : rib ? 0.3f : 0.4f);
                leftWing[i].localRotation *= rib ? Quaternion.Euler(-flap, 0f, 0f) : Quaternion.Euler(0f, 0f, -flap);
                rightWing[i].localRotation *= rib ? Quaternion.Euler(-flap, 0f, 0f) : Quaternion.Euler(0f, 0f, flap);
            }

        // Cánh quét sát máy quay thì tự gập lại, nếu không nó lấp kín khung hình đúng lúc cần nhìn tay trùm
        float close = 99f;
        if (leftWing.Length > 0 && Camera.main != null && boss != null && !boss.IsLeaping)
            for (int i = slashes.Length; i < marks.Length; i++) close = Mathf.Min(close, Vector3.Distance(marks[i].position, Camera.main.transform.position));
        tuck = Mathf.MoveTowards(tuck, Mathf.InverseLerp(8.5f, 4f, close), 5f * dt);
        if (tuck > 0f)
            for (int i = 0; i < leftWing.Length; i++)
            {
                float fold = leftWing[i].name == "Wing1" ? -52f : leftWing[i].name == "Wing3" ? 44f : leftWing[i].name == "Wing0" ? 14f : 0f;
                if (fold == 0f) continue;
                leftWing[i].localRotation *= Quaternion.Euler(0f, 0f, fold * tuck);
                rightWing[i].localRotation *= Quaternion.Euler(0f, 0f, -fold * tuck);
            }

        // Đang ra đòn thì trả lưng về đúng clip, nếu không vuốt sẽ cắm lút xuống sàn
        stoop = Mathf.MoveTowards(stoop, boss != null && boss.ComboName == "" && boss.currentHealth > 0f && boss.Phase == 1 ? hunch : 0f, 40f * dt);
        foreach (Transform bone in spine) bone.localRotation *= Quaternion.Euler(stoop, 0f, 0f);

        if (boss == null) return;
        Sway(dt);
        Dangle(dt);
        Look(dt);
        Tread(dt);
        Swipe();
    }

    // Vuốt đi mấy mét mỗi khung hình, nên phải tự thêm điểm theo cung tròn quanh vai thì vệt mới cong mượt
    void Swipe()
    {
        float sole = transform.position.y;
        for (int i = 0; i < marks.Length; i++)
        {
            bool now = i < slashes.Length ? boss.IsStriking : boss.IsSwooping, begins = now && !struck[i];
            Vector3 tip = marks[i].position, pivot = pivots[i] != null ? pivots[i].position : transform.position;
            if (begins)
            {
                low[i] = false;
                if (trails != null) trails.Cut(i);
            }
            else if (now)
            {
                Vector3 a = lastTip[i] - lastPivot[i], b = tip - pivot;
                float gone = (tip - lastTip[i]).magnitude;
                bool fast = gone > 13f * Time.deltaTime;        // Tay ghì run hay thu về thì không có vệt
                if (trails != null)
                {
                    // Đổi hướng gắt thì sang vệt mới, nối liền sẽ thành góc gập như dải giấy
                    if (!fast || Vector3.Dot(lastStep[i].normalized, (tip - lastTip[i]).normalized) < 0.55f) trails.Cut(i);
                    int many = fast ? Mathf.Clamp(Mathf.CeilToInt(gone / 0.25f), 1, 20) : 0;
                    Vector3 from = lastPivot[i];
                    Vector3 Arc(float u) => Vector3.Lerp(from, pivot, u) + Vector3.Slerp(a, b, u);
                    // Rời khung trước đúng với vận tốc lúc khung trước dừng, để hai đoạn nối nhau không gãy góc
                    Vector3 bend = trails.Joined(i) ? Vector3.ClampMagnitude(lastStep[i], gone * 1.6f) - (Arc(0.05f) - Arc(0f)) * 20f : Vector3.zero;
                    lastStep[i] = (Arc(1f) - Arc(0.95f)) * 20f;
                    for (int k = 1; k <= many; k++)
                    {
                        float u = (float)k / many;
                        trails.Add(i, Arc(u) + bend * (u * (1f - u) * (1f - u)), -Vector3.Slerp(a, b, u).normalized, Time.time - Time.deltaTime * (1f - u));
                    }
                }
                if (fast && fx != null) fx.Shed(lastTip[i], tip, i % 3 == 1 || i == 6);
                // Ngón giữa mỗi bàn tay: quét sát sàn thì cày rãnh
                if (i % 3 == 1 && i < 6 && Arena.Current != null && boss.IsGrounded && tip.y - sole < 1.25f)
                {
                    if (!low[i]) firstLow[i] = lastTip[i];
                    low[i] = true;
                    lastLow[i] = tip;
                    Vector3 way = Vector3.ProjectOnPlane(tip - lastTip[i], Vector3.up).normalized;
                    for (int k = 0; k < 2; k++) Arena.Current.Rake(Vector3.Lerp(lastTip[i], tip, k * 0.5f), way);
                }
            }
            else if (struck[i])
            {
                if (low[i] && Arena.Current != null) Arena.Current.Gouge(firstLow[i], lastLow[i], 2.3f);
            }
            lastTip[i] = tip;
            lastPivot[i] = pivot;
            struck[i] = now;
        }
        if (trails != null && Camera.main != null) trails.Draw(Camera.main.transform.position);
    }

    // Hông lao đi thì thân trên bị kéo lại phía sau, hông hãm thì thân trên đổ tới trước
    void Sway(float dt)
    {
        Vector3 now = Vector3.Lerp(speed, (transform.position - place) / dt, 1f - Mathf.Exp(-18f * dt));
        pull = Vector3.ClampMagnitude(transform.InverseTransformDirection((now - speed) / dt), 18f);
        speed = now;
        place = transform.position;
        // Bước nhỏ cố định để lò xo không nổ khi khung hình dài
        for (float left = Mathf.Min(dt, 0.1f); left > 0f; left -= 0.01f)
        {
            float h = Mathf.Min(left, 0.01f);
            swaySpeed += (new Vector2(-pull.z, pull.x) * 28f + new Vector2(0f, -turn * 0.9f) - sway * swayStiffness - swaySpeed * swayDamping) * h;
            sway += swaySpeed * h;
        }
        sway = Vector2.ClampMagnitude(sway, 14f);
        float share = (boss.ComboName == "" ? 1f : 0.5f) / back.Length;
        Quaternion lean = Quaternion.AngleAxis(sway.x * share, transform.right) * Quaternion.AngleAxis(sway.y * share, transform.forward);
        foreach (Transform bone in back) bone.rotation = lean * bone.rotation;
    }

    // Hai tay nặng treo ở vai: thân lao đi thì tay văng lại sau, thân phanh hay xoay thì tay vung tiếp rồi mới lắc về.
    // Hai bên cứng mềm khác nhau để không bao giờ đung đưa đều như nhau. Đang ra đòn thì bớt đi cho vuốt vẫn trúng chỗ
    void Dangle(float dt)
    {
        heft = Mathf.MoveTowards(heft, boss.IsCosmic ? 0f : boss.ComboName == "" ? 1f : 0.35f, 4f * dt);
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f, stiff = i == 0 ? 34f : 44f, damp = i == 0 ? 4.6f : 5.6f;
            Vector2 push = new Vector2(pull.z, -pull.x) * 38f + new Vector2(0f, side * Mathf.Min(Mathf.Abs(turn), 160f) * 2.6f);
            for (float rest = Mathf.Min(dt, 0.1f); rest > 0f; rest -= 0.01f)
            {
                float h = Mathf.Min(rest, 0.01f);
                swingSpeed[i] += (push - swing[i] * stiff - swingSpeed[i] * damp) * h;
                swing[i] += swingSpeed[i] * h;
            }
            swing[i] = Vector2.ClampMagnitude(swing[i], 22f);
            // Cẳng tay và bàn tay đi sau bắp tay một nhịp: lấy góc trừ bớt vận tốc
            for (int k = 0; k < 3; k++)
            {
                Vector2 a = (swing[i] * (k == 0 ? 0.75f : 0.5f) - swingSpeed[i] * (0.05f * k)) * heft;
                a = Vector2.ClampMagnitude(a, 20f);
                Quaternion late = Quaternion.AngleAxis(a.x, transform.right) * Quaternion.AngleAxis(a.y, transform.forward);
                if (k == 0) late = Quaternion.AngleAxis(Mathf.Clamp(-turn * 0.06f, -8f, 8f) * heft, Vector3.up) * late;
                arms[i * 3 + k].rotation = late * arms[i * 3 + k].rotation;
            }
        }
    }

    // Đầu ngoái theo người chơi, lúc ra đòn thì chỉ liếc theo một phần để không phá thế của clip
    void Look(float dt)
    {
        float yawWanted = 0f, nodWanted = 0f;
        if (boss.IsWatching)
        {
            Vector3 to = boss.PlayerPoint + Vector3.up * 1.4f - neck[2].position;
            Vector3 flat = Vector3.ProjectOnPlane(to, Vector3.up);
            float share = boss.ComboName == "" ? 1f : 0.4f;
            yawWanted = Mathf.Clamp(Vector3.SignedAngle(transform.forward, flat, Vector3.up), -maxLook, maxLook) * share;
            nodWanted = Mathf.Clamp(Mathf.Atan2(-to.y, flat.magnitude) * Mathf.Rad2Deg * 0.5f, -10f, 24f) * share;
        }
        look = Mathf.SmoothDampAngle(look, yawWanted, ref lookSpeed, 0.22f, 200f, dt);
        nod = Mathf.SmoothDampAngle(nod, nodWanted, ref nodSpeed, 0.22f, 120f, dt);
        for (int i = 0; i < neck.Length; i++)
        {
            float share = 0.26f + 0.07f * i;
            neck[i].rotation = Quaternion.AngleAxis(look * share, Vector3.up) * Quaternion.AngleAxis(nod * share, transform.right) * neck[i].rotation;
        }
    }

    // Báo mỗi lần bàn chân thật sự chạm sàn, clip nào cũng đúng nhịp mà không cần đánh dấu tay
    void Tread(float dt)
    {
        for (int i = 0; i < feet.Length; i++)
        {
            bool hand = i > 1;
            // Tay chỉ tính là chân trước khi trùm đang bò, lúc ra đòn thì tay chạm sàn đã có hiệu ứng của đòn
            if (feet[i] == null || hand && (boss.Phase < 2 || boss.ComboName != "")) continue;
            float rest = hand ? 0.045f : Ankle, height = transform.InverseTransformPoint(feet[i].position).y, fall = (lastHeight[i] - height) / dt * transform.lossyScale.y;
            lastHeight[i] = height;
            if (height > rest + (hand ? 0.05f : 0.022f)) raised[i] = true;
            else if (raised[i] && height < rest + (hand ? 0.02f : 0.008f))
            {
                raised[i] = false;
                Vector3 at = feet[i].position + Vector3.down * (rest * transform.lossyScale.y);
                if (boss.IsLeaping) continue;
                boss.Footfall(at, Mathf.Clamp(fall * (hand ? 0.16f : 0.35f), hand ? 0.3f : 0.4f, hand ? 0.8f : 1.4f));
                // Vuốt bấu xuống rồi giật đất về sau
                if (hand && Arena.Current != null && speed.sqrMagnitude > 4f) Arena.Current.Rake(at, -speed.normalized);
            }
        }
    }

    const float Ankle = 0.0859f;        // Cổ chân cách sàn khi đứng, phần chiều cao thân
}
