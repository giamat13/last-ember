using UnityEngine;
using LastEmber.Player;
public static class LookAt
{
    // Stands the player d metres from the point (x,z), facing it; pitch in degrees (negative = up).
    public static string Go(float x, float y, float z, float d, float yawDeg, float pitch)
    {
        var p = PlayerContext.Local;
        var cc = p.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
        var dir = Quaternion.Euler(0f, yawDeg, 0f) * Vector3.forward;
        p.transform.position = new Vector3(x, y, z) - dir * d;
        p.transform.rotation = Quaternion.LookRotation(dir);
        var cam = Camera.main.transform; cam.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        if (cc) cc.enabled = true;
        return "ok";
    }
}
