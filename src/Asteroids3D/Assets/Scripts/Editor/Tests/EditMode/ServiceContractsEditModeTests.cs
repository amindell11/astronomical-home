using System;
using System.Collections.Generic;
using NUnit.Framework;
using Objectives;
using Objectives.States;
using UnityEngine;
using Substrate.Services.Objectives;

namespace Tests.EditMode
{
    /// <summary>The objective service carries one sector's spine at a time, and a closed one leaves nothing behind.</summary>
    [Category("Services")]
    public class ServiceContractsEditModeTests
    {
        private readonly List<GameObject> tempObjects = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in tempObjects)
            {
                if (go != null)
                    UnityEngine.Object.DestroyImmediate(go);
            }
            tempObjects.Clear();
        }

        private T CreateMonoBehaviourService<T>() where T : MonoBehaviour
        {
            var go = new GameObject($"Test_{typeof(T).Name}");
            tempObjects.Add(go);
            return go.AddComponent<T>();
        }

        private static Dictionary<string, Func<ObjectiveState>> BuildDefaultBuilders(
            StubKeyTracker key = null, StubExtractionZone zone = null)
        {
            return new Dictionary<string, Func<ObjectiveState>>
            {
                ["explore"] = () => new ExploreState(key ?? new StubKeyTracker(false)),
                ["key"] = () => new KeyAcquiredState(),
                ["extraction"] = () => new ExtractionJumpState(zone ?? new StubExtractionZone(false), hero: null, onCommit: () => { }),
                ["extracted"] = () => new ExtractedState(),
                ["failed"] = () => new FailedState()
            };
        }

        [Test]
        public void ObjectiveService_SetSpineObjective_CreatesTracker_AndForwardsEvents()
        {
            var svc = CreateMonoBehaviourService<ObjectiveService>();
            var key = new StubKeyTracker(false);

            svc.SetSpineObjective(MissionDefinition.CreateDefault(), BuildDefaultBuilders(key));

            Assert.IsNotNull(svc.SpineTracker);
            Assert.AreEqual(ObjectiveType.Explore, svc.SpineState);

            var transitions = new List<(ObjectiveType from, ObjectiveType to)>();
            svc.OnSpineStateChanged += (f, t) => transitions.Add((f, t));

            key.HasKey = true;
            svc.SpineTracker.Tick(0.1f);
            Assert.AreEqual(1, transitions.Count);
            Assert.AreEqual(ObjectiveType.KeyAcquired, svc.SpineState);
        }

        [Test]
        public void ObjectiveService_HandleClose_RemovesTracker()
        {
            var svc = CreateMonoBehaviourService<ObjectiveService>();
            Assert.IsNull(svc.SpineTracker);
            Assert.IsNull(svc.SpineState);

            var handle = svc.SetSpineObjective(MissionDefinition.CreateDefault(), BuildDefaultBuilders());
            Assert.IsNotNull(svc.SpineTracker);
            Assert.AreSame(svc.SpineTracker, handle.Tracker);

            handle.Close();
            Assert.IsNull(svc.SpineTracker);
            Assert.IsNull(svc.SpineState);
        }

        [Test]
        public void ObjectiveService_HandleClose_DetachesForwarder_FromOldTracker()
        {
            var svc = CreateMonoBehaviourService<ObjectiveService>();
            var key = new StubKeyTracker(false);
            var handle = svc.SetSpineObjective(MissionDefinition.CreateDefault(), BuildDefaultBuilders(key));
            var oldTracker = svc.SpineTracker;

            var raised = 0;
            svc.OnSpineStateChanged += (f, t) => raised++;

            handle.Close();
            key.HasKey = true;
            oldTracker.Tick(0.1f);

            Assert.AreEqual(0, raised,
                "A cleared spine tracker must be detached from the service forwarder.");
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
    }
}
