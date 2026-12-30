#ifndef COSMIC_SKY_INCLUDED
#define COSMIC_SKY_INCLUDED
// Toạ độ của vết rách: bầu trời trải phẳng quanh hướng _RiftForward, tâm rách là gốc, r = 2 tan(góc / 2)
TEXTURE2D(_CosmicNoise);  SAMPLER(sampler_CosmicNoise);     // R mây cuộn, G mây mịn, B gân sáng, A bụi vụn
TEXTURE2D(_CosmicCells);  SAMPLER(sampler_CosmicCells);     // Kính vỡ: R mép mảnh to, G số của mảnh, B mép mảnh nhỏ, A số của mảnh nhỏ
float4 _RiftRight, _RiftUp, _RiftForward;
float4 _Rift;       // x nửa bề ngang, y nửa bề cao, z độ sáng mép, w bán kính lan của vết nứt trên trời
float _CosmicTime;

float2 RiftPlane(float3 dir)
{
    return float2(dot(dir, _RiftRight.xyz), dot(dir, _RiftUp.xyz)) * 2.0 / max(1.0 + dot(dir, _RiftForward.xyz), 0.02);
}

// Khoảng cách tới mép rách, âm là bên trong. Mép đi theo từng mảnh kính vỡ nên gãy góc chứ không cong đều
float RiftEdge(float2 p, out float4 cells)
{
    float2 warp = SAMPLE_TEXTURE2D_LOD(_CosmicNoise, sampler_CosmicNoise, p * 0.31 + 0.13, 4).rg - 0.5;
    cells = SAMPLE_TEXTURE2D(_CosmicCells, sampler_CosmicCells, p * 0.36 + warp * 0.05 + float2(0.21, 0.4));
    float tall = max(_Rift.y, 0.001), y = p.y / tall;
    float lean = (SAMPLE_TEXTURE2D_LOD(_CosmicNoise, sampler_CosmicNoise, float2(p.y * 0.42 + 0.35, 0.17), 2).g - 0.5) * 0.55 * tall + p.y * 0.12;
    float side = p.x < lean ? 0.31 : 0.74;
    float bite = SAMPLE_TEXTURE2D_LOD(_CosmicNoise, sampler_CosmicNoise, float2(p.y * 0.55 + side, side), 2).r;
    float wide = _Rift.x * saturate(1.0 - pow(abs(y), 1.7)) * (0.55 + 0.9 * bite);
    float rough = min(0.34, _Rift.x * 0.75 + 0.006);
    float jag = (cells.g - 0.5) * 0.75 + (cells.a - 0.5) * 0.35 + warp.x * 0.5;
    return abs(p.x - lean) - wide + jag * rough + max(0.0, abs(y) - 1.0) * 2.0;
}
#endif
