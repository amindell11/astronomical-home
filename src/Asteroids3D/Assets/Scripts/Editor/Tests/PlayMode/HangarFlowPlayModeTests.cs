#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Damage;
using Game;
using Game.Runs;
using NUnit.Framework;
using Ships.Registry;
using Substrate.Services;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using UI.Hangar.Hardware;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode
{
    /// <summary>
    /// Guards the hangar's non-interactive path: when presentation is off (headless/RL) the host's
    /// <see cref="GameHost.RunHangar"/> step must apply the standing loadout and finish on its
    /// own — never instantiate the screen or block waiting for a Launch click. Also guards the
    /// rig's parking invariant across that step: the player is parked outside a sector (so nothing
    /// of it renders behind the hangar) and live once the step hands it to the sector load.
    /// </summary>
    [Category("UI")]
    public class HangarFlowPlayModeTests : PlayModeWorldFixture
    {
        private const string RigPrefabPath = "Assets/Prefabs/MiscObjects/PlayerRig.prefab";
        private const string ConsolePrefabPath = "Assets/Prefabs/UI/HangarConsole.prefab";

        private GameObject hostGo;
        private GameObject servicesGo;
        private PlayerRig playerRig;
        private UnitService unitService;

        public override void TearDown()
        {
            if (playerRig) playerRig.Teardown();
            if (unitService) unitService.Clear();
            DestroyTestObject(hostGo);
            DestroyTestObject(playerRig ? playerRig.gameObject : null);
            DestroyTestObject(servicesGo);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator RunHangar_Headless_FinishesWithoutTheConsole_AndThePlayerIsLive()
        {
            var host = CreateHost();
            yield return BuildParkedRig();

            RunHeadlessHangar(host);

            Assert.IsNull(Object.FindFirstObjectByType<HangarConsole>(FindObjectsInactive.Include),
                "no hangar console was instantiated on the non-interactive path");
            Assert.IsTrue(playerRig.Player.gameObject.activeSelf, "the hangar step hands the sector load a live player");
        }

        [UnityTest]
        public IEnumerator AlivePlayer_ParkedOutsideSector_LiveAfterHangarStep()
        {
            var host = CreateHost();
            var died = false;
            yield return BuildParkedRig((_, _) => died = true);
            Assert.IsFalse(playerRig.Player.gameObject.activeSelf, "the first hangar sees the alive player parked");
            RunHeadlessHangar(host);

            // What the host does after a completed sector unloads, with the player still alive.
            playerRig.Park();
            Assert.IsFalse(playerRig.Player.gameObject.activeSelf,
                "the hangar after a completed sector sees the player parked");
            Assert.IsFalse(died, "parking an alive player does not read as a death");
            Assert.IsTrue(unitService.Registry.TryGetShip(playerRig.Player.Id, out _),
                "a parked player stays registered");

            RunHeadlessHangar(host);
            Assert.IsTrue(playerRig.Player.gameObject.activeSelf, "the next hangar step revives the parked player");
        }

        private void RunHeadlessHangar(GameHost host)
        {
            var step = host.RunHangar(playerRig, presentationEnabled: false, hostGo.transform);
            Assert.IsFalse(step.MoveNext(), "a headless hangar step never waits for a Launch click");
        }

        // An inactive host never runs Awake, so its flow stays idle and it needs unlocks.
        private GameHost CreateHost()
        {
            hostGo = new GameObject("TestHost");
            hostGo.SetActive(false);
            var host = hostGo.AddComponent<GameHost>();
            host.unlocks = NoUnlocks();
            host.hangarConsolePrefab = AssetDatabase.LoadAssetAtPath<HangarConsole>(ConsolePrefabPath);
            Assert.IsNotNull(host.hangarConsolePrefab, "test premise: the host has a console it could show");
            return host;
        }

        private IEnumerator BuildParkedRig(Action<ShipId, DamageInfo> onPlayerDeath = null)
        {
            servicesGo = new GameObject("TestServices");
            unitService = servicesGo.AddComponent<UnitService>();
            var objectiveService = servicesGo.AddComponent<ObjectiveService>();
            ShipServices.Compose(unitService, servicesGo.transform, presentationEnabled: false);

            playerRig = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PlayerRig>(RigPrefabPath));
            // With no observer and no presentation the rig builds no camera, so this runs hosted.
            yield return playerRig.Build(unitService, objectiveService, presentationEnabled: false, observer: null,
                servicesGo.transform, new SessionFrame(Vector2.zero), onPlayerDeath);
            Assert.IsNotNull(playerRig.Player, "rig built a player");
        }

        private static ShipUnlocks NoUnlocks() =>
            new(Path.Combine(Application.temporaryCachePath, "no-run-records.jsonl"),
                new Dictionary<string, string>());
    }
}
#endif
