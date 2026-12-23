using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Tables;
using LastEmber.Core;
using LastEmber.EditorTools;

namespace LastEmber.Tests
{
    public class TextTableTests
    {
        [TearDown] public void TearDown() { Loc.Use(null); Loc.UsingGamepad = false; }

        [Test]
        public void TouchTextsNameNoGamepadButtons()
        {
            foreach (var p in Loc.TouchSource)
                StringAssert.DoesNotMatch(@"\b(LT|RT|LB|RB|L3|X|Y|B|D-pad|View)\b|\(.*Start\)|[Mm]ouse", p.Value, p.Key);
        }

        [Test]
        public void TableForTranslatorsHasEveryText()
        {
            var table = TextTable.English();
            Assert.IsNotNull(table);
            var all = TextTable.Collect();
            var stale = all.Where(p => table.GetEntry(p.Key)?.Value != p.Value).Select(p => p.Key).ToList();
            Assert.IsEmpty(stale, "run Tools > Last Ember > Update Text Table: " + string.Join(", ", stale.Take(10)));
        }

        [Test]
        public void OtherLanguageReplacesTextsAndMissingOnesStayEnglish()
        {
            var shared = ScriptableObject.CreateInstance<SharedTableData>();
            var table = ScriptableObject.CreateInstance<StringTable>();
            table.SharedData = shared; table.LocaleIdentifier = "he";
            table.AddEntry("name.water", "מים"); table.AddEntry("item/stone", "אבן"); table.AddEntry("pad/tutorial.next", "A - הבא");
            Loc.Use(table);
            Assert.AreEqual("מים", Loc.Get("name.water"));
            Assert.AreEqual("אבן", Loc.Name("item", "stone", "Stone"));
            Assert.AreEqual("Stick", Loc.Name("item", "stick", "Stick"));
            Assert.AreEqual("LAST EMBER", Loc.Get("game.title"));
            Loc.UsingGamepad = true;
            Assert.AreEqual("A - הבא", Loc.Get("tutorial.next"));
            Loc.Use(null);
            Assert.AreEqual("Water", Loc.Get("name.water"));
            Object.DestroyImmediate(table); Object.DestroyImmediate(shared);
        }
    }
}
