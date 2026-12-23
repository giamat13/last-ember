#ifndef LE_WATER_INCLUDED
#define LE_WATER_INCLUDED
// Water as it looks from a distance, shared by the near water and the far land. Include after LEAtmosphere.hlsl.

float4 _LE_Water; // x = height of all open water, y = 1 when it is frozen

// share of light mirrored by a surface of small waves: less than a perfect mirror when looked at flat
half LE_WaterMirror(half facing) { return 0.02 + 0.90 * pow(1.0 - saturate(facing), 5.0); }

// waves tilt every mirror a little: the picture of the sky is pulled down and smeared
half3 LE_WaterSky(float3 r, float rough)
{
    r.y = abs(r.y) + 0.03 + rough * 0.10;
    return LE_Sky(normalize(r), 1.5 + rough * 4.0);
}

half3 LE_FarWater(float3 pos, float3 v, Light sun, half3 deepColor)
{
    float wind = _LE_Wind.z;
    // slow bands of ruffled and smooth water
    float2 p = pos.xz * 0.011;
    float bands = sin(p.x * 1.7 + sin(p.y * 1.3) * 1.6 + _Time.y * 0.02) * sin(p.y * 2.1 + sin(p.x * 0.9) * 1.8 - _Time.y * 0.016);
    float rough = saturate(0.25 + wind * 0.7 + bands * 0.18);
    float3 r = reflect(-v, float3(0, 1, 0));
    half mirror = LE_WaterMirror(v.y);
    half3 c = deepColor * (SampleSH(float3(0, 1, 0)) + sun.color * saturate(sun.direction.y)) * (1.0 - mirror);
    c += LE_WaterSky(r, rough) * mirror;
    // the sun's road on the water
    float3 h = normalize(sun.direction + v);
    float width = lerp(900.0, 60.0, rough);
    c += sun.color * (pow(saturate(h.y), width) * (width + 8.0) * 0.02 * mirror);
    return c;
}

#endif
