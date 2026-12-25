using System.Collections.Generic;
using System.Linq;
using LastEmber.Core;
using LastEmber.Net;
using NUnit.Framework;

namespace LastEmber.Tests
{
    public class TradeDeskTests
    {
        private const ulong A = 1, B = 2;
        private List<(ulong to, TradeDesk.Note n)> sent;
        private List<StackSave> dropped;
        private TradeDesk desk;
        private bool near, wolves;
        private int swaps;

        [SetUp]
        public void SetUp()
        {
            sent = new List<(ulong, TradeDesk.Note)>();
            dropped = new List<StackSave>();
            near = wolves = true;
            swaps = 0;
            desk = new TradeDesk((to, n) => sent.Add((to, n)), (a, b) => near, (a, b, x, y) => wolves, (id, things) => dropped.AddRange(things));
            desk.Swapped += (a, b, x, y) => swaps++;
        }

        private static List<StackSave> Things(string item, int count) => new List<StackSave> { new StackSave { item = item, count = count } };
        private void Say(ulong from, TradeDesk.Kind kind, ulong with = 0, List<StackSave> things = null, int version = 0, bool wolf = false) =>
            desk.Hear(from, new TradeDesk.Note { kind = (int)kind, with = with, things = things ?? new List<StackSave>(), version = version, wolf = wolf });
        private TradeDesk.Note Last(ulong to, TradeDesk.Kind kind) => sent.LastOrDefault(s => s.to == to && s.n.kind == (int)kind).n;
        private int Shown(ulong to) => Last(to, TradeDesk.Kind.Shown).version;

        private void BothOffer()
        {
            Say(A, TradeDesk.Kind.Open, B);
            Assert.IsNotNull(Last(B, TradeDesk.Kind.Asked));
            Assert.IsNull(Last(A, TradeDesk.Kind.Began));
            Say(A, TradeDesk.Kind.Offer, things: Things("flint", 2));
            Say(B, TradeDesk.Kind.Open, A);
            Assert.IsNotNull(Last(A, TradeDesk.Kind.Began));
            Assert.AreEqual("flint", Last(B, TradeDesk.Kind.Shown).things[0].item); // offered before they came
            Say(B, TradeDesk.Kind.Offer, things: Things("rope", 1));
        }

        [Test]
        public void ProtectedBuildings_AreOnlyTheirBuildersOrAnAdmins()
        {
            Assert.IsTrue(LastEmber.Building.PlacedStructures.MayTakeApart(false, "a", "b", false));
            Assert.IsFalse(LastEmber.Building.PlacedStructures.MayTakeApart(true, "a", "b", false));
            Assert.IsTrue(LastEmber.Building.PlacedStructures.MayTakeApart(true, "a", "b", true));
            Assert.IsTrue(LastEmber.Building.PlacedStructures.MayTakeApart(true, null, "", false));
        }

        [Test]
        public void Asking_IsShown_AndKnowledgeIsNotAnItem()
        {
            BothOffer();
            desk.Hear(A, new TradeDesk.Note { kind = (int)TradeDesk.Kind.Ask, asks = Things("rope", 3) });
            Assert.AreEqual(3, Last(B, TradeDesk.Kind.Shown).asks[0].count);
            var things = Things("flint", 1);
            things.Add(LastEmber.Crafting.Knowledge.Thing("rbow"));
            Assert.AreEqual("rbow\n", LastEmber.Crafting.Knowledge.In(things));
        }

        [Test]
        public void BothAgree_EachGetsWhatTheOtherGave()
        {
            BothOffer();
            Say(A, TradeDesk.Kind.Agree, things: Things("flint", 2), version: Shown(A));
            Assert.IsNull(Last(B, TradeDesk.Kind.Done));
            Assert.IsTrue(Last(B, TradeDesk.Kind.Shown).agreed);
            Say(B, TradeDesk.Kind.Agree, things: Things("rope", 1), version: Shown(B));
            Assert.AreEqual("rope", Last(A, TradeDesk.Kind.Done).things[0].item);
            Assert.AreEqual(2, Last(B, TradeDesk.Kind.Done).things[0].count);
            Assert.AreEqual(1, swaps);
            Assert.IsNull(Last(A, TradeDesk.Kind.Back));
            Assert.IsEmpty(desk.Seated());
        }

        [Test]
        public void ChangingTheOfferGivesBackWhatTheOtherAgreedTo()
        {
            BothOffer();
            int seen = Shown(A);
            Say(A, TradeDesk.Kind.Agree, things: Things("flint", 2), version: seen);
            Say(B, TradeDesk.Kind.Offer, things: Things("stick", 1));
            Assert.AreEqual("flint", Last(A, TradeDesk.Kind.Back).things[0].item);
            // agreed to an older offer than the one that stands now: back too, nothing is swapped
            sent.Clear();
            Say(A, TradeDesk.Kind.Agree, things: Things("flint", 2), version: seen);
            Assert.IsNotNull(Last(A, TradeDesk.Kind.Back));
            Assert.AreEqual(0, swaps);
        }

        [Test]
        public void NobodyAgreesWithSomethingElseThanTheyShowed()
        {
            BothOffer();
            Say(A, TradeDesk.Kind.Agree, things: Things("flint", 1), version: Shown(A));
            Assert.AreEqual(1, Last(A, TradeDesk.Kind.Back).things[0].count);
            Say(A, TradeDesk.Kind.Agree, things: Things("flint", 2), version: Shown(A), wolf: true);
            Assert.IsNotNull(Last(A, TradeDesk.Kind.Back));
            Say(B, TradeDesk.Kind.Agree, things: Things("rope", 1), version: Shown(B));
            Assert.AreEqual(0, swaps);
        }

        [Test]
        public void LeavingGivesEverythingBack()
        {
            BothOffer();
            Say(A, TradeDesk.Kind.Agree, things: Things("flint", 2), version: Shown(A));
            Say(B, TradeDesk.Kind.Leave);
            Assert.AreEqual(2, Last(A, TradeDesk.Kind.Back).things[0].count);
            Assert.IsNotNull(Last(A, TradeDesk.Kind.Ended));
            Assert.IsEmpty(desk.Seated());
        }

        [Test]
        public void ALostConnectionLosesNothing()
        {
            BothOffer();
            Say(A, TradeDesk.Kind.Agree, things: Things("flint", 2), version: Shown(A));
            desk.Gone(A);
            Assert.AreEqual("flint", dropped[0].item);
            Assert.IsNotNull(Last(B, TradeDesk.Kind.Ended));
            Assert.IsNull(Last(A, TradeDesk.Kind.Back)); // they are not there to get it
        }

        [Test]
        public void TooFarOrNoWolf_NothingIsSwapped()
        {
            near = false;
            Say(A, TradeDesk.Kind.Open, B);
            Assert.IsNotNull(Last(A, TradeDesk.Kind.Ended));
            near = true;
            BothOffer();
            wolves = false;
            Say(A, TradeDesk.Kind.Agree, things: Things("flint", 2), version: Shown(A));
            Say(B, TradeDesk.Kind.Agree, things: Things("rope", 1), version: Shown(B));
            Assert.AreEqual(0, swaps);
            Assert.AreEqual("flint", Last(A, TradeDesk.Kind.Back).things[0].item);
            Assert.AreEqual("rope", Last(B, TradeDesk.Kind.Back).things[0].item);
        }
    }
}
