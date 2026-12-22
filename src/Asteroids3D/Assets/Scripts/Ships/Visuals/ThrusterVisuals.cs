using System;
using Ships.Command;
using Ships.Movement;
using Ships.Presentation;
using Substrate;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ships.Visuals
{
    /// <summary>
    /// Drives the main exhaust and the RCS jets from the thrust the movement system applied.
    /// The main exhaust is a flipbook flame on each nozzle, grown from an idle pilot while
    /// the ship thrusts forward, and past full with forward thrust above full, as a keystone's
    /// thrust scale gives. The flight's posture also shapes the flame. A jet lights when its
    /// push and its torque about the ship help the applied thrust. Its size and opacity grow
    /// with that share up to full, and it stays on for a minimum time. Each jet is a card the
    /// RCS jet shader draws from <see cref="RcsJetFeel"/>;
    /// the card's object −Y is the jet axis and its scale one drawing's size. A roll jet leans outward
    /// and starts at the hull's skin, so only the hull's own depth hides it.
    /// </summary>
    public class ThrusterVisuals : MonoBehaviour, IShipVisual, IWearsLivery
    {
        private static readonly int FrameId = Shader.PropertyToID("_Frame");
        private static readonly int BaseId = Shader.PropertyToID("_Base");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        private const float SkinProbe = 3f;
        private static Mesh card;

        [Tooltip("Manoeuvring jet sockets. Each pushes the ship along its +Y; its jet points down its −Y.")]
        [SerializeField] private Transform[] rcsSockets = Array.Empty<Transform>();

        [Tooltip("Look of every RCS jet: shape, bands, glow, flicker and firing times.")]
        [SerializeField] private RcsJetFeel rcsFeel;

        [Tooltip("Flame material whose colour the main exhaust and the RCS jets wear until a livery sets one.")]
        [SerializeField] private Material authoredFlame;

        [Tooltip("Demand, as a fraction of the ship's full authority, at which a jet lights.")]
        [SerializeField] private float fireThreshold = 0.25f;

        [Tooltip("Seconds a lit jet stays on, so small corrections don't flicker.")]
        [SerializeField] private float minOnTime = 0.1f;

        [Tooltip("Jet length, as a fraction of its full length, at the faintest demand that lights it. Full demand shows the full length; the width grows with its square root.")]
        [SerializeField, Range(0f, 1f)] private float faintestSize = 0.35f;

        [Tooltip("Jet opacity at the faintest demand that lights it. Full demand is fully opaque.")]
        [SerializeField, Range(0f, 1f)] private float faintestOpacity = 0.35f;

        [Tooltip("Largest main exhaust length, as a multiple of its full length, that forward thrust above full grows it to.")]
        [SerializeField, Min(1f)] private float largestExhaust = 2f;

        private Func<AppliedThrust> thrust;
        private Func<Posture> readPosture;
        private Vector3[] push;
        private float[] yawLever;
        private float[] rollLever;
        private float[] litUntil;
        private float[] litStrength;
        private float[] envelope;
        private bool[] lit;
        private bool[] rolls;
        private Vector3[] outward;
        private float[] skin;
        private Transform[] cards;
        private MeshRenderer[] jets;
        private int[] drawing;
        private MaterialPropertyBlock block;
        // Its own generator, so drawing jets never shifts gameplay's shared Random state.
        private System.Random random;
        private float stepClock;
        private Vector4 jetColour;
        private EngineFlame[] mainFlames;

        public int RcsCount => rcsSockets.Length;
        public Transform RcsSocket(int index) => rcsSockets[index];
        public bool IsRcsLit(int index) => lit != null && lit[index];

        private void Awake()
        {
            if (!authoredFlame)
                throw new InvalidOperationException($"ThrusterVisuals on '{name}' needs its authored flame.");
            if (!rcsFeel)
                throw new InvalidOperationException($"ThrusterVisuals on '{name}' needs its RCS jet feel profile.");
            if (!rcsFeel.Material)
                throw new InvalidOperationException($"ThrusterVisuals on '{name}' needs the RCS jet feel's material.");

            // A hull with one nozzle leaves the other exhaust inactive.
            mainFlames = GetComponentsInChildren<EngineFlame>();
            var colour = EngineFlame.ColourOf(authoredFlame);
            foreach (var flame in mainFlames)
                flame.Colour = colour;
            jetColour = colour;

            var count = rcsSockets.Length;
            push = new Vector3[count];
            yawLever = new float[count];
            rollLever = new float[count];
            litUntil = new float[count];
            litStrength = new float[count];
            envelope = new float[count];
            lit = new bool[count];
            rolls = new bool[count];
            outward = new Vector3[count];
            skin = new float[count];
            cards = new Transform[count];
            jets = new MeshRenderer[count];
            drawing = new int[count];
            block = new MaterialPropertyBlock();
            random = new System.Random(GetInstanceID());
            if (!card) card = CreateCard();

            for (var i = 0; i < count; i++)
            {
                var socket = rcsSockets[i];
                if (!socket)
                    throw new InvalidOperationException($"ThrusterVisuals on '{name}' has an empty RCS socket at {i}.");
                var jet = new GameObject("RcsJet") { layer = socket.gameObject.layer };
                jet.AddComponent<MeshFilter>().sharedMesh = card;
                jets[i] = jet.AddComponent<MeshRenderer>();
                jets[i].sharedMaterial = rcsFeel.Material;
                jets[i].shadowCastingMode = ShadowCastingMode.Off;
                jets[i].receiveShadows = false;
                jets[i].enabled = false;
                cards[i] = jet.transform;
                cards[i].SetParent(socket, false);
                drawing[i] = random.Next(rcsFeel.Frames);
                Paint(i, faintestOpacity);
            }
        }

        public void Bind(in ShipView view)
        {
            thrust = view.Thrust;
            readPosture = view.Posture;
            if (!view.Root) return;

            for (var i = 0; i < rcsSockets.Length; i++)
            {
                var socket = rcsSockets[i];
                var p = view.Root.InverseTransformPoint(socket.position);
                var u = view.Root.InverseTransformDirection(socket.up).normalized;
                var torque = Vector3.Cross(p, u) / Mathf.Max(p.magnitude, 1e-4f);
                push[i] = u;
                yawLever[i] = torque.z;
                rollLever[i] = torque.y;
                // A roll jet fires across the play plane, and leans away from the centreline.
                rolls[i] = Mathf.Abs(u.z) > 0.7f;
                var away = socket.InverseTransformDirection(view.Root.TransformDirection(new Vector3(Mathf.Sign(p.x), 0f, 0f)));
                away.y = 0f;
                outward[i] = away.normalized;
                skin[i] = rolls[i] && view.Body ? SkinDepth(socket.position, -socket.up, view.Body) : 0f;
            }
        }

        public void Wear(in ShipLivery livery)
        {
            if (!livery.Flame) return;
            var colour = EngineFlame.ColourOf(livery.Flame);
            for (var i = 0; i < mainFlames.Length; i++)
                mainFlames[i].Colour = colour;
            jetColour = colour;
            for (var i = 0; i < jets.Length; i++)
                Paint(i, Opacity(i));
        }

        private void Update()
        {
            if (thrust == null) return;

            var applied = thrust();
            var thrusting = applied.Force.y > 0.05f;
            var size = Mathf.Clamp(applied.Force.y, 1f, largestExhaust);
            var posture = readPosture?.Invoke() ?? Posture.Steady;
            for (var i = 0; i < mainFlames.Length; i++)
                mainFlames[i].Tick(thrusting, size, Time.deltaTime, posture);

            StepDrawings(Time.deltaTime);
            for (var i = 0; i < rcsSockets.Length; i++)
            {
                var demand = push[i].x * applied.Force.x + push[i].y * applied.Force.y
                    + yawLever[i] * applied.Yaw + rollLever[i] * applied.Roll;
                if (demand > fireThreshold)
                {
                    litUntil[i] = Time.time + minOnTime;
                    litStrength[i] = Mathf.Clamp01((demand - fireThreshold) / (1f - fireThreshold));
                }

                var active = Time.time < litUntil[i];
                lit[i] = active;
                var seconds = active ? rcsFeel.IgniteTime : rcsFeel.CutoffTime;
                envelope[i] = seconds <= 0f ? (active ? 1f : 0f)
                    : Mathf.MoveTowards(envelope[i], active ? 1f : 0f, Time.deltaTime / seconds);
                jets[i].enabled = envelope[i] > 0f;
                if (!jets[i].enabled) continue;

                var share = Mathf.Lerp(faintestSize, 1f, litStrength[i]) * envelope[i];
                var drawingLength = rcsFeel.FrameLength;
                var width = drawingLength * Mathf.Sqrt(share) * (rolls[i] ? rcsFeel.RollWidthScale : 1f);
                cards[i].localScale = new Vector3(width, drawingLength * share, width);
                cards[i].localRotation = rolls[i] ? Lean(outward[i], rcsFeel.RollTilt) : Quaternion.identity;
                if (rolls[i]) cards[i].position = rcsSockets[i].position - cards[i].up * skin[i];
                Paint(i, Opacity(i));
            }
        }

        private float Opacity(int jet) => Mathf.Lerp(faintestOpacity, 1f, litStrength[jet]);

        private void StepDrawings(float deltaTime)
        {
            var step = 1f / rcsFeel.FramesPerSecond;
            stepClock += deltaTime;
            while (stepClock >= step)
            {
                stepClock -= step;
                for (var i = 0; i < drawing.Length; i++)
                    drawing[i] = rcsFeel.RandomOrder ? random.Next(rcsFeel.Frames) : (drawing[i] + 1) % rcsFeel.Frames;
            }
        }

        private void Paint(int jet, float opacity)
        {
            rcsFeel.Write(block);
            block.SetFloat(FrameId, drawing[jet]);
            block.SetVector(BaseId, jetColour);
            block.SetFloat(OpacityId, opacity);
            jets[jet].SetPropertyBlock(block);
        }

        private static readonly RaycastHit[] SkinHits = new RaycastHit[16];

        // A roll socket sits inside the hull; its jet starts where its axis leaves the hull's hitbox.
        private static float SkinDepth(Vector3 socket, Vector3 axis, Rigidbody body)
        {
            var depth = 0f;
            var count = Physics.RaycastNonAlloc(socket + axis * SkinProbe, -axis, SkinHits, SkinProbe,
                1 << LayerIds.Ship, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (SkinHits[i].rigidbody == body && SkinHits[i].collider.GetType() == typeof(MeshCollider))
                    depth = Mathf.Max(depth, SkinProbe - SkinHits[i].distance);
            return depth;
        }

        // The jet runs down the card's −Y; a roll jet tips that toward its outward side.
        private static Quaternion Lean(Vector3 outwardLocal, float degrees)
        {
            var radians = degrees * Mathf.Deg2Rad;
            var axis = Vector3.down * Mathf.Cos(radians) + outwardLocal * Mathf.Sin(radians);
            return Quaternion.FromToRotation(Vector3.down, axis);
        }

        private static Mesh CreateCard()
        {
            var mesh = new Mesh { name = "RCS jet card" };
            mesh.vertices = new Vector3[4];
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            // The shader places the card; these bounds hold it at any camera angle.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 6f);
            mesh.hideFlags = HideFlags.HideAndDontSave;
            return mesh;
        }
    }
}
