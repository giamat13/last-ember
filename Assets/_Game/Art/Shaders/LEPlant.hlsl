#ifndef LE_PLANT_INCLUDED
#define LE_PLANT_INCLUDED
// What the year does to leaves and what the snow does to everything that grows; the same for trees close by and far away.

#ifndef LE_GROUND_INCLUDED
float4 _LE_Ground;        // x = snow cover, y = wet from rain, z = season (0 spring .. 4), w = grass length left above the snow
#endif
#define LE_SNOW_COLOR half3(0.80, 0.83, 0.88)

// a number 0..1 that belongs to the plant standing here; the same whether it is drawn close by or as a far picture
float LE_Luck(float3 foot) { return frac(foot.x * 0.137 + foot.z * 0.291); }

// Where the wind moves a point of a plant. foot = where it stands, up01 = how far up the plant (0..1), give = how far its
// top gives way (m), loose = how much single twigs flutter (0 for wood). Bark and twigs use the same, so they stay together.
float3 LE_Sway(float3 pos, float3 foot, float up01, float give, float loose)
{
    float wind = _LE_Wind.z, t = _Time.y;
    // gusts run over the land
    float a = foot.x * 0.043 + foot.z * 0.031 - t * 0.9, b = foot.z * 0.037 - foot.x * 0.021 - t * 0.53;
    float gust = 0.55 + 0.45 * sin(a) * sin(b + 1.3);
    float own = LE_Luck(foot) * 6.2831853;
    float beat = 2.6 / sqrt(max(give, 0.06) * 6.0 + 0.4);           // tall plants swing slowly
    float bend = up01 * up01 * give * wind;
    float3 way = float3(_LE_Wind.x, 0.0, _LE_Wind.y), across = float3(way.z, 0.0, -way.x);
    float3 move = way * (bend * gust * (0.75 + 0.25 * sin(t * beat + own))) + across * (bend * 0.22 * sin(t * beat * 0.83 + own * 1.7));
    // branches bob, the more the farther out
    float2 off = pos.xz - foot.xz;
    float reach = min(length(off), 6.0);
    float phase = dot(pos, float3(0.75, 1.15, 0.9));
    move.y += reach * wind * (0.012 + 0.016 * gust) * sin(t * 2.1 + phase);
    move += loose * wind * (0.4 + 0.6 * gust) * float3(sin(t * 5.3 + pos.z * 5.1 + phase), sin(t * 6.1 + pos.x * 6.3), sin(t * 4.7 + pos.x * 4.3 + phase));
    return pos + move;
}

// how much of a leaf tree's summer coat it wears: 0 = bare, 1 = full. luck = 0..1, different for every tree
float LE_LeavesLeft(float luck)
{
    float s = _LE_Ground.z;
    float out1 = smoothstep(0.05 + luck * 0.15, 0.4 + luck * 0.15, s);         // spring: buds open
    float fall = smoothstep(2.45 + luck * 0.35, 2.75 + luck * 0.35, s);        // late autumn: they fall
    return out1 * (1.0 - fall);
}

// leaves through the year: light green in spring, gold in autumn. leafy = 0 for needles, which keep their colour
half3 LE_LeafColor(half3 c, half luck, half leafy)
{
    float s = _LE_Ground.z;
    half grey = dot(c, half3(0.3, 0.6, 0.1));
    half spring = (1.0 - smoothstep(0.5, 1.1, s)) * leafy;
    c = lerp(c, grey * half3(1.05, 1.55, 0.45), spring * 0.45);
    half gold = smoothstep(1.95 + luck * 0.3, 2.3 + luck * 0.3, s) * leafy;
    return lerp(c, grey * lerp(half3(2.6, 1.75, 0.22), half3(2.6, 1.15, 0.18), luck * luck), gold * 0.92);
}

// snow lying on something that faces up; hold = how well it holds snow
half LE_SnowOn(half3 n, half hold)
{
    half cover = _LE_Ground.x;
    return smoothstep(1.05 - cover * hold, 1.45 - cover * hold, n.y + 0.45) * step(0.01, cover);
}

#endif
