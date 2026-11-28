using NUnit.Framework;
using UnityEditor;
using LastEmber.AI;
using LastEmber.Player;
using LastEmber.Survival;
using PlayerSettings = LastEmber.Player.PlayerSettings; // UnityEditor has one too

namespace LastEmber.Tests
{
    public class EnduranceTests
    {
        [Test]
        public void TiresAfterItsSprintTime()
        {
            var e = new Endurance(5f, 20f, 0.5f);
            e.Tick(4.9f, true);
            Assert.IsFalse(e.IsTired);
            e.Tick(0.2f, true);
            Assert.IsTrue(e.IsTired);
        }

        [Test]
        public void StaysTiredUntilEnoughStrengthIsBack()
        {
            var e = new Endurance(5f, 20f, 0.5f);
            e.Tick(6f, true);
            e.Tick(9f, true); // still running, but slowly
            Assert.IsTrue(e.IsTired);
            e.Tick(1.1f, true);
            Assert.IsFalse(e.IsTired);
            e.Tick(2.6f, true); // only half is back, so the next burst is short
            Assert.IsTrue(e.IsTired);
        }

        [Test]
        public void ZeroSprintTimeNeverTires()
        {
            var e = new Endurance(0f, 20f, 0.5f);
            e.Tick(1000f, true);
            Assert.IsFalse(e.IsTired);
        }

        [Test]
        public void AHunterCanCatchATiredHare()
        {
            var hare = AssetDatabase.LoadAssetAtPath<AnimalDefinition>("Assets/_Game/Data/Animals/Animal_Hare.asset");
            var player = AssetDatabase.LoadAssetAtPath<PlayerSettings>("Assets/_Game/Data/Settings/PlayerSettings.asset");
            var survival = AssetDatabase.LoadAssetAtPath<SurvivalSettings>("Assets/_Game/Data/Settings/SurvivalSettings.asset");
            Assert.Greater(hare.runSpeed, player.sprintSpeed, "a fresh hare is faster than a person");
            Assert.Less(hare.tiredRunSpeed, player.sprintSpeed);
            Assert.Greater(hare.sprintSeconds, 0f);
            Assert.Greater(100f / survival.sprintStaminaPerSecond, hare.sprintSeconds * 2f, "the player outlasts a burst");
        }
    }
}
