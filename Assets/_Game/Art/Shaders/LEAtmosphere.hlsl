#ifndef LE_ATMOSPHERE_INCLUDED
#define LE_ATMOSPHERE_INCLUDED
// The sky and the air as every shader of the game sees them. SkyRenderer draws the maps and sets the values, so the sky,
// its mirror image in water, the haze in front of far things and the shade of clouds always belong together.
// Include after URP's Core.hlsl.

TEXTURE2D(_LE_SkyView);                         // colour of the sky by direction, clouds left out
TEXTURE2D(_LE_CloudsA); TEXTURE2D(_LE_CloudsB); // the two newest pictures of the clouds: rgb = their light, a = how much they cover
float4 _LE_CloudShift;                          // how far the clouds moved since picture A (xy) and B (zw) were drawn / their height
float4 _LE_CloudMix;                            // x = share of picture B, y = daylight that reaches the eye (caves)
TEXTURE2D(_LE_CloudShade);                      // sunlight left under the clouds, seen from above
float4 _LE_CloudShadeArea;                      // xy = middle (world), z = 1 / width, w = value where the player stands
float4 _LE_AirDensity;                          // rgb = light lost per metre of clear air, a = mist per metre at the height below
float4 _LE_Wind;                                // x, z direction, strength 0..1 (WindSystem)
float4 _LE_Mist;                                // x = height of the mist's base, y = 1 / its thickness, z = 1 when the eye is under water

float2 LE_SkyUV(float3 d)
{
    float2 h = d.xz / max(length(d.xz), 1e-5);
    return 0.5 + h * (1.0 - sqrt(saturate(d.y))) * 0.492;
}

// the sky without clouds; below the horizon the colour of the horizon
half3 LE_SkyColor(float3 d) { return SAMPLE_TEXTURE2D_LOD(_LE_SkyView, sampler_LinearClamp, LE_SkyUV(d), 0).rgb; }

float2 LE_CloudUV(float3 d, float2 shift)
{
    d.y = max(d.y, 0.0);
    d.xz += shift * d.y;
    d = normalize(d);
    return 0.5 + d.xz / (1.0 + d.y) * 0.498;
}

// light (rgb) and cover (a) of the clouds in this direction; lod blurs them (rough water)
half4 LE_Clouds(float3 d, float lod)
{
    half4 a = SAMPLE_TEXTURE2D_LOD(_LE_CloudsA, sampler_TrilinearClamp, LE_CloudUV(d, _LE_CloudShift.xy), lod);
    half4 b = SAMPLE_TEXTURE2D_LOD(_LE_CloudsB, sampler_TrilinearClamp, LE_CloudUV(d, _LE_CloudShift.zw), lod);
    half4 c = lerp(a, b, _LE_CloudMix.x) * smoothstep(-0.01, 0.015, d.y);
    c.rgb *= _LE_CloudMix.y;
    return c;
}

// sky and clouds together, for reflections
half3 LE_Sky(float3 d, float lod)
{
    half4 c = LE_Clouds(d, lod);
    return LE_SkyColor(d) * (1.0 - c.a) + c.rgb;
}

// the main light already carries the shade over the player: this is the shade here, compared to that
half LE_SunShade(float3 positionWS)
{
    float2 uv = (positionWS.xz - _LE_CloudShadeArea.xy) * _LE_CloudShadeArea.z + 0.5;
    return SAMPLE_TEXTURE2D_LOD(_LE_CloudShade, sampler_LinearClamp, uv, 0).r / max(_LE_CloudShadeArea.w, 0.05);
}

// what is left of a colour after the air between it and the eye: x, y, z = share per colour
float3 LE_AirLeft(float3 positionWS)
{
    float3 ray = positionWS - _WorldSpaceCameraPos;
    float len = length(ray);
    float k = clamp(ray.y * _LE_Mist.y, -60.0, 60.0);
    float slope = abs(k) < 0.01 ? 1.0 - k * 0.5 : (1.0 - exp(-k)) / k;
    float mist = _LE_AirDensity.a * exp(-max((_WorldSpaceCameraPos.y - _LE_Mist.x) * _LE_Mist.y, -2.0)) * slope;
    float fog = unity_FogParams.x * 0.693147; // the same fog as every other material has
    return exp(-(_LE_AirDensity.rgb + fog + min(mist, 1.0)) * len);
}

half3 LE_MixAir(half3 color, float3 positionWS, float3 left)
{
    float3 d = positionWS - _WorldSpaceCameraPos;
    return color * left + lerp(LE_SkyColor(d / max(length(d), 1e-4)), unity_FogColor.rgb, _LE_Mist.z) * (1.0 - left);
}

half3 LE_ApplyAir(half3 color, float3 positionWS) { return LE_MixAir(color, positionWS, LE_AirLeft(positionWS)); }

float LE_Noise(float2 pixel) { return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))); }

#endif
