using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>
    /// Real sky geometry. Equatorial vectors use the astronomy frame (x = spring equinox, z = north celestial pole).
    /// World vectors use the game frame (x = east, y = up, z = north).
    /// "Date" = the equator and equinox of the game's epoch (precessed), where the sun and moon are computed.
    /// </summary>
    public static class SkyMath
    {
        /// <summary>Tilt of Earth's axis (degrees). It drifted under 1 degree since the Ice Age; kept constant.</summary>
        public const float ObliquityDeg = 23.44f;
        /// <summary>Precession of the equinoxes (arcsec per year): Earth's axis traces a circle every ~25,800 years.</summary>
        public const float PrecessionArcsecPerYear = 50.29f;

        private static readonly Vector3 EclipticPoleJ2000 =
            new Vector3(0f, -Mathf.Sin(ObliquityDeg * Mathf.Deg2Rad), Mathf.Cos(ObliquityDeg * Mathf.Deg2Rad));

        /// <summary>J2000 equatorial -> equatorial of the epoch <paramref name="yearsAgo"/> (rows: equinox, 90 deg east, pole).</summary>
        public static Matrix4x4 Precession(float yearsAgo)
        {
            Vector3 pole = Rotate(Vector3.forward, EclipticPoleJ2000, yearsAgo * PrecessionArcsecPerYear / 3600f * Mathf.Deg2Rad);
            Vector3 x = Vector3.Cross(pole, EclipticPoleJ2000).normalized; // the equinox lies on both the equator and the ecliptic
            Vector3 y = Vector3.Cross(pole, x);
            var m = Matrix4x4.identity;
            m.SetRow(0, x); m.SetRow(1, y); m.SetRow(2, pole);
            return m;
        }

        /// <summary>The epoch's north celestial pole, in J2000 coordinates.</summary>
        public static Vector3 PoleOfEpochJ2000(float yearsAgo) => (Vector3)Precession(yearsAgo).GetRow(2);

        /// <summary>Direction of an ecliptic longitude (radians, latitude 0) in the date equatorial frame.</summary>
        public static Vector3 EclipticToEquatorial(float longitude)
        {
            float e = ObliquityDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(longitude), Mathf.Sin(longitude) * Mathf.Cos(e), Mathf.Sin(longitude) * Mathf.Sin(e));
        }

        /// <summary>Sun's ecliptic longitude: 0 at the start of spring (the equinox), one turn per game year.</summary>
        public static float SunLongitude(float yearFraction) => yearFraction * Mathf.PI * 2f;

        /// <summary>Moon's ecliptic longitude: the phase angle ahead of the sun (0 = new moon, pi = full moon).</summary>
        public static float MoonLongitude(float yearFraction, float phaseAngle) => SunLongitude(yearFraction) + phaseAngle;

        /// <summary>Local sidereal time (radians): the sun crosses the south meridian at 12:00.</summary>
        public static float SiderealTime(float hour, float yearFraction)
        {
            Vector3 sun = EclipticToEquatorial(SunLongitude(yearFraction));
            return Mathf.Atan2(sun.y, sun.x) + (hour - 12f) / 24f * Mathf.PI * 2f;
        }

        /// <summary>Date equatorial -> world (x east, y up, z north) for an observer at <paramref name="latitudeDeg"/>.
        /// Mirrors handedness (astronomy is right-handed, Unity left-handed), so use it on directions only.</summary>
        public static Matrix4x4 DateToWorld(float latitudeDeg, float siderealTime)
        {
            float c = Mathf.Cos(siderealTime), s = Mathf.Sin(siderealTime);
            var spin = Matrix4x4.identity; // turns the sky so x points at the meridian
            spin.SetRow(0, new Vector4(c, s, 0f, 0f));
            spin.SetRow(1, new Vector4(-s, c, 0f, 0f));
            float phi = latitudeDeg * Mathf.Deg2Rad;
            var horizon = Matrix4x4.identity;
            horizon.SetRow(0, new Vector4(0f, 1f, 0f, 0f));                                   // east
            horizon.SetRow(1, new Vector4(Mathf.Cos(phi), 0f, Mathf.Sin(phi), 0f));           // zenith
            horizon.SetRow(2, new Vector4(-Mathf.Sin(phi), 0f, Mathf.Cos(phi), 0f));          // north
            return horizon * spin;
        }

        private static Vector3 Rotate(Vector3 v, Vector3 axis, float angle) =>
            v * Mathf.Cos(angle) + Vector3.Cross(axis, v) * Mathf.Sin(angle) + axis * (Vector3.Dot(axis, v) * (1f - Mathf.Cos(angle)));
    }
}
