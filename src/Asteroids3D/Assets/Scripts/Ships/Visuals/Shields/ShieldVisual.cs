using System;
using System.Collections.Generic;
using System.Linq;
using Combat.Targeting;
using Damage;
using Ships;
using Ships.Damage;
using Ships.Presentation;
using UnityEngine;

namespace Ships.Visuals.Shields
{
    /// <summary>
    /// A rim of glass facets cut loosely round the ship. The facets left are the strength left.
    /// It is out of sight until it is hit, breaks or refills; then it shimmers into view from where it was
    /// touched and fades again. Level is polled, and only hits and the moment of refilling arrive as events, so
    /// it can be switched off and on at any time. A piece knocked off is handed to the world.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ShieldVisual : MonoBehaviour, IShipVisual, IWearsLivery
    {
        [Tooltip("The shield's paint (GlassShield.mat). Each ship draws with its own copy.")]
        [SerializeField] private Material paint;

        [Tooltip("How far the shield's outline relaxes from the hull's own shape toward a plain oval, 0 to 1. Lower hugs the ship; higher is rounder and simpler.")]
        [SerializeField, Range(0f, 1f)] private float looseness = 0.7f;

        [Tooltip("Clear space between the hull and the shield's edge, as a share of the hull's length. Raise it to stand the shield further off the ship.")]
        [SerializeField, Range(0f, 0.4f)] private float room = 0.12f;

        [Tooltip("Width of the glass wedges along the shield's edge; 1 is the widest they are drawn. Lower gives a finer edge.")]
        [SerializeField, Range(0.2f, 1.5f)] private float edgeWidth = 0.6f;

        [Tooltip("Seconds the shimmer takes to spread across the shield from where it was hit. Lower snaps the shield into view.")]
        [SerializeField, Range(0.05f, 1f)] private float appearSeconds = 0.25f;

        [Tooltip("Seconds the shield stays in view after its last hit, or after it finishes refilling, before it starts to fade.")]
        [SerializeField, Range(0f, 5f)] private float lingerSeconds = 0.8f;

        [Tooltip("Seconds the shield takes to fade out of sight once it starts. Higher lets its facets wink out more slowly.")]
        [SerializeField, Range(0.05f, 3f)] private float fadeSeconds = 0.7f;

        [Tooltip("Size of the mark left by the weakest hits; 1 is the drawn size. Raise it if light weapons feel unanswered.")]
        [SerializeField, Range(0.2f, 1f)] private float smallestHit = 0.5f;

        [Tooltip("Size of the mark left by a hit that breaks the shield; 1 is the drawn size. Raise it to make heavy hits louder.")]
        [SerializeField, Range(0.5f, 2f)] private float largestHit = 1.35f;

        [Tooltip("How much of the ship's speed a piece keeps once it comes off the shield. 0 leaves it hanging where it broke away, 1 lets it coast along beside the ship.")]
        [SerializeField, Range(0f, 1f)] private float pieceCarry = 0.2f;

        private const float Never = 1e6f;
        private const float ChipFlight = 0.30f;
        private const float BreakLife = 1f;
        private const float ShedLife = 0.5f;
        private const float MergeSeconds = 0.06f;
        private const int BreakWaves = 8;
        private const float LooseReach = 10f;

        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly int Unit = Shader.PropertyToID("_Unit");
        private static readonly int Size = Shader.PropertyToID("_Size");
        private static readonly int Perim = Shader.PropertyToID("_Perim");
        private static readonly int Skirt = Shader.PropertyToID("_Skirt");
        private static readonly int YRange = Shader.PropertyToID("_YRange");
        private static readonly int Clock = Shader.PropertyToID("_Clock");
        private static readonly int Boil = Shader.PropertyToID("_Boil");
        private static readonly int Level = Shader.PropertyToID("_Level");
        private static readonly int Alive = Shader.PropertyToID("_Alive");
        private static readonly int Charge = Shader.PropertyToID("_Charge");
        private static readonly int FullAge = Shader.PropertyToID("_FullAge");
        private static readonly int Show = Shader.PropertyToID("_Show");
        private static readonly int Woken = Shader.PropertyToID("_Wake");
        private static readonly int Edge = Shader.PropertyToID("_Edge");
        private static readonly int Front = Shader.PropertyToID("_Front");
        private static readonly int FrontCos = Shader.PropertyToID("_FrontCos");
        private static readonly int Break = Shader.PropertyToID("_Break");
        private static readonly int BreakShot = Shader.PropertyToID("_BreakShot");
        private static readonly int HitA = Shader.PropertyToID("_HitA");
        private static readonly int HitB = Shader.PropertyToID("_HitB");
        private static readonly int HitC = Shader.PropertyToID("_HitC");
        private static readonly int Seg = Shader.PropertyToID("_Seg");
        private static readonly int SegThrow = Shader.PropertyToID("_SegThrow");
        private static readonly int SegFrame = Shader.PropertyToID("_SegFrame");
        private static readonly int HitFrame = Shader.PropertyToID("_HitFrame");
        private static readonly int WaveFrame = Shader.PropertyToID("_WaveFrame");

        private static readonly Dictionary<(Mesh Hull, float Looseness, float Room), (ShieldCut Cut, Mesh Shape)> Cuts = new();

        private readonly Vector4[] hitPlace = new Vector4[ShieldCut.Hits];
        private readonly Vector4[] hitState = new Vector4[ShieldCut.Hits];
        private readonly Vector4[] hitThrow = new Vector4[ShieldCut.Hits];
        private readonly float[] chipThrown = new float[ShieldCut.MaxSegments];
        private readonly LoosePieces looseChips = new(ShieldCut.MaxSegments);
        private readonly LoosePieces looseSplinters = new(ShieldCut.Hits);
        private readonly LoosePieces looseShards = new(BreakWaves);

        private Ship ship;
        private MeshFilter filter;
        private MeshRenderer surface;
        private Material material;
        private (Renderer Part, Mesh Mesh)[] hull;
        private Color? worn;

        private IDamageEvents source;
        private Transform root;
        private LockChannel enemyLock;
        private ShieldCut cut;
        private RimChips chips;
        private bool subscribed;

        private float clock;
        private float sinceDamage;
        private float sinceWoken;
        private float wakeAge;
        private float shownBefore;
        private Vector2 wokenFrom;
        private float breakAge;
        private float fullAge;
        private float charge;
        private bool fronted;
        private ShieldHit? impact;
        private ShieldHit breaker;
        private int wavesGone;
        private (float Looseness, float Room) fitted;
        private Vector3 lastPosition;
        private Vector3 velocity;

        private void Awake()
        {
            if (!paint) throw new InvalidOperationException("The shield requires its GlassShield material.");
            var rig = GetComponentInParent<ShipVisualRig>(true);
            if (!rig) throw new InvalidOperationException("The shield requires a ship visual rig.");
            ship = rig.GetComponentInParent<Ship>(true);
            filter = GetComponent<MeshFilter>();
            surface = GetComponent<MeshRenderer>();
            hull = new (Renderer, Mesh)[rig.Silhouette.Count];
            for (var i = 0; i < hull.Length; i++)
            {
                var part = rig.Silhouette[i];
                hull[i] = (part, part is SkinnedMeshRenderer skinned ? skinned.sharedMesh : part.GetComponent<MeshFilter>().sharedMesh);
            }
            material = new Material(paint);
            surface.sharedMaterial = material;
            surface.enabled = false;
            if (worn.HasValue) material.SetColor(Tint, worn.Value);
        }

        // The livery and the ship can both arrive before the first Awake, while this object is still inactive.
        public void Wear(in ShipLivery livery)
        {
            worn = livery.ShieldRing;
            if (material) material.SetColor(Tint, livery.ShieldRing);
        }

        public void Bind(in ShipView view)
        {
            Unsubscribe();
            source = view.Damage ?? throw new ArgumentException("The shield requires damage resources.");
            root = view.Root;
            enemyLock = view.IsPlayer ? null : view.Lock;
            if (isActiveAndEnabled) Begin();
        }

        private void OnEnable()
        {
            if (source != null) Begin();
        }

        private void OnDisable()
        {
            Unsubscribe();
            surface.enabled = false;
        }

        private void OnDestroy()
        {
            if (material) Destroy(material);
        }

        private void Begin()
        {
            if (cut == null) Fit();
            clock = RimChips.ClockStart;
            breakAge = fullAge = sinceDamage = sinceWoken = wakeAge = Never;
            charge = 0f;
            impact = null;
            wavesGone = BreakWaves;
            looseSplinters.HoldAll();
            looseShards.HoldAll();
            velocity = Vector3.zero;
            lastPosition = root.position;
            for (var i = 0; i < hitState.Length; i++) hitState[i].x = Never;
            SettleChips();
            if (subscribed) return;
            source.OnDamaged += OnDamaged;
            source.Shield.OnFullyRegenerated += OnFullyRegenerated;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            source.OnDamaged -= OnDamaged;
            source.Shield.OnFullyRegenerated -= OnFullyRegenerated;
            subscribed = false;
        }

        private void SettleChips()
        {
            fronted = FrontOnly;
            chips.Cover(FrontCosine);
            chips.Settle(source.Shield.Pct);
            looseChips.HoldAll();
            Array.Copy(chips.Segments, chipThrown, chipThrown.Length);
        }

        // Ships of one model share one cut.
        private void Fit()
        {
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            fitted = (looseness, room);
            var key = (hull[0].Mesh, looseness, room);
            if (!Cuts.TryGetValue(key, out var fit) || !fit.Shape) Cuts[key] = fit = CutAround();
            cut = fit.Cut;
            chips = new RimChips(cut);
            filter.sharedMesh = fit.Shape;
            material.SetFloat(Unit, ShieldCut.UnitsPerPixel);
            material.SetFloat(Size, cut.Size);
            material.SetFloat(Perim, cut.Perimeter);
            material.SetFloat(Skirt, cut.Skirt);
            material.SetVector(YRange, cut.LengthRange);
        }

        private (ShieldCut, Mesh) CutAround()
        {
            var points = new Vector3[hull.Sum(part => part.Mesh.isReadable ? part.Mesh.vertexCount : 8)];
            var vertices = new List<Vector3>();
            var next = 0;
            foreach (var (part, mesh) in hull)
            {
                vertices.Clear();
                // A model imported unreadable is cut around its box instead.
                if (mesh.isReadable) mesh.GetVertices(vertices);
                else AddCorners(mesh.bounds, vertices);
                var toShield = Matrix4x4.Scale(new Vector3(1f, 1f, -1f) / ShieldCut.UnitsPerPixel)
                    * transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
                foreach (var vertex in vertices) points[next++] = toShield.MultiplyPoint3x4(vertex);
            }

            var shape = new ShieldCut(points, looseness, room);
            var drawn = new Mesh { name = "Shield " + hull[0].Mesh.name };
            drawn.SetVertices(shape.Positions);
            drawn.SetNormals(shape.Normals);
            for (var i = 0; i < shape.Channels.Length; i++) drawn.SetUVs(i, shape.Channels[i]);
            drawn.SetTriangles(shape.Triangles, 0, false);
            // The shader throws pieces about a hull length out, then leaves them behind as the ship flies on.
            drawn.bounds = new Bounds(Vector3.zero, Vector3.one * (3f * shape.Radius * ShieldCut.UnitsPerPixel + 2f * LooseReach));
            drawn.UploadMeshData(true);
            return (shape, drawn);
        }

        private static void AddCorners(Bounds bounds, List<Vector3> into)
        {
            for (var i = 0; i < 8; i++)
                into.Add(bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
        }

        // The hangar preview's rig has no ship.
        private bool FrontOnly => ship && ship.Headstrong.Held;

        private float FrontCosine => FrontOnly ? Mathf.Cos(ship.Headstrong.FrontArcHalfAngle * Mathf.Deg2Rad) : -1f;

        // The last chip is still in the air when the shield reads full.
        private void OnFullyRegenerated()
        {
            fullAge = -ChipFlight;
            Wake(Stern);
        }

        private Vector2 Stern => new(0f, cut.LengthRange.x);

        private float Shown => 1f - Mathf.SmoothStep(0f, 1f, (sinceWoken - lingerSeconds) / fadeSeconds);

        // A shield already in view stays as it is; only a hidden one spreads from the new point.
        private void Wake(Vector2 from)
        {
            var shown = Shown;
            if (shown < 1f)
            {
                shownBefore = shown;
                wokenFrom = from;
                wakeAge = 0f;
            }
            sinceWoken = 0f;
        }

        private void OnDamaged(AppliedDamage damage)
        {
            if (damage.Shield <= 0f) return;
            sinceDamage = 0f;
            fullAge = Never;
            Vector2 point = transform.InverseTransformPoint(damage.Info.HitPoint) / ShieldCut.UnitsPerPixel;
            Vector2 travel = transform.InverseTransformVector(damage.Info.HitVelocity);
            var entry = cut.Entry(point, travel);
            if (!chips.Covers(entry.Segment)) entry = cut.Nearest(point, chips.Covers);
            Wake(entry.Position);

            var broke = source.Shield.CurrentValue <= 0f;
            var share = broke ? 1f : Mathf.Sqrt(Mathf.Clamp01(damage.Shield / source.Shield.MaxValue));
            // Pieces spray back toward the shooter; a shot with no travel throws them straight off the rim.
            var back = travel.sqrMagnitude > 1e-6f ? (entry.Outward * 0.6f - travel.normalized).normalized : entry.Outward;
            var hit = new ShieldHit(entry, back, Mathf.Lerp(0.9f, 1.7f, share));
            impact = hit;
            Mark(hit, Mathf.Lerp(smallestHit, largestHit, share), Mathf.Lerp(2f, ShieldCut.Splinters, share));
            if (!broke) return;
            breakAge = 0f;
            breaker = hit;
            wavesGone = 0;
            looseShards.HoldAll();
        }

        // Pellets landing together make one bigger mark.
        private void Mark(in ShieldHit hit, float size, float splinters)
        {
            var entry = hit.Entry;
            var slot = 0;
            for (var i = 0; i < hitState.Length; i++)
            {
                var apart = Mathf.Abs(Mathf.DeltaAngle(hitPlace[i].z / cut.Perimeter * 360f, entry.Arc / cut.Perimeter * 360f));
                if (hitState[i].x < MergeSeconds && apart < 36f)
                {
                    hitState[i].y = Mathf.Max(size, Mathf.Min(largestHit, hitState[i].y + size * 0.25f));
                    return;
                }
                if (hitState[i].x > hitState[slot].x) slot = i;
            }
            hitPlace[slot] = new Vector4(entry.Position.x, entry.Position.y, entry.Arc, UnityEngine.Random.value);
            hitState[slot] = new Vector4(0f, size, entry.Outward.x, entry.Outward.y);
            hitThrow[slot] = new Vector4(hit.Back.x, hit.Back.y, Mathf.Round(splinters));
        }

        private void LateUpdate()
        {
            if (source == null) return;
            // The outline can be nudged in the inspector while the game runs.
            if (fitted != (looseness, room))
            {
                Fit();
                SettleChips();
            }
            var level = source.Shield.Pct;
            if (fronted != FrontOnly) SettleChips();
            if (breakAge == 0f) chips.Shatter(clock, breaker);
            chips.Track(level, clock, impact);
            impact = null;
            LetGo();
            if (level > 0f) breakAge = Never;
            charge = source.Shield.IsRegenerating ? Mathf.MoveTowards(charge, 1f, Time.deltaTime * 5f) : 0f;
            // A refill starts at the stern, the way its light runs.
            if (source.Shield.IsRegenerating) Wake(Stern);

            var shown = Shown;
            surface.enabled = ((level > 0f && shown > 0f) || breakAge < BreakLife || sinceDamage < ShedLife)
                && enemyLock is not { IsConcealed: true };
            if (surface.enabled) Draw(level, shown);
            Advance(Time.deltaTime);
        }

        // A piece follows the ship until the moment it comes off; a chip flying home never stops following.
        private void LetGo()
        {
            var kept = velocity * pieceCarry;
            for (var i = 0; i < cut.Rim.Length; i++)
            {
                var thrown = chips.Segments[i];
                if (thrown == chipThrown[i]) continue;
                // A chip waiting its turn in a break is part of the shield again, as is one flying home.
                var waiting = thrown < 0f && clock < -thrown;
                if (waiting || thrown > 0f) looseChips.Hold(i);
                else looseChips.LetGo(i, transform, kept);
                if (!waiting) chipThrown[i] = thrown;
            }
            for (var i = 0; i < hitState.Length; i++)
                if (hitState[i].x == 0f) looseSplinters.LetGo(i, transform, kept);
            // Shards leave in waves outward from the hit; each wave is let go halfway through its turn.
            while (wavesGone < BreakWaves && breakAge >= RimChips.BreakWait + RimChips.BreakSweep * (wavesGone + 0.5f) / BreakWaves)
                looseShards.LetGo(wavesGone++, transform, kept);
        }

        private void Draw(float level, float shown)
        {
            var breaking = breakAge < BreakLife;

            material.SetFloat(Clock, clock);
            material.SetFloat(Boil, Mathf.Floor(clock * 10f) % 64f);
            material.SetFloat(Level, level);
            material.SetFloat(Alive, level > 0f ? 1f : 0f);
            material.SetFloat(Charge, charge);
            material.SetFloat(FullAge, fullAge);
            material.SetFloat(Show, shown);
            material.SetVector(Woken, new Vector4(wokenFrom.x, wokenFrom.y, wakeAge / appearSeconds, shownBefore));
            material.SetFloat(Edge, edgeWidth);
            material.SetFloat(Front, fronted ? 1f : 0f);
            material.SetFloat(FrontCos, FrontCosine);
            var broken = breaker.Entry.Position;
            material.SetVector(Break, new Vector4(broken.x, broken.y, breaking ? breakAge : -1f));
            material.SetVector(BreakShot, -breaker.Back);
            material.SetVectorArray(HitA, hitPlace);
            material.SetVectorArray(HitB, hitState);
            material.SetVectorArray(HitC, hitThrow);
            material.SetFloatArray(Seg, chips.Segments);
            material.SetVectorArray(SegThrow, chips.Throws);
            if (looseChips.Place(transform)) material.SetMatrixArray(SegFrame, looseChips.Frames);
            if (looseSplinters.Place(transform)) material.SetMatrixArray(HitFrame, looseSplinters.Frames);
            if (looseShards.Place(transform)) material.SetMatrixArray(WaveFrame, looseShards.Frames);
        }

        private void Advance(float step)
        {
            if (step <= 0f) return;
            clock += step;
            sinceDamage += step;
            sinceWoken += step;
            wakeAge += step;
            fullAge += step;
            breakAge += step;
            for (var i = 0; i < hitState.Length; i++) hitState[i].x += step;
            looseChips.Age(step);
            looseSplinters.Age(step);
            looseShards.Age(step);

            var position = root.position;
            velocity = Vector3.Lerp(velocity, (position - lastPosition) / step, 0.5f);
            lastPosition = position;
        }
    }
}
