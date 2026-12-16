using System;
using Asteroids;
using Asteroids.Fragnetics;
using Asteroids.Spawning;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Ships;
using Ships.Loadout;
using Substrate.Sectors.Factions;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    [CreateAssetMenu(fileName = "HangarRangeLook", menuName = "Astronomical/UI/Hangar range look")]
    public sealed class RangeLook : ScriptableObject
    {
        [SerializeField]
        [Tooltip("Ink of shots and engine jets. Design colour, about (.84, .92, 1).")]
        private Color ink = new(.84f, .92f, 1f, 1f);

        [SerializeField]
        [Tooltip("Colour of the player's ship and active readout cells. Design colour, about (.62, .80, 1).")]
        private Color blue = new(.62f, .80f, 1f, 1f);

        [SerializeField]
        [Tooltip("Colour of transitional readout cells. Design colour, about (.45, .58, .68).")]
        private Color leader = new(.45f, .58f, .68f, 1f);

        [SerializeField]
        [Tooltip("Red of the caution triangle and a locked heat bar. Design colour, about (1, .42, .32).")]
        private Color caution = new(1f, .42f, .32f, 1f);

        [SerializeField]
        [Tooltip("Red of an enemy ship. Design colour, (226, 50, 76).")]
        private Color enemy = new(226f / 255f, 50f / 255f, 76f / 255f, 1f);

        [SerializeField]
        [Tooltip("Colour of an empty readout cell. Design colour, (66, 79, 95).")]
        private Color unlit = new(66f / 255f, 79f / 255f, 95f / 255f, 1f);

        [SerializeField]
        [Tooltip("Stroke width of ring and hit effects, in design pixels (1 to 4). Raising it makes these marks heavier.")]
        private float frameWeight = 2f;

        [SerializeField]
        [Tooltip("Width a shaped shot is built from, in design pixels. 1.5 to 9. Raising it makes bolts thicker.")]
        private float inkWeight = 3.5f;

        [SerializeField]
        [Tooltip("Length of the player's ship icon, in design pixels. 24 to 96. Raising it draws the ship larger than true scale.")]
        private float shipLength = 36f;

        [SerializeField]
        [Tooltip("Length of an enemy ship icon, in design pixels. 16 to 80. Raising it draws enemies larger.")]
        private float enemyLength = 27f;

        [SerializeField]
        [Tooltip("Length of a friendly ship icon, in design pixels. 12 to 56. Raising it draws friends larger.")]
        private float friendLength = 22f;

        [SerializeField]
        [Tooltip("Engine jet size, in design pixels. 0 to 20. A jet runs about twice this. Zero draws the ship with its engines out.")]
        private float plume = 9f;

        [SerializeField]
        [Tooltip("Gap between the hull and its engine jet, in design pixels. 0 to 12. Raising it sets the jet further behind the tail.")]
        private float jetGap = 4f;

        [SerializeField]
        [Tooltip("Distance between the left and right guns, in game units. 0.6 to 4. Raising it spreads a pair of bolts further apart than the hull.")]
        private float gunSpread = 1.6f;

        [SerializeField]
        [Tooltip("How far a hit ship's white outline sits outside the hull, in design pixels. 2 to 10. Raising it grows the outline.")]
        private float hitHalo = 5f;

        [SerializeField]
        [Tooltip("Seconds a hit ship keeps its white outline. 0.2 to 2. Raising it holds the outline longer.")]
        private float hitHold = .9f;

        [SerializeField]
        [Tooltip("Seconds a blast ring holds at full size. 0 to 1.5. Raising it keeps the ring up longer before it goes.")]
        private float blastHold = .4f;

        [SerializeField]
        [Tooltip("How far an enemy holding station drifts up and down, in design pixels. 0 to 14. Zero holds it still.")]
        private float idleSway = 5f;

        [SerializeField]
        [Tooltip("How far an enemy banks into its drift, in degrees. 0 to 30. Raising it leans the ship further.")]
        private float idleYaw = 10f;

        [SerializeField]
        [Tooltip("Design-pixel x of the muzzle, which is zero on the range scale. Raising it moves the whole range lane right.")]
        private float laneX0 = 78f;

        [SerializeField]
        [Tooltip("Design pixels kept clear at the right of the range lane. Raising it shortens the range lane and lowers pixels per unit.")]
        private float rightMargin = 18f;

        [SerializeField]
        [Tooltip("Design-pixel y of the firing line, from the top of the glass. Raising it moves the demo downward.")]
        private float laneY = 136f;

        [SerializeField]
        [Tooltip("Design-pixel y of the bottom of the range mask; the 49-pixel readout row sits directly under it, and the range brackets close around that row. About 380 to 435, so the readouts end above the slot tabs at 484. Raising it reveals more of the demo below the firing line and moves the readouts down.")]
        private float floorY = 232f;

        [SerializeField]
        [Tooltip("Design-pixel y of the top of the range brackets, under the weapon description; the lane mask starts 8 below it. About 180 to 250; the description ends at 178. Raising it crops more of the picture from the top.")]
        private float laneTop = 42f;

        [SerializeField]
        [Tooltip("Design-pixel margin of the readout cells from the glass's right edge and of the caution triangle from its left edge. 8 to 80; 60 keeps them inside the range brackets. Raising it pulls both further in.")]
        private float pad = 22f;

        [SerializeField]
        [Tooltip("Length of a single-gun bolt, in game units. 0.4 to 8. Raising it stretches each mark.")]
        private float boltLengthSingle = 2.8f;

        [SerializeField]
        [Tooltip("Length of a volley bolt, in game units. 0.4 to 8. Raising it stretches each mark of a paired shot.")]
        private float boltLengthVolley = 2.2f;

        [SerializeField]
        [Tooltip("Length of an alternating bolt, in game units. 0.4 to 8. Raising it stretches each mark.")]
        private float boltLengthAlternating = 1.5f;

        [SerializeField]
        [Tooltip("How many times faster dead time runs for a single gun, once the range lane is clear. 1 to 16. Raising it shortens the wait after the last bolt.")]
        private float deadCompressSingle = 2f;

        [SerializeField]
        [Tooltip("How many times faster dead time runs for a volley, once the range lane is clear. 1 to 16. Raising it shortens the wait after the last pair.")]
        private float deadCompressVolley = 2f;

        [SerializeField]
        [Tooltip("How many times faster dead time runs for alternating guns, once the range lane is clear. 1 to 16. Raising it shortens the reload wait.")]
        private float deadCompressAlternating = 1f;

        [SerializeField]
        [Tooltip("Faction whose ships the range stages as enemies: its minion in most pictures, its rival as the heavy cannon's target. Hull, mass, drag and shield come from those ships. Another faction stages different ships.")]
        private Faction stagingFaction;

        [SerializeField]
        [Tooltip("Rock the railgun breaks. Its health per unit of volume is how the staged health maps onto a real rock. Another prefab changes that ratio.")]
        private AsteroidDamage rockDamage;

        [SerializeField]
        [Tooltip("Spawn settings of the staged rock. Density, with the rock's volume, is the mass its pieces share. A denser setting makes heavier pieces.")]
        private AsteroidSpawnSettings rockSpawn;

        [SerializeField]
        [Tooltip("How a broken rock splits: how many pieces, what share of the mass they keep, and how fast they drift. Editing it changes the break on the glass.")]
        private AsteroidFragSettings rockFrag;

        [SerializeField]
        [Tooltip("Engine the ion-mine picture uses for the chase. Both ships fly at its top speed, in units per second, and a stalled pursuer coasts under its drag. Another engine changes how fast the lane scrolls and how far the stall carries the pursuer.")]
        private EngineModule chaseEngine;

        [SerializeField]
        [Tooltip("Gun the pursuing ship fires in the ion-mine picture. Its fire rate, bolt speed and reach are the bolts on the lane. Another gun changes that fire.")]
        private Lasers pursuerGun;

        [SerializeField]
        [Tooltip("Stroke width of the railgun beam, in design pixels. 2 to 16. Raising it draws a heavier beam.")]
        private float beamWidth = 7f;

        [SerializeField]
        [Tooltip("How far ahead the nearer enemy sits, in game units. 6 to 58. Raising it moves that ship down the range lane.")]
        private float targetNear = 24f;

        [SerializeField]
        [Tooltip("How far ahead the farther enemy sits, in game units. 6 to 58. Raising it moves that ship down the range lane.")]
        private float targetFar = 44f;

        [SerializeField]
        [Tooltip("How far ahead the rock sits, in game units. 4 to 40. Raising it moves the rock down the range lane, so the beam meets it later.")]
        private float rockAt = 12f;

        [SerializeField]
        [Tooltip("Health of the staged rock. 1 to 152. Raising it soaks more of the beam; at the beam's damage or above, the rock lives and stops the beam.")]
        private float rockHull = 24f;

        [SerializeField]
        [Tooltip("Radius of the staged rock, in design pixels. 6 to 40. Raising it draws the rock larger.")]
        private float rockSize = 26f;

        [SerializeField]
        [Tooltip("Seconds a killed ship's pieces take to fly apart and disappear. 0.2 to 1.5. Raising it keeps the break on screen longer.")]
        private float breakTime = .6f;

        [SerializeField]
        [Tooltip("How many times faster dead time runs for the railgun, once the beam and the break have played. 1 to 16. Raising it shortens the recovery wait.")]
        private float deadCompressRailgun = 1f;

        [SerializeField]
        [Tooltip("Length of a scattergun pellet, in game units. 0.4 to 8. Raising it stretches each mark.")]
        private float boltLengthScattergun = 1.3f;

        [SerializeField]
        [Tooltip("Where the scattergun target's nose starts, in game units. 3 to 17. Raising it sets the target further down the range lane.")]
        private float targetStart = 6f;

        [SerializeField]
        [Tooltip("Half-width of the scattergun target, in game units. 0.5 to 2.5. A pellet whose line passes inside it lands. Raising it lets wider pellets count.")]
        private float targetRadius = 1.15f;

        [SerializeField]
        [Tooltip("How many times faster dead time runs for the scattergun, once the range lane is clear. 1 to 16. Raising it shortens the reload wait.")]
        private float deadCompressScattergun = 1f;

        [SerializeField]
        [Tooltip("Radius of the target's shield ring, in design pixels. 16 to 48. Raising it draws a larger ring. A missile hit lights the hull and leaves this ring as it is.")]
        private float shieldRadius = 30f;

        [SerializeField]
        [Tooltip("Seconds the Cannon's ship drifts back from its kick before it returns to station, and the RECOIL caption shows. 0.1 to 1. Raising it holds the drift longer. It never ends before the gun's own thrust stall.")]
        private float recoilDrift = .35f;

        [SerializeField]
        [Tooltip("Half-width of the lock reticle when it appears, in design pixels. 30 to 60. It closes over the lock. Raising it opens the brackets wider of the target.")]
        private float reticleHalf = 44f;

        [SerializeField]
        [Tooltip("Scale of the lock reticle once the lock completes, as a fraction of its open size. 0.2 to 1. Raising it leaves the closed brackets larger.")]
        private float reticleLockedScale = .4f;

        [SerializeField]
        [Tooltip("Scale the lock reticle pops to when the lock completes, as a fraction of its open size. 0.2 to 1. Raising it makes that flash larger.")]
        private float reticleFlashScale = .48f;

        [SerializeField]
        [Tooltip("Seconds the lock reticle flashes white after the lock completes. 0 to 0.5. Raising it holds the white flash longer.")]
        private float reticleFlashTime = 2f / 15f;

        [SerializeField]
        [Tooltip("Length of each lock-bracket arm, as a fraction of the reticle's half-width. 0.1 to 0.6. Raising it lengthens the corners.")]
        private float reticleArm = 30f / 88f;

        [SerializeField]
        [Tooltip("How far ahead the missile target sits, in game units. 20 to 58. Raising it sets the target further down the range lane.")]
        private float missileTarget = 42f;

        [SerializeField]
        [Tooltip("How far the missile target weaves to either side, in game units. 0 to 8. Zero flies the dart straight. Raising it swings the target further off the line.")]
        private float missileWeave = 5f;

        [SerializeField]
        [Tooltip("The missile target's top sideways speed, in units per second. 0.5 to 15. Raising it makes the weave quicker.")]
        private float missileDrift = 8f;

        [SerializeField]
        [Tooltip("Seconds a finished missile lock holds before the launch. 0 to 1. Raising it delays the dart.")]
        private float missilePressDelay = .2f;

        [SerializeField]
        [Tooltip("How far past the blast centre the concussion target sits, in game units. 0 to 12. Raising it sets the target further down the range lane, still inside the blast.")]
        private float grenadeEnemyAhead = 6f;

        [SerializeField]
        [Tooltip("How far off the firing line the concussion target sits, in game units. -8 to 8. Raising it lifts the target off the line. The blast shoves it straight out from the centre.")]
        private float grenadeEnemySide = 2f;

        [SerializeField]
        [Tooltip("Where in the range lane the ion mine is dropped, in game units. 0 to 30. Raising it drops the mine further down the range lane.")]
        private float mineDropAt = 12f;

        [SerializeField]
        [Tooltip("How far the pursuer ends up off its line by the end of the stall, in game units. 0 to 6. Raising it carries the swerve further off the line.")]
        private float mineSwerve = 3f;

        [SerializeField]
        [Tooltip("How far the pursuer's nose turns off its line as it swerves, in degrees. 0 to 60. Raising it yaws the ship further. Stalled, it holds that heading.")]
        private float mineSwerveYaw = 24f;

        [SerializeField]
        [Tooltip("Seconds before the blast reaches the pursuer that it starts to swerve. 0 to 1. Raising it begins the turn earlier.")]
        private float mineSwerveLead = .35f;

        [SerializeField]
        [Tooltip("Seconds a ring bursts out around the mine as it leaves the tail. 0 to 0.8. Zero skips the flash. Raising it holds the flash longer.")]
        private float mineDropFlash = .3f;

        [SerializeField]
        [Tooltip("Brightness of the stalled pursuer, as a fraction of its full red. 0.15 to 1. Raising it keeps the stalled ship brighter.")]
        private float mineStallDim = .45f;

        [SerializeField]
        [Tooltip("How far behind the pursuer follows, in game units. 10 to 40. Raising it sets the chase further back, so the mine takes longer to meet it.")]
        private float minePursuerGap = 22f;

        [SerializeField]
        [Tooltip("How many times faster dead time runs for missiles, concussion charges and ion mines, once the picture has played. 1 to 16. Raising it shortens the reload wait. One is real time.")]
        private float ordnanceDeadCompress = 8f;

        public Color Ink => ink;
        public Color Blue => blue;
        public Color Leader => leader;
        public Color Caution => caution;
        public Color Enemy => enemy;
        public Color Unlit => unlit;
        public float FrameWeight => frameWeight;
        public float InkWeight => inkWeight;
        public float ShipLength => shipLength;
        public float EnemyLength => enemyLength;
        public float FriendLength => friendLength;
        public float Plume => plume;
        public float JetGap => jetGap;
        public float GunSpread => gunSpread;
        public float HitHalo => hitHalo;
        public float HitHold => hitHold;
        public float BlastHold => blastHold;
        public float IdleSway => idleSway;
        public float IdleYaw => idleYaw;
        public float LaneX0 => laneX0;
        public float RightMargin => rightMargin;
        public float LaneY => laneY;
        public float FloorY => floorY;
        public float LaneTop => laneTop;
        public float Pad => pad;
        public float BeamWidth => beamWidth;
        public float TargetNear => targetNear;
        public float TargetFar => targetFar;
        public float RockAt => rockAt;
        public float RockHull => rockHull;
        public float RockSize => rockSize;
        public float BreakTime => breakTime;
        public float RailgunDeadCompress => deadCompressRailgun;
        public float ScattergunBoltLength => boltLengthScattergun;
        public float TargetStart => targetStart;
        public float TargetRadius => targetRadius;
        public float ScattergunDeadCompress => deadCompressScattergun;
        public float ShieldRadius => shieldRadius;
        public float RecoilDrift => recoilDrift;
        public float ReticleHalf => reticleHalf;
        public float ReticleLockedScale => reticleLockedScale;
        public float ReticleFlashScale => reticleFlashScale;
        public float ReticleFlashTime => reticleFlashTime;
        public float ReticleArm => reticleArm;
        public float MissileTarget => missileTarget;
        public float MissileWeave => missileWeave;
        public float MissileDrift => missileDrift;
        public float MissilePressDelay => missilePressDelay;
        public float GrenadeEnemyAhead => grenadeEnemyAhead;
        public float GrenadeEnemySide => grenadeEnemySide;
        public float MineDropAt => mineDropAt;
        public float MineSwerve => mineSwerve;
        public float MineSwerveYaw => mineSwerveYaw;
        public float MineSwerveLead => mineSwerveLead;
        public float MineDropFlash => mineDropFlash;
        public float MineStallDim => mineStallDim;
        public float MinePursuerGap => minePursuerGap;
        public float OrdnanceDeadCompress => ordnanceDeadCompress;

        public EngineModule ChaseEngine
        {
            get
            {
                if (!chaseEngine)
                    throw new InvalidOperationException($"{name} has no chase engine.");
                return chaseEngine;
            }
        }

        public Lasers PursuerGun
        {
            get
            {
                if (!pursuerGun)
                    throw new InvalidOperationException($"{name} has no pursuer gun.");
                return pursuerGun;
            }
        }

        internal StagedHull Minion => StagedHull.Of(StagingFaction.Minion.ship);

        internal StagedHull Rival => StagedHull.Of(StagingFaction.Rival.ship);

        public AsteroidDamage RockDamage
        {
            get
            {
                if (!rockDamage)
                    throw new InvalidOperationException($"{name} has no staged rock.");
                return rockDamage;
            }
        }

        public AsteroidSpawnSettings RockSpawn
        {
            get
            {
                if (!rockSpawn)
                    throw new InvalidOperationException($"{name} has no rock spawn settings.");
                return rockSpawn;
            }
        }

        public AsteroidFragSettings RockFrag
        {
            get
            {
                if (!rockFrag)
                    throw new InvalidOperationException($"{name} has no rock fragment settings.");
                return rockFrag;
            }
        }

        private Faction StagingFaction
        {
            get
            {
                if (!stagingFaction)
                    throw new InvalidOperationException($"{name} has no staging faction.");
                return stagingFaction;
            }
        }

        public float BoltLength(FirePattern pattern) => pattern switch
        {
            FirePattern.Single => boltLengthSingle,
            FirePattern.Volley => boltLengthVolley,
            FirePattern.Alternating => boltLengthAlternating,
            _ => throw new ArgumentOutOfRangeException(nameof(pattern), pattern, null)
        };

        public float DeadCompress(FirePattern pattern) => pattern switch
        {
            FirePattern.Single => deadCompressSingle,
            FirePattern.Volley => deadCompressVolley,
            FirePattern.Alternating => deadCompressAlternating,
            _ => throw new ArgumentOutOfRangeException(nameof(pattern), pattern, null)
        };
    }

    internal readonly struct StagedHull
    {
        public StagedHull(float hull, float mass, float drag, float shield)
        {
            Hull = hull;
            Mass = mass;
            Drag = drag;
            Shield = shield;
        }

        public float Hull { get; }
        public float Mass { get; }
        public float Drag { get; }
        public float Shield { get; }

        public static StagedHull Of(Ship ship)
        {
            if (!ship.Engine)
                throw new InvalidOperationException($"{ship.name} has no engine.");
            var shield = ship.Shield ? ship.Shield.maxShield : 0f;
            return new StagedHull(ship.maxHealth, ship.mass, ship.Engine.linearDrag, shield);
        }

        public static float Coast(float speed, float drag, float seconds)
        {
            if (seconds <= 0f) return 0f;
            return drag > 1e-4f ? speed / drag * (1f - Mathf.Exp(-drag * seconds)) : speed * seconds;
        }
    }
}
