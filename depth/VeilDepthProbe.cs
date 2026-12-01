#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Asteroids;
using Asteroids.Fields;
using Asteroids.Fields.Core;
using Asteroids.Spawning;
using Cameras;
using Capture;
using Capture.Recording;
using Capture.Views;
using Game;
using Substrate;
using Substrate.Results;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using Tests.PlayMode.Recording;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Art review flythrough: the real GameHost runs SurvivalTrialRun's Veil row pinned to one locale, so the shipped
/// field generator lays out, streams and tumbles the rocks and the real flight camera follows the player. Only
/// the drawn look of each field rock is swapped, per stock mesh slot, for a Veil rock scaled to the slot's
/// stock volume (positions, rotations, mass factors, colliders and physics stay stock). Waves are held off and
/// the HUD hidden. Two areas of the layout are flown (a typical one and a dense one), then one frozen frame is
/// filmed twice: revised paint, then the first study's basic palette on the same geometry.
/// </summary>
public sealed class VeilDepthProbe : CaptureScenario
{
    private const string Rocks = "Assets/Visuals/Environment/Props/Veil/Field Rocks/";
    private const string Arc = "Assets/Visuals/Environment/Props/Veil/Listening Arc/";
    private const float LegSeconds = 6f;
    private const int StepsPerFrame = 2;
    private static readonly Color DeepShadow = new(0.34f, 0.35f, 0.5f, 1f);

    // Stock mesh slot -> Veil rock. Slot volumes (u^3): 0 7.9, 1 16.8, 2 27.2, 3 79.5, 4 121.8, 5 85.5, 6 31.3, 7 4.2, 8 24.4, 9 31.7.
    private static readonly string[] Table =
    {
        "Veil Splinter", "Veil Fan", "Veil Lobes", "Veil Chunk", "Veil Lobes",
        "Veil Fan", "Veil Saddle", "Veil Boulder", "Veil Wedge", "Veil Boulder",
    };

    private const string Locale = "CyanAurora";
    public override bool NeedsSession => false;
    public override GizmoCaptureProfile Profile => GizmoCaptureProfile.None;

    private readonly StringBuilder log = new();
    private readonly Dictionary<AsteroidController, (int slot, int variant, Transform root)> swapped = new();
    private readonly Dictionary<string, (Mesh surface, Mesh basic, Mesh drawing, Mesh contour, float volume, Vector3 centroid)> rocks = new();
    private readonly Dictionary<string, Material> paint = new();
    private Material basicPaint, ink, contour;
    private float[] stockVolumes;
    private static readonly string[] Variants = { "flat", "occlusion", "deepshadow", "both" };
    private int variant;
    private readonly Dictionary<string, Material[]> looks = new();

    public override IEnumerator Run()
    {
        var run = AssetDatabase.LoadAssetAtPath<SectorRun>("Assets/Settings/Game/SurvivalTrialRun.asset");
        var veil = AssetDatabase.LoadAssetAtPath<Faction>("Assets/Settings/Factions/Veil.asset");
        var sky = AssetDatabase.LoadAssetAtPath<LocaleSky>($"Assets/Prefabs/Locales/{Locale}.prefab");
        var row = run.Sectors.First(r => r.faction == veil).WithLocale(sky);
        var pinned = SectorRun.Create(row);
        var staging = new GameObject("Veil flight staging");
        staging.SetActive(false);
        var host = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameHost>("Assets/Prefabs/Game/GameHost.prefab"), staging.transform);
        host.sessionProfile = new SessionProfile { run = pinned, idleLocale = sky, presentation = true };
        host.openOnTitle = false;
        host.teachFirstSector = false;
        host.hangarConsolePrefab = null;
        host.runRecordPath = Path.Combine(ResultsRoot.Folder("veil-flight-records"), Guid.NewGuid().ToString("N"), "runs.jsonl");
        LoadLook();
        try
        {
            host.transform.SetParent(null, false);
            yield return AsyncAssert.WaitUntil(() => host.ActiveSector, 60f, "GameHost loaded the Veil sector");
            yield return null;
            foreach (var wave in Object.FindObjectsByType<WaveDirector>(FindObjectsSortMode.None)) wave.enabled = false;
            var rig = host.GetComponentInChildren<PlayerRig>();
            var observer = host.GetComponentInChildren<ObserverCam>();
            var player = rig.Player;
            rig.SetInputEnabled(false);
            foreach (var c in player.GetComponentsInChildren<Collider>()) c.enabled = false;
            var field = Object.FindObjectsByType<UpdatingAsteroidField>(FindObjectsSortMode.None).Single();
            var origin = GamePlane.WorldPointToPlane(field.transform.position);
            log.AppendLine($"# locale {Locale}; field '{field.name}' preset {field.settings.name} seed {typeof(UpdatingAsteroidField).GetField("seed", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(field)} origin {origin}; " +
                           $"player {player.name} maxSpeed {player.MaxSpeed:F1}; start {GamePlane.WorldPointToPlane(player.transform.position)}");
            var areas = Survey(field.Model.Layout, origin);

            using (CapturePacing.Locked(StepsPerFrame))
            using (var view = (IDisposable)Capture.GetType().GetMethod("PrepareGameTopdown").Invoke(Capture, new object[] { observer }))
            {
                HideCanvases();
                for (var area = 0; area < areas.Count; area++)
                {
                    var (centre, heading, label) = areas[area];
                    variant = 0;
                    yield return Place(player, centre - heading * 6f, heading, 4f);
                    for (var i = 0; i < 40; i++) { yield return new WaitForFixedUpdate(); Steer(player, heading, field); Swap(); HideCanvases(); }
                    Time.timeScale = 0f;
                    for (variant = 0; variant < Variants.Length; variant++)
                    {
                        Swap();
                        yield return null;
                        using var recording = Capture.Prepare(new CaptureRequest("results/capture", $"veil-depth-{Tag}-{(area == 0 ? "typical" : "dense")}-{Variants[variant]}", Commit, 1920, 1080));
                        yield return recording.Ready;
                        recording.Start();
                        for (var i = 0; i < 3; i++) { Swap(); HideCanvases(); yield return null; }
                        yield return new WaitForEndOfFrame();
                        Result = recording.Finish();
                        log.AppendLine($"# {label} {Variants[variant]} frames at {Result.FrameDirectory}");
                    }
                    Time.timeScale = 1f;
                }
            }
            yield return host.Shutdown();
        }
        finally
        {
            Time.timeScale = 1f;
            File.WriteAllText(Path.Combine(ResultsRoot.Folder("capture"), $"veil-flight-{Tag}.log"), log.ToString());
            Object.DestroyImmediate(host.gameObject);
            Object.DestroyImmediate(pinned);
            Object.DestroyImmediate(staging);
        }
    }

    private string Tag => Locale == "CyanAurora" ? "cyan" : "verdant";

    private static float Cruise(Ships.Ship player) => player.MaxSpeed * 0.55f;

    private IEnumerator Place(Ships.Ship player, Vector2 at, Vector2 heading, float settle)
    {
        var body = player.Rigidbody;
        body.position = GamePlane.PlanePointToWorld(at);
        body.rotation = GamePlane.Rotation * Quaternion.Euler(0f, 0f, Mathf.Atan2(-heading.x, heading.y) * Mathf.Rad2Deg);
        body.linearVelocity = GamePlane.PlaneDirToWorld(heading) * Cruise(player);
        body.angularVelocity = Vector3.zero;
        player.transform.SetPositionAndRotation(body.position, body.rotation);
        for (var t = 0f; t < settle; t += Time.fixedDeltaTime)
        {
            yield return new WaitForFixedUpdate();
            body.position = GamePlane.PlanePointToWorld(at);
            body.linearVelocity = GamePlane.PlaneDirToWorld(heading) * Cruise(player);
            Swap();
            HideCanvases();
            HoldWaves();
        }
    }

    /// <summary>Cruise along the leg's heading, bending around nearby rocks so the flight threads the gaps.</summary>
    private static void Steer(Ships.Ship player, Vector2 heading, UpdatingAsteroidField field)
    {
        var body = player.Rigidbody;
        var pos = GamePlane.WorldPointToPlane(body.position);
        var push = Vector2.zero;
        foreach (var rock in Object.FindObjectsByType<AsteroidController>(FindObjectsSortMode.None))
        {
            var d = pos - GamePlane.WorldPointToPlane(rock.transform.position);
            var clear = rock.Radius * 1.6f + 3f;
            var m = d.magnitude;
            if (m > clear + 6f || m < 0.01f) continue;
            if (Vector2.Dot(-d, heading) < -rock.Radius) continue;
            push += d / m * Mathf.Clamp01((clear + 6f - m) / 6f);
        }
        var want = (heading + push * 1.2f).normalized;
        var current = GamePlane.WorldDirToPlane(body.linearVelocity);
        var dir = Vector2.Lerp(current.sqrMagnitude > 0.01f ? current.normalized : heading, want, 0.06f).normalized;
        body.linearVelocity = GamePlane.PlaneDirToWorld(dir) * Cruise(player);
        body.angularVelocity = Vector3.zero;
        body.rotation = GamePlane.Rotation * Quaternion.Euler(0f, 0f, Mathf.Atan2(-dir.x, dir.y) * Mathf.Rad2Deg);
    }

    private static void HideCanvases()
    {
        foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) canvas.enabled = false;
    }

    private static void HoldWaves()
    {
        foreach (var wave in Object.FindObjectsByType<WaveDirector>(FindObjectsSortMode.None)) wave.enabled = false;
    }

    /// <summary>
    /// Lays the layout out over a wide square, measures what it would spawn, and picks a typical area (the 55th
    /// percentile of occupied windows) and a dense one (the 92nd), each away from the start clearing.
    /// </summary>
    private List<(Vector2 centre, Vector2 heading, string label)> Survey(AsteroidFieldLayout layout, Vector2 origin)
    {
        const float half = 360f;
        var specs = new List<FieldAsteroidSpec>();
        var lo = layout.CellOf(new Vector2(-half, -half));
        var hi = layout.CellOf(new Vector2(half, half));
        for (var x = lo.x; x <= hi.x; x++)
        for (var y = lo.y; y <= hi.y; y++)
            layout.GenerateCell(x, y, specs);
        var bySlot = new int[stockVolumes.Length];
        var radii = new List<float>();
        var factors = new List<float>();
        foreach (var s in specs)
        {
            bySlot[s.MeshIndex]++;
            factors.Add(s.Scale * s.Scale * s.Scale);
            radii.Add(Mathf.Pow(3f * stockVolumes[s.MeshIndex] * s.Scale * s.Scale * s.Scale / (4f * Mathf.PI), 1f / 3f));
        }
        radii.Sort();
        factors.Sort();
        float Q(List<float> v, float q) => v[Mathf.Clamp((int)(q * (v.Count - 1)), 0, v.Count - 1)];
        log.AppendLine($"# survey {specs.Count} rocks over {2 * half}x{2 * half} u; density {specs.Count / (4f * half * half):F4}/u^2; preset MediumField (SurvivalTrialRun Veil row)");
        log.AppendLine("# per slot: " + string.Join(" ", bySlot.Select((n, i) => $"{i}:{Table[i]}={n}")));
        log.AppendLine("# per rock: " + string.Join(" ", Table.Distinct().Select(r => $"{r}={Enumerable.Range(0, Table.Length).Where(i => Table[i] == r).Sum(i => bySlot[i])}")));
        log.AppendLine($"# mass factor q0 {Q(factors, 0):F2} q50 {Q(factors, .5f):F2} q100 {Q(factors, 1):F2}");
        log.AppendLine($"# equivalent radius q0 {Q(radii, 0):F2} q10 {Q(radii, .1f):F2} q50 {Q(radii, .5f):F2} q90 {Q(radii, .9f):F2} q100 {Q(radii, 1):F2}");
        var bins = new[] { 0f, 1.25f, 1.75f, 2.25f, 2.75f, 3.25f, 3.75f, 9f };
        log.AppendLine("# radius histogram " + string.Join(" ", Enumerable.Range(0, bins.Length - 1)
            .Select(b => $"[{bins[b]:F2},{bins[b + 1]:F2})={radii.Count(r => r >= bins[b] && r < bins[b + 1])}")));
        foreach (var rock in rocks)
            log.AppendLine($"# rock {rock.Key}: unity mesh volume {rock.Value.volume:F2} centroid {rock.Value.centroid} bounds {rock.Value.surface.bounds.size}");

        var windows = new List<(Vector2 c, int n)>();
        for (var x = -half + 40f; x <= half - 40f; x += 20f)
        for (var y = -half + 40f; y <= half - 40f; y += 20f)
        {
            var c = new Vector2(x, y);
            if (c.magnitude < 70f) continue;
            var n = specs.Count(s => Mathf.Abs(s.PlanePosition.x - x) < 34f && Mathf.Abs(s.PlanePosition.y - y) < 19f);
            if (n > 0) windows.Add((c, n));
        }
        windows.Sort((a, b) => a.n.CompareTo(b.n));
        var typical = windows[(int)(0.55f * (windows.Count - 1))];
        var dense = windows[(int)(0.92f * (windows.Count - 1))];
        log.AppendLine($"# windows 68x38 u: {windows.Count} occupied, counts q10 {windows[(int)(0.1f * (windows.Count - 1))].n} " +
                       $"q55 {typical.n} q92 {dense.n} max {windows[^1].n}");
        return new List<(Vector2, Vector2, string)>
        {
            (origin + typical.c, new Vector2(1f, 0.25f).normalized, $"typical ({typical.n} rocks in a 68x38 window)"),
            (origin + dense.c, new Vector2(-0.3f, 1f).normalized, $"dense ({dense.n} rocks in a 68x38 window)"),
        };
    }

    private void LoadLook()
    {
        var settings = AssetDatabase.LoadAssetAtPath<Asteroids.Spawning.AsteroidSpawnSettings>("Assets/Settings/Asteroids/SpawnSettings.asset");
        stockVolumes = settings.meshInfos.Select(m => m.cachedVolume).ToArray();
        if (stockVolumes.Length != Table.Length) throw new InvalidOperationException($"Table covers {Table.Length} slots, settings have {stockVolumes.Length}.");
        var slate = AssetDatabase.LoadAssetAtPath<Material>(Arc + "Materials/Listening Arc Slate Paint.mat");
        foreach (var name in Table.Distinct())
        {
            var surface = Mesh(name);
            var (vol, centroid) = VolumeOf(surface);
            rocks[name] = (surface, Mesh(name + " Basic"), Mesh(name + " Drawing"), Mesh(name + " Contour"), vol, centroid);
            Material Make(string tex, bool deep)
            {
                var m = new Material(slate) { name = $"{name} {tex} {(deep ? "deep" : "stock")}" };
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Rocks + name + tex + ".png"));
                if (deep) m.SetColor("_ShadowColor", DeepShadow);
                return m;
            }
            looks[name] = new[] { Make(" Paint Flat", false), Make(" Paint", false), Make(" Paint Flat", true), Make(" Paint", true) };
        }
        basicPaint = new Material(slate) { name = "Veil Rock Paint (basic)" };
        basicPaint.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Rocks + "Veil Rock Paint.png"));
        ink = AssetDatabase.LoadAssetAtPath<Material>("Assets/Visuals/Environment/Asteroids/DrawnField/FieldGraphite.mat");
        contour = AssetDatabase.LoadAssetAtPath<Material>("Assets/Visuals/Vfx/LayeredExplosion/Materials/AsteroidContour.mat");
    }

    /// <summary>Puts each live rock in its slot's Veil look; the stock renderers stay off for the whole run.</summary>
    private void Swap()
    {
        foreach (var rock in Object.FindObjectsByType<AsteroidController>(FindObjectsSortMode.None))
        {
            var slot = rock.MeshIndex;
            if (!swapped.TryGetValue(rock, out var s) || !s.root || s.slot != slot || s.variant != variant)
            {
                if (s.root) Object.Destroy(s.root.gameObject);
                s = (slot, variant, Build(rock.transform, slot));
                swapped[rock] = s;
            }
            foreach (var r in rock.GetComponentsInChildren<Renderer>())
                if (!r.transform.IsChildOf(s.root)) r.enabled = false;
        }
    }

    private Transform Build(Transform asteroid, int slot)
    {
        var name = Table[slot];
        var look = rocks[name];
        // Same volume as the stock shape it stands in for: asteroid scale^3 * stock volume.
        var k = Mathf.Pow(stockVolumes[slot] / look.volume, 1f / 3f);
        var root = new GameObject("Veil look").transform;
        root.SetParent(asteroid, false);
        root.localScale = Vector3.one * k;
        root.localPosition = -look.centroid * k;
        Part(root, name, look.surface, looks[name][variant]);
        Part(root, "Drawing", look.drawing, ink);
        Part(root, "Contour", look.contour, contour);
        return root;
    }

    private static void Part(Transform parent, string name, Mesh mesh, Material material)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private void LogVisible(Camera cam, string label)
    {
        var seen = new Dictionary<string, List<float>>();
        foreach (var rock in Object.FindObjectsByType<AsteroidController>(FindObjectsSortMode.None))
        {
            var v = cam.WorldToViewportPoint(rock.transform.position);
            if (v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1) continue;
            var key = Table[rock.MeshIndex];
            if (!seen.TryGetValue(key, out var list)) seen[key] = list = new List<float>();
            list.Add(Mathf.Pow(3f * rock.Volume / (4f * Mathf.PI), 1f / 3f));
        }
        log.AppendLine($"# visible at end of {label}: " + string.Join("; ", seen.OrderBy(p => p.Key)
            .Select(p => $"{p.Key} x{p.Value.Count} r {string.Join(",", p.Value.OrderBy(r => r).Select(r => r.ToString("F2", CultureInfo.InvariantCulture)))}")));
    }

    private static (float volume, Vector3 centroid) VolumeOf(Mesh mesh)
    {
        var v = mesh.vertices;
        var t = mesh.triangles;
        var total = 0f;
        var acc = Vector3.zero;
        for (var i = 0; i < t.Length; i += 3)
        {
            var a = v[t[i]];
            var b = v[t[i + 1]];
            var c = v[t[i + 2]];
            var vol = Vector3.Dot(a, Vector3.Cross(b, c)) / 6f;
            total += vol;
            acc += (a + b + c) * (vol / 4f);
        }
        return (Mathf.Abs(total), acc / total);
    }

    private static Mesh Mesh(string file) =>
        AssetDatabase.LoadAllAssetsAtPath(Rocks + file + ".fbx").OfType<Mesh>().FirstOrDefault()
        ?? throw new InvalidOperationException($"No mesh in {file}.fbx");
}

#endif
