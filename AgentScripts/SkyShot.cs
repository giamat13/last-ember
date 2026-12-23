using System.IO;
using LastEmber.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Pictures of the sky at many hours without starting the game: one sheet with a ball and a post standing on open ground.</summary>
public static class SkyShot
{
    private const string Out = "c:/Users/furst/code/last-ember/Tools/dev/gfx/shots/";

    /// <param name="look">Degrees from the sun the camera looks (0 = into the sun, 180 = away from it).</param>
    public static string Sheet(string name, float look, float pitch, float overcast, float moonShare, string hours, float fov, float cover = -1f, int cols = 3, int w = 640)
    {
        var s = Object.Instantiate(AssetDatabase.LoadAssetAtPath<TimeSettings>("Assets/_Game/Data/Settings/TimeSettings.asset"));
        if (cover >= 0f) s.fairClouds = new Vector2(cover, cover);
        var (sky, fogOn, mode, fogDensity) = (RenderSettings.skybox, RenderSettings.fog, RenderSettings.fogMode, RenderSettings.fogDensity);
        var list = hours.Split(' ');
        int h = w * 9 / 16;
        int rows = (list.Length + cols - 1) / cols;
        var sheet = new Texture2D(w * cols, h * rows, TextureFormat.RGB24, false);
        var root = new GameObject("SkyShot") { hideFlags = HideFlags.DontSave };
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var watch = new System.Diagnostics.Stopwatch();
        try
        {
            GameObject Make(PrimitiveType t, Vector3 at, Vector3 size, Color c)
            {
                var g = GameObject.CreatePrimitive(t); g.transform.SetParent(root.transform); g.transform.position = at; g.transform.localScale = size; g.layer = 31;
                g.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
                g.GetComponent<Renderer>().sharedMaterial.SetFloat("_Smoothness", 0.1f);
                return g;
            }
            Make(PrimitiveType.Plane, new Vector3(0, 0, 0), Vector3.one * 60f, new Color(0.42f, 0.45f, 0.28f));
            var cam = new GameObject("cam").AddComponent<Camera>(); cam.transform.SetParent(root.transform);
            cam.cullingMask = 1 << 31; cam.fieldOfView = fov; cam.targetTexture = rt; cam.clearFlags = CameraClearFlags.Skybox; cam.farClipPlane = 1500;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var vol = new GameObject("vol").AddComponent<Volume>(); vol.transform.SetParent(root.transform); vol.isGlobal = true; vol.priority = 100;
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/_Game/Data/Settings/VP_Global.asset");
            var sun = new GameObject("sun").AddComponent<Light>(); sun.transform.SetParent(root.transform); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft;
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/M_Sky.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.004f;
            var ball = Make(PrimitiveType.Sphere, Vector3.zero, Vector3.one * 1.6f, new Color(0.7f, 0.7f, 0.7f));
            var post = Make(PrimitiveType.Cube, Vector3.zero, new Vector3(0.4f, 3f, 0.4f), new Color(0.45f, 0.33f, 0.24f));
            for (int i = 0; i < list.Length; i++)
            {
                float hour = float.Parse(list[i], System.Globalization.CultureInfo.InvariantCulture), p = (hour - 6f) / 15f;
                float e = p >= 0f && p <= 1f ? Mathf.Sin(p * Mathf.PI) * 50f : -Mathf.Sin((hour + 3f) % 24f / 9f * Mathf.PI) * 30f;
                var turn = Quaternion.Euler(e, -30f + Mathf.Lerp(-100f, 100f, Mathf.Clamp01(p)), 0f);
                Vector3 to = turn * Vector3.back, moon = Quaternion.Euler(0, 60, 0) * new Vector3(0f, 0.6f, 0.8f);
                var o = OutdoorLight.At(s, to, moon, moonShare, 0f, overcast, 0.8f, 0f);
                var painter = root.AddComponent<SkyRenderer>(); painter.Init(s); // a new one draws all its clouds at once
                watch.Start(); painter.Show(o, 1f); watch.Stop();
                bool night = e < -7f;
                sun.transform.rotation = night ? Quaternion.LookRotation(-moon) : turn; OutdoorLight.Set(sun, night ? o.moon : o.sun);
                RenderSettings.sun = sun;
                RenderSettings.ambientSkyColor = o.up.gamma; RenderSettings.ambientEquatorColor = o.side.gamma; RenderSettings.ambientGroundColor = o.ground.gamma;
                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + look;
                cam.transform.SetPositionAndRotation(new Vector3(0, 1.7f, 0), Quaternion.Euler(-pitch, yaw, 0));
                Vector3 f = Quaternion.Euler(0, yaw, 0) * Vector3.forward, r = Quaternion.Euler(0, yaw, 0) * Vector3.right;
                ball.transform.position = f * 7f - r * 2f + Vector3.up * 0.8f; post.transform.position = f * 9f + r * 3f + Vector3.up * 1.5f;
                RenderSettings.fogColor = o.Horizon(f).gamma;
                cam.Render();
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, w, h), i % cols * w, (rows - 1 - i / cols) * h);
                RenderTexture.active = null;
                Object.DestroyImmediate(painter);
            }
            sheet.Apply();
            Directory.CreateDirectory(Out);
            File.WriteAllBytes(Out + name + ".jpg", sheet.EncodeToJPG(90));
            return $"{list.Length} pictures, sky maps {watch.ElapsedMilliseconds} ms (CPU)";
        }
        finally
        {
            Object.DestroyImmediate(root); rt.Release(); Object.DestroyImmediate(sheet);
            (RenderSettings.skybox, RenderSettings.fog, RenderSettings.fogMode, RenderSettings.fogDensity) = (sky, fogOn, mode, fogDensity);
        }
    }
}
