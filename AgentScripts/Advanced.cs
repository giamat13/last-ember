using UnityEngine; using LastEmber.Core;
// the advanced shaders switch, for photos
public static class Advanced { public static async System.Threading.Tasks.Task<string> Set(bool on) { QualityManager.Instance.AdvancedOn = on; await System.Threading.Tasks.Task.Delay(1500); return "advanced " + on + " " + QualitySettings.renderPipeline.name; } }
