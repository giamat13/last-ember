using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>
    /// How particles play the fire film (T_Flames_Sheet: each particle is a whole small fire) and carry the smoke puffs
    /// (T_Smoke_Sheet). Both pictures come from Tools/make_fire_textures.py.
    /// </summary>
    public static class FireLook
    {
        private const int FilmTiles = 8, PuffTiles = 2;
        private const float FilmFramesPerSecond = 24f;

        public static void Flames(ParticleSystem ps, float minLife, float maxLife)
        {
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            m.startRotation = 0f;
            var sheet = ps.textureSheetAnimation; sheet.enabled = true;
            sheet.numTilesX = FilmTiles; sheet.numTilesY = FilmTiles;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.cycleCount = 1;
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            float played = (minLife + maxLife) * 0.5f * FilmFramesPerSecond / (FilmTiles * FilmTiles);
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(played, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            Fade(ps, 0.25f, 0.7f);
            var size = ps.sizeOverLifetime; size.enabled = false;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.VerticalBillboard;
            r.pivot = new Vector3(0f, 0.44f, 0f);      // stands on its foot
        }

        public static void Smoke(ParticleSystem ps)
        {
            var m = ps.main;
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var turn = ps.rotationOverLifetime; turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            var sheet = ps.textureSheetAnimation; sheet.enabled = true;
            sheet.numTilesX = PuffTiles; sheet.numTilesY = PuffTiles;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            sheet.frameOverTime = 0f;
        }

        private static void Fade(ParticleSystem ps, float full, float until)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, full), new GradientAlphaKey(1f, until), new GradientAlphaKey(0f, 1f) });
            var c = ps.colorOverLifetime; c.enabled = true; c.color = new ParticleSystem.MinMaxGradient(g);
        }
    }
}
