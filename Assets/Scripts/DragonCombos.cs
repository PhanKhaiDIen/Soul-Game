// Từng bước của một chuỗi đòn
public enum Move
{
    Swing,      // Đòn cận chiến, lao tới trước nếu có dash
    Slam,       // Đập đất, sinh sóng chấn động
    Fissure,    // Đập đất, ba vết nứt chạy về phía trước
    Spin,       // Xoay một vòng quất đuôi
    Rings,      // Ba vòng cột sáng nở từ thân ra ngoài
    Roar,       // Gầm lấy đà, không gây sát thương
    Rise,       // Bay lên cao và lùi ra xa
    Blast,      // Tung chưởng. Có wave là chưởng lớn, không đỡ được
    Rain,       // Treo giữa trời gọi rồng trắng, sét đánh xuống sân thành từng đợt
    Dive,       // Từ trên cao giáng xuống
    Crash,      // Nhảy vọt tới chỗ người chơi rồi nện hai tay xuống
    Guard,      // Thủ thế: đỡ đòn chính diện rồi phản ngay, đòn thật nặng thì phá được thế thủ
    Swoop,      // Lướt cánh lao xuyên qua người chơi, xé một nhát rồi đáp ở phía bên kia
    Hop,        // Nhảy né theo góc angle so với hướng người chơi, không gây sát thương
    Cosmic      // Thiên Long Diệt Thế, CosmicUltimate tự lo từ đầu tới cuối
}

// Tình huống mới tung chuỗi đòn. None là chuỗi thường, rút theo bộ bài
public enum Cue
{
    None,
    Behind,     // Người chơi vòng ra sau lưng
    Swung,      // Người chơi vừa vung kiếm ở gần
    Pressed,    // Vừa bị chém liên tiếp
    Restless,   // Giai đoạn hai: đang rình thì bất chợt lách bóng sang bên
    Crowded     // Người chơi bám sát thân quá lâu, hoặc trùm sắp choáng
}

public struct Step
{
    public string state;                // Động tác trong Monster Controller
    public Move move;
    public float hit, after;            // Giây tới lúc trúng đòn, giây trước khi sang bước sau
    public float delay;                 // Thỉnh thoảng giữ thế lấy đà lâu thêm tối đa chừng này giây để bắt người né sớm
    public float reach, angle, damage;
    public float dash;                  // Lao tới tối đa bao nhiêu mét trước khi ra đòn
    public float wave;                  // Bán kính sóng chấn động hoặc chưởng lớn
    public int hits;                    // Số đợt, cách nhau gap giây
    public float gap;

    // Sức nặng: 0,5 nhẹ, 1 vừa, 1,6 nặng, 2,3 tuyệt kỹ. Quyết định khựng hình, rung, cỡ hiệu ứng
    // Còn với tới người chơi ở khoảng cách này không. Đòn bay, đòn chưởng, đòn gọi mưa thì xa mấy cũng tới
    public bool Reaches(float distance) => move == Move.Roar || move == Move.Blast || move == Move.Rain || move == Move.Rise
        || move == Move.Dive || move == Move.Hop || move == Move.Guard || move == Move.Swoop && distance < 26f || move == Move.Cosmic || distance <= System.Math.Max(reach + dash, move == Move.Fissure ? 18f : wave) + 1.5f;

    public float Power => damage <= 0f ? 0f : damage < 13f ? 0.5f : damage < 22f ? 1f : damage < 34f ? 1.6f : 2.3f;
}

public class Combo
{
    public string name;
    public int phase = 1;               // Chỉ dùng ở giai đoạn này: hai giai đoạn là hai lối đánh khác hẳn nhau. 0 là cả hai
    public bool ultimate;               // Khi máu xuống thấp, mỗi lần cách nhau gần một phút
    public Cue cue;
    public float range;                 // Người chơi ở trong tầm này mới tung
    public float rest;                  // Giây sơ hở sau chuỗi đòn
    public Step[] steps;
    public Step[][] ends;               // Các nhánh kết, chọn theo chỗ người chơi đang đứng khi đánh xong steps
}

// Nhịp chung: đòn mở đầu lấy đà khoảng 0,7 giây, đòn nối cách nhau từ nửa giây, đòn kết thu về khoảng 0,8 giây
public static class DragonCombos
{
    static Step Claw(string state, float hit, float dash = 2f, float damage = 12f) => new Step
        { state = state, move = Move.Swing, hit = hit, after = 0.12f, reach = 6.5f, angle = 80f, damage = damage, dash = dash };

    static Step Heavy(string state, float hit, float dash, float damage, float delay = 0f, float reach = 6.5f) => new Step
        { state = state, move = Move.Swing, hit = hit, after = 0.2f, delay = delay, reach = reach, angle = 75f, damage = damage, dash = dash };

    static Step Stomp(string state, float hit, float wave, float damage = 18f, float delay = 0f) => new Step
        { state = state, move = Move.Slam, hit = hit, after = 0.2f, delay = delay, reach = 6f, angle = 60f, damage = damage, wave = wave };

    static Step Tail(float hit, float wave) => new Step
        { state = "TailSweep", move = Move.Spin, hit = hit, after = 0.26f, reach = 9f, angle = 180f, damage = 20f, wave = wave };

    // Nhảy vọt: rời đất ở 40% thời gian, từ đó chỗ đáp đã chốt
    static Step Crash(float hit, float dash, float damage, float wave) => new Step
        { state = "Crash", move = Move.Crash, hit = hit, after = 0.32f, reach = 5.5f, angle = 180f, damage = damage, dash = dash, wave = wave };

    // Vồ thấp sát đất, nhanh và gọn hơn cú nhảy bổ
    static Step Pounce(float hit, float dash, float damage = 20f) => new Step
        { state = "Pounce", move = Move.Crash, hit = hit, after = 0.24f, reach = 5.5f, angle = 180f, damage = damage, dash = dash };

    static Step Swoop(float damage = 20f) => new Step
        { state = "Swoop", move = Move.Swoop, hit = 0.8f, after = 1f, reach = 6f, angle = 180f, damage = damage };

    static Step Hop(string state, float angle, float distance) => new Step
        { state = state, move = Move.Hop, hit = 0.54f, after = 0.06f, angle = angle, dash = distance };

    static Step March(string state, float hit, float wave)
    {
        Step step = Stomp(state, hit, wave);
        step.dash = 3.5f;
        step.after = 0.12f;
        return step;
    }

    static readonly Step Guard = new Step { state = "Guard", move = Move.Guard, hit = 1.5f, after = 0.04f };
    static readonly Step Fissure = new Step
        { state = "Smash", move = Move.Fissure, hit = 1f, after = 0.4f, delay = 0.35f, reach = 7f, angle = 40f, damage = 30f };
    static readonly Step Rise = new Step { state = "Leap", move = Move.Rise, hit = 1.05f, after = 0.08f };
    // Sau đợt cuối phải treo đủ lâu để tia cuối đánh xong rồi trùm mới lao xuống, không thì hai đòn trúng cùng lúc.
    // Mỗi đợt một tay giật sét xuống, nhịp trùng với clip Rain trong clips.py
    static Step Call(int volleys, float after) => new Step { state = "Rain", move = Move.Rain, hit = 0.7f, hits = volleys, gap = 0.55f, after = after, damage = 16f };

    static Step Dive(float hit, float damage, float wave) => new Step
        { state = "Dive", move = Move.Dive, hit = hit, after = 0.34f, reach = 5.5f, angle = 180f, damage = damage, wave = wave };

    // Bước cuối của chuỗi: đứng thu đòn, đây là cửa để người chơi đánh trả
    static Step End(Step step, float after)
    {
        step.after = after;
        return step;
    }

    // Giai đoạn một, chiến tướng: đứng vững trên đất, đấm nện húc, mỗi đòn nặng và có nhịp ghì, hết chuỗi là hở.
    // Giai đoạn hai, dã thú có cánh: vồ, cào, lướt qua đầu, lách bóng rồi thoát ra, chuỗi dài mà từng đòn nhẹ hơn
    public static readonly Combo[] All =
    {
        new Combo { name = "Liệt Địa", range = 8f, rest = 1.3f, steps = new[]
        {
            Heavy("Slash", 0.78f, 3f, 22f, 0.4f), Heavy("BackR", 0.56f, 2f, 18f)
        }, ends = new[]
        {
            new[] { End(Fissure, 0.95f) },
            new[] { End(Stomp("StompR", 0.78f, 12f, 26f, 0.35f), 0.9f) },
            new[] { End(Heavy("UpperL", 0.72f, 3f, 26f, 0.3f), 0.86f) }
        } },
        new Combo { name = "Thiết Quyền", range = 12f, rest = 1.3f, steps = new[]
        {
            Stomp("PoundR", 0.74f, 8f, 20f), Heavy("BackL", 0.56f, 4f, 18f), Heavy("UpperR", 0.66f, 2f, 20f)
        }, ends = new[]
        {
            new[] { End(Heavy("Slash", 0.82f, 4f, 28f, 0.45f), 0.86f) },
            new[] { End(Stomp("Smash", 1f, 14f, 28f, 0.35f), 0.95f) }
        } },
        new Combo { name = "Chấn Thiên", range = 11f, rest = 1.4f, steps = new[]
        {
            new Step { state = "Cast", move = Move.Roar, hit = 0.48f, after = 0.12f },
            Stomp("PoundR", 0.72f, 12f), Stomp("PoundL", 0.68f, 14f)
        }, ends = new[]
        {
            new[] { End(Stomp("Smash", 1f, 16f, 28f, 0.45f), 0.95f) },
            new[] { End(Crash(1.06f, 14f, 30f, 14f), 0.95f) }
        } },
        new Combo { name = "Phá Sơn", range = 14f, rest = 1.34f, steps = new[]
        {
            Heavy("Tackle", 0.84f, 10f, 24f, 0f, 6f), Heavy("UpperR", 0.66f, 2f, 20f)
        }, ends = new[]
        {
            new[] { End(Heavy("Sweep", 0.84f, 4f, 30f, 0.4f, 7f), 0.92f) },
            new[] { End(Stomp("PoundL", 0.78f, 11f, 24f, 0.35f), 0.86f) }
        } },
        // Vừa giậm vừa tiến, mỗi bước một vòng sóng
        new Combo { name = "Địa Chấn Bộ", range = 13f, rest = 1.36f, steps = new[]
        {
            March("StompR", 0.78f, 9f), March("StompL", 0.7f, 10f), March("StompR", 0.7f, 11f)
        }, ends = new[]
        {
            new[] { End(Fissure, 0.95f) },
            new[] { End(Heavy("Sweep", 0.84f, 3f, 30f, 0.35f, 7f), 0.92f) }
        } },
        new Combo { name = "Thiên Giáng", range = 22f, rest = 1.26f, steps = new[]
        {
            Crash(1.14f, 18f, 30f, 12f)
        }, ends = new[]
        {
            new[] { End(Heavy("Slash", 0.78f, 4f, 24f, 0.4f), 0.86f) },
            new[] { End(Heavy("Sweep", 0.8f, 3f, 28f, 0f, 7f), 0.92f) },
            new[] { End(Heavy("Tackle", 0.84f, 12f, 24f, 0f, 6f), 0.86f) }
        } },

        new Combo { name = "Vạn Lôi Triệu Long", phase = 2, range = 25f, rest = 1.3f, steps = new[]
        {
            Rise, Call(8, 1.1f), End(Dive(0.74f, 32f, 14f), 0.94f)
        } },
        new Combo { name = "Phi Dực Trảm", phase = 2, range = 24f, rest = 1.1f, steps = new[]
        {
            Swoop(), Swoop()
        }, ends = new[]
        {
            new[] { End(Swoop(24f), 1.3f) },
            new[] { End(Pounce(0.8f, 16f, 24f), 0.8f) },
            new[] { Claw("ClawR", 0.46f, 6f, 14f), End(Tail(0.66f, 0f), 0.82f) }
        } },
        new Combo { name = "Loạn Trảo", phase = 2, range = 17f, rest = 1.08f, steps = new[]
        {
            Pounce(0.78f, 14f, 16f), Claw("ClawL", 0.42f, 3f), Claw("ClawR", 0.38f, 3f), Claw("ClawL", 0.38f, 3f), Heavy("BackR", 0.44f, 3f, 14f)
        }, ends = new[]
        {
            new[] { Claw("UpperL", 0.54f, 2f, 16f), End(Tail(0.66f, 0f), 0.82f) },
            new[] { Hop("HopBack", 180f, 8f), End(Swoop(24f), 1.3f) },
            new[] { End(Pounce(0.76f, 16f, 24f), 0.8f) }
        } },
        new Combo { name = "Truy Phong Trảo", phase = 2, range = 16f, rest = 1.08f, steps = new[]
        {
            Heavy("Lunge", 0.64f, 13f, 16f), Claw("ClawL", 0.4f, 3f), Hop("HopR", 90f, 6f), Heavy("Lunge", 0.56f, 10f, 16f), Claw("ClawR", 0.4f, 3f)
        }, ends = new[]
        {
            new[] { Claw("ClawL", 0.38f, 3f), End(Tail(0.64f, 0f), 0.82f) },
            new[] { End(Pounce(0.76f, 14f, 22f), 0.8f) }
        } },
        new Combo { name = "Toàn Phong", phase = 2, range = 9f, rest = 1.22f, steps = new[]
        {
            Tail(0.74f, 8f), Tail(0.64f, 11f)
        }, ends = new[]
        {
            new[] { new Step { state = "Ground", move = Move.Rings, hit = 0.72f, after = 1.7f, damage = 24f } },
            new[] { Hop("HopBack", 180f, 7f), End(Pounce(0.78f, 15f, 24f), 0.8f) }
        } },
        new Combo { name = "Cuồng Nộ", phase = 2, range = 15f, rest = 1.16f, steps = new[]
        {
            Pounce(0.76f, 13f, 18f), Claw("ClawR", 0.42f, 3f), Pounce(0.7f, 12f, 18f), Claw("ClawL", 0.42f, 3f)
        }, ends = new[]
        {
            new[] { End(Pounce(0.72f, 14f, 24f), 0.84f) },
            new[] { Claw("ClawR", 0.38f, 3f), End(Heavy("Sweep", 0.74f, 4f, 26f, 0f, 7f), 0.86f) }
        } },
        new Combo { name = "Thiên Vẫn", phase = 2, range = 24f, rest = 1.16f, steps = new[]
        {
            Rise, Call(3, 0.8f), Dive(0.7f, 28f, 12f)
        }, ends = new[]
        {
            new[] { Claw("ClawL", 0.42f, 4f, 14f), End(Tail(0.66f, 0f), 0.82f) },
            new[] { End(Swoop(24f), 1.3f) }
        } },
        // Bước nhảy lùi chỉ dùng khi người chơi đang đứng sát, xem Monster.Launch
        new Combo { name = "Thiên Long Diệt Thế", phase = 2, ultimate = true, range = 60f, rest = 1f, steps = new[]
        {
            Hop("HopBack", 180f, 8f),
            new Step { state = "HeavensEnd", move = Move.Cosmic, hit = CosmicTimeline.Impact, after = 1f }
        } },

        // Phản đòn theo tình huống, không nằm trong bộ bài
        new Combo { name = "Hồi Mã Vĩ", phase = 0, cue = Cue.Behind, range = 9f, rest = 1f, steps = new[]
        {
            Tail(0.66f, 0f)
        }, ends = new[]
        {
            new[] { End(Heavy("BackL", 0.54f, 3f, 16f), 0.64f) },
            new[] { End(Heavy("UpperR", 0.64f, 3f, 20f), 0.72f) }
        } },

        // Chiến tướng không lùi: chém vào là nó thủ, trúng khiên tay thì ăn đòn phản
        new Combo { name = "Thủ Thế", cue = Cue.Swung, range = 12f, rest = 1f, steps = new[]
        {
            Guard, Heavy("BackR", 0.46f, 4f, 18f)
        }, ends = new[]
        {
            new[] { End(Heavy("UpperL", 0.66f, 3f, 22f), 0.76f) },
            new[] { End(Stomp("StompR", 0.72f, 9f, 22f), 0.8f) }
        } },
        new Combo { name = "Phản Chấn", cue = Cue.Pressed, range = 8f, rest = 1f, steps = new[]
        {
            Stomp("StompR", 0.64f, 9f, 20f)
        }, ends = new[]
        {
            new[] { End(Heavy("UpperL", 0.64f, 3f, 20f), 0.72f) },
            new[] { End(Heavy("BackL", 0.56f, 3f, 18f), 0.7f) }
        } },
        new Combo { name = "Đẩy Lùi", cue = Cue.Crowded, range = 7f, rest = 1f, steps = new[]
        {
            End(Stomp("StompL", 0.66f, 10f, 14f), 0.7f)
        } },

        // Dã thú thì không đứng yên chịu đòn: hụt là đã ở chỗ khác, rồi vồ lại
        new Combo { name = "Né Phản Kích", phase = 2, cue = Cue.Swung, range = 7f, rest = 1f, steps = new[]
        {
            Hop("HopBack", 180f, 7f)
        }, ends = new[]
        {
            new[] { End(Heavy("Lunge", 0.6f, 13f, 20f), 0.72f) },
            new[] { End(Pounce(0.74f, 14f, 22f), 0.78f) },
            new[] { End(Swoop(22f), 1.3f) }
        } },
        new Combo { name = "Lách Phản Kích", phase = 2, cue = Cue.Swung, range = 7f, rest = 1f, steps = new[]
        {
            Hop("HopR", 90f, 6f)
        }, ends = new[]
        {
            new[] { Claw("ClawR", 0.44f, 5f, 14f), End(Claw("ClawL", 0.42f, 3f, 16f), 0.7f) },
            new[] { End(Heavy("Sweep", 0.7f, 6f, 24f, 0f, 7f), 0.8f) }
        } },
        new Combo { name = "Vẫy Đuôi Thoát", phase = 2, cue = Cue.Pressed, range = 8f, rest = 1f, steps = new[]
        {
            Tail(0.62f, 7f), End(Hop("HopBack", 180f, 9f), 0.46f)
        } },
        new Combo { name = "Lách Bóng", phase = 2, cue = Cue.Restless, range = 18f, rest = 1f, steps = new[]
        {
            Hop("HopR", 80f, 8f)
        }, ends = new[]
        {
            new[] { End(Hop("HopL", -70f, 7f), 0.46f) },
            new[] { End(Pounce(0.74f, 15f, 20f), 0.78f) }
        } },
        // Giãn ra lấy lại khoảng cách, không gây sát thương nên không có nhánh kết
        new Combo { name = "Lùi Giãn Cách", phase = 2, cue = Cue.Crowded, range = 11f, rest = 1f, steps = new[]
        {
            End(Hop("HopBack", 180f, 11f), 0.46f)
        } },
        new Combo { name = "Lách Giãn Cách", phase = 2, cue = Cue.Crowded, range = 7f, rest = 1f, steps = new[]
        {
            End(Hop("HopR", 120f, 10f), 0.46f)
        } }
    };

    // Giây mà vuốt, nắm đấm hoặc đuôi chạm đích trong clip của từng động tác, đo bằng check.py
    public static float Strike(string state)
    {
        switch (state)
        {
            case "HeavensEnd": return CosmicTimeline.Impact;
            case "Slash": return 0.68f;
            case "ClawR":
            case "ClawL": return 0.47f;
            case "Lunge": return 0.52f;
            case "Smash": return 0.98f;
            case "PoundR":
            case "PoundL": return 0.72f;
            case "Dive": return 0.7f;
            case "Ground": return 0.72f;
            case "TailSweep": return 0.58f;
            case "PalmR":
            case "PalmL": return 0.38f;
            case "Palm": return 0.6f;
            case "BackR":
            case "BackL": return 0.52f;
            case "UpperR":
            case "UpperL": return 0.59f;
            case "Sweep": return 0.75f;
            case "Tackle": return 0.72f;
            case "StompR":
            case "StompL": return 0.68f;
            case "Crash": return 1.05f;
            case "Pounce": return 0.77f;
            case "Swoop": return 0.8f;
            case "Guard": return 1.5f;
            case "HopBack":
            case "HopR":
            case "HopL": return 0.42f;
            case "Cast":
            case "CastAir": return 0.46f;
            case "Rain": return 0.7f;
            case "Leap": return 0.75f;
            default: return 1.1f;
        }
    }
}
