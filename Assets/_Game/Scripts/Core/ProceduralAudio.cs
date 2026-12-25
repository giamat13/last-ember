using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>
    /// Generates every prototype sound in code (no external files). Several variations per sound so nothing repeats exactly.
    /// Replaced with recorded CC0 sounds in phase 3.
    /// </summary>
    public static class ProceduralAudio
    {
        private const int Rate = 44100;
        private static readonly Dictionary<string, AudioClip[]> Cache = new Dictionary<string, AudioClip[]>();

        public static AudioClip[] Get(string name)
        {
            if (Cache.TryGetValue(name, out var clips)) return clips;
            // a real recording (Audio/Resources/Audio/<name>/, free licence, see CREDITS.md) wins over the generated sound
            clips = Resources.LoadAll<AudioClip>("Audio/" + name);
            if (clips.Length == 0) clips = Build(name);
            Cache[name] = clips;
            return clips;
        }

        public static AudioClip GetRandom(string name)
        {
            var c = Get(name);
            return c.Length == 0 ? null : c[Random.Range(0, c.Length)];
        }

        private static AudioClip[] Build(string name)
        {
            switch (name)
            {
                case "wind": return new[] { Loop("wind", 12f, WindSample) };
                case "rain": return new[] { Loop("rain", 6f, RainSample) };
                case "thunder": return Variants("thunder", 3, (i, r) => Thunder(r));
                case "river": return new[] { Loop("river", 8f, RiverSample) };
                case "fire": return new[] { Loop("fire", 6f, FireSample) };
                case "night": return new[] { Loop("night", 10f, NightSample) };
                case "vision": return new[] { Loop("vision", 12f, VisionSample) };
                case "step_grass": return Variants("step_grass", 5, (i, r) => Step(r, 0.11f, 900f, 0.45f));
                case "step_stone": return Variants("step_stone", 5, (i, r) => Step(r, 0.07f, 2600f, 0.55f));
                case "step_water": return Variants("step_water", 4, (i, r) => Splash(r, 0.35f));
                case "step_snow": return Variants("step_snow", 5, (i, r) => SnowStep(r));
                case "land": return Variants("land", 3, (i, r) => Step(r, 0.18f, 600f, 0.9f));
                case "swing": return Variants("swing", 3, (i, r) => Whoosh(r, 0.28f));
                case "throw": return Variants("throw", 2, (i, r) => Whoosh(r, 0.45f));
                case "bow_draw": return Variants("bow_draw", 3, (i, r) => BowDraw(r)); // (#68)
                case "bow_shoot": return Variants("bow_shoot", 3, (i, r) => BowShoot(r));
                case "hit_flesh": return Variants("hit_flesh", 3, (i, r) => Thud(r, 0.16f, 180f, 0.9f));
                case "chop": return Variants("chop", 4, (i, r) => Chop(r));
                case "hit_hard": return Variants("hit_hard", 3, (i, r) => Thud(r, 0.09f, 1800f, 0.6f));
                case "pickup": return Variants("pickup", 4, (i, r) => Step(r, 0.08f, 1500f, 0.35f));
                case "eat": return Variants("eat", 3, (i, r) => Crunch(r, 0.6f));
                case "drink": return Variants("drink", 2, (i, r) => Gulp(r));
                case "breath": return Variants("breath", 3, (i, r) => Breath(r));
                case "chatter": return Variants("chatter", 2, (i, r) => Chatter(r));
                case "hurt": return Variants("hurt", 3, (i, r) => Grunt(r));
                case "shout": return Variants("shout", 3, (i, r) => Shout(r));
                case "whistle": return Variants("whistle", 2, (i, r) => Whistle(r));
                case "howl": return Variants("howl", 3, (i, r) => Howl(r));
                case "growl": return Variants("growl", 2, (i, r) => Growl(r));
                case "roar": return Variants("roar", 2, (i, r) => Roar(r));
                case "trumpet": return Variants("trumpet", 3, (i, r) => Trumpet(r));
                case "squeak": return Variants("squeak", 2, (i, r) => Squeak(r));
                case "chirp": return Variants("chirp", 4, (i, r) => Chirp(r, i)); // small ground birds (#93)
                case "wings": return Variants("wings", 3, (i, r) => Wings(r, 0.8f + 0.15f * i)); // a flock taking off (#93)
                case "snort": return Variants("snort", 3, (i, r) => Snort(r));
                case "craft": return Variants("craft", 3, (i, r) => Knap(r));
                case "drill": return Variants("drill", 2, (i, r) => Drill(r));
                case "ignite": return new[] { Make("ignite", 1.6f, Ignite(new System.Random(5))) };
                case "sting": return new[] { Make("sting", 6f, Sting()) };
                case "triumph": return new[] { Make("triumph", 9f, Triumph()) };
                // tea (#28)
                case "hiss": return Variants("hiss", 2, (i, r) => Hiss(r, 1.6f));
                case "bubble": return Variants("bubble", 2, (i, r) => Bubbles(r, 2.2f));
                case "clasp": return Variants("clasp", 3, (i, r) => Clasp(r)); // two hands meet
                case "plop": return Variants("plop", 4, (i, r) => Plop(r));
                case "stir": return Variants("stir", 3, (i, r) => Thud(r, 0.05f, 2200f + 400f * i, 0.4f));
                case "sip": return Variants("sip", 2, (i, r) => Sip(r));
                case "pour": return Variants("pour", 2, (i, r) => Splash(r, 0.9f));
                case "crack": return Variants("crack", 2, (i, r) => Crack(r));
                default: return new AudioClip[0];
            }
        }

        private delegate float[] Gen(int index, System.Random rng);

        private static AudioClip[] Variants(string name, int count, Gen gen)
        {
            var arr = new AudioClip[count];
            for (int i = 0; i < count; i++)
            {
                var data = gen(i, new System.Random(name.GetHashCode() + i * 7919));
                arr[i] = Make(name + "_" + i, data.Length / (float)Rate, data);
            }
            return arr;
        }

        private static AudioClip Make(string name, float seconds, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private delegate float SampleFn(float t, System.Random r, ref float state1, ref float state2);

        /// <summary>Seamless loop: generate, then crossfade the end into the start.</summary>
        private static AudioClip Loop(string name, float seconds, SampleFn fn)
        {
            int n = (int)(seconds * Rate);
            int fade = Rate / 2;
            var data = new float[n + fade];
            var rng = new System.Random(name.GetHashCode());
            float s1 = 0f, s2 = 0f;
            for (int i = 0; i < data.Length; i++) data[i] = fn(i / (float)Rate, rng, ref s1, ref s2);
            var outData = new float[n];
            for (int i = 0; i < n; i++)
            {
                float v = data[i];
                if (i < fade)
                {
                    float k = i / (float)fade;
                    v = data[i] * k + data[n + i] * (1f - k);
                }
                outData[i] = v;
            }
            Normalize(outData, 0.8f);
            return Make(name, seconds, outData);
        }

        private static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);

        private static void Normalize(float[] d, float peak)
        {
            float m = 0.0001f;
            foreach (var v in d) m = Mathf.Max(m, Mathf.Abs(v));
            float k = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
        }

        // ---------- loops ----------
        private static float RainSample(float t, System.Random r, ref float lp, ref float prev)
        {
            // a soft hiss with single drops ticking through it
            float n = Noise(r);
            lp += (n - lp) * 0.35f;
            float drop = r.NextDouble() < 0.002 ? Noise(r) * 2.5f : 0f;
            return lp * 0.6f + drop;
        }

        private static float[] Thunder(System.Random r)
        {
            var d = new float[Rate * 4];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                lp += (Noise(r) - lp) * 0.05f;
                lp2 += (lp - lp2) * 0.05f;
                float roll = 0.6f + 0.4f * Mathf.Sin(t * 9f) * Mathf.Sin(t * 3.3f);
                d[i] = lp2 * roll * Mathf.Exp(-t * 0.9f) * Mathf.Min(1f, t * 30f);
            }
            Normalize(d, 0.9f);
            return d;
        }

        private static float WindSample(float t, System.Random r, ref float lp, ref float lp2)
        {
            float gust = 0.55f + 0.45f * Mathf.Sin(t * 0.37f) * Mathf.Sin(t * 0.11f + 1f);
            float cutoff = 0.01f + 0.03f * gust;
            lp += (Noise(r) - lp) * cutoff;
            lp2 += (lp - lp2) * cutoff;
            return lp2 * gust * 6f;
        }

        private static float RiverSample(float t, System.Random r, ref float lp, ref float bp)
        {
            float n = Noise(r);
            lp += (n - lp) * 0.25f;
            bp += (lp - bp) * 0.05f;
            float burble = 0.6f + 0.4f * Mathf.PerlinNoise(t * 3f, 0.3f);
            return (lp - bp) * burble;
        }

        private static float FireSample(float t, System.Random r, ref float lp, ref float pop)
        {
            lp += (Noise(r) - lp) * 0.08f;
            float roar = lp * 0.5f * (0.7f + 0.3f * Mathf.PerlinNoise(t * 2f, 0f));
            if (r.NextDouble() < 0.0009) pop = 1f;
            pop *= 0.992f;
            float crackle = Noise(r) * pop;
            if (r.NextDouble() < 0.00008) pop = 2.5f;
            return roar + crackle * 0.8f;
        }

        private static float NightSample(float t, System.Random r, ref float lp, ref float s2)
        {
            // Very soft wind bed with distant insect-like ticks (late summer).
            lp += (Noise(r) - lp) * 0.008f;
            float tick = 0f;
            float cycle = (t * 3.1f) % 1f;
            if (cycle < 0.04f) tick = Mathf.Sin(t * 2f * Mathf.PI * 4200f) * (1f - cycle / 0.04f) * 0.08f * Mathf.PerlinNoise(t * 0.2f, 5f);
            return lp * 3f + tick;
        }

        private static float VisionSample(float t, System.Random r, ref float lp, ref float s2)
        {
            // A low hum in the ears: two close tones beating slowly, a fifth above that swells, a breath of noise.
            float hum = Mathf.Sin(t * 2f * Mathf.PI * 110f) + Mathf.Sin(t * 2f * Mathf.PI * 110.7f);
            float fifth = Mathf.Sin(t * 2f * Mathf.PI * 165f) * (0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI / 6f));
            lp += (Noise(r) - lp) * 0.01f;
            return hum * 0.12f + fifth * 0.07f + lp * 1.5f;
        }

        // ---------- one shots ----------
        private static float[] Step(System.Random r, float len, float cutoff, float gain)
        {
            int n = (int)(len * Rate);
            var d = new float[n];
            float lp = 0f;
            float a = Mathf.Clamp01(cutoff / Rate * 6.28f);
            float jitter = 0.8f + (float)r.NextDouble() * 0.4f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Exp(-t * 7f) * Mathf.Clamp01(t * 40f);
                lp += (Noise(r) - lp) * a * jitter;
                d[i] = lp * env;
            }
            Normalize(d, gain);
            return d;
        }

        private static float[] SnowStep(System.Random r)
        {
            int n = (int)(0.16f * Rate);
            var d = new float[n];
            float low = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Exp(-t * 7f) * Mathf.Clamp01(t * 35f);
                low += (Noise(r) - low) * 0.09f;
                d[i] = low * env * 0.75f;
            }

            // Small, irregular grains give the soft crunch of compressed snow.
            int grains = 7 + r.Next(5);
            for (int g = 0; g < grains; g++)
            {
                int start = r.Next(n);
                int length = Mathf.Min(Rate / 220, n - start);
                float gain = 0.07f + (float)r.NextDouble() * 0.08f;
                for (int j = 0; j < length; j++)
                    d[start + j] += Noise(r) * Mathf.Exp(-j / (float)length * 7f) * gain;
            }

            Normalize(d, 0.42f);
            return d;
        }

        /// <summary>A red-hot stone into water: a sharp hiss that boils down into seething.</summary>
        private static float[] Hiss(System.Random r, float len)
        {
            int n = (int)(len * Rate);
            var d = new float[n];
            float hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Clamp01(t * 60f) * (Mathf.Exp(-t * 3.5f) * 0.85f + 0.15f * (1f - t));
                float x = Noise(r);
                hp = 0.92f * (hp + x - prev); prev = x; // high-pass: steam is all hiss
                float seethe = Mathf.PerlinNoise(t * 90f, 0.3f) > 0.62f ? Noise(r) * 0.5f : 0f;
                d[i] = (hp * 0.8f + seethe * (1f - env)) * env;
            }
            Normalize(d, 0.55f);
            return d;
        }

        /// <summary>Water coming to the boil: many small bubbles bursting, more as it goes.</summary>
        private static float[] Bubbles(System.Random r, float len)
        {
            int n = (int)(len * Rate);
            var d = new float[n];
            int next = 0;
            while (next < n)
            {
                float t = next / (float)n;
                float f = 600f + (float)r.NextDouble() * 1400f;
                int blen = (int)(Rate * (0.015f + (float)r.NextDouble() * 0.03f));
                for (int j = 0; j < blen && next + j < n; j++)
                {
                    float k = j / (float)blen;
                    d[next + j] += Mathf.Sin(j / (float)Rate * 2f * Mathf.PI * f * (1f + k * 0.8f)) * Mathf.Sin(k * Mathf.PI) * 0.5f;
                }
                next += (int)(Rate * Mathf.Lerp(0.09f, 0.015f, t) * (0.5f + (float)r.NextDouble()));
            }
            float lp = 0f;
            for (int i = 0; i < n; i++) { lp += (Noise(r) - lp) * 0.05f; d[i] += lp * 0.4f * (i / (float)n); }
            Normalize(d, 0.45f);
            return d;
        }

        /// <summary>A berry into a cup: one rising bloop.</summary>
        private static float[] Plop(System.Random r)
        {
            int n = (int)(0.16f * Rate);
            var d = new float[n];
            float f0 = 300f + (float)r.NextDouble() * 150f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                phase += 2f * Mathf.PI * f0 * (1f + 2.2f * t) / Rate;
                d[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 7f) * Mathf.Clamp01(t * 80f) + Noise(r) * 0.05f * Mathf.Exp(-t * 30f);
            }
            Normalize(d, 0.5f);
            return d;
        }

        /// <summary>A careful slurp: air and liquid drawn in.</summary>
        private static float[] Sip(System.Random r)
        {
            int n = (int)(0.5f * Rate);
            var d = new float[n];
            float bp = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Sin(Mathf.Clamp01(t * 1.2f) * Mathf.PI);
                lp += (Noise(r) - lp) * 0.25f;
                bp += (lp - bp) * 0.5f;
                float gurgle = Mathf.Sin(i / (float)Rate * 2f * Mathf.PI * (380f + 120f * Mathf.Sin(t * 40f))) * 0.15f;
                d[i] = (lp - bp * 0.6f) * env * 0.8f + gurgle * env * Mathf.Clamp01(t * 2f - 0.4f);
            }
            Normalize(d, 0.35f);
            return d;
        }

        /// <summary>Clay giving way in the heat: a sharp crack and falling bits.</summary>
        private static float[] Crack(System.Random r)
        {
            int n = (int)(0.7f * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float snap = Mathf.Exp(-t * 60f);
                float bits = Mathf.PerlinNoise(t * 120f, 1.7f) > 0.7f ? Mathf.Exp(-t * 4f) * 0.4f : 0f;
                d[i] = Noise(r) * (snap + bits) + Mathf.Sin(i * 2f * Mathf.PI * 160f / Rate) * snap * 0.5f;
            }
            Normalize(d, 0.7f);
            return d;
        }

        private static float[] Splash(System.Random r, float len)
        {
            int n = (int)(len * Rate);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Exp(-t * 5f) * Mathf.Clamp01(t * 20f);
                lp += (Noise(r) - lp) * 0.35f;
                float bubble = Mathf.Sin(i / (float)Rate * 2f * Mathf.PI * (500f + 900f * t)) * 0.2f * env;
                d[i] = (Noise(r) - lp) * env * 0.7f + bubble;
            }
            Normalize(d, 0.5f);
            return d;
        }

        /// <summary>A short bird call: two to four quick notes, each a rising or falling whistle around 3-5 kHz.</summary>
        private static float[] Chirp(System.Random r, int variant)
        {
            int notes = 2 + variant % 3;
            float noteLen = 0.07f, gap = 0.04f;
            int n = (int)((notes * (noteLen + gap)) * Rate);
            var d = new float[n];
            float baseHz = 3200f + 500f * variant;
            for (int k = 0; k < notes; k++)
            {
                int start = (int)(k * (noteLen + gap) * Rate), len = (int)(noteLen * Rate);
                float from = baseHz * (0.9f + 0.3f * (float)r.NextDouble()), to = from * (k % 2 == 0 ? 1.35f : 0.75f);
                float phase = 0f;
                for (int i = 0; i < len && start + i < n; i++)
                {
                    float t = i / (float)len;
                    phase += Mathf.Lerp(from, to, t) * Mathf.PI * 2f / Rate;
                    d[start + i] = Mathf.Sin(phase) * Mathf.Sin(t * Mathf.PI);
                }
            }
            Normalize(d, 0.45f);
            return d;
        }

        /// <summary>Many small wings at once: soft noise chopped at a flutter rate that fades out as the flock leaves.</summary>
        private static float[] Wings(System.Random r, float len)
        {
            int n = (int)(len * Rate);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Min(1f, t * 12f) * (1f - t) * (1f - t);
                float flutter = 0.5f + 0.5f * Mathf.Sin(i / (float)Rate * Mathf.PI * 2f * (13f + 3f * t) + 4f * Mathf.Sin(t * 9f));
                lp += (Noise(r) - lp) * 0.18f;
                d[i] = lp * flutter * env;
            }
            Normalize(d, 0.5f);
            return d;
        }

        private static float[] Whoosh(System.Random r, float len)
        {
            int n = (int)(len * Rate);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Sin(t * Mathf.PI);
                float cut = 0.02f + 0.2f * env;
                lp += (Noise(r) - lp) * cut;
                d[i] = lp * env * env;
            }
            Normalize(d, 0.5f);
            return d;
        }

        /// <summary>Wood creaking in short ticks that come faster as the bow bends (#68).</summary>
        private static float[] BowDraw(System.Random r)
        {
            int n = (int)(0.9f * Rate);
            var d = new float[n];
            float next = 0.05f, last = -1f, pitch = 300f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                if (t >= next) { last = t; pitch = 260f + 200f * (float)r.NextDouble(); next = t + Mathf.Lerp(0.09f, 0.03f, t / 0.9f) * (0.6f + 0.8f * (float)r.NextDouble()); }
                if (last < 0f) continue;
                float a = t - last;
                d[i] = Mathf.Exp(-a * 160f) * (Mathf.Sin(a * 2f * Mathf.PI * pitch) + 0.3f * Noise(r)) * Mathf.Clamp01((0.9f - t) * 8f);
            }
            Normalize(d, 0.3f);
            return d;
        }

        /// <summary>The string slaps home and hums, and the arrow hisses off (#68).</summary>
        private static float[] BowShoot(System.Random r)
        {
            int n = (int)(0.45f * Rate);
            var d = new float[n];
            float lp = 0f, hum = 95f + 20f * (float)r.NextDouble();
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += (Noise(r) - lp) * 0.35f;
                float tone = Mathf.Sin(t * 2f * Mathf.PI * hum) + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * hum * 2.02f) + 0.25f * Mathf.Sin(t * 2f * Mathf.PI * hum * 3.05f);
                d[i] = tone * 0.5f * Mathf.Exp(-t * 16f) + lp * 1.2f * Mathf.Exp(-t * 70f) + lp * 0.35f * Mathf.Clamp01(t * 30f) * Mathf.Exp(-t * 10f);
            }
            Normalize(d, 0.75f);
            return d;
        }

        /// <summary>An axe biting into a trunk: a sharp crack, then the hollow knock of the wood.</summary>
        private static float[] Chop(System.Random r)
        {
            int n = (int)(0.26f * Rate);
            var d = new float[n];
            float f1 = 140f + (float)r.NextDouble() * 50f, f2 = f1 * 2.9f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += (Noise(r) - lp) * 0.5f;
                float crack = lp * Mathf.Exp(-t * 90f);
                float body = Mathf.Sin(t * 2f * Mathf.PI * f1) * Mathf.Exp(-t * 20f)
                             + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * f2) * Mathf.Exp(-t * 34f);
                d[i] = crack * 1.2f + body * 0.8f;
            }
            Normalize(d, 0.95f);
            return d;
        }

        private static float[] Thud(System.Random r, float len, float freq, float gain)
        {
            int n = (int)(len * Rate);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Exp(-t * 9f);
                float f = freq * (1f - 0.5f * t);
                lp += (Noise(r) - lp) * 0.2f;
                d[i] = (Mathf.Sin(i / (float)Rate * 2f * Mathf.PI * f) * 0.7f + lp * 0.6f) * env;
            }
            Normalize(d, gain);
            return d;
        }

        // skin on skin: a soft slap over a low, short knock
        private static float[] Clasp(System.Random r)
        {
            var d = Thud(r, 0.16f, 150f + 30f * (float)r.NextDouble(), 0.5f);
            var slap = Step(r, 0.07f, 2000f, 0.4f);
            for (int i = 0; i < slap.Length; i++) d[i] += slap[i];
            return d;
        }

        private static float[] Crunch(System.Random r, float len)
        {
            int n = (int)(len * Rate);
            var d = new float[n];
            for (int b = 0; b < 4; b++)
            {
                int start = (int)(n * (b / 4f + (float)r.NextDouble() * 0.05f));
                int blen = Rate / 12;
                float lp = 0f;
                for (int i = 0; i < blen && start + i < n; i++)
                {
                    float env = Mathf.Exp(-i / (float)blen * 6f);
                    lp += (Noise(r) - lp) * 0.5f;
                    d[start + i] += (Noise(r) - lp) * env;
                }
            }
            Normalize(d, 0.4f);
            return d;
        }

        private static float[] Gulp(System.Random r)
        {
            int n = Rate;
            var d = new float[n];
            for (int g = 0; g < 3; g++)
            {
                int start = (int)(n * (0.05f + g * 0.3f));
                int len = Rate / 7;
                float f0 = 260f + (float)r.NextDouble() * 60f;
                for (int i = 0; i < len && start + i < n; i++)
                {
                    float t = i / (float)len;
                    float env = Mathf.Sin(t * Mathf.PI);
                    d[start + i] += Mathf.Sin((start + i) / (float)Rate * 2f * Mathf.PI * (f0 + 300f * t)) * env;
                }
            }
            Normalize(d, 0.45f);
            return d;
        }

        private static float[] Breath(System.Random r)
        {
            int n = (int)(1.3f * Rate);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float inhale = t < 0.45f ? Mathf.Sin(t / 0.45f * Mathf.PI) : 0f;
                float exhale = t >= 0.5f ? Mathf.Sin((t - 0.5f) / 0.5f * Mathf.PI) : 0f;
                lp += (Noise(r) - lp) * (inhale > 0 ? 0.25f : 0.12f);
                d[i] = lp * (inhale * 0.7f + exhale);
            }
            Normalize(d, 0.35f);
            return d;
        }

        private static float[] Chatter(System.Random r)
        {
            int n = (int)(1.2f * Rate);
            var d = new float[n];
            int clicks = 9 + r.Next(5);
            for (int c = 0; c < clicks; c++)
            {
                int start = (int)(n * (c / (float)clicks) + r.Next(400));
                for (int i = 0; i < 260 && start + i < n; i++)
                    d[start + i] += Noise(r) * Mathf.Exp(-i / 40f);
            }
            Normalize(d, 0.35f);
            return d;
        }

        private static float[] Grunt(System.Random r)
        {
            int n = (int)(0.35f * Rate);
            var d = new float[n];
            float f0 = 120f + (float)r.NextDouble() * 30f;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Sin(Mathf.Sqrt(t) * Mathf.PI);
                float ph = i / (float)Rate * 2f * Mathf.PI * f0 * (1f - 0.25f * t);
                float voice = Mathf.Sign(Mathf.Sin(ph)) * 0.3f + Mathf.Sin(ph * 2f) * 0.3f;
                lp += (voice + Noise(r) * 0.3f - lp) * 0.15f;
                d[i] = lp * env;
            }
            Normalize(d, 0.6f);
            return d;
        }

        // A call to find the others (#97): "hoo-AH", a voiced vowel, the second syllable louder and brighter.
        private static float[] Shout(System.Random r)
        {
            int n = (int)(1.2f * Rate);
            var d = new float[n];
            float baseF = 200f + (float)r.NextDouble() * 60f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                bool first = t < 0.38f;
                if (!first && t < 0.46f) continue; // breath between the syllables
                float k = first ? t / 0.38f : (t - 0.46f) / 0.74f;
                float env = Mathf.Clamp01(k * 8f) * Mathf.Clamp01((1f - k) * (first ? 5f : 2.5f));
                float f = baseF * (first ? 0.9f + 0.1f * k : 1.15f - 0.25f * k * k) * (1f + 0.01f * Mathf.Sin(t * 2f * Mathf.PI * 6f));
                phase += 2f * Mathf.PI * f / Rate;
                float bright = first ? 0.25f : 0.6f;
                float v = Mathf.Sin(phase) + bright * (0.7f * Mathf.Sin(phase * 2f) + 0.5f * Mathf.Sin(phase * 3f)
                    + 0.3f * Mathf.Sin(phase * 4f) + 0.15f * Mathf.Sin(phase * 5f));
                d[i] = (v + ((float)r.NextDouble() * 2f - 1f) * 0.05f) * env * (first ? 0.7f : 1f);
            }
            float lp = 0f;
            for (int i = 0; i < n; i++) { lp += (d[i] - lp) * 0.5f; d[i] = lp; }
            int delay = (int)(0.28f * Rate);
            for (int i = n - 1; i >= delay; i--) d[i] += d[i - delay] * 0.25f;
            Normalize(d, 0.8f);
            return d;
        }

        // A two-note whistle through the fingers (#97): up, then down. Carries further than a shout.
        private static float[] Whistle(System.Random r)
        {
            int n = (int)(0.95f * Rate);
            var d = new float[n];
            float f0 = 1700f + (float)r.NextDouble() * 300f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                bool first = t < 0.36f;
                if (!first && t < 0.46f) continue;
                float k = first ? t / 0.36f : (t - 0.46f) / 0.49f;
                float env = Mathf.Clamp01(k * 10f) * Mathf.Clamp01((1f - k) * 6f);
                float f = first ? Mathf.Lerp(f0, f0 * 1.35f, k) : Mathf.Lerp(f0 * 1.35f, f0 * 1.05f, k);
                phase += 2f * Mathf.PI * f / Rate;
                d[i] = (Mathf.Sin(phase) + 0.05f * Mathf.Sin(phase * 2f) + ((float)r.NextDouble() * 2f - 1f) * 0.04f) * env;
            }
            Normalize(d, 0.7f);
            return d;
        }

        private static float[] Howl(System.Random r)
        {
            float len = 3.2f + (float)r.NextDouble();
            int n = (int)(len * Rate);
            var d = new float[n];
            float baseF = 380f + (float)r.NextDouble() * 120f;
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Clamp01(t * 6f) * Mathf.Clamp01((1f - t) * 3f);
                float f = baseF * (0.75f + 0.35f * Mathf.Sin(Mathf.Min(t * 2.2f, 1f) * Mathf.PI * 0.5f) - 0.2f * Mathf.Max(0f, t - 0.7f));
                f *= 1f + 0.012f * Mathf.Sin(i / (float)Rate * 2f * Mathf.PI * 5.5f);
                phase += 2f * Mathf.PI * f / Rate;
                d[i] = (Mathf.Sin(phase) + 0.25f * Mathf.Sin(phase * 2f) + 0.08f * Mathf.Sin(phase * 3f)) * env;
            }
            // Distance: soft lowpass + echo
            float lp = 0f;
            for (int i = 0; i < n; i++) { lp += (d[i] - lp) * 0.3f; d[i] = lp; }
            int delay = (int)(0.32f * Rate);
            for (int i = n - 1; i >= delay; i--) d[i] += d[i - delay] * 0.35f;
            Normalize(d, 0.6f);
            return d;
        }

        private static float[] Growl(System.Random r)
        {
            int n = (int)(1.1f * Rate);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Sin(t * Mathf.PI);
                float am = 0.5f + 0.5f * Mathf.Sin(i / (float)Rate * 2f * Mathf.PI * 28f);
                lp += (Noise(r) - lp) * 0.04f;
                d[i] = (lp * 4f * am + Mathf.Sin(i / (float)Rate * 2f * Mathf.PI * 85f) * 0.3f * am) * env;
            }
            Normalize(d, 0.6f);
            return d;
        }

        /// <summary>A bear's roar: longer and deeper than a growl, a falling chest tone under rough breath.</summary>
        private static float[] Roar(System.Random r)
        {
            int n = (int)(1.7f * Rate);
            var d = new float[n];
            float lp = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Pow(Mathf.Sin(Mathf.Min(1f, t * 1.6f) * Mathf.PI * 0.5f), 0.5f) * (1f - t * t);
                float am = 0.6f + 0.4f * Mathf.Sin(i / (float)Rate * 2f * Mathf.PI * 17f);
                lp += (Noise(r) - lp) * 0.025f;
                phase += 2f * Mathf.PI * Mathf.Lerp(70f, 48f, t) / Rate;
                d[i] = (lp * 5f * am + (Mathf.Sin(phase) * 0.45f + Mathf.Sin(phase * 2f) * 0.2f) * am) * env;
            }
            Normalize(d, 0.8f);
            return d;
        }

        /// <summary>Mammoth call: a brassy, rasping blast that rises and falls, with breath noise.</summary>
        private static float[] Trumpet(System.Random r)
        {
            int n = (int)(1.6f * Rate);
            var d = new float[n];
            float f0 = 360f + (float)r.NextDouble() * 140f, phase = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Clamp01(t * 12f) * (1f - t * t * t);
                phase += 2f * Mathf.PI * f0 * (1f + 0.25f * Mathf.Sin(t * Mathf.PI)) / Rate;
                float s = Mathf.Sin(phase) + 0.6f * Mathf.Sin(2f * phase) + 0.45f * Mathf.Sin(3f * phase) + 0.3f * Mathf.Sin(4f * phase) + 0.2f * Mathf.Sin(5f * phase);
                s = Mathf.Clamp(s * 1.6f, -1f, 1f);
                lp += (Noise(r) - lp) * 0.3f;
                d[i] = (s * 0.8f + lp * 0.25f) * env;
            }
            Normalize(d, 0.85f);
            return d;
        }

        /// <summary>A reindeer's alarm snort: a short hard burst of breath through the nose over a low grunt.</summary>
        private static float[] Snort(System.Random r)
        {
            int n = (int)((0.3f + (float)r.NextDouble() * 0.12f) * Rate);
            var d = new float[n];
            float lp = 0f, f0 = 95f + (float)r.NextDouble() * 30f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Clamp01(t * 30f) * Mathf.Pow(1f - t, 2.2f);
                lp += (Noise(r) - lp) * 0.22f;
                d[i] = (lp * 1.4f + Mathf.Sin(i / (float)Rate * 2f * Mathf.PI * f0) * 0.35f) * env;
            }
            Normalize(d, 0.7f);
            return d;
        }

        private static float[] Squeak(System.Random r)
        {
            int n = (int)(0.18f * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                d[i] = Mathf.Sin(i / (float)Rate * 2f * Mathf.PI * (2200f + 900f * Mathf.Sin(t * Mathf.PI))) * Mathf.Sin(t * Mathf.PI);
            }
            Normalize(d, 0.3f);
            return d;
        }

        private static float[] Knap(System.Random r)
        {
            int n = (int)(0.25f * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Exp(-t * 30f);
                d[i] = (Noise(r) * 0.6f + Mathf.Sin(i / (float)Rate * 2f * Mathf.PI * 3100f) * 0.5f) * env;
            }
            Normalize(d, 0.6f);
            return d;
        }

        private static float[] Drill(System.Random r)
        {
            int n = (int)(1.0f * Rate);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float am = 0.4f + 0.6f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f));
                lp += (Noise(r) - lp) * 0.3f;
                d[i] = (Noise(r) - lp) * am;
            }
            Normalize(d, 0.35f);
            return d;
        }

        private static float[] Ignite(System.Random r)
        {
            int n = (int)(1.6f * Rate);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Clamp01(t * 3f) * Mathf.Exp(-Mathf.Max(0f, t - 0.4f) * 2f);
                lp += (Noise(r) - lp) * (0.02f + 0.1f * t);
                d[i] = lp * env * 3f;
            }
            Normalize(d, 0.7f);
            return d;
        }

        /// <summary>A slow, low moment for a great hunt: deep open fifths over a soft drum pulse.</summary>
        private static float[] Triumph()
        {
            int n = 9 * Rate;
            var d = new float[n];
            float[] freqs = { 82.41f, 123.47f, 164.81f, 246.94f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Clamp01(t / 2f) * Mathf.Clamp01((9f - t) / 4f);
                float v = 0f;
                for (int k = 0; k < freqs.Length; k++)
                    v += Mathf.Sin(t * 2f * Mathf.PI * freqs[k] * (1f + 0.002f * k)) * (k == 0 ? 0.5f : 0.25f) * Mathf.Clamp01((t - k * 0.8f) * 1.5f);
                float beat = t % 1.5f;
                float drum = Mathf.Sin(beat * 2f * Mathf.PI * 55f) * Mathf.Exp(-beat * 9f) * 0.4f * Mathf.Clamp01((t - 2f) / 2f);
                d[i] = (v + drum) * env;
            }
            Normalize(d, 0.35f);
            return d;
        }

        /// <summary>A short, quiet musical moment for the first fire: soft open fifths.</summary>
        private static float[] Sting()
        {
            int n = 6 * Rate;
            var d = new float[n];
            float[] freqs = { 110f, 164.81f, 220f, 329.63f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Clamp01(t / 1.5f) * Mathf.Clamp01((6f - t) / 2.5f);
                float v = 0f;
                for (int k = 0; k < freqs.Length; k++)
                    v += Mathf.Sin(t * 2f * Mathf.PI * freqs[k] * (1f + 0.002f * k)) * (k == 0 ? 0.5f : 0.3f) * Mathf.Clamp01((t - k * 0.4f) * 2f);
                d[i] = v * env;
            }
            Normalize(d, 0.35f);
            return d;
        }
    }
}
