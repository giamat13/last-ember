using UnityEngine;
using LastEmber.Player;
public static class Grip
{
    public static string Set(float ox, float oy, float oz, float ex, float ey, float ez)
    {
        var h = Object.FindFirstObjectByType<FirstPersonHands>();
        var t = typeof(FirstPersonHands);
        var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        t.GetField("torchGripOffset", f).SetValue(h, new Vector3(ox, oy, oz));
        t.GetField("torchGripEuler", f).SetValue(h, new Vector3(ex, ey, ez));
        return "ok";
    }
}
