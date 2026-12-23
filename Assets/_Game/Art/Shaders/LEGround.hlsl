#ifndef LE_GROUND_INCLUDED
#define LE_GROUND_INCLUDED
// What the ground is made of, for the terrain around you and for the land far away. The scans lie in two texture arrays;
// the order of the slices is the one of Tools/make_ground_textures.py. All repeats are whole numbers per 128 m chunk, so
// chunks join without a seam and no big world coordinate ever reaches a texture (it would shimmer far from the start).

#define LE_CHUNK 128.0
#define LE_GRASS 0u
#define LE_EARTH 1u
#define LE_ROCK 2u
#define LE_GRAVEL 3u
#define LE_SNOW 4u
#define LE_MOSS 5u
#define LE_NEEDLES 6u
#define LE_MUD 7u
#define LE_TUNDRA 8u

TEXTURE2D_ARRAY(_GroundColor); SAMPLER(sampler_GroundColor);
TEXTURE2D_ARRAY(_GroundShape); SAMPLER(sampler_GroundShape); // normal xy, height
TEXTURE2D(_Patches); SAMPLER(sampler_Patches);               // r, g = soft patches, b = grain, a = ridges
TEXTURE2D(_LE_Land);      // from above, 2 m per point: r = forest floor, g = wet, b = dry, a = how much snow it holds
float4 _LE_LandScale;     // x = 1 / metres the picture covers
float4 _LE_Ground;        // x = snow cover, y = wet from rain, z = season (0 spring .. 4), w = grass length left above the snow

half4 LE_Land(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_LE_Land, sampler_LinearRepeat, xz * _LE_LandScale.x, 0); }

// colour of living and dry grass through the year: spring fresh, summer full, autumn straw, winter grey-brown
half3 LE_GrassTint(half dry)
{
    float s = _LE_Ground.z;
    half autumn = smoothstep(1.7, 2.5, s) * (1.0 - smoothstep(3.7, 4.0, s)) + (1.0 - smoothstep(0.0, 0.45, s));
    half winter = smoothstep(2.7, 3.1, s) + (1.0 - smoothstep(0.0, 0.3, s));
    dry = saturate(dry + autumn * 0.65);
    half3 c = lerp(half3(0.84, 1.03, 0.62), half3(1.32, 1.06, 0.66), dry);
    return lerp(c, half3(1.02, 0.90, 0.72) * 0.9, saturate(winter) * 0.8);
}

struct LEGroundMix { uint3 slice; half3 weight; };

void LE_Keep(inout LEGroundMix m, uint slice, half w)
{
    if (w > m.weight.x) { m.weight = half3(w, m.weight.xy); m.slice = uint3(slice, m.slice.xy); }
    else if (w > m.weight.y) { m.weight = half3(m.weight.x, w, m.weight.y); m.slice = uint3(m.slice.x, slice, m.slice.y); }
    else if (w > m.weight.z) { m.weight.z = w; m.slice.z = slice; }
}

// the three strongest kinds of ground at a point. ground = grass, earth, rock, gravel (or snow)
LEGroundMix LE_MixGround(half4 ground, half4 land, half4 wide, half4 near, bool snow)
{
    half forest = smoothstep(0.35, 0.65, land.r + (near.r - 0.5) * 0.7);
    half needles = smoothstep(0.42, 0.58, wide.g + (near.g - 0.5) * 0.35);
    half tundra = smoothstep(0.45, 0.7, land.b + (near.g - 0.5) * 0.8);
    half mud = smoothstep(0.3, 0.6, land.g + (near.r - 0.5) * 0.4);
    LEGroundMix m = (LEGroundMix)0;
    half open = ground.r * (1.0 - forest);
    LE_Keep(m, LE_GRASS, open * (1.0 - tundra));
    LE_Keep(m, LE_TUNDRA, open * tundra);
    LE_Keep(m, LE_MOSS, ground.r * forest * (1.0 - needles));
    LE_Keep(m, LE_NEEDLES, ground.r * forest * needles);
    LE_Keep(m, LE_EARTH, ground.g * (1.0 - mud));
    LE_Keep(m, LE_MUD, ground.g * mud);
    LE_Keep(m, LE_ROCK, ground.b);
    LE_Keep(m, snow ? LE_SNOW : LE_GRAVEL, ground.a);
    return m;
}

float LE_Of(float4 a, float4 b, float4 c, uint i) { return i < 4u ? a[i & 3u] : i < 8u ? b[i & 3u] : c[i & 3u]; }

#endif
