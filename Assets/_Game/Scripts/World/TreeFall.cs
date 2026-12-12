using UnityEngine;

namespace LastEmber.World
{
    /// <summary>A felled tree toppling: slow at first, then faster, lies a moment and is gone (its logs are already given).</summary>
    public class TreeFall : MonoBehaviour
    {
        private const float FallSeconds = 2.4f, LieSeconds = 1.5f, FallDegrees = 87f;
        private Quaternion upright;
        private Vector3 axis;
        private float age;

        public static void Spawn(GameObject prefab, Vector3 position, float yaw, Vector3 scale, Vector3 away)
        {
            var go = Instantiate(prefab, position, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.Scale(go.transform.localScale, scale);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            var fall = go.AddComponent<TreeFall>();
            fall.upright = go.transform.rotation;
            fall.axis = Vector3.Cross(Vector3.up, away);
        }

        private void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / FallSeconds);
            transform.rotation = Quaternion.AngleAxis(FallDegrees * t * t * t, axis) * upright;
            if (age > FallSeconds + LieSeconds) Destroy(gameObject);
        }
    }
}
