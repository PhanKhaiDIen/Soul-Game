#ifndef SOUL_HEAT_INCLUDED
#define SOUL_HEAT_INCLUDED
// Ảnh lửa -> ánh sáng HDR. Lục trong ảnh lửa chính là độ nóng: chỉ lõi mới trắng ngà, thân cam cháy, rìa đỏ than tối
float3 Heat(float3 fire, float left)
{
    fire = pow(fire, float3(1.12, 1.25, 1.5)) * float3(left * sqrt(left), left * left, left * left * left);
    float hot = fire.g;
    return fire * (0.42 + 1.1 * hot + 2.9 * hot * hot) + float3(0.5, 0.42, 0.26) * (3.0 * smoothstep(0.72, 1.0, hot));
}
#endif
