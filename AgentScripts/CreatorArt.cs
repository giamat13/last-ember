using UnityEditor;
using UnityEngine;
using LastEmber.Player;
public static class CreatorArt
{
    static Gradient G(params (float t, Color c)[] keys)
    {
        var g = new Gradient();
        var ck = new GradientColorKey[keys.Length];
        for (int i = 0; i < keys.Length; i++) ck[i] = new GradientColorKey(keys[i].c, keys[i].t);
        g.SetKeys(ck, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }
    public static string Run()
    {
        var art = AssetDatabase.LoadAssetAtPath<CharacterArt>("Assets/_Game/Data/Resources/CharacterArt.asset");
        string[] eyes = { "Brown", "brownlight", "green", "bluegreen", "grey", "blue", "lightblue" };
        Color[] iris = { new Color(0.19f,0.03f,0.01f), new Color(0.31f,0.19f,0.08f), new Color(0.12f,0.31f,0.16f), new Color(0.32f,0.5f,0.47f),
                         new Color(0.43f,0.49f,0.44f), new Color(0.09f,0.21f,0.33f), new Color(0.22f,0.4f,0.57f) };
        art.eyeColours = new Texture2D[eyes.Length];
        for (int i = 0; i < eyes.Length; i++) art.eyeColours[i] = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/_Game/Art/Characters/T_Eye_{eyes[i]}.png");
        art.eyeSwatches = iris;
        // Hair textures are now bright grey, so the tint is the hair colour (divided by their 0.8 average).
        art.hairTint = G((0f, new Color(0.07f,0.06f,0.055f)), (0.25f, new Color(0.26f,0.16f,0.1f)), (0.45f, new Color(0.5f,0.32f,0.18f)),
                         (0.62f, new Color(0.72f,0.33f,0.14f)), (0.82f, new Color(1.1f,0.9f,0.58f)), (1f, new Color(1.05f,1.04f,1.02f)));
        art.clothesTint = G((0f, new Color(1.75f,1.6f,1.4f)), (0.28f, new Color(1.3f,1.2f,1.1f)), (0.5f, new Color(0.95f,0.9f,0.85f)),
                            (0.7f, new Color(1.3f,0.8f,0.6f)), (0.86f, new Color(0.55f,0.45f,0.38f)), (1f, new Color(0.25f,0.22f,0.2f)));
        var fresh = ScriptableObject.CreateInstance<CharacterArt>();
        art.shapeStrength = fresh.shapeStrength; // the asset takes the tuned strengths from the code
        Object.DestroyImmediate(fresh);
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssets();
        int missing = System.Array.FindAll(art.eyeColours, t => t == null).Length;
        return $"eyes={art.eyeColours.Length} missing={missing} strengths={art.shapeStrength.Length}";
    }
}
