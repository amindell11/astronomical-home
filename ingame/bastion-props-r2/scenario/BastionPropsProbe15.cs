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

/// <summary>Capture-only probe: the eight Bastion props hand-placed beside the Bastion armory, a ship flown past them, camera half-height 15.</summary>
public sealed class BastionPropsProbe15 : CaptureScenario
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
        Place("Assets/Visuals/Environment/Stations/Armory/Bastion/Armory Bastion Model.prefab", 40f, 15f, 20f, 0f, 0f, 2f);
        for (var i = 0; i < 3; i++)
        {
            Prop("Approach Buoy A", -27f + 8f * i, 2.5f, 40f * i, 25f, 10f);
            Prop("Approach Buoy B", -26f + 8f * i, -8.5f, 70f * i, 20f, -15f);
        }
        Prop("Clan Standard", -31f, 11f, 15f, 55f, 5f);
        Prop("Caltrops", -15f, 12f, 30f, 15f, 20f);
        Prop("Caltrops", -5f, -15f, 200f, -20f, 10f);
        Prop("Half Slab", 3f, 6f, 18f, 50f, 8f);
        Prop("Half Slab", 9f, -11f, -25f, 45f, -12f);
        Prop("Generator Pod", 17f, 9f, 30f, 25f, 20f);
        Prop("Conduit Run", 24f, 10f, 10f, 20f, 0f);
        Prop("Relay", 15f, -12f, 10f, 30f, 10f);

        var (ship, _) = SpawnCombatShip(new Vector2(-36f, -3f), rotDeg: -90f, team: 0);
        var body = ship.GetComponent<Rigidbody>();
        // Half a second on screen first, so the editor finishes compiling the props' shaders before filming.
        for (var warm = 0; warm < 25; warm++) yield return new WaitForFixedUpdate();
        yield return Film(ship);

        var steps = Mathf.CeilToInt(10f / Time.fixedDeltaTime);
        for (var i = 0; i < steps && ship; i++)
        {
            // Capture-only: carry the ship along the lane at cruising speed so the camera passes the cluster.
            body.linearVelocity = Session.Frame.Place(new Vector2(7f, 0f)) - Session.Frame.Place(Vector2.zero);
            yield return new WaitForFixedUpdate();
        }
    }
}
#endif
