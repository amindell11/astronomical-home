#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Capture.Views;
using Ships;
using Ships.Command;
using Ships.Visuals;
using Substrate;
using Substrate.Sectors.Factions;
using Tests.PlayMode.Recording;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class RcsCompareToday : RcsCompareScenario { protected override string Look => null; }
public sealed class RcsCompareStub : RcsCompareScenario { protected override string Look => "stub"; }
public sealed class RcsCompareFan : RcsCompareScenario { protected override string Look => "fan"; }

public sealed class RcsScriptedPilot : Commander
{
    private IPilot pilot;
    public PilotCommand Command;
    public override void Initialize(in ShipControl control) => pilot = control.Pilot;
    private void FixedUpdate() => pilot?.Drive(Command);
}

public sealed class RcsFlipbookJet : MonoBehaviour
{
    private const float FullCell = 0.45f;
    private static Mesh quad;
    public Material Material;
    private ParticleSystem jet;
    private ParticleSystemRenderer particles;
    private Renderer sheet;
    private Transform sheetTransform;
    private MaterialPropertyBlock block;
    private Vector3 fullScale;
    private float clock;
    private int frame;
    private System.Random random;

    private void Start()
    {
        jet = GetComponent<ParticleSystem>();
        particles = GetComponent<ParticleSystemRenderer>();
        fullScale = transform.localScale;
        random = new System.Random(GetInstanceID());
        if (!quad)
        {
            quad = new Mesh();
            quad.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            quad.RecalculateBounds();
        }
        var go = new GameObject("RCS flipbook") { layer = gameObject.layer };
        go.AddComponent<MeshFilter>().sharedMesh = quad;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = Material; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        sheet = r;
        sheetTransform = go.transform;
        // The flame points down the socket's -Y, nozzle edge on the socket.
        sheetTransform.SetParent(transform.parent, false);
        block = new MaterialPropertyBlock();
    }

    private void LateUpdate()
    {
        particles.enabled = false;
        var lit = jet.isPlaying;
        sheet.enabled = lit;
        if (!lit) return;
        clock += Time.deltaTime;
        if (clock >= 1f / 12f) { clock = 0f; frame = random.Next(8); }
        var share = fullScale.y > 0f ? transform.localScale.y / fullScale.y : 1f;
        var alpha = jet.main.startColor.color.a;
        var parentScale = transform.parent.lossyScale.y;
        var size = FullCell * share / parentScale;
        sheetTransform.localScale = new Vector3(size, size, 1f);
        sheetTransform.localPosition = new Vector3(0f, -size / 2f, 0f);
        sheetTransform.localRotation = Quaternion.identity;
        var colour = EngineFlame.ColourOf(particles.sharedMaterial);
        block.SetFloat("_Frame", frame);
        block.SetColor("_BaseColor", colour);
        block.SetFloat("_RimAlpha", 0.78f * alpha);
        block.SetFloat("_MidAlpha", 0.88f * alpha);
        block.SetFloat("_Glow", 0.72f * alpha);
        sheet.SetPropertyBlock(block);
    }
}

public abstract class RcsCompareScenario : CaptureScenario
{
    protected abstract string Look { get; }
    public override GizmoCaptureProfile Profile => GizmoCaptureProfile.None;
    // The flight camera's base zoom; the capture is 1080p so the close-up crop has detail.
    protected override DiagnosticViewConfig View => new() { minHalfHeight = 15f, padding = 2f };
    protected override Capture.Recording.CaptureRequest Request => new("results/capture", GetType().Name, Commit, 1920, 1080);

    public override IEnumerator Run()
    {
        var template = new GameObject("[RCS compare] pilot template");
        template.AddComponent<RcsScriptedPilot>();
        var valis = Session.Units.SpawnShip(AssetDatabase.LoadAssetAtPath<Ship>("Assets/Prefabs/Ships/Valis.prefab"),
            template.GetComponent<RcsScriptedPilot>(), 0, Session.Frame.Place(new Vector2(-4f, 0f)), GamePlane.Rotation, null);
        var bastion = AssetDatabase.LoadAssetAtPath<Faction>("Assets/Settings/Factions/Bastion.asset");
        var bulwark = Session.Units.SpawnShip(bastion.Rival.ship,
            template.GetComponent<RcsScriptedPilot>(), 1, Session.Frame.Place(new Vector2(4f, 0f)), GamePlane.Rotation, null);
        bastion.Dress(bulwark, bastion.Rival, null);

        var ships = new[] { valis, bulwark };
        if (Look != null)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/Visuals/Vfx/EngineFlame/EngineFlame.mat");
            var material = new Material(source);
            material.SetTexture("_BandsMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Visuals/Vfx/RcsCompare/Rcs_{Look}_Bands.png"));
            material.SetTexture("_GlowMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Visuals/Vfx/RcsCompare/Rcs_{Look}_Glow.png"));
            foreach (var ship in ships)
                foreach (var ps in ship.GetComponentsInChildren<ParticleSystem>(true))
                    if (ps.name == "RcsJet") ps.gameObject.AddComponent<RcsFlipbookJet>().Material = material;
        }

        var pilots = new List<RcsScriptedPilot>();
        foreach (var ship in ships) pilots.Add(ship.GetComponentInChildren<RcsScriptedPilot>(true));
        yield return Film(ships);

        foreach (var (cmd, seconds) in new (PilotCommand, float)[]
        {
            (default, 0.6f),
            (new PilotCommand { strafe = -1f }, 1.0f),
            (new PilotCommand { strafe = 1f }, 1.0f),
            (default, 0.4f),
            (new PilotCommand { thrust = -1f }, 1.0f),
            (default, 0.4f),
            (new PilotCommand { yawTorque = 1f, thrust = 0.4f }, 1.3f),
            (new PilotCommand { yawTorque = -1f, thrust = 0.4f }, 1.3f),
            (new PilotCommand { thrust = 1f }, 1.2f),
            (default, 0.6f),
        })
        {
            foreach (var p in pilots) p.Command = cmd;
            var end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }
        Object.Destroy(template);
    }
}
#endif
