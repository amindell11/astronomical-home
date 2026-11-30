#if UNITY_EDITOR
using System.Collections;
using Capture.Views;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Services.Locales;
using Substrate.Sessions;
using Tests.PlayMode.Recording;
using UnityEditor;
using UnityEngine;

/// <summary>Capture-only probe: the eight Bastion props hand-placed beside the Bastion armory, two rows under a camera panning half a pixel a frame, half-height 9, to find flicker.</summary>
public sealed class BastionPropsPan15NoShadow : CaptureScenario
{
    private const string Props = "Assets/Visuals/Environment/Props/Bastion/";

    public override GizmoCaptureProfile Profile => GizmoCaptureProfile.None;
    protected override DiagnosticViewConfig View => new DiagnosticViewConfig { minHalfHeight = 15f, padding = 0f };

    public override SectorEntry SectorEntry
    {
        get
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Sector>("Assets/Prefabs/Sectors/TuningSector.prefab");
            var locale = AssetDatabase.LoadAssetAtPath<LocaleSky>("Assets/Prefabs/Locales/CopperTurquoise.prefab");
            Assert.IsNotNull(prefab);
            Assert.IsNotNull(locale);
            return new SectorEntry { prefab = prefab, locale = locale };
        }
    }

    private readonly System.Collections.Generic.List<Transform> props = new System.Collections.Generic.List<Transform>();

    private void Prop(string name, float x, float y, float spin)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Props + name + "/" + name + ".prefab");
        Assert.IsNotNull(prefab, name);
        var go = Object.Instantiate(prefab, Session.ActiveSector.transform);
        go.transform.position = Session.Frame.Place(new Vector2(x, y));
        go.transform.rotation = Quaternion.Euler(25f, 15f, spin) * Quaternion.Euler(-90f, 0f, 0f) * prefab.transform.localRotation;
        foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
        props.Add(go.transform);
    }

    public override IEnumerator Run()
    {
        Prop("Approach Buoy A", -6.25f, 4.5f, 0f);
        Prop("Approach Buoy B", 1.25f, 4.5f, 20f);
        Prop("Clan Standard", 8.75f, 4.5f, 40f);
        Prop("Caltrops", 16.25f, 4.5f, 60f);
        Prop("Conduit Run", -6.25f, -4.5f, 80f);
        Prop("Generator Pod", 1.25f, -4.5f, 100f);
        Prop("Half Slab", 8.75f, -4.5f, 120f);
        Prop("Relay", 16.25f, -4.5f, 140f);

        var (ship, _) = SpawnCombatShip(new Vector2(0f, 0f), rotDeg: 0f, team: 0);
        var body = ship.GetComponent<Rigidbody>();
        foreach (var r in ship.GetComponentsInChildren<Renderer>()) r.enabled = false;
        // Half a second on screen first, so the editor finishes compiling the props' shaders before filming.
        for (var warm = 0; warm < 25; warm++) yield return new WaitForFixedUpdate();
        yield return Film(ship);

        var steps = Mathf.CeilToInt(12f / Time.fixedDeltaTime);
        for (var i = 0; i < steps && ship; i++)
        {
            // Capture-only: half a pixel a frame at this zoom, so every second frame lines up exactly.
            body.linearVelocity = Session.Frame.Place(new Vector2(25f / 18f, 0f)) - Session.Frame.Place(Vector2.zero);
            yield return new WaitForFixedUpdate();
        }
    }
}
#endif
