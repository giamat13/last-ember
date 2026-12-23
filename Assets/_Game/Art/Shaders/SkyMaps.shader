Shader "Hidden/Last Ember/Sky Maps"
{
    // Draws the pictures the sky is made of (SkyRenderer): the clear sky by direction, the clouds, and their shade on the land.
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "LEAtmosphere.hlsl"

        TEXTURE3D(_LE_Air); TEXTURE3D(_LE_Haze); TEXTURE3D(_LE_CloudNoise);
        float4 _LE_AirSize;      // texels of the two sky tables
        float4 _LE_SunTo;        // xyz = towards the sun, w = its power
        float4 _LE_MoonTo;       // xyz = towards the moon
        float4 _LE_MoonPower;    // rgb
        float4 _LE_NightSky;     // rgb: the sky's own glow
        float4 _LE_OvercastSky;  // rgb = closed cloud cover overhead, a = how closed it is
        float4 _LE_CloudSun;     // rgb = sunlight (or moonlight) on the clouds
        float4 _LE_CloudLight;   // xyz = towards that light
        float4 _LE_CloudAbove, _LE_CloudBelow; // rgb = sky light on their tops, light from the land on their bases
        float4 _LE_Cloud;        // x = cover, y = base (m), z = top (m), w = light lost per metre of cloud
        float4 _LE_CloudOrigin;  // xy = where the clouds stand over the camera, z = 1 / size of the picture, w = grain
        float4 _LE_CloudAir;     // rgb = light lost per metre of clear air
        float4 _LE_ShadeSize;    // x = 1 / size of the picture, y = width of the land it covers (m), z = strength

        #define HAZE_G 0.76      // same as SkyAtmosphere.HazeG
        #define EARTH 6360000.0

        float4 Full(uint id : SV_VertexID) : SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }

        float Glow(float c, float g) { float g2 = g * g; return (1.0 - g2) / (4.0 * PI * pow(max(1.0 + g2 - 2.0 * g * c, 1e-4), 1.5)); }

        // the clear sky in direction d, lit by one far light; per unit of its light
        float3 ClearSky(float3 d, float3 l)
        {
            float2 a = d.xz / max(length(d.xz), 1e-5), b = l.xz / max(length(l.xz), 1e-5);
            float3 at = float3(acos(clamp(dot(a, b), -1.0, 1.0)) / PI, sqrt(saturate(d.y)), 0.5 + 0.5 * sign(l.y) * sqrt(abs(l.y)));
            at = (at * (_LE_AirSize.xyz - 1.0) + 0.5) / _LE_AirSize.xyz;
            return SAMPLE_TEXTURE3D_LOD(_LE_Air, sampler_LinearClamp, at, 0).rgb
                 + SAMPLE_TEXTURE3D_LOD(_LE_Haze, sampler_LinearClamp, at, 0).rgb * Glow(dot(d, l), HAZE_G);
        }

        float4 Sky(float4 pos : SV_POSITION) : SV_Target
        {
            float2 q = (pos.xy / 128.0 - 0.5) / 0.492;
            float r = length(q), y = Sq(1.0 - min(r, 1.0));
            float3 d = float3(q.x / max(r, 1e-5) * sqrt(1.0 - y * y), y, q.y / max(r, 1e-5) * sqrt(1.0 - y * y));
            float3 c = ClearSky(d, _LE_SunTo.xyz) * (PI * _LE_SunTo.w)
                     + ClearSky(d, _LE_MoonTo.xyz) * (PI * _LE_MoonPower.rgb)
                     + _LE_NightSky.rgb * (1.0 + 0.8 * pow(1.0 - y, 6.0));
            c = lerp(c, _LE_OvercastSky.rgb * (1.0 + 2.0 * y) / 3.0, _LE_OvercastSky.a);
            return float4(c, 1.0) * float4(_LE_CloudMix.yyy, 1.0);
        }

        // ---------- clouds ----------

        // how thick the cloud is at p (metres from the camera), h = height inside the cloud layer (0..1)
        float Thickness(float3 p, float h, bool fine)
        {
            float2 xz = p.xz + _LE_CloudOrigin.xy;
            // wide gaps and gatherings, so the sky is not evenly filled
            float gather = SAMPLE_TEXTURE3D_LOD(_LE_CloudNoise, sampler_TrilinearRepeat, float3(xz.x, 5000.0, xz.y) / 41000.0, 0).r;
            float cover = saturate(_LE_Cloud.x + (gather - 0.45) * 0.55);
            float3 s = float3(xz.x, p.y * 1.2, xz.y) / 9000.0;
            float billow = SAMPLE_TEXTURE3D_LOD(_LE_CloudNoise, sampler_TrilinearRepeat, s, 0).r * 0.72
                         + SAMPLE_TEXTURE3D_LOD(_LE_CloudNoise, sampler_TrilinearRepeat, s * 3.7 + 0.31, 0).r * 0.28;
            // flat base; the taller, the fewer
            float shape = billow * smoothstep(0.0, 0.07, h) * (1.0 - smoothstep(0.15, 1.0, h) * (1.1 - 0.6 * cover));
            float d = saturate((shape - (1.0 - cover) * 0.92) / max(cover, 0.05) * 1.6);
            if (fine && d > 0.0)
            {
                // the edges are torn into puffs, and the puffs into smaller ones
                float puff = SAMPLE_TEXTURE3D_LOD(_LE_CloudNoise, sampler_TrilinearRepeat, s * 7.3, 0).g;
                float curl = SAMPLE_TEXTURE3D_LOD(_LE_CloudNoise, sampler_TrilinearRepeat, s * 23.0, 0).g;
                float eat = (1.0 - puff) * 0.6 + (1.0 - curl) * 0.3;
                d = saturate((d - eat * 0.62) / (1.0 - eat * 0.62) * 4.0);
            }
            return d;
        }

        float LayerDistance(float up, float height) { float b = EARTH * up; return sqrt(b * b + 2.0 * EARTH * height + height * height) - b; }
        float HeightIn(float3 p) { return (p.y + dot(p.xz, p.xz) / (2.0 * EARTH) - _LE_Cloud.y) / (_LE_Cloud.z - _LE_Cloud.y); }

        float4 Clouds(float4 pos : SV_POSITION) : SV_Target
        {
            float2 q = (pos.xy * _LE_CloudOrigin.z - 0.5) / 0.498;
            float r2 = min(dot(q, q), 1.0);
            float3 d = normalize(float3(2.0 * q.x, max(1.0 - r2, 0.004), 2.0 * q.y));
            float3 l = _LE_CloudLight.xyz;
            float c = dot(d, l);
            float3 sky = LE_SkyColor(d) / max(_LE_CloudMix.y, 1e-3);

            // light scattered on: each bounce spreads wider and goes deeper into the cloud
            float p0 = lerp(Glow(c, 0.82), Glow(c, -0.25), 0.4), p1 = lerp(Glow(c, 0.45), Glow(c, -0.15), 0.4), p2 = lerp(Glow(c, 0.2), Glow(c, -0.08), 0.4);
            float t0 = LayerDistance(d.y, _LE_Cloud.y), t1 = min(LayerDistance(d.y, _LE_Cloud.z), t0 + 14000.0);
            const int steps = 44;
            float ds = (t1 - t0) / steps, left = 1.0, far = 0.0, seen = 0.0;
            float3 light = 0.0;
            float t = t0 + ds * LE_Noise(pos.xy + _LE_CloudOrigin.w * 5.588238);
            [loop] for (int i = 0; i < steps; i++, t += ds)
            {
                float3 p = d * t;
                float h = HeightIn(p);
                float thick = Thickness(p, h, true);
                if (thick < 0.004) continue;
                float depth = 0.0, stepLight = 45.0, at = 0.0;
                [loop] for (int j = 0; j < 5; j++)
                {
                    at += stepLight * 0.5;
                    float3 pl = p + l * at;
                    depth += Thickness(pl, HeightIn(pl), false) * stepLight;
                    at += stepLight * 0.5;
                    stepLight *= 1.9;
                }
                depth *= _LE_Cloud.w;
                float3 s = _LE_CloudSun.rgb * (p0 * exp(-depth * 0.7) + 0.7 * p1 * exp(-depth * 0.2) + 0.75 * p2 * exp(-depth * 0.05)) * 2.2
                         + lerp(_LE_CloudBelow.rgb, _LE_CloudAbove.rgb, saturate(h * 0.8 + 0.2));
                float passes = exp(-thick * _LE_Cloud.w * ds), gone = left * (1.0 - passes);
                light += s * gone; far += t * gone; seen += gone;
                left *= passes;
                if (left < 0.01) break;
            }
            float cover = 1.0 - left;
            far = seen > 1e-3 ? far / seen : t0;
            float3 clear = exp(-_LE_CloudAir.rgb * far);
            light = light * clear + sky * (1.0 - clear) * cover;

            // cirrus: ice streaks far above
            float tc = LayerDistance(d.y, 8500.0);
            float2 x = (d.xz * tc + _LE_CloudOrigin.xy * 0.6) / 30000.0;
            float bend = SAMPLE_TEXTURE3D_LOD(_LE_CloudNoise, sampler_TrilinearRepeat, float3(x * 0.7, 0.3), 0).r;
            float2 along = float2(x.x * 0.8 + x.y * 0.6, (x.y * 0.8 - x.x * 0.6) * 3.6) + bend * float2(0.35, 0.8);
            float streak = SAMPLE_TEXTURE3D_LOD(_LE_CloudNoise, sampler_TrilinearRepeat, float3(along, 0.71), 0).r * 0.65
                         + SAMPLE_TEXTURE3D_LOD(_LE_CloudNoise, sampler_TrilinearRepeat, float3(along * float2(2.3, 4.1), 0.13), 0).g * 0.35;
            float ice = smoothstep(0.5, 1.0, streak * (0.55 + bend * 0.8)) * 0.55 * saturate(d.y * 6.0);
            float3 iceClear = exp(-_LE_CloudAir.rgb * min(tc, 60000.0) * 0.4);
            float3 iceLight = sky * 0.75 + _LE_CloudSun.rgb * (0.05 + 0.25 * p0 + 0.25 * p1);
            light += left * ice * (iceLight * iceClear + sky * (1.0 - iceClear));
            left *= 1.0 - ice;

            // a closed cover: grey, only faintly uneven
            float closed = smoothstep(0.3, 0.9, _LE_OvercastSky.a);
            float2 o = (d.xz * t0 + _LE_CloudOrigin.xy) / 9000.0;
            float uneven = SAMPLE_TEXTURE3D_LOD(_LE_CloudNoise, sampler_TrilinearRepeat, float3(o, 0.4), 0).r * 0.6
                         + SAMPLE_TEXTURE3D_LOD(_LE_CloudNoise, sampler_TrilinearRepeat, float3(o * 3.1, 0.8), 0).r * 0.4;
            float3 grey = _LE_OvercastSky.rgb * (1.0 + 2.0 * d.y) / 3.0 * lerp(1.0, 0.62 + 0.8 * uneven, exp(-t0 / 14000.0));
            return lerp(float4(light, 1.0 - left), float4(grey, 1.0), closed);
        }

        float4 Shade(float4 pos : SV_POSITION) : SV_Target
        {
            float3 l = normalize(float3(_LE_CloudLight.x, max(_LE_CloudLight.y, 0.12), _LE_CloudLight.z));
            float2 xz = (pos.xy * _LE_ShadeSize.x - 0.5) * _LE_ShadeSize.y;
            float depth = 0.0;
            for (int j = 0; j < 8; j++)
            {
                float h = (j + 0.5) / 8.0, y = lerp(_LE_Cloud.y, _LE_Cloud.z, h);
                depth += Thickness(float3(xz.x + l.x / l.y * y, y, xz.y + l.z / l.y * y), h, false);
            }
            depth *= (_LE_Cloud.z - _LE_Cloud.y) / 8.0 * _LE_Cloud.w;
            return lerp(1.0, 0.16 + 0.84 * exp(-depth * 0.35), _LE_ShadeSize.z);
        }
        ENDHLSL

        Pass { Name "Sky" HLSLPROGRAM
            #pragma vertex Full
            #pragma fragment Sky
            ENDHLSL }
        Pass { Name "Clouds" HLSLPROGRAM
            #pragma vertex Full
            #pragma fragment Clouds
            ENDHLSL }
        Pass { Name "Shade" HLSLPROGRAM
            #pragma vertex Full
            #pragma fragment Shade
            ENDHLSL }
    }
}
