#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using Substrate.Sectors.Elements.Stations;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Sectors
{
    /// <summary>The shipped armory, which no run sector places today: the one record of when it claims and when it is spent.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class ArmoryPlayModeTests : FindStationFixture
    {
        [UnityTest]
        [Timeout(60000)]
        public IEnumerator EachFlyIn_Claims_AndOnlyATakeOrTheAlarmSpendsTheArmory()
        {
            UnityEngine.Random.InitState(1333);
            var hero = SpawnHero();
            var hunt = NewHunt(hero);
            var armory = NewStation<Armory>("Armory");
            armory.Configure(Distance, hunt, spacing: Distance, armories: 2);
            Drive(armory.Setup(Context(hero)));
            yield return null;
            yield return null;
            var station = armory.Stations[0];
            var untaken = armory.Stations[1];
            AssertFinds(armory, station, untaken);

            yield return FlyTo(hero, station.Position);
            Assert.AreEqual(1, armory.Claims, "A fly-in counts a claim.");
            Assert.AreEqual(new[] { "arrived Armory", "claimed Armory" }, Beats);
            yield return null;
            Assert.AreEqual(1, armory.Claims, "Sitting in the armory claims nothing more.");
            Assert.IsFalse(station.Spent, "A claim alone leaves the armory live.");

            yield return FlyTo(hero, Away(station));
            yield return FlyTo(hero, station.Position);
            Assert.AreEqual(2, armory.Claims, "Flying back in after a skip claims again.");
            Assert.AreEqual(2, Beats.Count, "The arrival events fire only on the first arrival.");

            armory.Take();
            Assert.IsTrue(station.Spent);
            Assert.IsFalse(station.Lit.activeSelf, "A taken armory goes dark.");
            AssertFinds(armory, untaken);

            yield return FlyTo(hero, Away(station));
            yield return FlyTo(hero, station.Position);
            Assert.AreEqual(2, armory.Claims, "A spent armory gives no claim.");
            Assert.Throws<InvalidOperationException>(armory.Take, "A take needs an open claim.");

            RaiseAlarm(hunt);
            yield return null;
            Assert.IsTrue(untaken.Lit.activeSelf, "An armory stays lit through the gap after the alarm.");
            ReleaseHunt(hunt);
            yield return null;
            Assert.IsTrue(untaken.Spent, "The release spends an untaken armory.");
            AssertFinds(armory);
        }
    }
}
#endif
