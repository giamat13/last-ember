using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>Holes broken in the winter ice. They freeze over again after some hours and all go when the ice melts.</summary>
    public static class IceHoles
    {
        private struct Hole { public Vector3 p; public double until; public GameObject look; }
        private struct Crack { public Vector3 p; public float damage; }

        private static readonly List<Hole> holes = new List<Hole>();
        private static readonly List<Crack> cracks = new List<Crack>();

        /// <summary>Radius of a hole (m), set by the world.</summary>
        public static float Radius { get; set; } = 0.8f;

        /// <summary>Makes what a hole looks like (set by the world; none in tests).</summary>
        public static System.Func<Vector3, GameObject> MakeLook { get; set; }

        public static int Count => holes.Count;

        public static bool InHole(Vector3 p)
        {
            for (int i = 0; i < holes.Count; i++)
            {
                float dx = p.x - holes[i].p.x, dz = p.z - holes[i].p.z;
                if (dx * dx + dz * dz < Radius * Radius) return true;
            }
            return false;
        }

        /// <summary>A blow at a point. True when the blows there add up to a break (the cracks there are then used up).</summary>
        public static bool Hit(Vector3 p, float damage, float breakDamage)
        {
            if (InHole(p)) return false;
            float sum = damage;
            for (int i = 0; i < cracks.Count; i++)
                if (Near(cracks[i].p, p)) sum += cracks[i].damage;
            if (sum < breakDamage) { cracks.Add(new Crack { p = p, damage = damage }); return false; }
            cracks.RemoveAll(c => Near(c.p, p));
            return true;
        }

        public static void Add(Vector3 p, double untilHour)
        {
            if (InHole(p)) return;
            holes.Add(new Hole { p = p, until = untilHour, look = MakeLook?.Invoke(p) });
        }

        /// <summary>Holes whose time is up freeze over.</summary>
        public static void Prune(double nowHour)
        {
            for (int i = holes.Count - 1; i >= 0; i--)
                if (holes[i].until <= nowHour) Remove(i);
        }

        public static void Clear()
        {
            for (int i = holes.Count - 1; i >= 0; i--) Remove(i);
            cracks.Clear();
        }

        private static void Remove(int i)
        {
            if (holes[i].look != null) Object.Destroy(holes[i].look);
            holes.RemoveAt(i);
        }

        private static bool Near(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz < Radius * Radius;
        }
    }
}
