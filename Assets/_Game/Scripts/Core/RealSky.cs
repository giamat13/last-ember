using System;

namespace LastEmber.Core
{
    /// <summary>
    /// The real moon over the player's computer: full moons and lunar eclipses for any year
    /// (Meeus, Astronomical Algorithms, chapters 49 and 54; good to a few minutes, plenty to name the night).
    /// A "night" runs from noon of its date to noon of the next day, local time.
    /// </summary>
    public static class RealSky
    {
        private const double Rad = Math.PI / 180.0;
        private static readonly DateTime J2000 = new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        public struct FullMoon
        {
            public DateTime utc;          // moment of full moon (eclipse maximum when there is one)
            public double umbralMagnitude; // > 0: partial or total lunar eclipse; >= 1: total
            public bool Eclipse => umbralMagnitude > 0.0;
        }

        /// <summary>The full moon with Meeus lunation number k (k = 0 was 6 Jan 2000).</summary>
        public static FullMoon FullMoonNumber(long k)
        {
            double kk = k + 0.5;
            double T = kk / 1236.85, T2 = T * T, T3 = T2 * T, T4 = T3 * T;
            double jde = 2451550.09766 + 29.530588861 * kk + 0.00015437 * T2 - 0.000000150 * T3 + 0.00000000073 * T4;
            double E = 1.0 - 0.002516 * T - 0.0000074 * T2;
            double M = Deg(2.5534 + 29.10535670 * kk - 0.0000014 * T2 - 0.00000011 * T3);
            double Mp = Deg(201.5643 + 385.81693528 * kk + 0.0107582 * T2 + 0.00001238 * T3 - 0.000000058 * T4);
            double F = Deg(160.7108 + 390.67050284 * kk - 0.0016118 * T2 - 0.00000227 * T3 + 0.000000011 * T4);
            double Om = Deg(124.7746 - 1.56375588 * kk + 0.0020672 * T2 + 0.00000215 * T3);

            double fullFix = -0.40614 * Math.Sin(Mp) + 0.17302 * E * Math.Sin(M) + 0.01614 * Math.Sin(2 * Mp) + 0.01043 * Math.Sin(2 * F)
                + 0.00734 * E * Math.Sin(Mp - M) - 0.00515 * E * Math.Sin(Mp + M) + 0.00209 * E * E * Math.Sin(2 * M)
                - 0.00111 * Math.Sin(Mp - 2 * F) - 0.00057 * Math.Sin(Mp + 2 * F) + 0.00056 * E * Math.Sin(2 * Mp + M)
                - 0.00042 * Math.Sin(3 * Mp) + 0.00042 * E * Math.Sin(M + 2 * F) + 0.00038 * E * Math.Sin(M - 2 * F)
                - 0.00024 * E * Math.Sin(2 * Mp - M) - 0.00017 * Math.Sin(Om);
            var moon = new FullMoon { utc = FromJd(jde + fullFix), umbralMagnitude = -1.0 };

            // eclipse only when the moon is near a node of its orbit
            if (Math.Abs(Math.Sin(F)) > 0.36) return moon;
            double F1 = F - 0.02665 * Rad * Math.Sin(Om);
            double A1 = Deg(299.77 + 0.107408 * kk - 0.009173 * T2);
            double maxFix = -0.4065 * Math.Sin(Mp) + 0.1727 * E * Math.Sin(M) + 0.0161 * Math.Sin(2 * Mp) - 0.0097 * Math.Sin(2 * F1)
                + 0.0073 * E * Math.Sin(Mp - M) - 0.0050 * E * Math.Sin(Mp + M) - 0.0023 * Math.Sin(Mp - 2 * F1)
                + 0.0021 * E * Math.Sin(2 * M) + 0.0012 * Math.Sin(Mp + 2 * F1) + 0.0006 * E * Math.Sin(2 * Mp + M)
                - 0.0004 * Math.Sin(3 * Mp) - 0.0003 * E * Math.Sin(M + 2 * F1) + 0.0003 * Math.Sin(A1)
                - 0.0002 * E * Math.Sin(M - 2 * F1) - 0.0002 * E * Math.Sin(2 * Mp - M) - 0.0002 * Math.Sin(Om);
            double P = 0.2070 * E * Math.Sin(M) + 0.0024 * E * Math.Sin(2 * M) - 0.0392 * Math.Sin(Mp) + 0.0116 * Math.Sin(2 * Mp)
                - 0.0073 * E * Math.Sin(Mp + M) + 0.0067 * E * Math.Sin(Mp - M) + 0.0118 * Math.Sin(2 * F1);
            double Q = 5.2207 - 0.0048 * E * Math.Cos(M) + 0.0020 * E * Math.Cos(2 * M) - 0.3299 * Math.Cos(Mp)
                - 0.0060 * E * Math.Cos(Mp + M) + 0.0041 * E * Math.Cos(Mp - M);
            double W = Math.Abs(Math.Cos(F1));
            double gamma = (P * Math.Cos(F1) + Q * Math.Sin(F1)) * (1.0 - 0.0048 * W);
            double u = 0.0059 + 0.0046 * E * Math.Cos(M) - 0.0182 * Math.Cos(Mp) + 0.0004 * Math.Cos(2 * Mp) - 0.0005 * Math.Cos(M + Mp);
            moon.umbralMagnitude = (1.0128 - u - Math.Abs(gamma)) / 0.5450;
            if (moon.Eclipse) moon.utc = FromJd(jde + maxFix);
            return moon;
        }

        /// <summary>The full moon (if any) whose moment falls in the night of <paramref name="local"/>.</summary>
        public static bool FullMoonTonight(DateTime local, TimeSpan utcOffset, out FullMoon moon)
        {
            DateTime nightStart = (local.Hour < 12 ? local.Date.AddDays(-1) : local.Date).AddHours(12) - utcOffset; // in UTC
            long k = (long)Math.Floor((nightStart - J2000).TotalDays / 29.530588861) - 1;
            for (long i = k; i <= k + 2; i++)
            {
                var m = FullMoonNumber(i);
                if (m.utc >= nightStart && m.utc < nightStart.AddHours(24)) { moon = m; return true; }
            }
            moon = default;
            return false;
        }

        /// <summary>Real full moon tonight, on the computer's clock (or the debug pretend date).</summary>
        public static bool FullMoonTonight(out FullMoon moon) =>
            FullMoonTonight(Christmas.Today, TimeZoneInfo.Local.GetUtcOffset(DateTime.Now), out moon);

        private static double Deg(double degrees) => (degrees % 360.0) * Rad;
        private static DateTime FromJd(double jd) => J2000.AddDays(jd - 2451545.0);
    }
}
