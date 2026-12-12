using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>Small dust and chips that fly off at each work beat. One reusable particle system, no prefab needed.</summary>
    public class WorkDust : MonoBehaviour
    {
        [SerializeField] private int puffCount = 5;
        [SerializeField] private float puffSpeed = 0.35f;
        private ParticleSystem system;

        private void Awake()
        {
            system = new GameObject("WorkDust").AddComponent<ParticleSystem>();
            system.transform.SetParent(transform, false);
            var main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.5f;
            main.startSize = 0.015f;
            main.startColor = new Color(0.6f, 0.5f, 0.38f, 0.7f);
            main.gravityModifier = 0.6f;
            main.maxParticles = 64;
            var emission = system.emission;
            emission.enabled = false;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader != null) system.GetComponent<ParticleSystemRenderer>().material = new Material(shader);
            system.Play();
        }

        /// <summary>Bigger, faster, pale flakes: what an axe knocks out of a trunk.</summary>
        public WorkDust AsWoodChips()
        {
            puffCount = 18; puffSpeed = 1.6f;
            var main = system.main;
            main.startSize = 0.035f;
            main.startLifetime = 0.8f;
            main.startColor = new Color(0.72f, 0.55f, 0.33f, 1f);
            return this;
        }

        public void Puff(Vector3 position)
        {
            for (int i = 0; i < puffCount; i++)
            {
                var velocity = Random.insideUnitSphere * puffSpeed + Vector3.up * puffSpeed * 0.5f;
                system.Emit(new ParticleSystem.EmitParams { position = position, velocity = velocity }, 1);
            }
        }
    }
}
