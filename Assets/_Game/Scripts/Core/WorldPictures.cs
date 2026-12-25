using System;
using System.IO;
using UnityEngine;
using LastEmber.Building;
using LastEmber.Player;

namespace LastEmber.Core
{
    /// <summary>
    /// Two pictures kept beside every save: what the player saw, small, for the lists of worlds and backups, and the camp
    /// (or, away from it, the same view) large, for the main menu and the loading screen.
    /// </summary>
    public static class WorldPictures
    {
        private const float CampRange = 40f;    // a fire this near is the camp you stopped in
        private const float CampDistance = 7f, CampHeight = 2.2f, FireHeight = 0.6f;
        private const int CampDirections = 12;

        public static string Eye(string folder) => Path.Combine(folder, "picture.jpg");
        public static string Camp(string folder) => Path.Combine(folder, "camp.jpg");

        /// <summary>The large picture, or the small one, or null when there is none yet.</summary>
        public static Texture2D Load(string folder, bool large)
        {
            string path = large && File.Exists(Camp(folder)) ? Camp(folder) : Eye(folder);
            return LoadFile(path);
        }

        /// <summary>A picture file as a texture the caller destroys, or null.</summary>
        public static Texture2D LoadFile(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                var picture = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
                if (picture.LoadImage(File.ReadAllBytes(path), true)) return picture;
                UnityEngine.Object.Destroy(picture);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Could not read the picture: " + e.Message); }
            return null;
        }

        /// <summary>The save changed without being played: the pictures of the old one go, and this one (or none) comes.</summary>
        public static void Replace(string folder, byte[] eye)
        {
            try
            {
                if (!Directory.Exists(folder)) return;
                File.Delete(Camp(folder));
                if (eye == null) File.Delete(Eye(folder));
                else File.WriteAllBytes(Eye(folder), eye);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Could not change the pictures: " + e.Message); }
        }

        /// <summary>Takes the pictures now. Quick: only the small one, when a pause in the game would hurt.</summary>
        public static void Take(string folder, PlayerContext player, bool quick)
        {
            var camera = player != null ? player.Camera : null;
            if (camera == null || !camera.isActiveAndEnabled) return;
            var view = camera.transform;
            view.GetPositionAndRotation(out var position, out var rotation);
            int mask = camera.cullingMask;
            var target = camera.targetTexture;
            try
            {
                camera.cullingMask &= ~LayerMask.GetMask("FirstPerson"); // the place, not the hands
                Shoot(camera, 480, 270, Eye(folder));
                if (quick) { File.Delete(Camp(folder)); return; }
                if (CampView(position, out var from, out var look)) view.SetPositionAndRotation(from, look);
                Shoot(camera, 1600, 900, Camp(folder));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Could not keep the picture: " + e.Message); }
            finally
            {
                camera.targetTexture = target;
                camera.cullingMask = mask;
                view.SetPositionAndRotation(position, rotation);
            }
        }

        /// <summary>A clear view of the nearest fire, from the side the player stands on if that side is clear.</summary>
        private static bool CampView(Vector3 player, out Vector3 from, out Quaternion look)
        {
            from = default;
            look = default;
            Campfire fire = null;
            foreach (var placed in PlacedStructures.All)
            {
                if (placed.Instance == null || !placed.Instance.TryGetComponent<Campfire>(out var found)) continue;
                float distance = Vector3.Distance(player, found.transform.position);
                if (distance < CampRange && (fire == null || distance < Vector3.Distance(player, fire.transform.position))) fire = found;
            }
            if (fire == null) return false;
            var centre = fire.transform.position + Vector3.up * FireHeight;
            var side = Vector3.ProjectOnPlane(player - centre, Vector3.up);
            side = side.sqrMagnitude > 0.01f ? side.normalized : Vector3.back;
            for (int i = 0; i < CampDirections; i++)
            {
                // 0, then left and right of it by turns
                float turn = (i + 1) / 2 * (i % 2 == 0 ? 1f : -1f) * 360f / CampDirections;
                var to = Quaternion.Euler(0f, turn, 0f) * side * CampDistance + Vector3.up * (CampHeight - FireHeight);
                if (Physics.Raycast(centre + to.normalized, to, to.magnitude, ~LayerMask.GetMask("Player", "FirstPerson", "Animal"), QueryTriggerInteraction.Ignore)) continue;
                from = centre + to;
                look = Quaternion.LookRotation(-to);
                return true;
            }
            return false;
        }

        private static void Shoot(Camera camera, int width, int height, string path)
        {
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            camera.Render();
            var before = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = before;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            byte[] bytes = picture.EncodeToJPG(85);
            UnityEngine.Object.Destroy(picture);
            File.WriteAllBytes(path, bytes);
        }
    }
}
