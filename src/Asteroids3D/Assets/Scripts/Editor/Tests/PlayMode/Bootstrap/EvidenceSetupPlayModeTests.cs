#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using Game;
using Game.Dev;
using Game.Runs;
using NUnit.Framework;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Stations;
using Tests.PlayMode.Common;
using UI.Screens;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Bootstrap
{
    [Category("Bootstrap")]
    [Category("RequiresLfsPng")]
    [Category("RequiresGraphics")]
    public class EvidenceSetupPlayModeTests : PlayModeWorldFixture
    {
        private GameHost host;

        public override void TearDown()
        {
            if (host)
            {
                var recordDir = Path.GetDirectoryName(host.runRecordPath);
                host.Units?.Clear();
                DestroyTestObject(host);
                if (Directory.Exists(recordDir)) Directory.Delete(recordDir, true);
            }
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator RestartFromOpenPick_ResetsTheSectorAndOffersTheSameMod()
        {
            Boot(sector: "Bastion", offer: "AnchorPin");
            yield return WaitFor(() => Ready(), "the first evidence attempt entered flight");
            var rig = host.GetComponentInChildren<PlayerRig>();
            var first = host.ActiveSector;
            var firstLead = AssertArrivalOutsideStation(rig);
            Assert.That(rig.Player.Weapons.SecondaryMountPrefab.name, Is.EqualTo("Harpoons"));
            Assert.That(host.runRecordPath, Is.Not.EqualTo(new RunRecordStore().Path));
            Assert.That(rig.Mods.All(), Is.Empty);

            Claim(rig, firstLead);
            yield return WaitFor(() => Pick(), "claim opened the first real mod pick");
            Assert.That(Time.timeScale, Is.Zero);
            RestartButton().onClick.Invoke();
            yield return WaitFor(() => Ready(first), "the second evidence attempt entered flight");
            Assert.That(Pick(), Is.Null);
            Assert.That(Time.timeScale, Is.GreaterThan(0f));
            Assert.That(host.GetComponentsInChildren<EvidenceOverlay>(), Has.Length.EqualTo(1));
            var secondLead = AssertArrivalOutsideStation(rig);

            Claim(rig, secondLead);
            yield return WaitFor(() => Pick(), "claim after restart opened a new mod pick");
            Pick().Choose(0);
            yield return WaitFor(() => !Pick(), "selecting the pinned card closed the pick");
            Assert.That(rig.Mods.PickedNames(), Is.EqualTo(new[] { "AnchorPin" }));
            yield return host.Shutdown();
        }

        [UnityTest]
        public IEnumerator StartingMod_ReappliesOneCopyOnEachAttempt()
        {
            Boot(sector: "Shoal", mod: "Backstab");
            yield return WaitFor(() => Ready(), "the starting-mod attempt entered flight");
            var first = host.ActiveSector;
            var rig = host.GetComponentInChildren<PlayerRig>();
            Assert.That(rig.Mods.PickedNames(), Is.EqualTo(new[] { "Backstab" }));
            Assert.That(Pick(), Is.Null);

            RestartButton().onClick.Invoke();
            yield return WaitFor(() => Ready(first), "the next attempt entered the same faction sector");
            Assert.That(rig.Mods.PickedNames(), Is.EqualTo(new[] { "Backstab" }));
            Assert.That(host.ActiveSector.Faction.id, Is.EqualTo("shoal"));
            yield return host.Shutdown();
        }

        private void Boot(string sector, string mod = null, string offer = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameHost>("Assets/Prefabs/Game/GameHost.prefab");
            var staging = new GameObject("Inactive game host staging");
            staging.SetActive(false);
            host = Object.Instantiate(prefab, staging.transform);
            host.gameObject.SetActive(false);
            host.transform.SetParent(null);
            Object.Destroy(staging);
            host.musicPrefab = null;
            host.companionLines = null;
            host.evidenceSetup = new EvidenceSetup
            {
                id = Guid.NewGuid().ToString("N"),
                label = "evidence-test",
                instruction = "Check the staged scenario.",
                sector = sector,
                primary = "Lasers",
                secondary = "Harpoons",
                mod = mod,
                offer = offer,
            };
            host.gameObject.SetActive(true);
        }

        private bool Ready(Sector prior = null)
        {
            var rig = host.GetComponentInChildren<PlayerRig>();
            return host.ActiveSector && host.ActiveSector != prior && rig && rig.Tally.SecondsSurvived > 0f;
        }

        private ModStation.Station AssertArrivalOutsideStation(PlayerRig rig)
        {
            var mods = host.ActiveSector.Module<ModStation>();
            var lead = mods.Stations[0];
            Assert.That(mods.Offered(0), Is.True);
            Assert.That(mods.Claims, Is.Zero);
            Assert.That(lead.Zone.IsPlayerInZone, Is.False);
            Assert.That(Vector3.Distance(rig.Player.transform.position, lead.Position), Is.LessThan(mods.ClearRadius));
            Assert.That(Vector3.Dot(rig.Player.transform.up, (lead.Position - rig.Player.transform.position).normalized),
                Is.GreaterThan(.98f));
            return lead;
        }

        private void Claim(PlayerRig rig, ModStation.Station lead) =>
            host.Units.RespawnShip(rig.Player.Id, GamePlane.WorldPointToPlane(lead.Position), 0f);

        private LullPickScreen Pick() => host.GetComponentInChildren<LullPickScreen>();

        private Button RestartButton() =>
            host.GetComponentInChildren<EvidenceOverlay>().transform.Find("Evidence card/Restart").GetComponent<Button>();

        private static IEnumerator WaitFor(Func<bool> condition, string message) =>
            AsyncAssert.WaitUntil(condition, 30f, message);
    }
}
#endif
