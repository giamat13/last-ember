using LastEmber.Core;
using LastEmber.Player;
using System.Linq;
using System.Reflection;
public static class HumanCheck
{
    static void Run(string command)
    {
        var ui = UnityEngine.Object.FindObjectOfType<LastEmber.UI.UIRoot>();
        var f = typeof(LastEmber.UI.UIRoot).GetFields(BindingFlags.NonPublic | BindingFlags.Instance).First(x => x.FieldType == typeof(TMPro.TMP_InputField));
        ((TMPro.TMP_InputField)f.GetValue(ui)).text = command;
        typeof(LastEmber.UI.UIRoot).GetMethod("SubmitDebugCommand", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, null);
    }
    static string State()
    {
        var c = PlayerContext.Local;
        return $"{GameSession.Species} carry={c.Bag.Inventory.MaxWeightKg:0.0} cold={c.Vitals.Model.ColdLossScale} dmg={c.Vitals.Model.DamageTakenScale} speed={GameSession.Human.speedMultiplier} strengthXp={c.Skills.Model.Xp(Skill.Strength):0.0}";
    }
    public static string Check()
    {
        string a = State(); Run("human Neanderthal"); string b = State(); Run("human HomoSapiens"); string c = State();
        return a + "\n" + b + "\n" + c;
    }
}
