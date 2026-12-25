using LastEmber.Core;
using LastEmber.UI;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class LoadingInfoTests
    {
        private static SaveData World(double hours) => new SaveData
        {
            totalHours = hours,
            player = new PlayerSave { warmth = 80, hunger = 80, thirst = 80, rest = 80, wornBody = "fur_coat" },
        };

        [Test]
        public void Fire_IsTheOneByThePlayer()
        {
            var data = World(12);
            Assert.AreEqual(LoadingInfo.FireState.None, LoadingInfo.Fire(data));
            data.structures.Add(new StructureSave { recipe = "campfire", position = new Vector3(500, 0, 0), lit = true, fuelMinutes = 900 });
            Assert.AreEqual(LoadingInfo.FireState.None, LoadingInfo.Fire(data), "too far");
            var near = new StructureSave { recipe = "campfire", position = new Vector3(3, 0, 0) };
            data.structures.Add(near);
            Assert.AreEqual(LoadingInfo.FireState.Out, LoadingInfo.Fire(data));
            near.emberMinutesLeft = 5;
            Assert.AreEqual(LoadingInfo.FireState.Embers, LoadingInfo.Fire(data));
            near.lit = true; near.fuelMinutes = 10;
            Assert.AreEqual(LoadingInfo.FireState.AlmostOut, LoadingInfo.Fire(data));
            near.fuelMinutes = 500;
            Assert.AreEqual(LoadingInfo.FireState.Burning, LoadingInfo.Fire(data));
        }

        [Test]
        public void StateTips_MostUrgentFirst_AndAllHaveTexts()
        {
            Assert.IsEmpty(LoadingInfo.StateTips(World(12)), "day 1 is summer, all is well");
            var data = World(12);
            data.player.hunger = 10; data.player.warmth = 10; data.player.rest = 5; data.player.woundHoursLeft = 3;
            data.player.brokenLegHoursLeft = 3; data.player.wornBody = null; data.player.thirst = 1;
            var tips = LoadingInfo.StateTips(data);
            Assert.AreEqual("tip.state.cold", tips[0]);
            foreach (var tip in tips) Assert.AreNotEqual(tip, Loc.Get(tip));
            foreach (LoadingInfo.FireState f in System.Enum.GetValues(typeof(LoadingInfo.FireState)))
                if (f != LoadingInfo.FireState.None) Assert.IsTrue(Loc.Source.ContainsKey("load.fire." + f.ToString().ToLowerInvariant()));
        }

        [Test]
        public void EverySeasonAndHour_HasAPicture()
        {
            foreach (Season season in System.Enum.GetValues(typeof(Season)))
                for (int hour = 0; hour < 24; hour++)
                    Assert.IsNotNull(Resources.Load<TextAsset>("Loading/" + LoadingInfo.Picture(season, hour)), season + " " + hour);
        }

        [Test]
        public void People_ShowsNamesAndClothes()
        {
            var data = World(12);
            data.here.Add(new HereSave { name = "Uma", body = "fur_coat" });
            StringAssert.Contains("Uma", LoadingInfo.People(data));
            StringAssert.Contains("fur coat", LoadingInfo.People(data));
        }
    }
}
