using System;
using System.Collections.Generic;
using NUnit.Framework;
using Objectives;
using Objectives.States;
using Ships;
using Ships.Command;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>ObjectiveTracker state machine; the tracker advances at most one step per Tick so UI/audio hooks see every intermediate state.</summary>
    [Category("Objectives")]
    public class ObjectiveTrackerEditModeTests
    {
        private Ship hero;
        private int commits;

        [SetUp]
        public void SetUp()
        {
            hero = new GameObject("Hero").AddComponent<Ship>();
            commits = 0;
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(hero.gameObject);

        private void RequestJump() => ((IJumpDrive)hero).RequestJump();

        private (ObjectiveTracker tracker, StubKeyTracker key, BoolRef alive, StubExtractionZone zone)
            BuildExploreTracker(bool playerInZone = false)
        {
            var key = new StubKeyTracker(false);
            var alive = new BoolRef(true);
            var zone = new StubExtractionZone(playerInZone);

            var builders = new Dictionary<string, Func<ObjectiveState>>
            {
                ["explore"] = () => new ExploreState(key),
                ["key"] = () => new KeyAcquiredState(),
                ["extraction"] = () => new ExtractionJumpState(zone, hero, () => commits++),
                ["extracted"] = () => new ExtractedState(),
                ["failed"] = () => new FailedState()
            };

            var tracker = new ObjectiveTracker(
                MissionDefinition.CreateDefault(
                    failCriteria: () => !alive.Value),
                builders);

            return (tracker, key, alive, zone);
        }

        [Test]
        public void Explore_TransitionsToKeyAcquired_WhenKeyPickedUp()
        {
            var (tracker, key, _, _) = BuildExploreTracker();

            tracker.Tick(0.1f); // key=false → stays Explore
            Assert.AreEqual(ObjectiveType.Explore, tracker.CurrentState);

            key.HasKey = true;
            tracker.Tick(0.1f); // ExploreState.IsComplete=true → KeyAcquired
            Assert.AreEqual(ObjectiveType.KeyAcquired, tracker.CurrentState);
        }

        [Test]
        public void AnyState_TransitionsToFailed_WhenPlayerDies_DuringExtraction()
        {
            var (tracker, key, alive, _) = BuildExploreTracker();

            key.HasKey = true;
            tracker.Tick(0.1f); // → KeyAcquired
            tracker.Tick(0.1f); // → ExtractionChallenge
            Assert.AreEqual(ObjectiveType.ExtractionChallenge, tracker.CurrentState);

            alive.Value = false;
            tracker.Tick(0.1f);
            Assert.AreEqual(ObjectiveType.Failed, tracker.CurrentState);

            alive.Value = true;
            tracker.Tick(9999f);
            Assert.AreEqual(ObjectiveType.Failed, tracker.CurrentState, "A lost sector stays lost.");
        }

        [Test]
        public void OnStateChanged_FiresOncePerTransition_FullSuccessPath()
        {
            var (tracker, key, _, zone) = BuildExploreTracker(playerInZone: true);

            var transitions = new List<(ObjectiveType from, ObjectiveType to)>();
            tracker.OnStateChanged += (f, t) => transitions.Add((f, t));
            var steps = new List<string> { tracker.CurrentStep };
            tracker.OnStepChanged += step =>
            {
                steps.Add(step);
                Assert.AreEqual(step, tracker.CurrentStep);
            };

            key.HasKey = true;
            tracker.Tick(0.1f); // Explore → KeyAcquired
            tracker.Tick(0.1f); // KeyAcquired → ExtractionChallenge
            RequestJump();
            tracker.Tick(0.1f); // ExtractionChallenge → Extracted
            tracker.Tick(9999f); // a won sector stays won

            CollectionAssert.AreEqual(new[] { "explore", "key", "extraction", "extracted" }, steps);

            Assert.AreEqual(3, transitions.Count, "Expected exactly 3 transitions on the success path.");
            Assert.AreEqual((ObjectiveType.Explore,              ObjectiveType.KeyAcquired),         transitions[0]);
            Assert.AreEqual((ObjectiveType.KeyAcquired,          ObjectiveType.ExtractionChallenge),  transitions[1]);
            Assert.AreEqual((ObjectiveType.ExtractionChallenge,  ObjectiveType.Extracted),            transitions[2]);
        }

        [Test]
        public void ExtractionJump_CommitsOnlyOnARequestWhileEligible()
        {
            var (tracker, key, _, zone) = BuildExploreTracker();

            key.HasKey = true;
            tracker.Tick(0.1f); // → KeyAcquired
            zone.InZone = true;
            RequestJump(); // before the gate step opens
            tracker.Tick(0.1f); // → ExtractionChallenge
            Assert.AreEqual(ObjectiveType.ExtractionChallenge, tracker.CurrentState);

            zone.InZone = false;
            RequestJump();
            tracker.Tick(0.1f);
            Assert.AreEqual(ObjectiveType.ExtractionChallenge, tracker.CurrentState,
                "A request while the zone reports the hero outside must not commit.");

            zone.InZone = true;
            tracker.Tick(0.1f);
            Assert.AreEqual(ObjectiveType.ExtractionChallenge, tracker.CurrentState,
                "Eligibility alone must not commit; the earlier request was dropped.");

            RequestJump();
            RequestJump();
            tracker.Tick(0.1f);
            Assert.AreEqual(ObjectiveType.Extracted, tracker.CurrentState);

            RequestJump();
            Assert.AreEqual(1, commits, "One jump, however often the key is pressed.");
        }

        [Test]
        public void OnStepChanged_FiresForSameTypeStepTransition_WhereOnStateChangedStaysSilent()
        {
            var mission = new MissionDefinition("a", new Dictionary<string, string> { { "a", "b" } });
            var builders = new Dictionary<string, Func<ObjectiveState>>
            {
                ["a"] = () => new KeyAcquiredState(),
                ["b"] = () => new KeyAcquiredState()
            };
            var tracker = new ObjectiveTracker(mission, builders);

            var steps = new List<string>();
            var typeTransitions = 0;
            tracker.OnStepChanged += steps.Add;
            tracker.OnStateChanged += (_, _) => typeTransitions++;

            tracker.Tick(0.1f);

            CollectionAssert.AreEqual(new[] { "b" }, steps,
                "Same-type step transitions must raise the step event.");
            Assert.AreEqual(0, typeTransitions,
                "Sanity: the type-level event suppresses same-type transitions.");
        }

        [Test]
        public void KeyPickup_SpawnKey_RepositionsAndReactivates()
        {
            var go = new GameObject("Key");
            go.AddComponent<SphereCollider>();
            try
            {
                var kp = go.AddComponent<KeyPickup>();
                kp.SpawnKey(Vector3.zero);
                go.SetActive(false);

                kp.SpawnKey(new Vector3(10f, 0f, 0f));
                Assert.IsTrue(go.activeSelf, "SpawnKey should reactivate the key");
                Assert.IsFalse(kp.PlayerHasKey);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private sealed class StubKeyTracker : IKeyTracker
        {
            public bool HasKey;
            public StubKeyTracker(bool hasKey) => HasKey = hasKey;
            public bool PlayerHasKey => HasKey;
        }

        private sealed class StubExtractionZone : IExtractionZone
        {
            public bool InZone;
            public StubExtractionZone(bool inZone) => InZone = inZone;
            public bool IsPlayerInZone => InZone;
        }

        /// <summary>Mutable reference wrapper for bool, used in Func closures.</summary>
        private sealed class BoolRef
        {
            public bool Value;
            public BoolRef(bool value) => Value = value;
        }
    }
}
