using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Imports the trade clips made by Blender/tools/human_trade_anim.py and puts them on AC_Human's "Trade" layer.
public static class TradeAnimImport
{
    const string Dir = "Assets/_Game/Art/Characters/";

    public static string Run()
    {
        AssetDatabase.ImportAsset(Dir + "A_Human_Trade.fbx");
        var im = (ModelImporter)AssetImporter.GetAtPath(Dir + "A_Human_Trade.fbx");
        var basic = (ModelImporter)AssetImporter.GetAtPath(Dir + "A_Human_Basic.fbx");
        im.materialImportMode = ModelImporterMaterialImportMode.None;
        im.animationType = ModelImporterAnimationType.Human;
        im.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        im.animationCompression = basic.animationCompression;
        im.importAnimation = true;
        im.clipAnimations = new ModelImporterClipAnimation[0];
        im.SaveAndReimport();
        var clips = im.defaultClipAnimations;
        foreach (var c in clips)
        {
            c.name = c.takeName.Substring(c.takeName.LastIndexOf('|') + 1);
            c.loopTime = false;
            c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true;
            c.keepOriginalOrientation = c.keepOriginalPositionY = c.keepOriginalPositionXZ = true;
        }
        im.clipAnimations = clips;
        im.SaveAndReimport();
        return "imported";
    }

    public static string Layer()
    {
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Dir + "AC_Human.controller");
        int i = System.Array.FindIndex(ac.layers, l => l.name == "Trade");
        if (i >= 0) ac.RemoveLayer(i);
        ac.AddLayer("Trade");
        var layers = ac.layers;
        var layer = layers[layers.Length - 1];
        layer.defaultWeight = 0f;
        layer.blendingMode = AnimatorLayerBlendingMode.Override;
        ac.layers = layers;
        var sm = layer.stateMachine;
        sm.defaultState = sm.AddState("None");
        string made = "";
        foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(Dir + "A_Human_Trade.fbx").OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")))
        {
            sm.AddState(clip.name).motion = clip;
            made += clip.name + " " + clip.length.ToString("0.00") + "s human=" + clip.humanMotion + "; ";
        }
        EditorUtility.SetDirty(ac);
        AssetDatabase.SaveAssets();
        return made;
    }
}
