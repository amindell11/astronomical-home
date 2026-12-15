using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cameras;
using Cameras.Shake;
using Combat.Targeting;
using Damage;
using Movement;
using NUnit.Framework;
using Ships.Command;
using Ships.Damage;
using Ships.Loadout;
using Ships.Registry;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Substrate;

namespace Tests.PlayMode.Cameras
{

[Category("Camera")]
public class CameraFollowPlayModeTests : PlayModeWorldFixture
{
    private ObserverCam cam;
    private FlightCameraProfile feel;
    private CameraShakeProfile shakeProfile;
    private List<GameObject> enemies;
    private GameObject subject;
    private SimulationMode simulationMode;
    private bool previousManual;
    private float previousShakeScale;

    private const float StepSec = 0.02f;
    private const float SettleSec = 6f;
    private const float FollowThreshold = 0.1f;
    private const float SizeTolerance = 0.05f;
    private const float LeadSpeed = 10f;
    private const float JumpFlightSec = 0.5f;
    private const float WhipWindowSec = 0.1f;
    private const string FlightCameraPath = "Assets/Settings/Cameras/FlightCamera.asset";
    private const string PlayerOfferPath = "Assets/Settings/Ships/PlayerLoadout.asset";

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        previousManual = CameraSettings.ManualCamera;
        previousShakeScale = CameraSettings.ShakeScale;
        CameraSettings.ManualCamera = false;
        CameraSettings.ShakeScale = 1f;
        simulationMode = Physics.simulationMode;

        cam = TestAssets.NewObserverCam();
        // The cursor comes from SetCursor alone; the editor's live mouse would move the lead.
        cam.GetComponent<ObserverCamInputHandler>().enabled = false;
        cam.transform.position = Vector3.zero;
        feel = TestAssets.Load<FlightCameraProfile>(FlightCameraPath);
        subject = new GameObject("Subject");
        enemies = new List<GameObject>();
    }

    [TearDown]
    public override void TearDown()
    {
        if (shakeProfile)
            UnityEngine.Object.DestroyImmediate(shakeProfile);
        DestroyTestObject(cam);
        DestroyTestObject(subject);
        foreach (var enemy in enemies)
            DestroyTestObject(enemy);
        Physics.simulationMode = simulationMode;
        CameraSettings.ManualCamera = previousManual;
        CameraSettings.ShakeScale = previousShakeScale;
        base.TearDown();
    }

    [Test]
    [Category("Smoke")]
    public void Single_Subject_FollowsSubject()
    {
        cam.SetSubject(subject.transform);
        subject.transform.position = GamePlane.Forward * 2;

        Settle();
        AssertCentersOn(subject.transform.position);
    }

    [Test]
    public void Subject_Goes_Inactive_Camera_DoesNotFollow()
    {
        cam.SetSubject(subject.transform);
        var start = cam.transform.position;
        subject.SetActive(false);
        subject.transform.position = GamePlane.Forward * 10;

        Settle();
        AssertCentersOn(start);
    }

    [Test]
    public void Locked_CentersAheadAlongTheVelocity_FurtherInABoost_AndBackOnTheSubjectWhenItStops()
    {
        Assume.That(feel.overspeedLead, Is.GreaterThan(0f), "this tuning turns the overspeed lead off");
        var boost = feel.referenceHullSpeed * (1f + feel.overspeedRange);
        Assume.That(boost * feel.leadSeconds, Is.GreaterThan(feel.maxLead + FollowThreshold), "this tuning never reaches the usual cap");
        var body = GiveSubjectVelocity(GamePlane.Right * LeadSpeed);
        cam.SetSubject(subject.transform, body, newHull: new HullStub(feel.referenceHullSpeed));
        Settle();
        AssertCentersOn(GamePlane.Right * Mathf.Min(LeadSpeed * feel.leadSeconds, feel.maxLead));

        body.linearVelocity = GamePlane.Right * boost;
        Settle();
        Assert.That(CameraCenter.magnitude, Is.GreaterThan(feel.maxLead + FollowThreshold), "a boost led no further than the usual cap");

        body.linearVelocity = Vector3.zero;
        Settle();
        AssertCentersOn(Vector3.zero);
    }

    [Test]
    public void ResumeFollow_EasesTheLeadInInsteadOfWhippingToIt()
    {
        cam.SetSubject(subject.transform);
        cam.SetCursor(cam.Cam.ViewportToScreenPoint(new Vector3(1f, .5f)));

        for (var t = 0f; t < JumpFlightSec; t += StepSec)
        {
            cam.Step(StepSec);
            cam.transform.position -= GamePlane.PlaneDirToWorld(CameraCenter);
        }
        cam.ResumeFollow();
        StepFor(WhipWindowSec);

        Assert.That(CameraCenter.magnitude, Is.LessThan(.25f * feel.cursorLead),
            "the camera whipped toward the lead it built while the jump flight held it");
        Settle();
        AssertCentersOn(GamePlane.Right * feel.cursorLead);
    }

    [TestCase(0f)]
    [TestCase(1f)]
    public void EveryOfferedHull_StaysOnScreen_AtTopSpeedInABoostAndStopping_WithTheCursorAtTheEdge(float cursorHeight)
    {
        var offered = TestAssets.Load<ItemSubset>(PlayerOfferPath).ships;
        Assert.That(offered.Length, Is.GreaterThan(0));
        var body = GiveSubjectVelocity(Vector3.zero);
        cam.SetCursor(cam.Cam.ViewportToScreenPoint(new Vector3(.5f, cursorHeight)));
        foreach (var ship in offered)
        {
            var topSpeed = ship.ResolveStats().maxSpeed;
            cam.SetSubject(subject.transform, body, newHull: new HullStub(topSpeed));
            Settle();
            foreach (var speed in new[] { topSpeed, topSpeed * (1f + feel.overspeedRange), 0f })
            {
                // The view is widest side to side, so flying up the screen is the tight case.
                body.linearVelocity = GamePlane.Forward * speed;
                for (var t = 0f; t < SettleSec; t += StepSec)
                {
                    subject.transform.position += body.linearVelocity * StepSec;
                    cam.Step(StepSec);
                    AssertInView(subject.transform, $"{ship.name} left the view at {speed} u/s");
                }
            }
        }
    }

    [Test]
    public void Locked_CursorAtScreenEdge_WidensAMovingShip_AndLeavesAParkedShip()
    {
        Assume.That(feel.cursorZoomOut, Is.GreaterThan(SizeTolerance), "this tuning turns the cursor zoom off");
        var body = GiveSubjectVelocity(Vector3.zero);
        cam.SetSubject(subject.transform, body, newHull: new HullStub(feel.referenceHullSpeed));
        var parked = ZoomWithCursorAt(.5f);
        Assert.That(ZoomWithCursorAt(1f), Is.EqualTo(parked).Within(SizeTolerance), "a parked ship widened when the cursor moved to the screen edge");

        body.linearVelocity = GamePlane.Right * feel.referenceHullSpeed;
        var centered = ZoomWithCursorAt(.5f);
        Assume.That(centered, Is.LessThan(feel.maxZoomOut - SizeTolerance), "this tuning leaves the cursor no room to widen");
        Assert.That(ZoomWithCursorAt(1f), Is.GreaterThan(centered + SizeTolerance), "the cursor at the screen edge showed a moving ship no more room");

        float ZoomWithCursorAt(float across)
        {
            cam.SetCursor(cam.Cam.ViewportToScreenPoint(new Vector3(across, .5f)));
            Settle();
            return Zoom;
        }
    }

    [Test]
    public void Locked_ZoomWidensWithSpeed()
    {
        Assume.That(feel.zoomPerSpeed, Is.GreaterThan(0f), "this tuning turns the speed zoom off");
        var speed = feel.maxWiden / feel.zoomPerSpeed / 2f;
        cam.SetSubject(subject.transform, GiveSubjectVelocity(GamePlane.Right * speed));

        Settle();
        AssertZoom(feel.zoom + feel.zoomPerSpeed * speed);
    }

    [Test]
    public void Locked_ZoomWidensForAFasterHull_AndPastTheUsualLimitInABoost()
    {
        Assume.That(feel.zoomPerHullSpeed, Is.GreaterThan(0f), "this tuning turns the hull-speed zoom off");
        Assume.That(feel.overspeedZoomOut, Is.GreaterThan(0f), "this tuning turns the overspeed headroom off");
        var fast = 2f * feel.referenceHullSpeed;
        var body = GiveSubjectVelocity(Vector3.zero);
        cam.SetSubject(subject.transform, body, newHull: new HullStub(feel.referenceHullSpeed));
        Settle();
        AssertZoom(feel.zoom);

        cam.SetSubject(subject.transform, body, newHull: new HullStub(fast));
        Settle();
        Assert.That(Zoom, Is.GreaterThan(feel.zoom + SizeTolerance), "a faster hull got the same view");

        body.linearVelocity = GamePlane.Right * fast;
        Settle();
        Assert.That(Zoom, Is.LessThan(feel.maxZoomOut + SizeTolerance), "a hull at its own top speed passed the usual limit");

        cam.SetSubject(subject.transform, body, newHull: new HullStub(feel.referenceHullSpeed));
        Settle();
        Assert.That(Zoom, Is.GreaterThan(feel.maxZoomOut + SizeTolerance), "a boost gave no wider view");
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Locked_LiveKitEnding_ComesBackWithinTheReturnTime(bool stillFast)
    {
        var stub = LiveKitHull();
        var speed = stillFast ? stub.MaxSpeed * (1f + feel.overspeedRange) : 0f;
        cam.SetSubject(subject.transform, GiveSubjectVelocity(GamePlane.Right * speed), newHull: stub);
        Settle();
        AssertZoom(LiveKitWidth);

        stub.LiveCap = 0f;
        StepFor(4f * feel.kitReturnTime);

        var target = Mathf.Min(Mathf.Clamp(cam.SpeedZoom, cam.BaseZoom, cam.BaseZoom + feel.maxWiden),
            feel.maxZoomOut);
        Assume.That(LiveKitWidth - target, Is.GreaterThan(1f),
            "this tuning never separates the live width from the return");
        Assert.AreEqual(target, Zoom, 0.25f);
    }

    [Test]
    public void Locked_LiveKitPop_OvershootsThenSettles()
    {
        var live = LiveKitHull();
        var stub = new HullStub(live.MaxSpeed);
        cam.SetSubject(subject.transform, newHull: stub);
        Settle();
        AssertZoom(feel.zoom);

        stub.LiveCap = live.LiveCap;
        var peak = Zoom;
        for (var t = 0f; t < 3f * feel.kitPopTime; t += StepSec)
        {
            cam.Step(StepSec);
            peak = Mathf.Max(peak, Zoom);
        }

        Assert.That(peak, Is.GreaterThan(LiveKitWidth + SizeTolerance));
        Settle();
        AssertZoom(LiveKitWidth);
    }

    [Test]
    public void Locked_ZoomIgnoresAFarEnemy_AndHoldsAnEngagedOneUntilPastTheMargin()
    {
        var inside = 0.95f * feel.fightRadius;
        var band = feel.fightRadius + feel.releaseMargin / 2f;
        Assume.That(inside, Is.GreaterThan(feel.zoom), "this tuning shows the whole fight radius at rest");
        cam.SetSubject(subject.transform);
        var enemy = AddEnemy(OnForward(band));
        Settle();
        AssertZoom(feel.zoom, "an enemy that never came inside fightRadius widened the zoom");

        enemy.position = OnForward(inside);
        Settle();
        AssertInView(enemy, "an enemy inside fightRadius stayed off screen");

        enemy.position = OnForward(band);
        Settle();
        AssertInView(enemy, "an engaged enemy was released inside the release margin");

        enemy.position = OnForward(feel.fightRadius + 2f * feel.releaseMargin);
        Settle();
        AssertZoom(feel.zoom, "an enemy past the release margin was still framed");
    }

    [Test]
    public void Auto_ZoomNeverExceedsTheMax()
    {
        Assume.That(feel.zoomPerSpeed, Is.GreaterThan(0f), "this tuning turns the speed zoom off");
        var distance = feel.fightRadius - 0.5f;
        cam.SetSubject(subject.transform, GiveSubjectVelocity(GamePlane.Right * (feel.maxZoomOut / feel.zoomPerSpeed)));
        AddEnemy(OnForward(distance));
        AddEnemy(OnForward(-distance));

        for (var t = 0f; t < SettleSec; t += StepSec)
        {
            cam.Step(StepSec);
            Assert.That(Zoom, Is.LessThan(feel.maxZoomOut + SizeTolerance), "the zoom passed the max zoom-out");
        }
        AssertZoom(feel.maxZoomOut);
    }

    [TestCase(0f)]
    [TestCase(90f)]
    [TestCase(180f)]
    public void Locked_KeepsTheShipAndAnEngagedEnemyInView_OnAnyBearing(float bearing)
    {
        cam.SetSubject(subject.transform, GiveSubjectVelocity(GamePlane.Forward * LeadSpeed));
        var direction = Quaternion.AngleAxis(bearing, GamePlane.Normal) * GamePlane.Forward;
        var enemy = AddEnemy(direction * (0.9f * feel.fightRadius));

        Settle();
        AssertInView(subject.transform, "the player's ship is off screen");
        AssertInView(enemy, "the enemy is off screen");
    }

    [Test]
    public void Auto_FramesOnlyTheNearestFightCountEnemies()
    {
        cam.SetSubject(subject.transform);
        Transform farthest = null;
        for (var i = 0; i < feel.fightCount + 1; i++)
            farthest = AddEnemy(OnForward(feel.fightRadius * (i + 1) / (feel.fightCount + 2)));

        cam.Step(StepSec);

        Assert.That(cam.Engaged.Count, Is.EqualTo(feel.fightCount));
        // NUnit compares Transforms as child collections, so membership goes through the set.
        Assert.IsFalse(cam.Engaged.Contains(farthest), "the farthest enemy was framed past fightCount");
    }

    [Test]
    public void ManualCamera_IgnoresANearbyEnemy()
    {
        CameraSettings.ManualCamera = true;
        cam.SetSubject(subject.transform);
        AddEnemy(OnForward(feel.fightRadius / 2f));

        Settle();
        AssertZoom(feel.zoom);
        AssertCentersOn(subject.transform.position);
        Assert.That(cam.Engaged, Is.Empty);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Hit_ShakesTheView_WithoutMovingTheTransform(bool fatal)
    {
        Assume.That(fatal ? feel.deathTrauma : feel.traumaPerHit, Is.GreaterThan(.05f), "this tuning turns the shake off");
        Assume.That(feel.maxShakeOffset + feel.maxShakeRoll, Is.GreaterThan(0f), "this tuning turns the shake amplitude off");
        var damage = new DamageEventsStub();
        cam.SetSubject(subject.transform, newDamage: damage);
        Settle();
        var held = cam.transform.position;

        if (fatal) damage.Die();
        else damage.Hit(100f);
        cam.Step(StepSec);

        Assert.That(cam.Trauma, Is.GreaterThan(0f));
        Assert.That(ViewShake, Is.GreaterThan(1e-4f));
        Assert.That(Vector3.Distance(cam.transform.position, held), Is.LessThan(1e-3f), "the shake moved the transform");
    }

    [Test]
    public void ShakeScaleZero_RaisesTrauma_AndLeavesTheViewUnshaken()
    {
        Assume.That(feel.traumaPerHit, Is.GreaterThan(0f), "this tuning turns hit shake off");
        CameraSettings.ShakeScale = 0f;
        var damage = new DamageEventsStub();
        cam.SetSubject(subject.transform, newDamage: damage);
        damage.Hit(100f);
        cam.Step(StepSec);
        Assert.That(cam.Trauma, Is.GreaterThan(0f));
        Assert.That(ViewShake, Is.LessThanOrEqualTo(1e-4f));
    }

    [Test]
    public void Disabling_ClearsEveryShakeFromTheView_AndStopsHearingBlasts()
    {
        var damage = new DamageEventsStub();
        var channel = Listen(damage);
        damage.Hit(100f);
        channel.Raise(shakeProfile, shakeProfile, Vector2.up);
        cam.Step(StepSec);
        Assert.That(ViewShake, Is.GreaterThan(1e-4f));

        cam.enabled = false;
        ShakeListener.Hear(subject.transform.position, shakeProfile);

        Assert.That(ViewShake, Is.LessThanOrEqualTo(1e-4f));
        Assert.That(cam.Trauma, Is.EqualTo(0f), "a re-enabled camera would resume a stale shake");
        Assert.That(cam.ShakeLayerCount, Is.EqualTo(0), "a re-enabled camera would resume a stale layer");
    }

    [Test]
    public void Trauma_DrainsToZero_AndTheViewSteadies()
    {
        Assume.That(feel.traumaDecay, Is.GreaterThan(0f), "this tuning turns the shake drain off");
        var damage = new DamageEventsStub();
        cam.SetSubject(subject.transform, newDamage: damage);
        damage.Hit(100f);
        StepFor(1f / feel.traumaDecay + .2f);
        Assert.That(cam.Trauma, Is.EqualTo(0f));
        Assert.That(ViewShake, Is.LessThanOrEqualTo(1e-4f));
    }

    [Test]
    public void Rebinding_IgnoresHitsOnThePreviousSource()
    {
        var first = new DamageEventsStub();
        var second = new DamageEventsStub();
        cam.SetSubject(subject.transform, newDamage: first);
        cam.SetSubject(subject.transform, newDamage: second);
        first.Hit(100f);
        Assert.That(cam.Trauma, Is.EqualTo(0f));
    }

    [UnityTest, Category("RequiresGraphics")]
    public IEnumerator VisibleSubjectImpact_HoldsTheWorldAndReturnsToTheLiveFrame()
    {
        var channel = Listen();
        var camera = cam.Cam;
        var target = RenderTexture.GetTemporary(64, 64, 24);
        var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.cullingMask = 0;
            camera.clearFlags = CameraClearFlags.SolidColor;
            var visible = camera.ViewportToWorldPoint(new Vector3(.5f, .5f, 10f));
            new ShakeChannel().RaiseImpact(visible);
            channel.RaiseImpact(camera.ViewportToWorldPoint(new Vector3(2f, .5f, 10f)));
            Assert.That(DrawRedMinusGreen(Color.red), Is.GreaterThan(16));
            Assert.That(DrawRedMinusGreen(Color.green), Is.LessThan(-16));

            var scale = Time.timeScale;
            var step = Time.fixedDeltaTime;
            var fixedTime = Time.fixedTimeAsDouble;
            channel.RaiseImpact(visible);
            Assert.That(DrawRedMinusGreen(Color.red), Is.GreaterThan(16));
            Assert.That(DrawRedMinusGreen(Color.green), Is.GreaterThan(16), "the contact frame is still on screen");
            Assert.That(Time.timeScale, Is.EqualTo(scale));
            Assert.That(Time.fixedDeltaTime, Is.EqualTo(step));

            yield return new WaitForFixedUpdate();
            yield return new WaitForSecondsRealtime(.06f);
            Assert.That(Time.fixedTimeAsDouble, Is.GreaterThan(fixedTime));
            Assert.That(DrawRedMinusGreen(Color.green), Is.LessThan(-16), "the world is live again");
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(pixel);
        }

        int DrawRedMinusGreen(Color background)
        {
            camera.backgroundColor = background;
            camera.Render();
            RenderTexture.active = target;
            pixel.ReadPixels(new Rect(32, 32, 1, 1), 0, 0);
            pixel.Apply();
            var color = pixel.GetPixels32()[0];
            return color.r - color.g;
        }
    }

    [Test]
    public void StoppedClock_KeepsHeldLayers_OffTheView()
    {
        var channel = Listen();
        shakeProfile.sustainAt = .5f;
        channel.Raise(shakeProfile, shakeProfile, Vector2.up);
        var scale = Time.timeScale;
        Time.timeScale = 0f;
        try
        {
            cam.Step(StepSec);
            Assert.AreEqual(1, cam.ShakeLayerCount);
            Assert.That(ViewShake, Is.LessThanOrEqualTo(1e-4f));
        }
        finally
        {
            Time.timeScale = scale;
        }
        cam.Step(StepSec);
        Assert.That(ViewShake, Is.GreaterThan(1e-4f));
    }

    private ShakeChannel Listen(IDamageEvents damage = null)
    {
        shakeProfile = ScriptableObject.CreateInstance<CameraShakeProfile>();
        shakeProfile.envelope = AnimationCurve.Constant(0f, 1f, 1f);
        shakeProfile.jitter = 0f;
        shakeProfile.roll = 0f;
        shakeProfile.kick = .1f;
        var channel = new ShakeChannel();
        cam.SetSubject(subject.transform, newDamage: damage, newShake: channel);
        return channel;
    }

    private float LiveKitWidth => Mathf.Min(
        feel.zoom + feel.maxWiden + feel.overspeedZoomOut,
        feel.maxZoomOut + feel.overspeedZoomOut);

    private HullStub LiveKitHull()
    {
        Assume.That(feel.overspeedZoomOut, Is.GreaterThan(0f), "this tuning turns the overspeed headroom off");
        var hullSpeed = feel.referenceHullSpeed;
        return new HullStub(hullSpeed, hullSpeed * 1.5f);
    }

    // Script mode keeps the body's velocity without moving it, so follow smoothing adds no lag.
    private Rigidbody GiveSubjectVelocity(Vector3 velocity)
    {
        Physics.simulationMode = SimulationMode.Script;
        var body = subject.AddComponent<Rigidbody>();
        body.useGravity = false;
        body.linearVelocity = velocity;
        return body;
    }

    private Vector3 OnForward(float distance) => subject.transform.position + GamePlane.Forward * distance;

    private Transform AddEnemy(Vector3 position)
    {
        var enemy = new GameObject("Enemy");
        enemy.transform.position = position;
        enemies.Add(enemy);
        cam.AddSecondarySubject(enemy.transform);
        return enemy.transform;
    }

    private void Settle() => StepFor(SettleSec);

    private void StepFor(float seconds)
    {
        for (var t = 0f; t < seconds; t += StepSec)
            cam.Step(StepSec);
    }

    private Vector2 CameraCenter => GamePlane.WorldPointToPlane(cam.transform.position);

    private float Zoom => cam.Cam.orthographicSize;

    private void AssertCentersOn(Vector3 world) =>
        Assert.That(Vector2.Distance(CameraCenter, GamePlane.WorldPointToPlane(world)), Is.LessThan(FollowThreshold));

    private void AssertZoom(float size, string failureMessage = null) =>
        Assert.AreEqual(size, Zoom, SizeTolerance, failureMessage);

    private void AssertInView(Transform target, string failureMessage) =>
        Assert.IsTrue(CameraUtils.InView(cam.Cam, target.position), failureMessage);

    private float ViewShake => ViewDelta(cam.Cam.worldToCameraMatrix, UnshakenView());

    private Matrix4x4 UnshakenView() =>
        Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * cam.transform.worldToLocalMatrix;

    private static float ViewDelta(Matrix4x4 actual, Matrix4x4 expected)
    {
        var delta = 0f;
        for (var row = 0; row < 4; row++)
            for (var column = 0; column < 4; column++)
                delta = Mathf.Max(delta, Mathf.Abs(actual[row, column] - expected[row, column]));
        return delta;
    }

    private sealed class DamageEventsStub : IDamageEvents
    {
        public event Action<AppliedDamage> OnDamaged;
        public event Action<ShipId, DamageInfo> OnDeath;
        public Resource Health { get; } = new(100f);
        public RegenResource Shield { get; } = new(100f, 0f, 999f);

        public void Hit(float hull) => OnDamaged?.Invoke(new AppliedDamage(default, 0f, hull));

        public void Die() => OnDeath?.Invoke(default, default);
    }

    private sealed class HullStub : IShipStatus
    {
        private readonly float maxSpeed;

        public HullStub(float maxSpeed, float liveCap = 0f)
        {
            this.maxSpeed = maxSpeed;
            LiveCap = liveCap;
        }

        public float LiveCap { get; set; }

        public ShipId Id => default;
        public Transform Transform => null;
        public Kinematics Kinematics => default;
        public Dynamics Dynamics => LiveCap <= 0f
            ? default
            : new Dynamics(
                mass: 1f, forwardAcc: 0f, reverseAcc: 0f, maxStrafeAcc: 0f, minStrafeAcc: 0f,
                maxSpeed: LiveCap, maxYawRate: 1f, yawTorque: 1f, angularDrag: 0f, linearDrag: 0f);
        public float HealthPct => default;
        public float ShieldPct => default;
        public bool BoostAvailable => default;
        public float BoostCooldownRemaining => default;
        public float BoostCooldownPct => default;
        public float MaxSpeed => maxSpeed;
        public float MaxYawRate => default;
        public IReadOnlyList<ITrackingMissile> TrackingMissiles => null;
    }
}

} // namespace Tests.PlayMode.Cameras
