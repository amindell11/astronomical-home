using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AI;
using Capture;
using Capture.Recording;
using Game;
using Game.Player;
using Game.Preview.Fixtures;
using Ships;
using Substrate.Sectors;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using Substrate.Sessions;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Tests.PlayMode.Common
{

/// <summary>
/// Centralized asset loading for PlayMode tests.
/// Reduces duplication of AssetDatabase.LoadAssetAtPath calls across test suites.
/// </summary>
public static class TestAssets
{
    // Standard asset paths
    private const string CrimsonPrefabPath = "Assets/Prefabs/Ships/Crimson.prefab";
    private const string TestPilotMpcPath = "Assets/Prefabs/Pilots/TestPilotMPC.prefab";
    private const string PlayerPilotPath = "Assets/Prefabs/Pilots/PlayerPilot.prefab";
    private const string ObserverCamPrefabPath = "Assets/Prefabs/Cameras/Main Camera.prefab";
    private const string TrialRunPath = "Assets/Settings/Game/SurvivalTrialRun.asset";
    private const string PreviewFixturesPath = "Assets/Settings/Game/Preview/PreviewFixtures.asset";

    public static Ship LoadCrimsonPrefab() => Load<Ship>(CrimsonPrefabPath);

    public static AIFlight LoadTestPilotMpc() => Load<AIFlight>(TestPilotMpcPath);

    public static PlayerFlight LoadPlayerPilot() => Load<PlayerFlight>(PlayerPilotPath);

    public static PreviewFixture Fixture(string layout)
    {
        var fixtures = Load<PreviewFixtures>(PreviewFixturesPath);
        if (!fixtures)
            throw new InvalidOperationException($"'{PreviewFixturesPath}' is not a {nameof(PreviewFixtures)} asset.");
        return fixtures.Fixture(layout);
    }

    public static SectorRun TrialRun() => Load<SectorRun>(TrialRunPath);

    /// <summary>The shipped run's run sector at <paramref name="position"/>, dealt there in written order with its first locale.</summary>
    public static DealtSector Dealt(int position) => TrialRun().InOrder()[position];

    public static RunSector RunSector(string factionId) =>
        TrialRun().Sectors.Single(sector => sector.Layout.Faction.id == factionId);

    /// <summary>The shipped run sector flying <paramref name="factionId"/>, dealt to <paramref name="position"/> with its first locale.</summary>
    public static DealtSector Dealt(string factionId, int position)
    {
        var sectors = TrialRun().Sectors.ToList();
        var sector = RunSector(factionId);
        sectors.Remove(sector);
        sectors.Insert(position, sector);
        var run = SectorRun.Create(sectors.ToArray());
        try
        {
            return run.InOrder()[position];
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(run);
        }
    }

    /// <summary>Each of <paramref name="layouts"/> staged at its index with empty pacing under <paramref name="locale"/>.</summary>
    public static DealtSector[] PlainDeal(LocaleSky locale, params Sector[] layouts) =>
        layouts.Select((layout, position) => SectorRun.Stage(layout, position, locale, new PacingBlock())).ToArray();

    /// <summary>Each of <paramref name="layouts"/> staged at its index with empty pacing under Bastion's first locale.</summary>
    public static DealtSector[] PlainDeal(params Sector[] layouts) => PlainDeal(RunSector("bastion").Locales[0], layouts);

    /// <summary>A staged deal for <see cref="GameHost.stagedDeal"/> that flies <paramref name="deal"/> in every run.</summary>
    public static Func<System.Random, IReadOnlyList<DealtSector>> StagedEveryRun(params DealtSector[] deal) => _ => deal;

    /// <summary>
    /// <paramref name="dealt"/>'s position and locale staged on the scratch <paramref name="layout"/> with
    /// <paramref name="pacing"/>, the layout first given the dealt prefab's faction and station dress.
    /// </summary>
    public static DealtSector Restaged(this DealtSector dealt, Sector layout, PacingBlock pacing)
    {
        layout.SetIdentity(dealt.Faction, dealt.Layout.StationDress);
        return SectorRun.Stage(layout, dealt.Position, dealt.Locale, pacing);
    }

    /// <summary><paramref name="dealt"/> staged again under <paramref name="locale"/>, keeping its layout, position and pacing.</summary>
    public static DealtSector Under(this DealtSector dealt, LocaleSky locale) =>
        SectorRun.Stage(dealt.Layout, dealt.Position, locale, dealt.Pacing.ToBlock());

    /// <summary>
    /// A run sector on <paramref name="layout"/>'s own GameObject, with <paramref name="lookOf"/>'s station dress and
    /// locales, flying <paramref name="faction"/> (null: lookOf's) and <paramref name="pacing"/> at every position
    /// (null: lookOf's pacing assets), and showing <paramref name="locale"/> alone when one is given.
    /// </summary>
    public static RunSector ScratchRunSector(Action<UnityEngine.Object> track, Sector layout, Faction faction = null,
        PacingBlock pacing = null, LocaleSky locale = null, string lookOf = "bastion")
    {
        var source = RunSector(lookOf);
        layout.SetIdentity(faction ? faction : source.Layout.Faction, source.Layout.StationDress);
        if (!layout.TryGetComponent<RunSector>(out var sector))
        {
            // The editor checks a component as it is added, before Set authors it; deals recheck.
            LogAssert.Expect(LogType.Exception,
                new Regex($"Run sector '{Regex.Escape(layout.name)}' lists no locales\\."));
            sector = layout.gameObject.AddComponent<RunSector>();
        }
        SectorPacing first = source.PacingAt(0), second = source.PacingAt(1), third = source.PacingAt(2);
        if (pacing != null)
        {
            var asset = ScriptableObject.CreateInstance<SectorPacing>();
            asset.block = pacing;
            track(asset);
            first = second = third = asset;
        }
        sector.Set(locale ? new[] { locale } : source.Locales.ToArray(), first, second, third);
        return sector;
    }

    /// <summary>
    /// A copy of the shipped run sector flying <paramref name="lookOf"/>, on its own copied layout, showing
    /// <paramref name="locale"/> alone. The copy sits under an inactive holder, so none of its parts wake.
    /// </summary>
    public static RunSector ScratchRunSector(Action<UnityEngine.Object> track, LocaleSky locale, string lookOf)
    {
        var holder = new GameObject("Scratch run sector");
        holder.SetActive(false);
        track(holder);
        var source = RunSector(lookOf);
        var copy = UnityEngine.Object.Instantiate(source, holder.transform);
        copy.Set(new[] { locale }, source.PacingAt(0), source.PacingAt(1), source.PacingAt(2));
        return copy;
    }

    /// <summary>
    /// A test's own faction and pacing dealt to <paramref name="position"/> on <paramref name="layout"/>, in
    /// <paramref name="lookOf"/>'s station dress, beside the other two shipped run sectors.
    /// </summary>
    public static DealtSector ScratchDealt(Action<UnityEngine.Object> track, Faction faction, Sector layout,
        PacingBlock pacing, int position = 0, string lookOf = "bastion")
    {
        var source = RunSector(lookOf);
        var sectors = TrialRun().Sectors.Where(sector => sector != source).ToList();
        sectors.Insert(position, ScratchRunSector(track, layout, faction, pacing, lookOf: lookOf));
        var run = SectorRun.Create(sectors.ToArray());
        try
        {
            return run.InOrder()[position];
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(run);
        }
    }

    public static T Load<T>(string assetPath) where T : UnityEngine.Object
    {
#if UNITY_EDITOR
        return AssetDatabase.LoadAssetAtPath<T>(assetPath);
#else
        return null;
#endif
    }

    /// <summary>A live observer camera built from the authored prefab the game host spawns.</summary>
    public static global::Cameras.ObserverCam NewObserverCam()
    {
#if UNITY_EDITOR
        var prefab = AssetDatabase.LoadAssetAtPath<global::Cameras.ObserverCam>(ObserverCamPrefabPath);
        return prefab ? UnityEngine.Object.Instantiate(prefab) : null;
#else
        return null;
#endif
    }

    public static string CaptureCommit()
    {
        var args = Environment.GetCommandLineArgs();
        for (var i = 0; i < args.Length - 1; i++)
            if (args[i] == "-captureCommit") return args[i + 1];
        throw new InvalidOperationException("Graphics capture tests require the launcher's -captureCommit.");
    }

    /// <summary>The Editor-owned capture module, resolved by name because the test assemblies do not reference its assembly.</summary>
    public static IEpisodeCapture NewNativeCapture() => (IEpisodeCapture)ScriptableObject.CreateInstance(
        Type.GetType("Capture.GameView.GameViewEpisodeCapture, Capture.GameView.Editor",
            throwOnError: true));
}

} // namespace Tests.PlayMode.Common
