#if UNITY_EDITOR
using System.Collections;
using AI.Jobs.Search;
using AI.Tactics;
using NUnit.Framework;
using AI.Pilots;
using Substrate;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Tactics
{
    /// <summary>A hunt patrol's handback, without the hunt: a tactics pilot flown unaware on a steer, then woken
    /// and released the way the alarm does it, fights once it sees its target.</summary>
    [Category("AI")]
    public class SteerHandbackPlayModeTests : AIIntegrationFixture
    {
        private const int SteeredSteps = 50;
        private const int AcquireSteps = 200;

        private Temper settings;
        private SearchSettings search;

        public override void SetUp()
        {
            base.SetUp();
            settings = ScriptableObject.CreateInstance<Temper>();
            search = ScriptableObject.CreateInstance<SearchSettings>();
        }

        public override void TearDown()
        {
            Object.DestroyImmediate(settings);
            Object.DestroyImmediate(search);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator SteeredUnaware_ThenWokenAndReleased_EngagesItsTarget()
        {
            var (hero, _) = CreateAIShip(Vector3.zero, team: 0);
            var (_, patrol) = CreateAIShip(GamePlane.PlanePointToWorld(new Vector2(0f, 20f)), team: 1);
            var brain = patrol.InstallBrain<Pilot>();
            var serialized = new SerializedObject(brain);
            serialized.FindProperty("liveTargeting").boolValue = true;
            serialized.FindProperty("tactics").objectReferenceValue = settings;
            serialized.FindProperty("searchSettings").objectReferenceValue = search;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            patrol.Scout.Unaware = true;
            brain.SteerTo(new Vector2(40f, 20f), 5f);
            for (var step = 0; step < SteeredSteps; step++)
            {
                yield return new WaitForFixedUpdate();
                Assert.IsNull(patrol.context.Anchor, "on its steer it fights nobody");
            }

            patrol.Scout.Unaware = false;
            brain.ClearSteer();
            for (var step = 0; patrol.context.Anchor != hero.Id || !patrol.Gunner.HasTarget; step++)
            {
                Assert.Less(step, AcquireSteps, "released, it takes its target and aims at it");
                yield return new WaitForFixedUpdate();
            }
        }
    }
}
#endif
