#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Capture.Views;
using Ships;
using Ships.Command;
using Ships.Movement;
using Ships.Visuals;
using Substrate;
using Tests.PlayMode.Recording;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Throwaway prototype for the RCS roll jets (#1785): roll flame straight along the socket's -Y, drawn as an axial billboard.
public sealed class RcsRollUpClose : RcsRollUpScenario
{
    protected override bool Posed => true;
    protected override DiagnosticViewConfig View => new() { minHalfHeight = 4.4f, padding = 0.6f };
}

public sealed class RcsRollUpGame : RcsRollUpScenario
{
    protected override bool Posed => false;
    protected override DiagnosticViewConfig View => new() { minHalfHeight = 15f, padding = 2f };
}

public sealed class RcsRollUpPilot : Commander
{
    private IPilot pilot;
    public PilotCommand Command;
    public override void Initialize(in ShipControl control) => pilot = control.Pilot;
    private void FixedUpdate() => pilot?.Drive(Command);
}

public static class RcsProto
{
    public const float Length = 0.62f;
    private static Mesh quad;
    private static Texture2D glowBands, glowBlur, puffBands, puffBlur, gasBands, gasBlur;

    public static Mesh Quad
    {
        get
        {
            if (quad) return quad;
            quad = new Mesh();
            quad.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            quad.RecalculateBounds();
            quad.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            return quad;
        }
    }

    public static Material FlameMaterial()
    {
        var m = new Material(Shader.Find("Astronomical/Vfx/Rcs Proto"));
        m.SetTexture("_BandsMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Visuals/Vfx/RcsCompare/Rcs_stub_Bands.png"));
        m.SetTexture("_GlowMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Visuals/Vfx/RcsCompare/Rcs_stub_Glow.png"));
        return m;
    }

    public static Material GlowMaterial()
    {
        if (!glowBands)
        {
            const int n = 64;
            glowBands = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
            glowBlur = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
            var bands = new Color[n * n];
            var blur = new Color[n * n];
            for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var r = new Vector2((x + 0.5f) / n - 0.5f, (y + 0.5f) / n - 0.5f).magnitude * 2f;
                float Disc(float radius) => Mathf.Clamp01((radius - r) / 0.08f);
                bands[y * n + x] = new Color(Disc(0.75f), Disc(0.5f), Disc(0.28f), 1f);
                var g = Mathf.Exp(-r * r * 4f);
                blur[y * n + x] = new Color(g, g, g, 1f);
            }
            glowBands.SetPixels(bands); glowBands.Apply();
            glowBlur.SetPixels(blur); glowBlur.Apply();
        }
        var m = new Material(Shader.Find("Astronomical/Vfx/Rcs Proto"));
        m.SetTexture("_BandsMap", glowBands);
        m.SetTexture("_GlowMap", glowBlur);
        m.SetFloat("_Columns", 1f);
        m.SetFloat("_Rows", 1f);
        return m;
    }

    public static Material PuffMaterial()
    {
        if (!puffBands)
        {
            const int n = 64, cols = 4, rows = 2;
            puffBands = new Texture2D(n * cols, n * rows, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
            puffBlur = new Texture2D(n * cols, n * rows, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
            var bands = new Color[n * cols * n * rows];
            var blur = new Color[bands.Length];
            var rnd = new System.Random(7);
            for (var f = 0; f < cols * rows; f++)
            {
                var phase = (float)rnd.NextDouble() * 6.283f;
                var lobes = 5 + f % 3;
                var cx = f % cols;
                var cy = rows - 1 - f / cols;
                for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var v = new Vector2((x + 0.5f) / n - 0.5f, (y + 0.5f) / n - 0.5f) * 2f;
                    var r = v.magnitude;
                    var a = Mathf.Atan2(v.y, v.x);
                    var wob = 1f + 0.16f * Mathf.Sin(lobes * a + phase) + 0.07f * Mathf.Sin((lobes + 3) * a - phase * 1.7f);
                    float Disc(float radius) => Mathf.Clamp01((radius * wob - r) / 0.07f);
                    var i = (cy * n + y) * n * cols + cx * n + x;
                    bands[i] = new Color(Disc(0.8f), Disc(0.55f), Disc(0.3f), 1f);
                    var g = Mathf.Exp(-r * r * 3f);
                    blur[i] = new Color(g, g, g, 1f);
                }
            }
            puffBands.SetPixels(bands); puffBands.Apply();
            puffBlur.SetPixels(blur); puffBlur.Apply();
        }
        var m = new Material(Shader.Find("Astronomical/Vfx/Rcs Proto"));
        m.SetTexture("_BandsMap", puffBands);
        m.SetTexture("_GlowMap", puffBlur);
        return m;
    }

    // Soft, ragged gas blobs in flat nested bands, 4x2 frames.
    public static Material GasMaterial()
    {
        if (!gasBands)
        {
            const int n = 64, cols = 4, rows = 2;
            gasBands = new Texture2D(n * cols, n * rows, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
            gasBlur = new Texture2D(n * cols, n * rows, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
            var bands = new Color[n * cols * n * rows];
            var blur = new Color[bands.Length];
            var rnd = new System.Random(11);
            for (var f = 0; f < cols * rows; f++)
            {
                var ph = new float[3];
                for (var k = 0; k < ph.Length; k++) ph[k] = (float)rnd.NextDouble() * 6.283f;
                var off = new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 0.08f;
                var cx = f % cols;
                var cy = rows - 1 - f / cols;
                for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var v = new Vector2((x + 0.5f) / n - 0.5f, (y + 0.5f) / n - 0.5f) * 2f;
                    var ang = Mathf.Atan2(v.y, v.x);
                    float Edge(float radius, float rag, Vector2 o)
                    {
                        var r = (v - o).magnitude;
                        var w = 1f + rag * (0.5f * Mathf.Sin(3 * ang + ph[0]) + 0.3f * Mathf.Sin(5 * ang + ph[1]) + 0.2f * Mathf.Sin(8 * ang + ph[2]));
                        return r < radius * w ? 1f : 0f;
                    }
                    var rim = Edge(0.86f, 0.10f, Vector2.zero);
                    var mid = Edge(0.58f, 0.14f, off) * rim;
                    var core = Edge(0.30f, 0.18f, off * 1.5f) * mid;
                    var i = (cy * n + y) * n * cols + cx * n + x;
                    bands[i] = new Color(rim, mid, core, 1f);
                    var rr = v.magnitude;
                    var g = Mathf.Exp(-rr * rr * 2.5f);
                    blur[i] = new Color(g, g, g, 1f);
                }
            }
            gasBands.SetPixels(bands); gasBands.Apply();
            gasBlur.SetPixels(blur); gasBlur.Apply();
        }
        var m = new Material(Shader.Find("Astronomical/Vfx/Rcs Proto"));
        m.SetTexture("_BandsMap", gasBands);
        m.SetTexture("_GlowMap", gasBlur);
        return m;
    }

    private static Texture2D raggedShapes;

    // R: ragged gas puff, outline wobbling on several harmonics plus edge lobes. G: broken wisp fragments. 4x2 frames.
    public static Material[] BandMaterials()
    {
        if (!raggedShapes)
        {
            const int n = 96, cols = 4, rows = 2;
            raggedShapes = new Texture2D(n * cols, n * rows, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * cols * n * rows];
            var rnd = new System.Random(23);
            float R() => (float)rnd.NextDouble();
            for (var f = 0; f < cols * rows; f++)
            {
                var harm = new[] { 2, 3, 5, 7, 11 };
                var amp = new[] { 0.10f, 0.11f, 0.08f, 0.06f, 0.04f };
                var ph = new float[harm.Length];
                for (var k = 0; k < ph.Length; k++) ph[k] = R() * 6.283f;
                var lobes = new Vector3[3];
                for (var k = 0; k < lobes.Length; k++)
                {
                    var a = R() * 6.283f;
                    var d = 0.5f + 0.15f * R();
                    lobes[k] = new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0.18f + 0.12f * R());
                }
                var wisps = new Vector3[4];
                var wph = new float[4];
                for (var k = 0; k < wisps.Length; k++)
                {
                    var a = R() * 6.283f;
                    var d = 0.15f + 0.5f * R();
                    wisps[k] = new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0.12f + 0.16f * R());
                    wph[k] = R() * 6.283f;
                }
                var cx = f % cols;
                var cy = rows - 1 - f / cols;
                for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var v = new Vector2((x + 0.5f) / n - 0.5f, (y + 0.5f) / n - 0.5f) * 2f;
                    var ang = Mathf.Atan2(v.y, v.x);
                    var w = 1f;
                    for (var k = 0; k < harm.Length; k++) w += amp[k] * Mathf.Sin(harm[k] * ang + ph[k]);
                    var field = 0.66f * w - v.magnitude;
                    foreach (var l in lobes) field = Mathf.Max(field, l.z - (v - new Vector2(l.x, l.y)).magnitude);
                    var wisp = -1f;
                    for (var k = 0; k < wisps.Length; k++)
                    {
                        var o = v - new Vector2(wisps[k].x, wisps[k].y);
                        var wa = Mathf.Atan2(o.y, o.x);
                        var ww = 1f + 0.3f * Mathf.Sin(3 * wa + wph[k]) + 0.15f * Mathf.Sin(7 * wa - wph[k]);
                        wisp = Mathf.Max(wisp, wisps[k].z * ww - o.magnitude);
                    }
                    var i = (cy * n + y) * n * cols + cx * n + x;
                    px[i] = new Color(Mathf.Clamp01(0.5f + field / 0.04f), Mathf.Clamp01(0.5f + wisp / 0.04f), 0f, 1f);
                }
            }
            raggedShapes.SetPixels(px); raggedShapes.Apply();
        }
        var shader = Shader.Find("Astronomical/Vfx/Rcs Band");
        var mats = new Material[3];
        for (var b = 0; b < 3; b++)
        {
            mats[b] = new Material(shader) { renderQueue = 3100 + b };
            mats[b].SetTexture("_ShapeMap", raggedShapes);
            mats[b].SetFloat("_Shade", b);
            mats[b].SetFloat("_StencilRef", 32 * (b + 1));
        }
        return mats;
    }

    public static MeshRenderer NewQuad(string name, int layer, Material material)
    {
        var go = new GameObject(name) { layer = layer };
        go.AddComponent<MeshFilter>().sharedMesh = Quad;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return r;
    }

    public static Vector3 ToCamera(Camera cam, Vector3 at) =>
        cam.orthographic ? -cam.transform.forward : (cam.transform.position - at).normalized;
}

/// <summary>Base for both looks: reads the jet's push share and opacity from the ThrusterVisuals-driven particle system.</summary>
public abstract class RcsProtoJet : MonoBehaviour
{
    public bool ForceFull;
    protected ParticleSystem jet;
    protected ParticleSystemRenderer particles;
    protected Vector3 fullScale;
    protected MaterialPropertyBlock block;
    private float clock;
    protected int frame;
    private System.Random random;

    protected virtual void Start()
    {
        jet = GetComponent<ParticleSystem>();
        particles = GetComponent<ParticleSystemRenderer>();
        fullScale = transform.localScale;
        random = new System.Random(GetInstanceID());
        block = new MaterialPropertyBlock();
    }

    protected bool Lit => ForceFull || jet.isPlaying;
    protected float Share => ForceFull ? 1f : (fullScale.y > 0f ? transform.localScale.y / fullScale.y : 1f);
    protected float Alpha => ForceFull ? 1f : jet.main.startColor.color.a;

    protected void Tick()
    {
        particles.enabled = false;
        clock += Time.deltaTime;
        if (clock >= 1f / 12f) { clock = 0f; frame = random.Next(8); }
    }

    protected void Fill(Renderer r, int cell, float alpha, float fade, float core = 1f)
    {
        block.SetFloat("_CoreAlpha", core);
        block.SetFloat("_Frame", cell);
        block.SetColor("_BaseColor", EngineFlame.ColourOf(particles.sharedMaterial));
        block.SetFloat("_RimAlpha", 0.78f * alpha);
        block.SetFloat("_MidAlpha", 0.88f * alpha);
        block.SetFloat("_Glow", 0.72f * alpha);
        block.SetFloat("_Fade", fade);
        r.SetPropertyBlock(block);
    }
}

/// <summary>Round-2 long stub for the strafe/corner jets, the flame lying in the play plane along the socket's -Y.</summary>
public sealed class RcsPlaneJet : RcsProtoJet
{
    public Material Material;
    private MeshRenderer sheet;

    protected override void Start()
    {
        base.Start();
        sheet = RcsProto.NewQuad("RCS long stub", gameObject.layer, Material);
    }

    private void OnDestroy() { if (sheet) Destroy(sheet.gameObject); }

    private void LateUpdate()
    {
        Tick();
        sheet.enabled = Lit;
        if (!Lit) return;
        var socket = transform.parent;
        var normal = GamePlane.Normal;
        var dir = Vector3.ProjectOnPlane(-socket.up, normal).normalized;
        var length = RcsProto.Length * Share;
        var width = RcsProto.Length / 4f * Mathf.Sqrt(Share);
        sheet.transform.SetPositionAndRotation(socket.position + dir * (length / 2f), Quaternion.LookRotation(normal, -dir));
        sheet.transform.localScale = new Vector3(width, length, 1f);
        Fill(sheet, frame, Alpha, 1f);
    }
}

/// <summary>
/// Roll jet: the flame runs exactly along the socket's -Y (no outward cant), drawn as an axial billboard: its long
/// axis is locked to the jet axis and it turns about that axis to face each camera, so its projected length is
/// L·sin(angle to view). A small camera-facing glow sits at the nozzle and is always drawn while the jet is lit;
/// the flame fades out as its projected length drops through FadeBelow of full.
/// </summary>
public sealed class RcsAxialJet : RcsProtoJet
{
    public const float FadeBelow = 0.15f;
    public const float FadeBand = 0.05f;
    public const float GlowSize = 0.24f;
    public const float GlowLift = 0.25f;
    public const float PuffSize = 0.42f;
    public const float PuffGoneAt = 0.5f;

    public bool Puff;
    public bool OutboardOnly;
    private Transform hull;

    public Material Flame;
    public Material GlowMat;
    private MeshRenderer sheet, glow;
    private static readonly List<RcsAxialJet> all = new();
    private static bool hooked;

    protected override void Start()
    {
        base.Start();
        sheet = RcsProto.NewQuad("RCS roll flame", gameObject.layer, Flame);
        glow = RcsProto.NewQuad("RCS roll glow", gameObject.layer, GlowMat);
        hull = GetComponentInParent<Ship>().transform;
        all.Add(this);
        if (!hooked) { RenderPipelineManager.beginCameraRendering += Orient; hooked = true; }
    }

    private void OnDestroy()
    {
        all.Remove(this);
        if (sheet) Destroy(sheet.gameObject);
        if (glow) Destroy(glow.gameObject);
        if (all.Count == 0 && hooked) { RenderPipelineManager.beginCameraRendering -= Orient; hooked = false; }
    }

    private void LateUpdate()
    {
        Tick();
        glow.enabled = Lit;
        if (!Lit) sheet.enabled = false;
    }

    public float ProjectedShare(Camera cam)
    {
        var axis = -transform.parent.up;
        return Vector3.Cross(axis, RcsProto.ToCamera(cam, transform.parent.position)).magnitude;
    }

    private static void Orient(ScriptableRenderContext _, Camera cam)
    {
        foreach (var j in all) j.OrientFor(cam);
    }

    private void OrientFor(Camera cam)
    {
        if (!Lit || !sheet) return;
        var socket = transform.parent;
        var axis = -socket.up;
        var nozzle = socket.position;
        var toCam = RcsProto.ToCamera(cam, nozzle);
        var side = Vector3.Cross(axis, toCam);
        var s = side.magnitude;
        var share = Share;
        var length = RcsProto.Length * share;
        var width = RcsProto.Length / 4f * Mathf.Sqrt(share);

        var fade = Mathf.InverseLerp(FadeBelow - FadeBand, FadeBelow + FadeBand, s);
        if (OutboardOnly)
        {
            // A flame projecting across the hull (a braking jet once banked) leaves the puff alone.
            var across = Vector3.ProjectOnPlane(axis, toCam).normalized;
            var outward = Vector3.ProjectOnPlane(nozzle - hull.position, toCam).normalized;
            fade *= Mathf.InverseLerp(-0.1f, 0.1f, Vector3.Dot(across, outward));
        }
        sheet.enabled = fade > 0f;
        if (sheet.enabled)
        {
            side /= s;
            var facing = Vector3.Cross(side, axis);
            sheet.transform.SetPositionAndRotation(nozzle + axis * (length / 2f), Quaternion.LookRotation(facing, -axis));
            sheet.transform.localScale = new Vector3(width, length, 1f);
            Fill(sheet, frame, Alpha, fade);
        }

        var g = GlowSize * Mathf.Sqrt(share);
        if (Puff) g = Mathf.Lerp(PuffSize, GlowSize, Mathf.InverseLerp(0f, PuffGoneAt, s * fade)) * Mathf.Sqrt(share) * (0.9f + 0.025f * frame);
        glow.transform.SetPositionAndRotation(nozzle + toCam * GlowLift, Quaternion.LookRotation(-toCam, cam.transform.up));
        glow.transform.localScale = new Vector3(g, g, 1f);
        Fill(glow, Puff ? frame : 0, Alpha, 1f);
    }
}

/// <summary>
/// Round 2 roll jet: a chain of camera-facing hand-drawn gas puffs placed along the true jet axis (socket -Y), growing
/// and fading toward the end, like the original particles. End-on they stack into one round glow the size of the wide
/// end; banked they spread into a short, wide cone. Underside jets (flame pointing away from the camera) are not drawn.
/// </summary>
public sealed class RcsPlumeJet : RcsProtoJet
{
    public const int Count = 6;
    public const float Length = 0.52f;
    public const float NozzleSize = 0.11f;
    public const float EndSize = 0.24f;

    public Material Gas;
    private MeshRenderer[] puffs;
    private int[] cells;
    private Transform hull;
    private static readonly List<RcsPlumeJet> all = new();
    private static bool hooked;
    private float clock2;
    private System.Random rnd;

    protected override void Start()
    {
        base.Start();
        hull = GetComponentInParent<Ship>().transform;
        rnd = new System.Random(GetInstanceID() * 7);
        puffs = new MeshRenderer[Count];
        cells = new int[Count];
        for (var i = 0; i < Count; i++)
        {
            puffs[i] = RcsProto.NewQuad("RCS plume puff", gameObject.layer, Gas);
            cells[i] = rnd.Next(8);
        }
        all.Add(this);
        if (!hooked) { RenderPipelineManager.beginCameraRendering += Orient; hooked = true; }
    }

    private void OnDestroy()
    {
        all.Remove(this);
        if (puffs != null) foreach (var p in puffs) if (p) Destroy(p.gameObject);
        if (all.Count == 0 && hooked) { RenderPipelineManager.beginCameraRendering -= Orient; hooked = false; }
    }

    private void LateUpdate()
    {
        Tick();
        clock2 += Time.deltaTime;
        if (clock2 >= 1f / 12f)
        {
            clock2 = 0f;
            for (var i = 0; i < Count; i++) cells[i] = rnd.Next(8);
        }
        if (!Lit) foreach (var p in puffs) p.enabled = false;
    }

    private static void Orient(ScriptableRenderContext _, Camera cam)
    {
        foreach (var j in all) j.OrientFor(cam);
    }

    public bool Underside(Camera cam)
    {
        var toCam = RcsProto.ToCamera(cam, transform.parent.position);
        var cameraSide = Mathf.Sign(Vector3.Dot(toCam, GamePlane.Normal));
        return hull.InverseTransformDirection(-transform.parent.up).z * cameraSide < 0f;
    }

    private void OrientFor(Camera cam)
    {
        if (!Lit || puffs == null) return;
        var socket = transform.parent;
        var axis = -socket.up;
        var nozzle = socket.position;
        var toCam = RcsProto.ToCamera(cam, nozzle);
        var underside = Underside(cam);
        var share = Share;
        var grow = Mathf.Sqrt(share);
        for (var i = 0; i < Count; i++)
        {
            var p = puffs[i];
            p.enabled = !underside;
            if (underside) continue;
            var t = i / (Count - 1f);
            var along = Mathf.Pow(t, 1.15f) * Length * share;
            var size = Mathf.Lerp(NozzleSize, EndSize, t) * grow;
            p.transform.SetPositionAndRotation(nozzle + axis * along, Quaternion.LookRotation(-toCam, cam.transform.up));
            p.transform.localScale = new Vector3(size, size, 1f);
            Fill(p, cells[i], Alpha * Mathf.Lerp(1f, 0.45f, t), 1f, Mathf.Clamp01(1f - 1.6f * t));
        }
    }
}

/// <summary>
/// Round 3 roll jet: the round-2 puff chain, drawn per band instead of per puff. Each puff is up to three quads (rim,
/// mid, core); all rims draw before all mids before all cores, and a stencil lets each pixel take each band once, so
/// the union of the puffs reads as one outline. The last puff is rim-only wisp fragments.
/// </summary>
public sealed class RcsBandPlumeJet : RcsProtoJet
{
    public const int Count = 7;
    public const float Length = 0.52f;
    public const float NozzleSize = 0.11f;
    public const float EndSize = 0.34f;

    public Material[] Bands;
    private MeshRenderer[,] quads;
    private int[] cells;
    private float[] jitter;
    private Transform hull;
    private static readonly List<RcsBandPlumeJet> all = new();
    private static bool hooked;
    private float clock2;
    private System.Random rnd;

    protected override void Start()
    {
        base.Start();
        hull = GetComponentInParent<Ship>().transform;
        rnd = new System.Random(GetInstanceID() * 13);
        quads = new MeshRenderer[Count, 3];
        cells = new int[Count];
        jitter = new float[Count];
        for (var i = 0; i < Count; i++)
        for (var b = 0; b < 3; b++)
            quads[i, b] = RcsProto.NewQuad("RCS band puff", gameObject.layer, Bands[b]);
        Reroll();
        all.Add(this);
        if (!hooked) { RenderPipelineManager.beginCameraRendering += Orient; hooked = true; }
    }

    private void OnDestroy()
    {
        all.Remove(this);
        if (quads != null) foreach (var q in quads) if (q) Destroy(q.gameObject);
        if (all.Count == 0 && hooked) { RenderPipelineManager.beginCameraRendering -= Orient; hooked = false; }
    }

    private void Reroll()
    {
        for (var i = 0; i < Count; i++)
        {
            cells[i] = rnd.Next(8);
            jitter[i] = (float)rnd.NextDouble() * 2f - 1f;
        }
    }

    private void LateUpdate()
    {
        Tick();
        clock2 += Time.deltaTime;
        if (clock2 >= 1f / 12f) { clock2 = 0f; Reroll(); }
        if (!Lit) foreach (var q in quads) q.enabled = false;
    }

    private static void Orient(ScriptableRenderContext _, Camera cam)
    {
        foreach (var j in all) j.OrientFor(cam);
    }

    private bool Underside(Camera cam)
    {
        var toCam = RcsProto.ToCamera(cam, transform.parent.position);
        var cameraSide = Mathf.Sign(Vector3.Dot(toCam, GamePlane.Normal));
        return hull.InverseTransformDirection(-transform.parent.up).z * cameraSide < 0f;
    }

    private void OrientFor(Camera cam)
    {
        if (!Lit || quads == null) return;
        var socket = transform.parent;
        var axis = -socket.up;
        var nozzle = socket.position;
        var toCam = RcsProto.ToCamera(cam, nozzle);
        var underside = Underside(cam);
        var share = Share;
        var grow = Mathf.Sqrt(share);
        var side = Vector3.Cross(axis, toCam);
        side = side.magnitude > 0.1f ? side.normalized : cam.transform.right;
        var rot = Quaternion.LookRotation(-toCam, cam.transform.up);
        var colour = EngineFlame.ColourOf(particles.sharedMaterial);
        for (var i = 0; i < Count; i++)
        {
            var t = i / (Count - 1f);
            var last = i == Count - 1;
            var size = Mathf.Lerp(NozzleSize, EndSize, t) * grow;
            var scale = new[] { 1f, last ? 0f : Mathf.Lerp(0.7f, 0.3f, t), t < 0.5f ? 0.65f * Mathf.Sqrt(1f - t / 0.5f) : 0f };
            var at = nozzle + axis * (Mathf.Pow(t, 1.3f) * Length * share) + side * (jitter[i] * (0.012f + 0.04f * t) * grow);
            for (var b = 0; b < 3; b++)
            {
                var q = quads[i, b];
                q.enabled = !underside && scale[b] > 0.02f;
                if (!q.enabled) continue;
                var s = size * scale[b];
                q.transform.SetPositionAndRotation(at, rot);
                q.transform.localScale = new Vector3(s, s, 1f);
                block.SetFloat("_Frame", cells[i]);
                block.SetVector("_Channel", last ? new Vector4(0, 1, 0, 0) : new Vector4(1, 0, 0, 0));
                block.SetColor("_BaseColor", colour);
                block.SetFloat("_Alpha", new[] { 0.78f, 0.88f, 1f }[b] * Alpha);
                q.SetPropertyBlock(block);
            }
        }
    }
}

public abstract class RcsRollUpScenario : CaptureScenario
{
    protected abstract bool Posed { get; }
    public override GizmoCaptureProfile Profile => GizmoCaptureProfile.None;
    protected override Capture.Recording.CaptureRequest Request => new("results/capture", GetType().Name, Commit, 1920, 1080);

    private sealed class Subject
    {
        public string Name;
        public int Look;
        public bool New => Look > 0;
        public Ship Ship;
        public Vector2 Home;
        public RcsRollUpPilot Pilot;
        public readonly List<ParticleSystem> RollJets = new();
        public readonly List<Vector3> RollScale = new();
        public readonly List<RcsProtoJet> Proto = new();
        public readonly List<RcsProtoJet> RollProto = new();
        public readonly List<bool> RollIn = new();
    }

    private readonly StringBuilder log = new();
    private readonly StringBuilder marks = new();
    private int startFrame;

    private static float Bank(Transform t) => Vector3.SignedAngle(GamePlane.Normal, t.forward, t.up);

    public override IEnumerator Run()
    {
        var template = new GameObject("[RCS roll-up] pilot template");
        var templatePilot = template.AddComponent<RcsRollUpPilot>();
        var subjects = new List<Subject>();
        var flame = RcsProto.FlameMaterial();
        var gasMat = RcsProto.GasMaterial();
        var bandMats = RcsProto.BandMaterials();
        var dx = Posed ? 2.9f : 5f;
        var dy = Posed ? 1.9f : 3.5f;
        foreach (var (name, y) in new[] { ("Vanguard", dy), ("Valis", -dy) })
        foreach (var look in new[] { 0, 1, 2 })
        {
            var isNew = look > 0;
            var home = new Vector2((look - 1) * dx, y);
            var ship = Session.Units.SpawnShip(AssetDatabase.LoadAssetAtPath<Ship>($"Assets/Prefabs/Ships/{name}.prefab"),
                templatePilot, 0, Session.Frame.Place(home), GamePlane.Rotation, null);
            var s = new Subject { Name = name, Look = look, Ship = ship, Home = home, Pilot = ship.GetComponentInChildren<RcsRollUpPilot>(true) };
            foreach (var ps in ship.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps.name != "RcsJet") continue;
                var roll = ps.transform.parent.name.StartsWith("Roll");
                if (roll) { s.RollJets.Add(ps); s.RollScale.Add(ps.transform.localScale); }
                if (!isNew) continue;
                if (roll)
                {
                    RcsProtoJet j;
                    if (look == 1)
                    {
                        var pl = ps.gameObject.AddComponent<RcsPlumeJet>();
                        pl.Gas = gasMat;
                        j = pl;
                    }
                    else
                    {
                        var bp = ps.gameObject.AddComponent<RcsBandPlumeJet>();
                        bp.Bands = bandMats;
                        j = bp;
                    }
                    s.RollProto.Add(j);
                    s.Proto.Add(j);
                }
                else
                {
                    var j = ps.gameObject.AddComponent<RcsPlaneJet>();
                    j.Material = flame;
                    s.Proto.Add(j);
                }
            }
            subjects.Add(s);
        }

        var ships = new List<Ship>();
        foreach (var s in subjects) ships.Add(s.Ship);
        yield return Film(ships.ToArray());
        startFrame = Time.frameCount;

        foreach (var cam in Camera.allCameras)
            log.AppendLine($"# camera {cam.name} enabled={cam.enabled} ortho={cam.orthographic} size={cam.orthographicSize:F2} viewVsNormalDeg={Vector3.Angle(-cam.transform.forward, GamePlane.Normal):F2}");
        foreach (var s in subjects)
            foreach (var ps in s.RollJets)
                log.AppendLine($"# {s.Name} {(new[] { "today", "r2", "r3" }[s.Look])} {ps.transform.parent.name} jetLocalRot={ps.transform.localRotation.eulerAngles} socketUpVsNormalDeg={Vector3.Angle(ps.transform.parent.up, GamePlane.Normal):F1}");
        log.AppendLine("frame,t,phase,ship,look,bank,rollLit,projShare");

        if (Posed)
        {
            var cam = Camera.main ? Camera.main : Camera.allCameras[0];
            foreach (var s in subjects)
            {
                Pose(s, 35f);
                foreach (var ps in s.RollJets)
                {
                    var socket = ps.transform.parent;
                    var across = Vector3.ProjectOnPlane(-socket.up, cam.transform.forward);
                    var outward = Vector3.ProjectOnPlane(socket.position - s.Ship.transform.position, cam.transform.forward);
                    s.RollIn.Add(Vector3.Dot(across, outward) > 0f);
                }
            }
            foreach (var (label, bank, rollIn) in new[] { ("pose0", 0f, true), ("pose17", 17.5f, true), ("pose35", 35f, true), ("brake35", 35f, false) })
            {
                foreach (var s in subjects) Hold(s, true, rollIn);
                for (var i = 0; i < 24; i++)
                {
                    foreach (var s in subjects) Pose(s, bank);
                    if (i == 16) marks.AppendLine($"{label},{Time.frameCount - startFrame}");
                    Sample(label, subjects);
                    yield return null;
                }
            }
            marks.AppendLine($"sweep,{Time.frameCount - startFrame}");
            foreach (var (rollIn, from, to) in new[] { (true, 0f, 35f), (false, 35f, 0f) })
            {
                foreach (var s in subjects) Hold(s, true, rollIn);
                for (var i = 0; i <= 150; i++)
                {
                    var bank = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, i / 150f));
                    foreach (var s in subjects) Pose(s, bank);
                    Sample(rollIn ? "sweepIn" : "sweepBack", subjects);
                    yield return null;
                }
            }
            marks.AppendLine($"sweepEnd,{Time.frameCount - startFrame}");
            foreach (var s in subjects) Hold(s, false, true);
            for (var i = 0; i < 10; i++) yield return null;
        }

        marks.AppendLine($"live,{Time.frameCount - startFrame}");
        var steps = new List<(string, float, float)>
        {
            ("level", 0f, 0.8f), ("holdRight", 1f, 1.6f), ("release", 0f, 1.0f), ("holdLeft", -1f, 1.6f), ("release", 0f, 1.0f),
        };
        for (var i = 0; i < 10; i++) steps.Add(("hardRoll", i % 2 == 0 ? 1f : -1f, 0.4f));
        steps.Add(("release", 0f, 1.2f));
        foreach (var (phase, strafe, seconds) in steps)
        {
            marks.AppendLine($"{phase},{Time.frameCount - startFrame}");
            foreach (var s in subjects) s.Pilot.Command = new PilotCommand { strafe = strafe };
            var end = Time.time + seconds;
            while (Time.time < end) { Sample(phase, subjects); yield return null; }
        }

        var dir = Path.GetFullPath("results/capture");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, GetType().Name + "-bank.csv"), log.ToString());
        File.WriteAllText(Path.Combine(dir, GetType().Name + "-marks.csv"), marks.ToString());
        Object.Destroy(template);
    }

    private void Sample(string phase, List<Subject> subjects)
    {
        var cam = Camera.main;
        foreach (var s in subjects)
        {
            var lit = 0;
            foreach (var ps in s.RollJets) if (ps.isPlaying) lit++;
            var proj = -1f;
            if (s.New && cam)
                foreach (var p in s.Proto)
                    if (p is RcsAxialJet a) { proj = a.ProjectedShare(cam); break; }
            log.AppendLine(string.Join(",", (Time.frameCount - startFrame).ToString(), Time.time.ToString("F3", CultureInfo.InvariantCulture), phase, s.Name,
                new[] { "today", "r2", "r3" }[s.Look], Bank(s.Ship.transform).ToString("F2", CultureInfo.InvariantCulture), lit.ToString(), proj.ToString("F3", CultureInfo.InvariantCulture)));
        }
    }

    private static void Hold(Subject s, bool posed, bool rollIn)
    {
        var rb = s.Ship.GetComponent<Rigidbody>();
        var mc = s.Ship.GetComponentInChildren<MovementController>(true);
        var tv = s.Ship.GetComponentInChildren<ThrusterVisuals>(true);
        if (rb)
        {
            if (!posed) { rb.isKinematic = false; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            else rb.isKinematic = true;
        }
        if (mc) mc.enabled = !posed;
        if (tv) tv.enabled = !posed;
        foreach (var p in s.Proto) p.ForceFull = false;
        for (var i = 0; i < s.RollJets.Count; i++)
        {
            var ps = s.RollJets[i];
            var on = posed && s.RollIn[i] == rollIn;
            if (s.New) s.RollProto[i].ForceFull = on;
            if (on && !s.New)
            {
                ps.transform.localScale = s.RollScale[i];
                var main = ps.main;
                main.startColor = new Color(1f, 1f, 1f, 1f);
                ps.Play(true);
            }
            else if (posed) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (posed)
            foreach (var ps in s.Ship.GetComponentsInChildren<ParticleSystem>(true))
                if (ps.name == "RcsJet" && !s.RollJets.Contains(ps)) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void Pose(Subject s, float bank)
    {
        var t = s.Ship.transform;
        t.SetPositionAndRotation(Session.Frame.Place(s.Home), GamePlane.Rotation * Quaternion.AngleAxis(bank, Vector3.up));
    }
}
#endif
