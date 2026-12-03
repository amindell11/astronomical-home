using System;
using Asteroids;
using Asteroids.Fragnetics;
using Asteroids.Spawning;
using Combat.Weapons;
using Substrate.Sectors.Factions;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    [CreateAssetMenu(fileName = "HangarRangeLook", menuName = "Astronomical/UI/Hangar range look")]
    public sealed class RangeLook : ScriptableObject
    {
        [SerializeField]
        [Tooltip("Ink of shots, engine jets and the reach number. Design colour, about (.84, .92, 1).")]
        private Color ink = new(.84f, .92f, 1f, 1f);

        [SerializeField]
        [Tooltip("Colour of the player's ship and the reach bar. Design colour, about (.62, .80, 1).")]
        private Color blue = new(.62f, .80f, 1f, 1f);

        [SerializeField]
        [Tooltip("Colour of the readout's name. Design colour, about (.62, .70, .78).")]
        private Color label = new(.62f, .70f, .78f, 1f);

        [SerializeField]
        [Tooltip("Colour of the floor line and its ticks. Design colour, about (.45, .58, .68).")]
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
        [Tooltip("Stroke width of the floor and its ticks, in design pixels. 1 to 4. Raising it makes the ruler heavier.")]
        private float frameWeight = 2f;

        [SerializeField]
        [Tooltip("Width a shaped shot is built from, in design pixels. 1.5 to 6. Raising it makes bolts thicker.")]
        private float inkWeight = 3.5f;

        [SerializeField]
        [Tooltip("Length of the player's ship icon, in design pixels. 24 to 56. Raising it draws the ship larger than true scale.")]
        private float shipLength = 36f;

        [SerializeField]
        [Tooltip("Length of an enemy ship icon, in design pixels. 16 to 44. Raising it draws enemies larger.")]
        private float enemyLength = 27f;

        [SerializeField]
        [Tooltip("Length of a friendly ship icon, in design pixels. 12 to 40. Raising it draws friends larger.")]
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
        [Tooltip("Game units where CLOSE ends and MID begins. 10 to 30. Raising it pushes the close band further down the range lane.")]
        private float bandClose = 20f;

        [SerializeField]
        [Tooltip("Game units where MID ends and LONG begins. 30 to 50. Raising it pushes the long band further down the range lane.")]
        private float bandMid = 40f;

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
        [Tooltip("Design-pixel y of the firing line, from the top of the glass. Raising it drops the line toward the floor.")]
        private float laneY = 136f;

        [SerializeField]
        [Tooltip("Design-pixel y of the floor line, from the top of the glass. Raising it drops the ruler.")]
        private float floorY = 232f;

        [SerializeField]
        [Tooltip("Design-pixel y where the range-lane mask starts, under the readout. Raising it crops more of the picture from the top.")]
        private float laneTop = 42f;

        [SerializeField]
        [Tooltip("Design-pixel margin for the caution mark and the RANGE label. Raising it insets them further from the glass edge.")]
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
        [Tooltip("Faction whose minion the range stages as the enemy. Hull, mass, drag and shield come from that minion. Another faction stages a different ship.")]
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

        public Color Ink => ink;
        public Color Blue => blue;
        public Color Label => label;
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
        public float BandClose => bandClose;
        public float BandMid => bandMid;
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

        internal StagedHull Minion
        {
            get
            {
                if (!stagingFaction)
                    throw new InvalidOperationException($"{name} has no staging faction.");
                var rank = stagingFaction.Minion;
                var ship = rank.ship;
                if (!ship.Engine)
                    throw new InvalidOperationException($"{ship.name} has no engine.");
                var scale = rank.scale;
                var shield = ship.Shield ? ship.Shield.maxShield * scale.Shield : 0f;
                return new StagedHull(ship.maxHealth * scale.Hull, ship.mass * scale.Mass, ship.Engine.linearDrag,
                    shield);
            }
        }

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
    }
}
