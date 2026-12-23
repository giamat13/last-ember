using System.Threading.Tasks;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;
using UnityEngine.Rendering.Universal;
// what costs time at the place where the player stands: frame time with one thing off at a time
public static class GfxCost
{
    static async Task<float> Ms(float seconds)
    {
        await Task.Delay(500);
        int f = Time.frameCount; float t = Time.realtimeSinceStartup;
        await Task.Delay((int)(seconds * 1000));
        return 1000f * (Time.realtimeSinceStartup - t) / (Time.frameCount - f);
    }

    public static async Task<string> Run(float x, float z, float yaw, float pitch)
    {
        var qm = QualityManager.Instance; var q = qm.Profile; string s = "";
        if (x != 0f) await GfxShotGo(x, z, yaw, pitch);
        float trees = q.treeDistance, grass = q.grassDistance, bias = q.lodBias, shadows = q.shadowDistance, scale = q.renderScale;
        var cam = PlayerContext.Local.Camera; var data = cam.GetUniversalAdditionalCameraData(); int mask = cam.cullingMask;
        void Put() { var m = typeof(QualityManager).GetMethod("Apply", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, System.Type.EmptyTypes, null); if (m != null) m.Invoke(qm, null); else qm.SetLevel(qm.Level); }
        try
        {
            s += $"all {await Ms(2):F1}";
            q.treeDistance = 1f; Put(); s += $" | no trees {await Ms(2):F1}"; q.treeDistance = trees;
            q.grassDistance = 0f; Put(); s += $" | no grass {await Ms(2):F1}"; q.grassDistance = grass;
            q.lodBias = bias * 0.5f; Put(); s += $" | half lod {await Ms(2):F1}"; q.lodBias = bias;
            q.shadowDistance = 0f; Put(); s += $" | no shadows {await Ms(2):F1}"; q.shadowDistance = shadows;
            q.renderScale = scale * 0.5f; Put(); s += $" | half scale {await Ms(2):F1}"; q.renderScale = scale;
            Put();
            cam.cullingMask = mask & ~(1 << 1); s += $" | no far land {await Ms(2):F1}"; cam.cullingMask = mask;
            data.renderPostProcessing = false; s += $" | no post {await Ms(2):F1}"; data.renderPostProcessing = true;
            s += $" | all {await Ms(2):F1}";
        }
        finally { q.treeDistance = trees; q.grassDistance = grass; q.lodBias = bias; q.shadowDistance = shadows; q.renderScale = scale; cam.cullingMask = mask; data.renderPostProcessing = true; Put(); }
        return s + $" | cpu main {FrameTimingText()}";
    }

    static string FrameTimingText()
    {
        FrameTimingManager.CaptureFrameTimings(); var t = new FrameTiming[1];
        return FrameTimingManager.GetLatestTimings(1, t) > 0 ? $"{t[0].cpuMainThreadFrameTime:F1} render {t[0].cpuRenderThreadFrameTime:F1} gpu {t[0].gpuFrameTime:F1}" : "?";
    }

    static async Task GfxShotGo(float x, float z, float yaw, float pitch)
    {
        var ctx = PlayerContext.Local; var w = LastEmber.World.WorldStreamer.Instance;
        ctx.Motor.Teleport(new Vector3(x, Mathf.Max(w.Noise.Height(x, z), w.Settings.waterLevel) + 1.2f, z));
        await Task.Delay(5000);
        ctx.transform.rotation = Quaternion.Euler(0, yaw, 0); ctx.GetComponent<PlayerLook>().Pitch = pitch;
        Object.FindAnyObjectByType<TimeOfDay>().SetTime(GameClock.Day * 24.0 + 10.0); await Task.Delay(1000);
    }
}
