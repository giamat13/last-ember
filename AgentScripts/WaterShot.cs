using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using LastEmber.World;

// Preview of the river water: real world chunks around a river, seen from the bank.
public static class WaterShot
{
    public static string Run(int seed, string outName, float sunElev, bool depthTex, float rain, float wind, float time, float camSide, float camHeight)
    {
        var s = AssetDatabase.LoadAssetAtPath<WorldGenSettings>("Assets/_Game/Data/World/WG_Default.asset");
        var water = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/M_Water.mat");
        var ground = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/M_Ground.mat");
        var noise = new WorldNoise(seed, s);

        // a river point with a good current
        Vector3 best = Vector3.zero; float bestSpeed = 0f;
        for (int r = 0; r < 4000 && bestSpeed < 1.0f; r += 16)
            for (int a = 0; a < 16; a++)
            {
                float ang = a * Mathf.PI / 8f;
                float x = Mathf.Cos(ang) * r, z = Mathf.Sin(ang) * r;
                if (noise.RiverDistance(x, z) > 1.5f) continue;
                var f = noise.RiverFlow(x, z, noise.Height(x, z));
                if (f.magnitude > bestSpeed) { bestSpeed = f.magnitude; best = new Vector3(x, s.waterLevel, z); }
            }
        var flow2 = noise.RiverFlow(best.x, best.z, noise.Height(best.x, best.z));
        var along = new Vector3(flow2.x, 0f, flow2.y).normalized;
        var across = Vector3.Cross(Vector3.up, along);

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        float size = s.chunkSize;
        int ccx = Mathf.FloorToInt(best.x / size), ccz = Mathf.FloorToInt(best.z / size);
        for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var d = WorldChunkGenerator.Generate(noise, s, default, ccx + dx, ccz + dz);
                int n = d.res;
                var gm = new Mesh { indexFormat = IndexFormat.UInt32 };
                var v = new Vector3[n * n]; var uv = new Vector2[n * n]; var t = new int[(n - 1) * (n - 1) * 6]; int k = 0;
                for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) { v[z * n + x] = new Vector3(x * d.spacing, d.heightsExt[z + 1, x + 1], z * d.spacing); uv[z * n + x] = new Vector2(x, z) * 0.25f; }
                for (int z = 0; z < n - 1; z++) for (int x = 0; x < n - 1; x++) { int a = z * n + x; t[k++] = a; t[k++] = a + n; t[k++] = a + 1; t[k++] = a + 1; t[k++] = a + n; t[k++] = a + n + 1; }
                gm.vertices = v; gm.uv = uv; gm.triangles = t; gm.RecalculateNormals();
                var g = new GameObject("Ground"); g.transform.position = d.origin;
                g.AddComponent<MeshFilter>().sharedMesh = gm; g.AddComponent<MeshRenderer>().sharedMaterial = ground;
                var wm = new Mesh();
                WorldStreamer.BuildWaterGrid(d, s.waterLevel, wm);
                var w = new GameObject("Water"); w.transform.position = new Vector3(d.origin.x, s.waterLevel, d.origin.z);
                w.AddComponent<MeshFilter>().sharedMesh = wm; var wr = w.AddComponent<MeshRenderer>(); wr.sharedMaterial = water; wr.shadowCastingMode = ShadowCastingMode.Off;
            }

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = Mathf.Lerp(0.3f, 1.3f, Mathf.Clamp01(sunElev / 40f)); sun.shadows = LightShadows.Soft;
        sun.color = Color.Lerp(new Color(1f, 0.6f, 0.4f), new Color(1f, 0.96f, 0.9f), Mathf.Clamp01(sunElev / 30f));
        // the sun ahead, a little to the side, so its glint lies on the water
        float el = sunElev * Mathf.Deg2Rad;
        sun.transform.forward = -(Quaternion.AngleAxis(25f, Vector3.up) * (along * Mathf.Cos(el) + Vector3.up * Mathf.Sin(el)));
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.65f, 0.8f) * 0.9f;
        RenderSettings.ambientEquatorColor = new Color(0.6f, 0.62f, 0.62f) * 0.8f;
        RenderSettings.ambientGroundColor = new Color(0.25f, 0.25f, 0.2f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogDensity = 0.006f;
        RenderSettings.fogColor = new Color(0.68f, 0.74f, 0.8f);
        var sky = new Material(Shader.Find("Skybox/Procedural")); RenderSettings.skybox = sky;

        Shader.SetGlobalVector("_LE_Wind", new Vector4(along.x, along.z, wind, 0f));
        Shader.SetGlobalFloat("_LE_Rain", rain);
        Shader.SetGlobalVector("_Time", new Vector4(time / 20f, time, time * 2f, time * 3f));

        var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 70f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 500f;
        var camPos = best + across * camSide - along * 6f;
        camPos.y = Mathf.Max(noise.Height(camPos.x, camPos.z), s.waterLevel) + camHeight;
        cam.transform.position = camPos;
        cam.transform.rotation = Quaternion.LookRotation((best + along * 14f) - camPos);
        cam.clearFlags = CameraClearFlags.Skybox;

        var rp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        bool prev = rp.supportsCameraDepthTexture;
        rp.supportsCameraDepthTexture = depthTex;
        if (depthTex) Shader.EnableKeyword("LE_WATER_DEPTH"); else Shader.DisableKeyword("LE_WATER_DEPTH");
        const int W = 960, H = 540;
        var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
        cam.targetTexture = rt; cam.Render(); cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        RenderTexture.active = null;
        rp.supportsCameraDepthTexture = prev;
        Shader.DisableKeyword("LE_WATER_DEPTH");
        Directory.CreateDirectory("Screenshots/Water");
        File.WriteAllBytes($"Screenshots/Water/{outName}.png", tex.EncodeToPNG());
        return $"river at {best} speed {bestSpeed:F2} flow {flow2}";
    }
}
