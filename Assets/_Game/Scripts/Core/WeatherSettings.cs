using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>Which footprint something leaves in the snow. Saved by number in assets: only add at the end.</summary>
    public enum TrackKind { None = 0, Human = 1, Hoof = 2, Paw = 3, Hare = 4, Bear = 5, Mammoth = 6 }

    /// <summary>Snowfall, blizzards, the long winter storm and the snow on the ground (#126, #145, #61).</summary>
    [CreateAssetMenu(menuName = "Last Ember/Weather Settings")]
    public class WeatherSettings : ScriptableObject
    {
        [Header("Snowfall")]
        [Tooltip("Share of the time it snows, through the year (0 = first day of spring, 0.75 = first day of winter).")]
        public AnimationCurve snowChance = new AnimationCurve(
            new Keyframe(0f, 0.3f), new Keyframe(0.15f, 0.1f), new Keyframe(0.25f, 0f), new Keyframe(0.55f, 0f),
            new Keyframe(0.65f, 0.15f), new Keyframe(0.75f, 0.4f), new Keyframe(0.88f, 0.5f), new Keyframe(1f, 0.4f));
        [Tooltip("Game hours a typical snowy or clear spell lasts.")]
        public float spellHours = 9f;
        [Tooltip("How far above the snow line the sky noise must be for the heaviest snow.")]
        public float heavySnowExcess = 0.22f;
        [Tooltip("How far above the snow line a snowfall turns into a blizzard (only cold, snowy times get there).")]
        public float blizzardExcess = 0.27f;
        [Tooltip("Above this air temperature (°C, no wind) no snow falls.")]
        public float snowMaxTemperature = 1f;

        [Header("The long storm (#145)")]
        [Tooltip("Chance that a winter has one long blizzard.")]
        [Range(0f, 1f)] public float stormChancePerWinter = 0.6f;
        public float stormDays = 3f;
        [Tooltip("Game hours the storm takes to build up and to die down.")]
        public float stormRampHours = 5f;
        [Tooltip("Game hours before the storm when the sky turns heavy and the wind rises.")]
        public float stormWarningHours = 8f;

        [Header("Spring flood (#144)")]
        [Tooltip("Chance that a spring has a flood.")]
        [Range(0f, 1f)] public float floodChancePerSpring = 0.5f;
        public float floodDays = 6f;
        [Tooltip("Metres the water rises above its normal level at the peak.")]
        public float floodRise = 1.6f;

        [Header("Strong wind (#125)")]
        [Tooltip("Chance that a half day has a spell of strong wind.")]
        [Range(0f, 1f)] public float galeChancePerHalfDay = 0.3f;
        public float galeHours = 5f;
        [Tooltip("Game hours the wind takes to rise and to drop.")]
        public float galeRampHours = 1f;
        [Tooltip("Wind added by a spell of strong wind (0..1 wind strength).")]
        public float galeWind = 0.6f;

        [Header("Clouds, rain and fog (#60, #123, #124)")]
        [Range(0f, 1f)] public float cloudChance = 0.45f;
        public float cloudHours = 7f;
        [Tooltip("Overcast (0..1) under a full cloud cover without rain.")]
        public float cloudOvercast = 0.75f;
        [Range(0f, 1f)] public float rainChancePerHalfDay = 0.22f;
        public float rainHours = 4f;
        public float rainFog = 0.012f;
        [Tooltip("The same in the picture: heavy rain hides hills a kilometre away, not the trees next to you.")]
        public float rainVeil = 0.0035f;
        public float rainWind = 0.1f;
        public float rainDropsPerSecond = 900f;
        [Range(0f, 1f)] public float fogChancePerDay = 0.25f;
        [Tooltip("Hours of the day between which the morning fog may start.")]
        public Vector2 fogStartHours = new Vector2(3f, 6f);
        public float fogHours = 4f;
        [Tooltip("Extra fog density in thick fog (0.07 = you see about 40 m).")]
        public float mistFog = 0.07f;

        [Header("Lightning (#193)")]
        [Range(0f, 1f)] public float thunderChancePerDay = 0.12f;
        public float thunderHours = 3f;
        public float thunderMinTemperature = 4f;
        public float strikeSlotHours = 0.25f;
        [Range(0f, 1f)] public float strikeChancePerSlot = 0.08f;
        public float strikeCellMetres = 96f;
        [Tooltip("A strike lights the nearest tree within this distance.")]
        public float strikeTreeReach = 25f;
        public float treeBurnHours = 1.5f;
        [Tooltip("The campfire prefab: a burning tree borrows its flames and smoke.")]
        public Component fireLook;

        [Header("Snow on the ground")]
        [Tooltip("Metres of snow an hour of the heaviest snowfall adds.")]
        public float snowfallPerHour = 0.03f;
        [Tooltip("Metres of snow that melt per hour for each degree above zero.")]
        public float meltPerDegreeHour = 0.004f;
        public float maxDepth = 0.6f;
        [Tooltip("Depth (m) that hides flat ground completely.")]
        public float fullCoverDepth = 0.08f;
        [Tooltip("Depth (m) at which the grass starts to vanish, and at which it is gone.")]
        public Vector2 grassBuriedDepth = new Vector2(0.06f, 0.3f);
        [Tooltip("Share of walking speed lost in snow this deep (m) or deeper, for a person of normal build.")]
        public float deepSnowDepth = 0.5f;
        [Range(0f, 1f)] public float deepSnowSlowdown = 0.35f;

        [Header("Sky")]
        [Tooltip("Extra fog density at the heaviest snowfall, and in a blizzard (0.25 = you see about 12 m).")]
        public float snowFog = 0.02f;
        [Tooltip("The same in the picture.")]
        public float snowVeil = 0.009f;
        public float blizzardFog = 0.25f;
        [Tooltip("Colour the fog turns to under a snowy sky (darkened by the time of day like the normal fog).")]
        public Color snowFogColor = new Color(0.78f, 0.8f, 0.84f);
        [Tooltip("Share of the direct sunlight a fully overcast sky blocks.")]
        [Range(0f, 1f)] public float overcastSunBlock = 0.8f;
        [Range(0f, 1f)] public float overcastSkyDim = 0.55f;
        [Tooltip("Wind added by snowfall and by a blizzard (0..1 wind strength).")]
        public float snowWind = 0.15f;
        public float blizzardWind = 0.6f;

        [Header("Snowflakes")]
        [Tooltip("Transparent particle material for the flakes (soft dot).")]
        public Material flakeMaterial;
        [Tooltip("Flakes per second at the heaviest snowfall, at full particle quality.")]
        public float flakesPerSecond = 500f;
        public float blizzardFlakesPerSecond = 1300f;
        public int maxFlakes = 6000;
        public Vector2 flakeSize = new Vector2(0.015f, 0.035f);
        public float fallSpeed = 1.1f;
        [Tooltip("How fast (m/s) a blizzard drives the flakes sideways.")]
        public float blizzardDrift = 11f;

        [Header("Tracks (#61)")]
        public TrackStyle[] tracks =
        {
            new TrackStyle(), // None
            new TrackStyle { length = 0.27f, width = 0.12f, stride = 0.72f, side = 0.11f },  // Human
            new TrackStyle { length = 0.11f, width = 0.11f, stride = 0.75f, side = 0.12f },  // Hoof (reindeer)
            new TrackStyle { length = 0.11f, width = 0.09f, stride = 0.7f, side = 0.06f },   // Paw (wolf)
            new TrackStyle { length = 0.25f, width = 0.16f, stride = 1.1f, side = 0f },      // Hare (a group of four)
            new TrackStyle { length = 0.3f, width = 0.18f, stride = 0.9f, side = 0.2f },     // Bear
            new TrackStyle { length = 0.48f, width = 0.48f, stride = 1.6f, side = 0.45f },   // Mammoth
        };
        public Material trackMaterial;
        [Tooltip("Tracks on screen at most, at full particle quality.")]
        public int maxTracks = 500;
        [Tooltip("Only walkers this close (m) to the camera leave tracks.")]
        public float trackRadius = 60f;
        [Tooltip("Least snow (m) that takes a print.")]
        public float minTrackDepth = 0.01f;
        [Tooltip("Share of a print that wind and settling smooth away per game hour, with no snowfall.")]
        public float trackFadePerHour = 0.03f;
        [Tooltip("Share of a print that an hour of heavy snowfall fills, and an hour of blizzard.")]
        public float trackFillPerSnowHour = 0.8f;
        public float trackFillPerBlizzardHour = 2.5f;
        [Tooltip("Longer-lasting prints for a hunter at full Perception (0.75 = +75%).")]
        public float trackPerceptionBonus = 0.75f;

        [Header("Track depth and mud (#97)")]
        [Tooltip("How much deeper a print is when you press down on purpose (crouch key), and when running.")]
        public float pressedDepth = 1.8f;
        public float runDepth = 1.3f;
        [Tooltip("Faster than this (m/s) a walker runs: longer strides between prints.")]
        public float runSpeed = 4.2f;
        public float runStride = 1.7f;
        [Tooltip("Depth where a print turns from shallow to normal, and from normal to deep.")]
        public Vector2 depthSteps = new Vector2(0.8f, 1.5f);
        [Tooltip("How dark a shallow, normal and deep print shows.")]
        public float[] depthAlpha = { 0.5f, 0.8f, 1f };
        [Tooltip("Colour of a print in mud (the snow print texture tinted).")]
        public Color mudTrackColor = new Color(0.28f, 0.19f, 0.11f, 1f);
        [Tooltip("Ground up to this high (m) above the water is wet mud that takes prints.")]
        public float mudAboveWater = 1.3f;
        [Tooltip("Game hours of full rain until the ground looks soaked, and until it looks dry again.")]
        public float soakHours = 0.5f, dryHours = 5f;
        [Tooltip("Rain this strong (0-1) softens any earth into mud that takes prints.")]
        public float mudRain = 0.35f;
        [Tooltip("Share of a mud print that settles per game hour, and that an hour of hard rain washes away.")]
        public float mudFadePerHour = 0.02f;
        public float mudWashPerRainHour = 0.25f;

        /// <summary>How deep a print sinks: a heavier body, pressing down and running all go deeper.</summary>
        public float PrintDepth(float scale, float body, bool pressed, bool running) =>
            scale * body * (pressed ? pressedDepth : 1f) * (running ? runDepth : 1f);

        /// <summary>0 shallow, 1 normal, 2 deep.</summary>
        public int DepthTier(float depth) => depth < depthSteps.x ? 0 : depth < depthSteps.y ? 1 : 2;

        [System.Serializable]
        public struct TrackStyle
        {
            public float length, width;
            [Tooltip("Metres walked between two prints.")]
            public float stride;
            [Tooltip("How far (m) left and right prints sit from the line of travel.")]
            public float side;
        }

        public TrackStyle Track(TrackKind k) => tracks != null && (int)k < tracks.Length ? tracks[(int)k] : default;
    }
}
