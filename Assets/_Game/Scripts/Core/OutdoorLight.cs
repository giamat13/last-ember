using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>
    /// All the light outdoors at one moment, worked out together from the baked sky (<see cref="SkyAtmosphere"/>): sun, moon,
    /// blue sky, clouds, and light thrown back by the ground. Colours are linear and can be brighter than 1.
    /// </summary>
    public struct OutdoorLight
    {
        /// <summary>Towards the sun and the moon.</summary>
        public Vector3 sunDir, moonDir;
        /// <summary>Sun and moon above the air, after the eye got used to the hour.</summary>
        public float sunPower;
        public Color moonPower;
        /// <summary>Direct light on the ground.</summary>
        public Color sun, moon;
        /// <summary>Light from above, from the side and from below.</summary>
        public Color up, side, ground;
        /// <summary>Sky light on the tops of clouds, light from the land on their bases.</summary>
        public Color skyLight, landLight;
        /// <summary>The sky's own faint glow at night.</summary>
        public Color night;
        /// <summary>How closed the clouds are, and how bright they are overhead then.</summary>
        public float overcast;
        public Color overcastSky;
        private SkyAtmosphere air;

        /// <param name="moonShare">Moonlight 0..1: phase and height (GameClock.MoonLight).</param>
        /// <param name="snow">How much of the land is white, 0..1.</param>
        public static OutdoorLight At(TimeSettings s, Vector3 sunDir, Vector3 moonDir, float moonShare, float moonRed,
            float overcast, float sunBlock, float snow)
        {
            var a = s.atmosphere;
            float elevation = Mathf.Asin(Mathf.Clamp(sunDir.y, -1f, 1f)) * Mathf.Rad2Deg, dark = Mathf.Clamp01(-elevation / 6f);
            var o = new OutdoorLight { air = a, sunDir = sunDir, moonDir = moonDir, overcast = overcast };
            o.sunPower = s.sunlight * s.eyeAdaptation.Evaluate(elevation);
            o.sun = SkyAtmosphere.Read(a.sun, sunDir.y) * o.sunPower;
            Color moonColor = Color.Lerp(s.moonColor, s.eclipseMoonColor, moonRed).linear;
            o.moonPower = moonColor * (s.moonMaxIntensity * moonShare * dark * Mathf.Lerp(1f, s.eclipseMoonLight, moonRed));
            o.moon = SkyAtmosphere.Read(a.sun, Mathf.Max(moonDir.y, 0.05f)) * o.moonPower;

            Color Sky(Color[] t) => SkyAtmosphere.Read(t, sunDir.y) * (Mathf.PI * o.sunPower) + SkyAtmosphere.Read(t, moonDir.y) * o.moonPower * Mathf.PI;
            o.up = Sky(a.up); o.side = Sky(a.side);
            Color fallen = o.sun * Mathf.Max(0f, sunDir.y) + o.moon * Mathf.Max(0f, moonDir.y);

            // under a closed cover all light is grey and comes from everywhere above
            Color under = fallen + o.up;
            float grey = under.grayscale;
            under = Color.Lerp(under, new Color(grey * 0.97f, grey, grey * 1.04f), 0.8f) * s.overcastLight;
            o.overcastSky = under * (9f / 7f);
            o.sun *= 1f - overcast * sunBlock; o.moon *= 1f - overcast * sunBlock;
            fallen *= 1f - overcast * sunBlock;
            o.up = Color.Lerp(o.up, under, overcast); o.side = Color.Lerp(o.side, under * 0.4f, overcast);

            Color bounce = Mul(Color.Lerp(s.groundTint, s.snowTint, snow).linear, fallen + o.up);
            // what the clouds get, before the eye helps
            o.skyLight = o.up; o.landLight = bounce;
            float boost = s.shadeBoost.Evaluate(elevation);
            o.up *= boost; o.side = (o.side + bounce * 0.5f) * boost; o.ground = bounce * boost;

            // never quite black: on every screen you must see a little
            o.night = s.nightSky.linear * dark;
            Color floor = s.nightAmbient.linear * Mathf.Lerp(s.moonlessAmbient, s.fullMoonAmbient, moonShare);
            if (moonRed > 0f)
            {
                // the eclipse reddens the whole night
                floor = Color.Lerp(floor, moonColor * floor.grayscale * 1.6f, moonRed);
                o.night = Color.Lerp(o.night, moonColor * o.night.grayscale * 1.6f, moonRed);
            }
            o.up = AtLeast(o.up, floor); o.side = AtLeast(o.side, floor * 0.7f); o.ground = AtLeast(o.ground, floor * 0.35f);
            o.overcastSky = AtLeast(o.overcastSky, floor);
            return o;
        }

        /// <summary>The sky just above the horizon in this direction: what far things fade into.</summary>
        public Color Horizon(Vector3 view)
        {
            Color c = air.Horizon(view, sunDir) * (Mathf.PI * sunPower) + Mul(air.Horizon(view, moonDir), moonPower) * Mathf.PI + night * 1.8f;
            return Color.Lerp(c, overcastSky / 3f, overcast);
        }

        /// <summary>Never darker than the floor, which vanishes in brighter light: dusk fades into night without a bump.</summary>
        private static Color AtLeast(Color c, Color floor) => new Color(Mathf.Sqrt(c.r * c.r + floor.r * floor.r),
            Mathf.Sqrt(c.g * c.g + floor.g * floor.g), Mathf.Sqrt(c.b * c.b + floor.b * floor.b), 1f);

        public static Color Mul(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, 1f);

        /// <summary>Gives a light this linear colour (Unity keeps a light's colour and strength apart).</summary>
        public static void Set(Light light, Color linear)
        {
            float power = Mathf.Max(linear.r, linear.g, linear.b);
            light.enabled = power > 0.0005f;
            if (!light.enabled) { light.intensity = 0f; return; }
            linear.a = 1f;
            light.intensity = power;
            light.color = new Color(linear.r / power, linear.g / power, linear.b / power, 1f).gamma;
        }
    }
}
