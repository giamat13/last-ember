// Play mode: give materials, look at the ground and start placing a campfire.
var ctx = LastEmber.Player.PlayerContext.Local;
var db = new System.Func<string, LastEmber.Crafting.ItemDefinition>(id =>
    UnityEditor.AssetDatabase.FindAssets("t:ItemDefinition")
        .Select(g => UnityEditor.AssetDatabase.LoadAssetAtPath<LastEmber.Crafting.ItemDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(g)))
        .First(i => i.id == id));
ctx.Bag.Give(db("stone"), 5);
ctx.Bag.Give(db("stick"), 3);
var recipe = UnityEditor.AssetDatabase.FindAssets("t:RecipeDefinition")
    .Select(g => UnityEditor.AssetDatabase.LoadAssetAtPath<LastEmber.Crafting.RecipeDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(g)))
    .First(r => r.id == "campfire");
var crafting = ctx.GetComponent<LastEmber.Crafting.CraftingSystem>();
crafting.Learn("campfire");
ctx.Look.AddRecoil(-35f);
var input = UnityEngine.InputSystem.InputSystem.settings;
input.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
input.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
crafting.Begin(recipe);
return "build mode=" + ctx.GetComponent<LastEmber.Building.BuildMode>().Active;
