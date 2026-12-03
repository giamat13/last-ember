using System.Linq;
using System.Reflection;
using UnityEngine;
using LastEmber.Player;
public static class Cmd
{
    public static string Run(string command)
    {
        var ui = Object.FindObjectOfType<LastEmber.UI.UIRoot>();
        var f = typeof(LastEmber.UI.UIRoot).GetFields(BindingFlags.NonPublic | BindingFlags.Instance).First(x => x.FieldType == typeof(TMPro.TMP_InputField));
        ((TMPro.TMP_InputField)f.GetValue(ui)).text = command;
        typeof(LastEmber.UI.UIRoot).GetMethod("SubmitDebugCommand", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, null);
        return "ok";
    }
    /// <summary>Stand next to the nearest fallen tree, looking at it.</summary>
    public static string GoFallen()
    {
        var p = PlayerContext.Local;
        Transform best = null; float bd = 1e9f;
        foreach (var t in Object.FindObjectsOfType<LODGroup>())
            if (t.transform.eulerAngles.x > 60f && t.transform.eulerAngles.x < 100f)
            { float d = (t.transform.position - p.transform.position).sqrMagnitude; if (d < bd) { bd = d; best = t.transform; } }
        if (best == null) return "none";
        var cc = p.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
        p.transform.position = best.position + best.right * 7f + Vector3.up * 1f;
        p.transform.rotation = Quaternion.LookRotation(-best.right);
        if (cc) cc.enabled = true;
        return "dist " + Mathf.Sqrt(bd);
    }
}
