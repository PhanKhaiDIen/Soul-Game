#ifndef BOSS_LIGHT
#define BOSS_LIGHT
// Dùng chung cho khói, lửa, tia và mặt sàn vỡ. BossFlash và MonsterFx đặt các biến này
float4 _BossCool, _BossMid, _BossHot;
float4 _FlashPlace[4];      // xyz chỗ loé, w bán kính
float4 _FlashColor[4];

// Màu phát xạ theo độ nóng: than hồng, lửa, lõi trắng. Nóng gấp đôi thì sáng hơn nhiều lần, như vật nóng thật
float3 Ramp(float h)
{
    float3 fire = _BossCool.rgb * smoothstep(0.04, 0.34, h);
    fire = lerp(fire, _BossMid.rgb, smoothstep(0.28, 0.62, h));
    return lerp(fire, _BossHot.rgb, smoothstep(0.58, 0.98, h));
}

// Gom các chớp sáng gần đó: rgb màu, và hướng trung bình tới chúng
float3 Flashes(float3 world, out float3 way)
{
    float3 sum = 0.0;
    way = 0.0;
    for (int i = 0; i < 4; i++)
    {
        float3 to = _FlashPlace[i].xyz - world;
        float far = length(to), fall = saturate(1.0 - far / max(_FlashPlace[i].w, 0.01));
        float3 light = _FlashColor[i].rgb * (fall * fall / (1.0 + 0.18 * far * far * 0.25));
        sum += light;
        way += to / max(far, 0.01) * dot(light, 0.333);
    }
    way /= max(length(way), 0.0001);
    return sum;
}
#endif
