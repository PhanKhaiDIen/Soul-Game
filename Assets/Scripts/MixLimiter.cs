using UnityEngine;

// Hãm đỉnh ở đầu ra: nhìn trước 3 phần nghìn giây rồi hạ âm lượng vừa đủ, để nhiều tiếng nổ chồng nhau vẫn dày chứ không vỡ.
// Gắn cùng chỗ với AudioListener thì Unity đưa cả bản trộn cuối cùng qua đây
public class MixLimiter : MonoBehaviour
{
    const float Ceiling = 0.96f, Look = 0.003f, Release = 0.22f;

    private float[] line = new float[0];
    private int rate = 48000, head, hold;
    private float gain = 1f, floor = 1f;

    void OnEnable() => rate = AudioSettings.outputSampleRate;

    void OnAudioFilterRead(float[] data, int channels) => Limit(data, channels);

    public void Limit(float[] data, int channels)
    {
        int size = Mathf.Max(1, (int)(rate * Look)) * channels;
        if (line.Length != size) { line = new float[size]; head = 0; }
        float down = 1f - Mathf.Exp(-5f / (Look * rate)), up = 1f - Mathf.Exp(-1f / (Release * rate));
        for (int i = 0; i < data.Length; i += channels)
        {
            float peak = 0f;
            for (int c = 0; c < channels; c++) peak = Mathf.Max(peak, Mathf.Abs(data[i + c]));
            float want = peak > Ceiling ? Ceiling / peak : 1f;
            hold = want <= floor ? size / channels : hold - 1;
            floor = hold > 0 ? Mathf.Min(floor, want) : want;
            gain += (floor - gain) * (floor < gain ? down : up);
            for (int c = 0; c < channels; c++)
            {
                float old = line[head + c];
                line[head + c] = data[i + c];
                data[i + c] = Mathf.Clamp(old * gain, -1f, 1f);
            }
            head = (head + channels) % size;
        }
    }
}
