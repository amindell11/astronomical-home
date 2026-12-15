using System;
using System.Collections.Generic;
using System.Linq;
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
using UI.Audio;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditorInternal;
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
    private const string GameHostPrefabPath = "Assets/Prefabs/Game/GameHost.prefab";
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

    /// <summary>The shipped run's sector at <paramref name="position"/>, dealt there in written order with its first locale.</summary>
    public static DealtSector Dealt(int position) => TrialRun().InOrder()[position];

    /// <summary>The shipped run's sector prefab flying <paramref name="factionId"/>.</summary>
    public static Sector RunSector(string factionId) =>
        TrialRun().Sectors.Single(sector => sector.Faction.id == factionId);

    /// <summary>The shipped sector flying <paramref name="factionId"/>, staged at <paramref name="position"/> with its first locale.</summary>
    public static DealtSector Dealt(string factionId, int position)
    {
        var sector = RunSector(factionId);
        return SectorRun.Stage(sector, position, sector.Locales[0]);
    }

    /// <summary>Each of <paramref name="layouts"/> staged at its index under <paramref name="locale"/>.</summary>
    public static DealtSector[] PlainDeal(LocaleSky locale, params Sector[] layouts) =>
        layouts.Select((layout, position) => SectorRun.Stage(layout, position, locale)).ToArray();

    /// <summary>Each of <paramref name="layouts"/> staged at its index under Bastion's first locale.</summary>
    public static DealtSector[] PlainDeal(params Sector[] layouts) => PlainDeal(RunSector("bastion").Locales[0], layouts);

    /// <summary>A staged deal for <see cref="GameHost.stagedDeal"/> that flies <paramref name="deal"/> in every run.</summary>
    public static Func<System.Random, IReadOnlyList<DealtSector>> StagedEveryRun(params DealtSector[] deal) => _ => deal;

    /// <summary>
    /// <paramref name="dealt"/>'s position and locale staged on the scratch <paramref name="layout"/>, the layout
    /// first given the dealt prefab's faction and station dress. The layout's parts carry their own settings.
    /// </summary>
    public static DealtSector Restaged(this DealtSector dealt, Sector layout)
    {
        layout.SetIdentity(dealt.Faction, dealt.Layout.StationDress);
        return SectorRun.Stage(layout, dealt.Position, dealt.Locale);
    }

    /// <summary><paramref name="dealt"/> staged again under <paramref name="locale"/>, keeping its layout and position.</summary>
    public static DealtSector Under(this DealtSector dealt, LocaleSky locale) =>
        SectorRun.Stage(dealt.Layout, dealt.Position, locale);

    /// <summary>
    /// <paramref name="layout"/> made a run sector: <paramref name="lookOf"/>'s station dress and locales, flying
    /// <paramref name="faction"/> (null: lookOf's), and showing <paramref name="locale"/> alone when one is given.
    /// </summary>
    public static Sector ScratchRunSector(Sector layout, Faction faction = null, LocaleSky locale = null,
        string lookOf = "bastion")
    {
        var source = RunSector(lookOf);
        layout.SetIdentity(faction ? faction : source.Faction, source.StationDress,
            locale ? new[] { locale } : source.Locales.ToArray());
        return layout;
    }

    /// <summary>
    /// A copy of the shipped sector flying <paramref name="lookOf"/>, showing <paramref name="locale"/> alone.
    /// The copy sits under an inactive holder, so none of its parts wake.
    /// </summary>
    public static Sector ScratchRunSector(Action<UnityEngine.Object> track, LocaleSky locale, string lookOf)
    {
        var holder = new GameObject("Scratch run sector");
        holder.SetActive(false);
        track(holder);
        var copy = UnityEngine.Object.Instantiate(RunSector(lookOf), holder.transform);
        copy.SetIdentity(copy.Faction, copy.StationDress, new[] { locale });
        return copy;
    }

    /// <summary>
    /// <paramref name="layout"/> flying <paramref name="faction"/> in <paramref name="lookOf"/>'s station dress, dealt
    /// to <paramref name="position"/> beside the other two shipped sectors; its parts carry their own settings.
    /// </summary>
    public static DealtSector ScratchDealt(Faction faction, Sector layout, int position = 0, string lookOf = "bastion")
    {
        var source = RunSector(lookOf);
        var sectors = TrialRun().Sectors.Where(sector => sector != source).ToList();
        sectors.Insert(position, ScratchRunSector(layout, faction, lookOf: lookOf));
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

#if UNITY_EDITOR
    /// <summary>A host that presents refuses to run without its screen audio.</summary>
    public static void AddScreenAudio(GameObject host)
    {
        ComponentUtility.CopyComponent(Load<UIScreenAudio>(GameHostPrefabPath));
        ComponentUtility.PasteComponentAsNew(host);
    }
#endif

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
