using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastEmber.Player
{
    /// <summary>
    /// Shows only part of a mesh, measured along an axis: a cord growing as it is twisted, a basket rising
    /// round by round, lashing winding on. The triangles are sorted along the axis once, then each frame only
    /// the index count changes, so it costs nothing to animate.
    /// </summary>
    public class MeshReveal
    {
        private readonly Mesh mesh;
        private readonly float[][] keys; // per sub-mesh: sorted 0..1 position of each triangle along the axis

        public MeshReveal(MeshFilter filter, Vector3 axisWorld)
        {
            mesh = Object.Instantiate(filter.sharedMesh);
            filter.sharedMesh = mesh;
            Vector3 axis = filter.transform.InverseTransformDirection(axisWorld).normalized;
            var v = mesh.vertices;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var p in v) { float d = Vector3.Dot(p, axis); lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d); }
            float span = Mathf.Max(1e-5f, hi - lo);
            keys = new float[mesh.subMeshCount][];
            var all = new List<int>();
            var desc = new SubMeshDescriptor[mesh.subMeshCount];
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                int n = tris.Length / 3;
                var order = new int[n];
                var k = new float[n];
                for (int i = 0; i < n; i++)
                {
                    order[i] = i;
                    k[i] = (Vector3.Dot(v[tris[i * 3]] + v[tris[i * 3 + 1]] + v[tris[i * 3 + 2]], axis) / 3f - lo) / span;
                }
                System.Array.Sort(k, order);
                keys[s] = k;
                desc[s] = new SubMeshDescriptor(all.Count, n * 3);
                foreach (int t in order) { all.Add(tris[t * 3]); all.Add(tris[t * 3 + 1]); all.Add(tris[t * 3 + 2]); }
            }
            mesh.SetIndexBufferParams(all.Count, IndexFormat.UInt32);
            mesh.SetIndexBufferData(all, 0, 0, all.Count, MeshUpdateFlags.DontRecalculateBounds);
            mesh.subMeshCount = desc.Length;
            for (int s = 0; s < desc.Length; s++) mesh.SetSubMesh(s, desc[s], MeshUpdateFlags.DontRecalculateBounds);
            starts = new int[desc.Length];
            for (int s = 0; s < desc.Length; s++) starts[s] = desc[s].indexStart;
        }

        private readonly int[] starts;
        private float shownShare = -1f;

        /// <summary>Shows the triangles in the first share (0..1) along the axis.</summary>
        public void Show(float share)
        {
            if (Mathf.Approximately(share, shownShare)) return;
            shownShare = share;
            for (int s = 0; s < keys.Length; s++)
            {
                int count = UpperBound(keys[s], share);
                mesh.SetSubMesh(s, new SubMeshDescriptor(starts[s], count * 3),
                    MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers);
            }
        }

        /// <summary>Number of sorted keys at or below x.</summary>
        public static int UpperBound(float[] sorted, float x)
        {
            int lo = 0, hi = sorted.Length;
            while (lo < hi) { int mid = (lo + hi) >> 1; if (sorted[mid] <= x) lo = mid + 1; else hi = mid; }
            return lo;
        }

        public void Dispose() => Object.Destroy(mesh);
    }
}
