#ifndef LE_LIGHTING_INCLUDED
#define LE_LIGHTING_INCLUDED
// One way to light everything outdoors: sun or moon with the shade of the clouds, sky light, fires and torches,
// light that shines through leaves, the sky mirrored in wet and icy things, and the air in front.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "LEAtmosphere.hlsl"

struct LESurface
{
    half3 albedo;
    half3 normal;       // world
    half smoothness;    // 0 = dry earth, 0.9 = wet stone
    half occlusion;     // sky light that gets in
    half3 through;      // colour of the light that comes through from behind (leaves, grass); 0 = solid
    half sun;           // sunlight left under the clouds here, see LE_SunShade
    half open;          // sunlight that gets through the plant's own leaves, for where no shadows are drawn
#ifdef LE_THING
    half3 soft;         // how far light creeps round the edge of the shade, per colour (skin, fur); 0 = hard
    half metal;
#endif
};

half3 LE_OneLight(LESurface s, BRDFData brdf, half3 view, Light light)
{
    half3 light3 = light.color * (light.distanceAttenuation * light.shadowAttenuation);
    half facing = dot(s.normal, light.direction);
#ifdef LE_THING
    half3 c = brdf.diffuse * saturate((facing + s.soft) / (1.0 + s.soft));
#else
    half3 c = s.albedo * saturate(facing);
#endif
#ifdef LE_THROUGH
    // leaves glow when the sun stands behind them
    half behind = saturate(-facing * 0.7 + 0.3) * 0.75 + pow(saturate(dot(-view, light.direction)), 5.0) * 0.9;
    c += s.through * behind * saturate(1.0 - facing);
#endif
    c += brdf.specular * DirectBRDFSpecular(brdf, s.normal, light.direction, view) * saturate(facing);
    return c * light3;
}

// normal map in the plane of the triangle, for cards and other things without tangents
half3 LE_CardNormal(half2 slope, float3 pos, float2 uv, half3 view)
{
    float3 px = ddx(pos), py = ddy(pos); float2 ux = ddx(uv), uy = ddy(uv);
    float3 flat3 = cross(py, px);
    flat3 *= dot(flat3, view) < 0.0 ? -1.0 : 1.0;
    float3 a = cross(py, flat3), b = cross(flat3, px);
    float3 t = a * ux.x + b * uy.x, w = a * ux.y + b * uy.y;
    float k = rsqrt(max(max(dot(t, t), dot(w, w)), 1e-20));
    half3 n = flat3 * rsqrt(max(dot(flat3, flat3), 1e-20));
    return n * sqrt(saturate(1.0 - dot(slope, slope))) + (half3)(t * k) * slope.x + (half3)(w * k) * slope.y;
}

half3 LE_Light(LESurface s, float3 positionWS, float2 screenUV)
{
    half3 view = GetWorldSpaceNormalizeViewDir(positionWS);
    half alpha = 1.0;
    BRDFData brdf;
#ifdef LE_THING
    InitializeBRDFData(s.albedo, s.metal, half3(0.04, 0.04, 0.04), s.smoothness, alpha, brdf);
    s.albedo = brdf.diffuse;
#else
    InitializeBRDFData(s.albedo, 0.0, half3(0.04, 0.04, 0.04), s.smoothness, alpha, brdf);
#endif
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);

    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS), positionWS, half4(1, 1, 1, 1));
    sun.color *= s.sun * ao.directAmbientOcclusion;
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    sun.color *= lerp(1.0, s.open, GetMainLightShadowFade(positionWS));
#else
    sun.color *= s.open;
#endif
    half3 c = LE_OneLight(s, brdf, view, sun);

    half skyShare = s.occlusion * ao.indirectAmbientOcclusion;
    half3 around = SampleSH(s.normal);
    c += s.albedo * around * skyShare;
#ifdef LE_THROUGH
    c += s.through * SampleSH(-s.normal) * (skyShare * 0.5);
#endif
    [branch] if (s.smoothness > 0.35) // wet or icy: the sky shows in it
    {
        half3 r = reflect(-view, s.normal);
        half rough = 1.0 - s.smoothness;
        half edge = pow(1.0 - saturate(dot(s.normal, view)), 5.0);
        half3 seen = LE_Sky(normalize(float3(r.x, max(r.y, 0.02), r.z)), rough * 7.0);
#ifdef LE_THING
        half3 mirror = brdf.specular + 0.6 * edge * s.smoothness;
#else
        half mirror = 0.04 + 0.6 * edge * s.smoothness;
#endif
        c += seen * (mirror * (smoothstep(0.35, 0.8, s.smoothness) * skyShare));
    }

#if defined(_ADDITIONAL_LIGHTS)
    uint count = GetAdditionalLightsCount();
    for (uint i = 0u; i < count; i++)
        c += LE_OneLight(s, brdf, view, GetAdditionalLight(i, positionWS, half4(1, 1, 1, 1)));
#endif
    return c;
}

#endif
