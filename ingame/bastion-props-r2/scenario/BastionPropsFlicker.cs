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

/// <summary>Capture-only probe: the eight Bastion props hand-placed beside the Bastion armory, two rows turning slowly under a still camera, half-height 9, to find flicker.</summary>
public sealed class BastionPropsFlicker : CaptureScenario
{
    private const string Props = "Assets/Visuals/Environment/Props/Bastion/";

    public override GizmoCaptureProfile Profile => GizmoCaptureProfile.None;
    protected override DiagnosticViewConfig View => new DiagnosticViewConfig { minHalfHeight = 9f, padding = 0f };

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
        props.Add(go.transform);
    }

    public override IEnumerator Run()
    {
        Prop("Approach Buoy A", -11.25f, 4.5f, 0f);
        Prop("Approach Buoy B", -3.75f, 4.5f, 20f);
        Prop("Clan Standard", 3.75f, 4.5f, 40f);
        Prop("Caltrops", 11.25f, 4.5f, 60f);
        Prop("Conduit Run", -11.25f, -4.5f, 80f);
        Prop("Generator Pod", -3.75f, -4.5f, 100f);
        Prop("Half Slab", 3.75f, -4.5f, 120f);
        Prop("Relay", 11.25f, -4.5f, 140f);

        var (ship, _) = SpawnCombatShip(new Vector2(0f, 0f), rotDeg: 0f, team: 0);
        var body = ship.GetComponent<Rigidbody>();
        foreach (var r in ship.GetComponentsInChildren<Renderer>()) r.enabled = false;
        // Half a second on screen first, so the editor finishes compiling the props' shaders before filming.
        for (var warm = 0; warm < 25; warm++) yield return new WaitForFixedUpdate();
        yield return Film(ship);

        var steps = Mathf.CeilToInt(12f / Time.fixedDeltaTime);
        for (var i = 0; i < steps && ship; i++)
        {
            body.linearVelocity = Vector3.zero;
            // Capture-only: the slow turn a floating prop would make, so every face sweeps past the camera.
            foreach (var p in props)
            {
                p.Rotate(Vector3.forward, 8f * Time.fixedDeltaTime, Space.World);
                p.Rotate(Vector3.right, 5f * Time.fixedDeltaTime, Space.World);
            }
            yield return new WaitForFixedUpdate();
        }
    }
}
#endif
