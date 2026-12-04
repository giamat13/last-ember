using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;

// Records N frames in Play Mode and returns the top main-thread markers (self time + GC alloc).
public static class Prof
{
    public static async Task<string> Run(int frames)
    {
        ProfilerDriver.ClearAllFrames();
        ProfilerDriver.enabled = true;
        Profiler.enabled = true;
        int start = Time.frameCount;
        while (Time.frameCount < start + frames + 5) await Task.Yield();
        ProfilerDriver.enabled = false;

        var self = new Dictionary<string, double>();
        var gc = new Dictionary<string, double>();
        var calls = new Dictionary<string, double>();
        int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex, n = 0;
        double total = 0;
        for (int f = Mathf.Max(first, last - frames); f <= last; f++)
        {
            using var v = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName | HierarchyFrameDataView.ViewModes.HideEditorOnlySamples, HierarchyFrameDataView.columnSelfTime, false);
            if (!v.valid) continue;
            n++; total += v.frameTimeMs;
            var stack = new Stack<int>(); stack.Push(v.GetRootItemID());
            var kids = new List<int>();
            while (stack.Count > 0)
            {
                int id = stack.Pop();
                string name = v.GetItemName(id);
                Add(self, name, v.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnSelfTime));
                Add(gc, name, v.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnGcMemory));
                Add(calls, name, v.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnCalls));
                v.GetItemChildren(id, kids);
                foreach (var k in kids) stack.Push(k);
            }
        }
        if (n == 0) return "no frames";
        var s = $"frames={n} avgFrame={total / n:F2}ms fps={1000 * n / total:F0}\nTOP SELF ms/frame:\n";
        foreach (var kv in self.OrderByDescending(k => k.Value).Take(35)) s += $"  {kv.Value / n:F3}  x{calls[kv.Key] / n:F0}  {kv.Key}\n";
        s += "TOP GC bytes/frame:\n";
        foreach (var kv in gc.OrderByDescending(k => k.Value).Take(15)) s += $"  {kv.Value / n:F0}  {kv.Key}\n";
        return s;
    }

    static void Add(Dictionary<string, double> d, string k, double v) { d.TryGetValue(k, out var o); d[k] = o + v; }
}
