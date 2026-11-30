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

/// <summary>Capture-only probe: the eight Bastion props hand-placed beside the Bastion armory, one row, a ship drifting along it, camera half-height 5, to find flicker.</summary>
public sealed class BastionPropsCloseup : CaptureScenario
{
    private const string Props = "Assets/Visuals/Environment/Props/Bastion/";

    public override GizmoCaptureProfile Profile => GizmoCaptureProfile.None;
    protected override DiagnosticViewConfig View => new DiagnosticViewConfig { minHalfHeight = 5f, padding = 0f };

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

    private void Place(string path, float x, float y, float spin, float tipX, float tipY, float depth = 0f)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert.IsNotNull(prefab, path);
        // Instantiated asleep so the armory model's motion driver, which needs a station body, can be removed first.
        var holder = new GameObject("capture holder");
        holder.SetActive(false);
        holder.transform.SetParent(Session.ActiveSector.transform);
        var go = Object.Instantiate(prefab, holder.transform);
        foreach (var motion in go.GetComponentsInChildren<Substrate.Sectors.Elements.Stations.Visual.StationMotion>(true))
            Object.DestroyImmediate(motion);
        // Placed before it wakes: the motion seeds itself from where it stands.
        go.transform.position = Session.Frame.Place(new Vector2(x, y)) + new Vector3(0f, 0f, depth);
        go.transform.SetParent(Session.ActiveSector.transform, true);
        Object.Destroy(holder);
        // Model top toward the camera, then tipped and spun the way dressing would sit.
        go.transform.rotation = Quaternion.Euler(tipX, tipY, spin) * Quaternion.Euler(-90f, 0f, 0f) * prefab.transform.localRotation;
    }

    private void Prop(string name, float x, float y, float spin, float tipX = 20f, float tipY = 15f) =>
        Place(Props + name + "/" + name + ".prefab", x, y, spin, tipX, tipY);

    public override IEnumerator Run()
    {
        Prop("Approach Buoy A", -42f, 3.5f, 0f, 25f, 15f);
        Prop("Approach Buoy B", -30f, 3.5f, 20f, 25f, 15f);
        Prop("Clan Standard", -18f, 3.5f, 40f, 25f, 15f);
        Prop("Caltrops", -6f, 3.5f, 60f, 25f, 15f);
        Prop("Conduit Run", 6f, 3.5f, 80f, 25f, 15f);
        Prop("Generator Pod", 18f, 3.5f, 100f, 25f, 15f);
        Prop("Half Slab", 30f, 3.5f, 120f, 25f, 15f);
        Prop("Relay", 42f, 3.5f, 140f, 25f, 15f);

        var (ship, _) = SpawnCombatShip(new Vector2(-48f, 1.5f), rotDeg: -90f, team: 0);
        var body = ship.GetComponent<Rigidbody>();
        // Half a second on screen first, so the editor finishes compiling the props' shaders before filming.
        for (var warm = 0; warm < 25; warm++) yield return new WaitForFixedUpdate();
        yield return Film(ship);

        var steps = Mathf.CeilToInt(24f / Time.fixedDeltaTime);
        for (var i = 0; i < steps && ship; i++)
        {
            // Capture-only: carry the ship along the lane at cruising speed so the camera passes the cluster.
            body.linearVelocity = Session.Frame.Place(new Vector2(4f, 0f)) - Session.Frame.Place(Vector2.zero);
            yield return new WaitForFixedUpdate();
        }
    }
}
#endif
