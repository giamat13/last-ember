using System.Threading.Tasks; using UnityEngine; using LastEmber.Player;
public static class FireInfo
{
    public static async Task<string> Run()
    {
        var tr = PlayerContext.Local.transform;
        var go = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Structures/PF_Campfire.prefab"), tr.position + tr.forward * 2.6f, Quaternion.identity);
        var f = go.GetComponent<LastEmber.Building.Campfire>(); f.Catch();
        await Task.Delay(2500);
        string s = "lit " + f.IsLit + " ts " + Time.timeScale + "\n";
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>())
        {
            var r = ps.GetComponent<ParticleSystemRenderer>(); var a = new ParticleSystem.Particle[4]; int n = ps.GetParticles(a);
            s += $"{ps.name} count {ps.particleCount} playing {ps.isPlaying} emit {ps.isEmitting} paused {ps.isPaused} vis {r.isVisible} on {r.enabled} mat {r.sharedMaterial.name}/{r.sharedMaterial.shader.name} mode {r.renderMode} b {r.bounds} max {ps.main.maxParticles} rate {ps.emission.rateOverTime.constant}"
              + (n > 0 ? $" size {a[0].GetCurrentSize(ps)} col {a[0].GetCurrentColor(ps)} at {a[0].position}" : "") + $" layer {r.gameObject.layer} sheet {ps.textureSheetAnimation.startFrame.constantMax} {ps.textureSheetAnimation.frameOverTime.curveMultiplier}\n";
        }
        Object.Destroy(go); return s;
    }
}
