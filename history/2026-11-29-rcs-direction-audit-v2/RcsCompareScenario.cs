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

public sealed class RcsLongToday : RcsCompareScenario { protected override string Look => null; }
public sealed class RcsLongStub : RcsCompareScenario { protected override string Look => "stub"; }
public sealed class RcsLongFan : RcsCompareScenario { protected override string Look => "fan"; }

public sealed class RcsFixLineupA : RcsLineupScenario { protected override string[] Ships => new[] { "Bulwark", "BulwarkElite", "BulwarkMinion", "BulwarkRival", "Crimson", "Nightshade", "NightshadeElite" }; }
public sealed class RcsFixLineupB : RcsLineupScenario { protected override string[] Ships => new[] { "NightshadeMinion", "NightshadeRival", "Valis", "ValisElite", "ValisMinion", "ValisRival", "Vanguard" }; }

public sealed class RcsScriptedPilot : Commander
{
    private IPilot pilot;
    public PilotCommand Command;
    public override void Initialize(in ShipControl control) => pilot = control.Pilot;
    private void FixedUpdate() => pilot?.Drive(Command);
}

public sealed class RcsFlipbookJet : MonoBehaviour
{
    // World size of the full-push sheet cell, 1:4, about twice today's puff.
    public float Length = 0.62f;
    public bool ForceFull;
    public Material Material;
    private static Mesh quad;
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
        r.sharedMaterial = Material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        sheet = r;
        sheetTransform = go.transform;
        block = new MaterialPropertyBlock();
    }

    private void OnDestroy()
    {
        if (sheetTransform) Destroy(sheetTransform.gameObject);
    }

    private void LateUpdate()
    {
        particles.enabled = false;
        var lit = ForceFull || jet.isPlaying;
        sheet.enabled = lit;
        if (!lit) return;
        clock += Time.deltaTime;
        if (clock >= 1f / 12f) { clock = 0f; frame = random.Next(8); }
        var share = ForceFull ? 1f : (fullScale.y > 0f ? transform.localScale.y / fullScale.y : 1f);
        var alpha = ForceFull ? 1f : jet.main.startColor.color.a;
        var socket = transform.parent;
        // Outboard is judged against this ship's own centreline.
        var root = socket.GetComponentInParent<Ships.Presentation.ShipVisualRig>().transform;
        var normal = GamePlane.Normal;
        // The flame runs down the socket's -Y as the camera sees it; a jet canted out of the plane points outboard.
        var dir = Vector3.ProjectOnPlane(-socket.up, normal);
        if (dir.magnitude < 0.3f)
            dir = root.right * Mathf.Sign(root.InverseTransformPoint(socket.position).x);
        dir.Normalize();
        var length = Length * share;
        var width = Length / 4f * Mathf.Sqrt(share);
        // Nozzle end of the sheet sits on the socket.
        sheetTransform.SetPositionAndRotation(socket.position + dir * (length / 2f), Quaternion.LookRotation(normal, -dir));
        sheetTransform.localScale = new Vector3(width, length, 1f);
        block.SetFloat("_Frame", frame);
        block.SetColor("_BaseColor", EngineFlame.ColourOf(particles.sharedMaterial));
        block.SetFloat("_RimAlpha", 0.78f * alpha);
        block.SetFloat("_MidAlpha", 0.88f * alpha);
        block.SetFloat("_Glow", 0.72f * alpha);
        sheet.SetPropertyBlock(block);
    }
}

public abstract class RcsLineupScenario : CaptureScenario
{
    protected abstract string[] Ships { get; }
    public override bool NeedsSession => false;
    public override GizmoCaptureProfile Profile => GizmoCaptureProfile.None;

    public override IEnumerator Run()
    {
        var subjects = new List<Ship>();
        foreach (var n in Ships) subjects.Add(AssetDatabase.LoadAssetAtPath<Ship>($"Assets/Prefabs/Ships/{n}.prefab"));
        var material = RcsCompareScenario.LookMaterial("stub");
        var prepare = Capture.GetType().GetMethod("PrepareLineupNeutral");
        using ((System.IDisposable)prepare.Invoke(Capture, new object[] { subjects }))
        {
            var root = GameObject.Find("[Capture] Neutral lineup");
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps.name != "RcsJet") continue;
                var j = ps.gameObject.AddComponent<RcsFlipbookJet>();
                j.Material = material;
                j.ForceFull = true;
            }
            using var recording = Capture.Prepare(new Capture.Recording.CaptureRequest("results/capture", GetType().Name, Commit, 2048, 512,
                System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")));
            yield return recording.Ready;
            for (var i = 0; i < 3; i++) yield return null;
            recording.Start();
            for (var i = 0; i < 4; i++) yield return null;
            Result = recording.Finish();
        }
    }
}

public abstract class RcsCompareScenario : CaptureScenario
{
    protected abstract string Look { get; }
    public override GizmoCaptureProfile Profile => GizmoCaptureProfile.None;
    // The flight camera's base zoom; the capture is 1080p so the close-up crop has detail.
    protected override DiagnosticViewConfig View => new() { minHalfHeight = 15f, padding = 2f };
    protected override Capture.Recording.CaptureRequest Request => new("results/capture", GetType().Name, Commit, 1920, 1080);

    public static Material LookMaterial(string look)
    {
        var material = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Visuals/Vfx/EngineFlame/EngineFlame.mat"));
        material.SetTexture("_BandsMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Visuals/Vfx/RcsCompare/Rcs_{look}_Bands.png"));
        material.SetTexture("_GlowMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Visuals/Vfx/RcsCompare/Rcs_{look}_Glow.png"));
        return material;
    }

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
            var material = LookMaterial(Look);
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
