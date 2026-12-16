using System;
using System.Collections.Generic;
using NUnit.Framework;
using Objectives;
using Objectives.Presentation;
using Substrate.Services.Objectives;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode
{
    [TestFixture]
    [Category("Objectives")]
    public class ObjectiveCallEditModeTests
    {
        private GameObject root;
        private ObjectiveService service;
        private Sprite icon;
        private SectorPhaseProgress phase;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Objective call");
            service = root.AddComponent<ObjectiveService>();
            icon = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), Vector2.zero);
            phase = new SectorPhaseProgress(1, 3, 16f, false, caption: PhaseCaption.Lull);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(icon);
        }

        private void OpenSpine(ObjectiveType state, Transform target = null) => service.SetSpineObjective(
            new MissionDefinition("spine", new Dictionary<string, string>()),
            new Dictionary<string, Func<ObjectiveState>> { ["spine"] = () => new FixedState(state) },
            target, () => phase);

        private FindMarker Find(FindOffer offer, bool wanted)
        {
            var find = service.MarkFind(root.transform, icon, Color.white, offer);
            find.Wanted = wanted;
            return find;
        }

        [Test]
        public void NoSpine_CallsNothing() =>
            Assert.AreEqual(ObjectiveCallKind.None, ObjectiveCall.Of(service));

        [Test]
        public void AHeldHunt_CallsTheModStation_AndPulsesEveryModFind()
        {
            phase = new SectorPhaseProgress(-1, 3, 40f, false, HuntReading.Held);
            OpenSpine(ObjectiveType.Survive);
            var repair = Find(FindOffer.Repair, true);
            var mod = Find(FindOffer.Upgrade, false);

            var call = ObjectiveCall.Of(service);

            Assert.AreEqual(ObjectiveCallKind.FlyToModStation, call);
            Assert.IsTrue(ObjectiveCall.Pulses(call, mod));
            Assert.IsFalse(ObjectiveCall.Pulses(call, repair));
        }

        [Test]
        public void ALull_WithWantedRepairAndMod_CallsRepair()
        {
            OpenSpine(ObjectiveType.Survive);
            var repair = Find(FindOffer.Repair, true);
            var mod = Find(FindOffer.Upgrade, true);

            var call = ObjectiveCall.Of(service);

            Assert.AreEqual(ObjectiveCallKind.Repair, call);
            Assert.IsTrue(ObjectiveCall.Pulses(call, repair));
            Assert.IsFalse(ObjectiveCall.Pulses(call, mod));
        }

        [Test]
        public void ALull_WithAnUnwantedRepair_AndAWantedMod_CallsUpgrades()
        {
            OpenSpine(ObjectiveType.Survive);
            Find(FindOffer.Repair, false);
            var mod = Find(FindOffer.Upgrade, true);

            var call = ObjectiveCall.Of(service);

            Assert.AreEqual(ObjectiveCallKind.Upgrades, call);
            Assert.IsTrue(ObjectiveCall.Pulses(call, mod));
        }

        [Test]
        public void TheClosingLull_WithOnlyTheBeaconOpen_CallsUpgrades()
        {
            phase = new SectorPhaseProgress(3, 3, 16f, false, caption: PhaseCaption.EliteIn);
            OpenSpine(ObjectiveType.Survive, root.transform);

            Assert.AreEqual(ObjectiveCallKind.Upgrades, ObjectiveCall.Of(service));
        }

        [Test]
        public void ALull_WithOnlyAWantedArmory_CallsNothing()
        {
            OpenSpine(ObjectiveType.Survive);
            var armory = Find(FindOffer.Weapon, true);

            var call = ObjectiveCall.Of(service);

            Assert.AreEqual(ObjectiveCallKind.None, call);
            Assert.IsFalse(ObjectiveCall.Pulses(call, armory));
        }

        [Test]
        public void AnActiveCue_SuppressesTheLullCall()
        {
            phase = new SectorPhaseProgress(1, 3, 16f, false, caption: PhaseCaption.Lull,
                cue: new ObjectiveCue(ObjectiveCueKind.Site, "RESTORE POWER TO THE JUMP GATE · 0/2"));
            OpenSpine(ObjectiveType.Survive);
            Find(FindOffer.Repair, true);
            Find(FindOffer.Upgrade, true);

            Assert.AreEqual(ObjectiveCallKind.None, ObjectiveCall.Of(service));
        }

        [Test]
        public void OutsideALull_CallsNothing()
        {
            phase = new SectorPhaseProgress(1, 3, 16f, false, caption: PhaseCaption.NextWave);
            OpenSpine(ObjectiveType.Survive);
            Find(FindOffer.Repair, true);
            Assert.AreEqual(ObjectiveCallKind.None, ObjectiveCall.Of(service), "A wave is no lull.");

            phase = new SectorPhaseProgress(3, 3, 0f, false, caption: PhaseCaption.EliteIn);
            OpenSpine(ObjectiveType.ClearHostiles);
            Assert.AreEqual(ObjectiveCallKind.None, ObjectiveCall.Of(service), "The elite fight is no lull.");
        }

        private sealed class FixedState : ObjectiveState
        {
            private readonly ObjectiveType state;
            public FixedState(ObjectiveType state) => this.state = state;
            public override ObjectiveType StateType => state;
            public override bool IsComplete => false;
            public override void Tick(float deltaTime) { }
        }
    }
}
