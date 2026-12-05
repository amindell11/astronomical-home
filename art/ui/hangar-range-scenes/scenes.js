'use strict';
/* ════════════════════════════════════════════════════════════════════════════
   1. GAME NUMBERS
   Read from the weapon and projectile prefabs. Nothing here is tuned for looks.
   Sources, field by field, are in weapon-numbers.json.
   ════════════════════════════════════════════════════════════════════════════ */
const DT = 0.02;            // the game's fixed timestep; the firing replays below step at it
const LANE_UNITS = 60;      // game units across the lane, the same in every scene

const GAME = {
  lasers: {
    name: 'LASERS', slot: 'primary',
    desc: 'Steady bolts that never run dry. Hold the trigger too long and the guns overheat.',
    catchLine: 'Hold the trigger too long and they overheat.',
    cooldown: { fireRate: 0.4, spinUpTime: 0, coldFireRate: 0.2, spinDownTime: 0.4 },
    heat: { maxHeat: 100, heatPerShot: 15, coolingRate: 30, coolDownDelay: 0.2, overheatPenaltyTime: 0 },
    proj: { speed: 50, maxDistance: 50 },
  },
  turbo: {
    name: 'TURBOLASERS', slot: 'primary',
    desc: 'Twin-linked lasers. Two bolts leave the guns on every shot.',
    catchLine: 'Spins up before full rate, and runs hot fast.',
    cooldown: { fireRate: 0.075, spinUpTime: 1.5, coldFireRate: 0.2, spinDownTime: 0.4 },
    heat: { maxHeat: 100, heatPerShot: 8, coolingRate: 35, coolDownDelay: 0.1, overheatPenaltyTime: 0 },
    proj: { speed: 65, maxDistance: 45 },
  },
  railgun: {
    name: 'RAILGUN', slot: 'primary',
    desc: 'Hold to charge, release for an instant beam. Engines cut while it charges.',
    catchLine: 'Engines cut while it charges.',
    range: 60, damage: 75, beamRadius: 0.5,
    // A field rock, as the beam meets it. AsteroidDamage: health is healthPerUnitVolume × volume, and a kill hands on the overkill
    // exactly as a ship's does. SpawnSettings: mass is volume × density × a mass factor of 0.5 to 2.5. FragSettings and Fragnetics'
    // Calculator: a killed rock leaves 2 to 5 real rocks that share massShare of its mass, each at least minMass, drifting apart.
    rock: { healthPerUnitVolume: 0.5, density: 170, healthRange: [1, 152],
            frag: { massShare: 0.43, minMass: 90, min: 2, max: 5, countBias: 0.52, speed: 1.5, outward: 0.76, along: 1, random: 0.3 } },
    charge: { chargeTime: 1, minChargeToFire: 1 },
    cooldown: { fireRate: 1.7 },
    visual: { fadeTime: 0.34 },                    // RailBeamVisual.fadeTime: how long the game's beam stays on screen
  },
  scattergun: {
    name: 'SCATTERGUN', slot: 'primary',
    desc: 'A cone of pellets. Brutal up close, and it shoves the target back.',
    catchLine: 'Nothing past short range.',
    pellets: 8, spreadDegrees: 20,
    cooldown: { fireRate: 0.5, spinUpTime: 0, coldFireRate: 0.2, spinDownTime: 0.4 },
    rounds: { maxAmmo: 6, reloadTime: 2, refill: 'magazine' },
    proj: { speed: 60, maxDistance: 18, knockback: 500 },   // ScatterPellet.knockback: N·s to the hull each pellet lands on, along its flight
  },
  rippers: {
    name: 'RIPPERS', slot: 'primary',
    desc: 'Fast slugs from a magazine. Empty it and you wait out the reload.',
    catchLine: 'Empty the magazine and you wait out the reload.',
    cooldown: { fireRate: 0.05, spinUpTime: 0, coldFireRate: 0.2, spinDownTime: 0.4 },
    rounds: { maxAmmo: 48, reloadTime: 1.5, refill: 'magazine' },
    proj: { speed: 60, maxDistance: 30 },
  },
  missiles: {
    name: 'MISSILES', slot: 'ordnance',
    desc: 'Locks on and homes. A direct hit skips shields, and the blast catches whatever is close.',
    catchLine: 'A direct hit skips shields.',
    cooldown: { fireRate: 1 },
    rounds: { maxAmmo: 2, reloadTime: 10, refill: 'sequential' },
    lock: { coneAngle: 30, lockOnTime: 0.85 },
    // The player's lock reticle. lockOnReticle.svg: four corner brackets, each arm 30 of the 88 from centre to corner.
    // lockOnReticle.controller blends its scale 1 → 0.4 on lockProgress; reticleFlash.anim then pops it to 0.48 and back
    // in 2/15 s while its colour goes red → white → red.
    reticle: { lockedScale: 0.4, flashScale: 0.48, flashTime: 2 / 15, arm: 30 / 88 },
    proj: { initialSpeed: 1, acceleration: 20, homingSpeed: 25, homingTurnRate: 60, maxLifetime: 3.5,
            maxDistance: 1000, explosionRadius: 1, navGain: 4 },
  },
  grenades: {
    name: 'CONCUSSION', slot: 'ordnance',
    desc: 'A lobbed charge with a wide blast. It hurts friend and foe alike.',
    catchLine: 'Hurts friend and foe alike.',
    cooldown: { fireRate: 1 },
    rounds: { maxAmmo: 3, reloadTime: 10, refill: 'sequential' },
    proj: { maxDistance: 25, launchSpeed: 40, brakingThrust: 64, armingTime: 0.6, proximityRadius: 4 },
    wave: { maxRadius: 10, expandSpeed: 15, impulse: 8000, impulseFalloffPower: 1 },   // impulse: N·s at the centre
  },
  mines: {
    name: 'ION MINE', slot: 'ordnance',
    desc: 'A mine dropped behind you. Its blast stalls enemy engines, guns and keystones, but does no damage.',
    catchLine: 'No damage.',
    cooldown: { fireRate: 1 },
    rounds: { maxAmmo: 3, reloadTime: 10, refill: 'sequential' },
    proj: { dropGap: 1.5, armingTime: 0.5, fuseTime: 4, proximityRadius: 4 },
    blast: { maxRadius: 12, expandSpeed: 20, stallSeconds: 2.5, stallsGuns: true },   // stallsGuns: a proposed change, the prefab does not do this yet
    chase: { speed: 25, drag: 0.3 },                             // Default_Engine maxSpeed and linearDrag, for the staged chase
    pursuerGun: { fireRate: 0.4, speed: 50, maxDistance: 50 },   // the Lasers numbers, for the pursuer's fire
  },
};
// Enemy hulls the scenes stage. Hit points are the prefab's maxHealth times the faction's tier scale.
// mass is Ship.mass (the Shoal minion scale leaves it at ×1); drag is Valis_Engine.linearDrag. MovementController writes both to the Rigidbody.
const HULLS = {
  minion: { name: 'ValisMinion', hull: 36, shield: 0, mass: 650, drag: 0.3 },    // maxHealth 80 × Shoal.asset minion scale: hull 0.45, shield 0
  rival:  { name: 'ValisRival', hull: 80, shield: 50 },    // maxHealth 80, Default_Shield maxShield 50, no tier scale
};
const IDS = ['lasers', 'turbo', 'railgun', 'scattergun', 'rippers', 'missiles', 'grenades', 'mines'];
// The order the console steps in: PlayerLoadout.asset order, split by slot.
const SLOT_ORDER = { primary: ['lasers', 'rippers', 'scattergun', 'railgun', 'turbo'], ordnance: ['missiles', 'grenades', 'mines'] };

// Missile.Reach, as the game computes it.
function missileReach(P) {
  const ramp = Math.min(Math.max((P.homingSpeed - P.initialSpeed) / P.acceleration, 0), P.maxLifetime);
  return Math.min(P.maxDistance, P.initialSpeed * ramp + 0.5 * P.acceleration * ramp * ramp + P.homingSpeed * (P.maxLifetime - ramp));
}

/* ════════════════════════════════════════════════════════════════════════════
   2. KNOBS
   Every design decision is one entry: default, range, step, and a one-line note.
   The page builds a live control from each entry. Export prints the values.
   ════════════════════════════════════════════════════════════════════════════ */
const num = (v, min, max, step, doc) => ({ v, min, max, step, doc });
const tog = (v, doc) => ({ v, min: 0, max: 1, step: 1, doc });
const pick = (v, opts, doc) => ({ v, opts, doc });
const deadCompress = v => num(v, 1, 16, 0.5, 'in compressed timing, how many times faster dead time runs once the lane is clear');
const boltLength = v => num(v, 0.4, 8, 0.1, 'length of each shot mark, game units');

const KNOBS = {
  global: {
    timing:      pick('compressed', ['compressed', 'real'], 'compressed fast-forwards reloads and venting once the lane is clear; real plays every second'),
    ffMark:      tog(0, 'show the » ×N mark next to the readout while dead time is fast-forwarded; off by default, since reload timing is not the point'),
    timeScale:   num(1, 0.25, 3, 0.05, 'multiplier on all scene time'),
    scanlines:   num(0.2, 0, 0.6, 0.01, 'darkness of the glass’s scanlines'),
    frameWeight: num(2, 1, 4, 0.25, 'stroke width of the thin lines: floor, ticks, shield ring, missile path, streaks; a hit ship’s outline is half a pixel heavier; design px'),
    inkWeight:   num(3.5, 1.5, 6, 0.25, 'stroke width of everything a scene draws: blast rings, the lock reticle, plain-line shots and engine dashes; a shaped shot is sized from it; design px'),
    shipIcon:    pick('kite', ['arrow', 'dart', 'delta', 'chevron', 'kite', 'fighter'], 'the shape every ship is drawn with: arrow is notched, dart is slimmer with a deeper notch, delta is a plain triangle, chevron is an open V, kite is a diamond, fighter has swept wings and a tail'),
    shipLength:  num(36, 24, 56, 1, 'length of the player’s arrow, design px; an icon, larger than true scale'),
    enemyLength: num(27, 16, 44, 1, 'length of the enemy arrow, design px; the same arrow as the player’s, red, in every scene'),
    friendLength: num(22, 12, 40, 1, 'length of a friendly ship’s arrow, design px; the player’s arrow, smaller'),
    idleSway:    num(5, 0, 14, 0.5, 'how far an enemy holding station drifts up and down in a lazy figure eight, design px; 0 holds them dead still'),
    idleYaw:     num(10, 0, 30, 1, 'how far an enemy banks into its drift, degrees'),
    enemyRed:    pick('deep', ['deep', 'caution', 'dim'], 'the red of an enemy: deep is a darker crimson than the caution red, caution is the same red, dim is the caution red at lower brightness'),
    engineStyle: pick('jets', ['jets', 'flame', 'dashes'], 'how a ship shows its engines are lit: jets are flat white wedges that sit on the hull’s own rear edges (two on a kite, one in an arrow’s notch) and flicker in length only; flame is the two-tone teardrop; dashes is the first pair of lines'),
    plume:       num(9, 0, 20, 1, 'engine size, design px: a jet or flame runs about twice this, the dashes this long; engines go out when they cut or stall'),
    jetGap:      num(4, 0, 12, 0.5, 'in jets, the gap between the hull and its engine jet, design px'),
    boltStyle:   pick('shaped', ['shaped', 'line'], 'how a shot is drawn: shaped gives each weapon its own flat mark (a laser bolt is a needle, wide at the head and tapering back; a Rippers slug is a blunt block with a thin tracer; a Scattergun pellet is a dot with a thin tail); line is the earlier plain stroke'),
    gunSpread:   num(1.6, 0.6, 4, 0.1, 'distance between the left and right guns on TurboLasers and Rippers, game units; wider than the hull sockets so the pair reads'),
    hitHalo:     num(5, 2, 10, 0.5, 'how far outside a hit ship its white outline sits, design px; the ship keeps its own colour inside it'),
    hitHold:     num(0.9, 0.2, 2, 0.05, 'seconds a hit ship keeps its white outline; its caution word shows for the same time'),
    blastHold:   num(0.4, 0, 1.5, 0.05, 'seconds a blast ring holds at full size before it goes'),
    bandClose:   num(20, 10, 30, 1, 'units where CLOSE ends and MID begins'),
    bandMid:     num(40, 30, 50, 1, 'units where MID ends and LONG begins'),
    cautionWord: tog(1, 'show the red triangle and a word at the moment the catch happens'),
    gameWidth:   num(420, 300, 600, 10, 'width of the game-scale view, screen px'),
  },
  lasers:     { boltLength: boltLength(2.8), deadCompress: deadCompress(2) },
  turbo:      { boltLength: boltLength(2.2), deadCompress: deadCompress(2) },
  railgun: {
    beamWidth: num(7, 2, 16, 0.5, 'stroke width of the beam, design px; it shows for the game’s own 0.34 s'),
    targetNear: num(24, 6, 58, 1, 'how far ahead the nearer enemy sits on the firing line, game units; a ValisMinion'),
    targetFar:  num(44, 6, 58, 1, 'how far ahead the farther enemy sits, game units'),
    rockAt:     num(12, 4, 40, 1, 'how far ahead the rock sits on the firing line, game units; the beam meets it first'),
    rockHull:   num(24, 1, 152, 1, 'the rock’s health. In game it is 0.5 per unit of volume: field rocks run from 1 to 152 and the middle one is 20 to 25. The beam breaks the rock and carries on with 75 less this; at 75 or more the rock survives and stops the beam'),
    rockSize:   num(26, 6, 40, 1, 'radius of the rock, design px; the default is true scale for a 24-health rock (the facts table gives the true size for any health)'),
    rockBreak:  pick('fragments', ['fragments', 'scatter'], 'what a broken rock leaves: fragments is the game’s own rule, smaller rocks that share 43% of its mass and drift apart at about 1.5 u/s until the loop restarts; scatter is the earlier look, shards that fly off and are gone'),
    breakTime:  num(0.6, 0.2, 1.5, 0.05, 'seconds a killed ship’s pieces take to fly apart and go; the rock’s too, in scatter'),
    farHull:    pick('minion', ['minion', 'rival'], 'the farther enemy’s hull. With the default rock and near target, 15 damage reaches it: a minion’s 36 hull or a rival’s 50 shield both survive that, and the beam stops there. At 3 rock health or less a minion dies too'),
    deadCompress: deadCompress(1),
  },
  scattergun: {
    boltLength: boltLength(1.3),
    targetStart:    num(6, 3, 17, 0.5, 'where the target’s nose starts, game units'),
    targetRadius:   num(1.15, 0.5, 2.5, 0.05, 'half-width of the target, game units; a pellet whose line passes inside it lands'),
    shove:          pick('impulse', ['impulse', 'steps'], 'how a blast moves the target: impulse gives it each landed pellet’s 500 N·s on a 650-mass hull, then lets it coast under 0.3 drag with no thrust back; steps is the earlier look, a set distance per pellet and then it sits'),
    shovePerPellet: num(1, 0, 2, 0.05, 'in steps, units each landed pellet shoves the target back; a look value'),
    shoveTime:      num(0.12, 0, 0.4, 0.01, 'in steps, seconds the target takes to slide back after a blast, at constant speed'),
    deadCompress: deadCompress(1),
  },
  rippers:    { boltLength: boltLength(1.5), deadCompress: deadCompress(1) },
  missiles: {
    targetDist:  num(42, 20, 58, 1, 'how far ahead the target sits, game units'),
    targetWeave: num(5, 0, 8, 0.5, 'how far the target weaves to either side, game units; with no weave the missile flies straight and does not read as homing'),
    targetDrift: num(8, 0.5, 15, 0.5, 'the target’s top sideways speed, units per second; nudged so a whole number of weaves fits the loop'),
    salvo:       num(1, 1, 2, 1, 'missiles launched per loop'),
    pressDelay:  num(0.2, 0, 1, 0.05, 'seconds the finished lock holds before the launch'),
    reticle:     num(44, 30, 60, 1, 'half-width of the lock reticle when it appears, design px; it closes to 0.4 of this over the lock, as the game’s does, and the default ends just clear of the arrow'),
    deadCompress: deadCompress(8),
  },
  grenades: {
    push:      pick('impulse', ['impulse', 'look'], 'how the blast moves the enemy: impulse gives it the wave’s 8000 N·s, scaled by distance, on a 650-mass hull that then coasts under 0.3 drag with no thrust back; look is the set distance below'),
    shove:     num(4, 0, 8, 0.25, 'in look, how far the blast knocks the enemy straight away from its centre, game units; not from the prefab'),
    shoveTime: num(0.3, 0, 0.8, 0.02, 'in look, seconds the knockback takes, easing out'),
    aimDistance: num(25, 6, 25, 0.5, 'how far the charge is lobbed, game units; the weapon caps it at 25'),
    deadCompress: deadCompress(8),
  },
  mines: {
    camera: pick('world', ['world', 'ship'], 'world holds the lane still: both ships fly across it, left to right, and the mine stays where it dropped; ship rides with the player, with streaks drifting past to show the motion'),
    dropAt: num(12, 0, 30, 1, 'in world camera, where on the floor scale the mine is dropped, game units'),
    swerve:     num(3, 0, 6, 0.25, 'how far the pursuer ends up off its line by the end of the stall, game units; it steers back once its engines return'),
    swerveYaw:  num(24, 0, 60, 1, 'how far the pursuer’s nose turns off its line as it swerves, degrees; stalled, it holds that heading'),
    swerveLead: num(0.35, 0, 1, 0.05, 'seconds before the blast reaches it that the pursuer starts to swerve'),
    dropFlash:  num(0.3, 0, 0.8, 0.05, 'seconds a ring bursts out around the mine as it leaves the player’s tail'),
    stallLook: pick('both', ['both', 'sparks', 'dim', 'none'], 'how the stalled pursuer shows its engines are out: ion sparks crawling over it, its red dimmed, both, or neither'),
    stallDim:  num(0.45, 0.15, 1, 0.05, 'brightness of the stalled pursuer’s red, as a fraction of full'),
    pursuerGap: num(22, 10, 40, 1, 'how far behind the pursuer follows, game units'),
    streaks:      num(7, 0, 16, 1, 'in ship camera, how many streaks are on the lane at once; they drift aft at the ship’s speed, so the dropped mine stays level with them'),
    streakLength: num(1.6, 0.4, 4, 0.1, 'length of each streak, game units'),
    deadCompress: deadCompress(8),
  },
};

const KV = {};                                            // current values
const DEFAULTS = {};
for (const sect in KNOBS) { KV[sect] = {}; DEFAULTS[sect] = {}; for (const k in KNOBS[sect]) KV[sect][k] = DEFAULTS[sect][k] = KNOBS[sect][k].v; }

/* ════════════════════════════════════════════════════════════════════════════
   3. THE FRAME AND THE MARKS
   The agreed static layout: ship at the left edge firing right, CLOSE / MID / LONG along the
   floor, RANGE at the bottom left, the reach bar, the ammo or charge readout at the top right.
   Colours are HangarDisplayBuilder's. Every mark is flat: one colour, one width, square ends.
   ════════════════════════════════════════════════════════════════════════════ */
const D = {
  W: 786, H: 296,        // design size of the top glass
  laneX0: 78,            // x of the muzzle: zero on the range scale
  ppu: 11.5,             // design px per game unit, so 60 units end at x = 768
  laneY: 136,            // y of the firing line
  floorY: 232,           // y of the floor line with the range ticks
  pad: 22,               // margin for labels and readouts
  laneTop: 42,           // the lane starts under the readout and caution line; blasts are cut there
  shield: 30,            // radius of the target's shield ring, design px; it holds the closed lock reticle
};
const COL = {
  navy: '#03060f',               // backing (.012, .022, .06)
  ink: [214, 235, 255],          // Ink (.84, .92, 1)
  blue: [158, 204, 255],         // BlueWhite (.62, .80, 1)
  label: [158, 179, 199],        // Label (.62, .70, .78)
  rock: [115, 148, 173],         // a rock: LeaderInk, the floor's own grey, so it sits behind the ships and the beam
  leader: [115, 148, 173],       // LeaderInk (.45, .58, .68)
  red: [255, 106, 83],           // Locked (1, .42, .32): the catch only, and only on the top line
  enemy: { deep: [226, 50, 76], caution: [255, 106, 83], dim: [176, 73, 58] },   // an enemy's arrow and the lock reticle on it; the only red in the lane
  unlit: [66, 79, 95],           // an unlit stat cell on the ship screen
};
const rgba = (c, a = 1) => `rgba(${c[0]},${c[1]},${c[2]},${a})`;
const LABEL_FONT = px => `500 ${px}px Rajdhani, sans-serif`;
const TITLE_FONT = px => `500 ${px}px Orbitron, sans-serif`;

const clamp01 = x => x < 0 ? 0 : x > 1 ? 1 : x;
const lerp = (a, b, t) => a + (b - a) * t;
const smooth = x => x * x * (3 - 2 * x);              // an animation curve between two keys with flat tangents
const mix = (a, b, t) => a.map((v, i) => Math.round(lerp(v, b[i], t)));

function seg(c, x1, y1, x2, y2) { c.beginPath(); c.moveTo(x1, y1); c.lineTo(x2, y2); c.stroke(); }
function label(c, str, x, y, font, color, align = 'left') {
  c.font = font; c.fillStyle = color; c.textAlign = align; c.textBaseline = 'alphabetic'; c.fillText(str, x, y);
}
function ink(S, color = COL.ink, width = S.G.inkWeight) { const c = S.c; c.strokeStyle = rgba(color); c.lineWidth = width; c.lineCap = 'butt'; c.lineJoin = 'miter'; }

// Every ship is one arrow, seen from above. (x, y) is its nose, or its middle with o.mid.
// o.face: +1 points right, −1 left. o.hit: a white outline around the ship, the one mark for "this ship was just hit".
const ARROW_HALF = 0.42;                              // half-width of the arrow as a fraction of its length
// Ship icon outlines: nose at (0, 0), tail at x = -1, y as a fraction of the length. Picked by the shipIcon knob.
const SHIP_SHAPES = {
  arrow:   [[0, 0], [-1, ARROW_HALF], [-0.72, 0], [-1, -ARROW_HALF]],
  dart:    [[0, 0], [-1, 0.3], [-0.55, 0], [-1, -0.3]],
  delta:   [[0, 0], [-1, 0.4], [-1, -0.4]],
  chevron: [[0, 0], [-0.62, 0.42], [-0.92, 0.42], [-0.36, 0], [-0.92, -0.42], [-0.62, -0.42]],
  kite:    [[0, 0], [-0.62, 0.32], [-1, 0], [-0.62, -0.32]],
  fighter: [[0, 0], [-0.42, 0.1], [-0.72, 0.42], [-0.86, 0.42], [-0.78, 0.12], [-1, 0.16], [-1, -0.16], [-0.78, -0.12], [-0.86, -0.42], [-0.72, -0.42], [-0.42, -0.1]],
};
// Where each hull carries its engines: points on its rear edge, [x, y] as fractions of the length. A jet runs straight aft
// from each, so the exhaust follows the hull's own outline: two on a kite, one each side of the tail point.
const ENGINE_MOUNTS = {
  arrow:   [[-0.72, 0]],
  dart:    [[-0.55, 0]],
  delta:   [[-1, 0.2], [-1, -0.2]],
  chevron: [[-0.36, 0]],
  kite:    [[-1, 0]],
  fighter: [[-1, 0.09], [-1, -0.09]],
};
const JET = { len: 2.1, single: 0.13, twin: 0.095 };   // length as a multiple of plume; half-width at the hull as a fraction of the ship's length
// How far behind a ship's tail its exhaust runs, design px. The pursuer's shots in the Ion Mine scene stop there.
function engineReach(G, L) {
  if (!(G.plume > 0)) return 0;
  if (G.engineStyle === 'dashes') return 3 + G.plume;
  if (G.engineStyle === 'flame') return Math.max(0, G.plume * 2.08 - L * 0.22);
  const m = ENGINE_MOUNTS[G.shipIcon] || ENGINE_MOUNTS.arrow;
  return Math.max(0, G.jetGap + G.plume * JET.len - L * (1 + m[0][0]));
}
function drawArrow(S, x, y, o) {
  const c = S.c, L = o.length, f = o.face || 1;
  if (o.mid) x += f * L / 2;
  if (o.angle) { c.save(); c.translate(x - f * L / 2, y); c.rotate(o.angle); x = f * L / 2; y = 0; }   // yawed about its middle
  if (o.plume && S.G.plume > 0) {
    if (S.G.engineStyle === 'dashes') { ink(S); for (const side of [-1, 1]) seg(c, x - f * (L + 3), y + side * L * 0.16, x - f * (L + 3 + S.G.plume), y + side * L * 0.16); }
    else if (S.G.engineStyle === 'jets') {            // a wedge from each mount: one colour, a hard edge, only its length flickers
      const mounts = ENGINE_MOUNTS[S.G.shipIcon] || ENGINE_MOUNTS.arrow, hw = L * (mounts.length > 1 ? JET.twin : JET.single);
      c.fillStyle = rgba(COL.ink);
      mounts.forEach(([mx, my], i) => {
        const fl = 0.84 + 0.1 * Math.sin(S.tau * 43 + L + i * 2.1) + 0.06 * Math.sin(S.tau * 71 + i * 4.4), len = S.G.plume * JET.len * fl;
        const bx = x + f * L * mx - f * S.G.jetGap, by = y + L * my;   // the wedge starts jetGap behind the hull, standing clear of it
        c.beginPath(); c.moveTo(bx, by - hw); c.lineTo(bx - f * len, by); c.lineTo(bx, by + hw); c.closePath(); c.fill();
      });
    }
    else {                                            // a flame out of the notch: the ship's own colour, a white core, flickering
      const fl = 0.8 + 0.12 * Math.sin(S.tau * 41 + L) + 0.08 * Math.sin(S.tau * 67 + 1.7 * y), len = S.G.plume * 2.6 * fl, x0 = x - f * L * 0.78;
      const flame = (ln, wd) => { c.beginPath(); c.moveTo(x0, y - wd); c.quadraticCurveTo(x0 - f * ln * 0.35, y - wd * 1.05, x0 - f * ln, y); c.quadraticCurveTo(x0 - f * ln * 0.35, y + wd * 1.05, x0, y + wd); c.closePath(); c.fill(); };
      c.fillStyle = rgba(o.color); flame(len, L * 0.15);           // the plume: the ship's own colour, a long soft teardrop
      c.fillStyle = rgba(COL.ink); flame(len * 0.62, L * 0.07);     // a white-hot core
    }
  }
  const path = k => {                                 // the arrow, grown by k about its middle
    c.beginPath();
    (SHIP_SHAPES[S.G.shipIcon] || SHIP_SHAPES.arrow).forEach(([px, py], i) => { const qx = x + f * L * (-0.5 + k * (px + 0.5)), qy = y + L * k * py; i ? c.lineTo(qx, qy) : c.moveTo(qx, qy); });
    c.closePath();
  };
  path(1); c.fillStyle = rgba(o.color); c.fill();
  if (o.hit) { path(1 + 2 * S.G.hitHalo / L); ink(S, COL.ink, S.G.frameWeight + 0.5); c.stroke(); }
  if (o.angle) c.restore();
}
const drawPlayer = (S, x, y, o = {}) => drawArrow(S, x, y, { length: S.G.shipLength, color: COL.blue, face: 1, plume: o.plume !== false });
const drawFriend = (S, x, y, o = {}) => drawArrow(S, x, y, { length: S.G.friendLength, color: COL.blue, face: 1, mid: true, hit: o.hit });
// An enemy holding station is never dead still: it drifts in a lazy figure eight and banks into the drift. A whole number of
// drifts fits the scene's shown loop, so the loop closes without a jump. o.idle is a seed that sets the phase; o.idleAmt scales it.
function idleWave(S, seed, tau = S.tau) {
  const L = dispLen(S.s, S.comp), n = Math.max(1, Math.round(L / 2.4)), th = 2 * Math.PI * n * tau / L + seed * 2.4, A = S.G.idleSway;
  return { dx: 0.35 * A * Math.sin(2 * th), dy: A * Math.sin(th), ang: S.G.idleYaw * Math.PI / 180 * Math.cos(th) };
}
const drawEnemy = (S, x, y, o = {}) => {
  const f = o.face || -1; let a = o.angle || 0;
  if (o.idle !== undefined && S.G.idleSway > 0) { const w = idleWave(S, o.idle), m = o.idleAmt === undefined ? 1 : o.idleAmt; x += w.dx * m; y += w.dy * m; a += f * w.ang * m; }
  drawArrow(S, x, y, { length: S.G.enemyLength, color: o.dim ? COL.enemy[S.G.enemyRed].map(v => Math.round(v * o.dim)) : COL.enemy[S.G.enemyRed], face: f, mid: o.mid, hit: o.hit, plume: o.plume, angle: a });
};
function drawRing(S, x, y, r, color = COL.ink, width = S.G.inkWeight) { const c = S.c; ink(S, color, width); c.beginPath(); c.arc(x, y, r, 0, Math.PI * 2); c.stroke(); }
// A rock: a lumpy grey polygon. The same seed gives the same shape every time.
function drawRock(S, x, y, r, hit, seed = 17, turn = 0) {
  const c = S.c, n = r < 9 ? 6 : 9, path = k => { c.beginPath(); for (let i = 0; i < n; i++) { const a = i / n * Math.PI * 2 + turn, q = r * k * (0.72 + 0.28 * hash(i + seed)); i ? c.lineTo(x + Math.cos(a) * q, y + Math.sin(a) * q) : c.moveTo(x + Math.cos(a) * q, y + Math.sin(a) * q); } c.closePath(); };
  path(1); c.fillStyle = rgba(COL.rock); c.fill();
  if (hit) { path(1 + S.G.hitHalo / r); ink(S, COL.ink, S.G.frameWeight + 0.5); c.stroke(); }
}
// What a killed rock leaves, as Fragger does it: n smaller rocks that share massShare of its mass. Each starts inside the
// old outline and drifts off along outward + the shot's direction + a little chance, at about 1.5 u/s. The count is the
// middle roll of the game's rule; the shares and headings are fixed, so the picture is the same every loop.
function rockFragments(health) {
  const R = GAME.railgun.rock, F = R.frag, mass = health / R.healthPerUnitVolume * R.density, feasible = Math.min(F.max, Math.floor(mass * F.massShare / F.minMass));
  if (feasible < F.min) return [];                    // too small to split: it is just gone
  const n = F.min + Math.floor(Math.pow(0.5, F.countBias) * (feasible - 1)), share = Array.from({ length: n }, (_, i) => 0.7 + 0.6 * hash(i * 5 + 2)), total = share.reduce((a, b) => a + b, 0);
  return share.map((w, i) => {
    const a = (i + 0.5) / n * Math.PI * 2 + 0.5, ra = hash(i + 31) * Math.PI * 2;
    const dx = F.outward * Math.cos(a) + F.along + F.random * Math.cos(ra), dy = F.outward * Math.sin(a) + F.random * Math.sin(ra), dl = Math.hypot(dx, dy) || 1;
    return { ax: Math.cos(a), ay: Math.sin(a), dx: dx / dl, dy: dy / dl, speed: F.speed * (0.8 + 0.4 * hash(i + 53)), size: Math.cbrt(F.massShare * w / total), seed: 40 + i * 11 };
  });
}
// A ship the beam kills: its own outline, cut into pieces about its middle, thrown apart and carried on along the beam,
// turning and shrinking to nothing. f runs 0 to 1.
const SHIP_CORE = { chevron: -0.2 };                  // a point inside the hull to cut from; the middle, unless the hull is open there
function drawShatter(S, x, y, o, f) {
  const c = S.c, L = o.length, face = o.face || 1, e = 1 - (1 - f) * (1 - f), k = 1 - f * f;
  const P = (SHIP_SHAPES[S.G.shipIcon] || SHIP_SHAPES.arrow).map(([px, py]) => [x + face * L * px, y + L * py]), cx = x + face * L * (SHIP_CORE[S.G.shipIcon] || -0.55);
  c.fillStyle = rgba(o.color);
  P.forEach((a, i) => {
    const b = P[(i + 1) % P.length], mx = (a[0] + b[0] + cx) / 3, my = (a[1] + b[1] + y) / 3, dl = Math.hypot(mx - cx, my - y) || 1;
    const d = L * e * (0.55 + 0.5 * hash(i * 3 + 1)), ox = mx + ((mx - cx) / dl + 0.8) * d, oy = my + (my - y) / dl * d, rot = (hash(i + 9) - 0.5) * 3 * e, cs = Math.cos(rot) * k, sn = Math.sin(rot) * k;
    c.beginPath();
    [a, b, [cx, y]].forEach(([vx, vy], j) => { const rx = vx - mx, ry = vy - my, qx = ox + rx * cs - ry * sn, qy = oy + rx * sn + ry * cs; j ? c.lineTo(qx, qy) : c.moveTo(qx, qy); });
    c.closePath(); c.fill();
  });
}
// Something breaking: shards of its colour thrown outward, carried on along the beam, shrinking as they go. f runs 0 to 1.
function drawBreak(S, x, y, f, color, r, seed) {
  const c = S.c, n = 7, e = 1 - (1 - f) * (1 - f);
  c.fillStyle = rgba(color);
  for (let i = 0; i < n; i++) {
    const a = i / n * Math.PI * 2 + hash(seed * 7 + i) * 0.8, dx = Math.cos(a) + 0.9, dy = Math.sin(a), dl = Math.hypot(dx, dy);
    const d = r * (0.3 + e * (1.6 + 1.2 * hash(seed + i * 3))), sx = x + dx / dl * d, sy = y + dy / dl * d, s = r * 0.42 * (1 - 0.7 * f), spin = a + f * 4;
    c.beginPath(); for (let j = 0; j < 3; j++) { const b = spin + j * 2.1; j ? c.lineTo(sx + Math.cos(b) * s, sy + Math.sin(b) * s) : c.moveTo(sx + Math.cos(b) * s, sy + Math.sin(b) * s); } c.closePath(); c.fill();
  }
}
// One shot. (tx, ty) → (hx, hy) is the whole mark from tail to head, design px; only the stretch between `from` and `to` px
// along it is drawn, which is how a shot grows out of the muzzle and runs out at its reach. Each kind is one flat shape in ink:
//   needle  a laser bolt: widest just behind its point, tapering to the tail
//   slug    a Rippers round: a blunt block with a short nose, and a thin tracer behind it
//   pellet  a Scattergun pellet: a dot with a thin tail
const SHOT_KIND = { lasers: 'needle', turbo: 'needle', rippers: 'slug', scattergun: 'pellet', mines: 'needle' };
function drawShot(S, kind, tx, ty, hx, hy, from = 0, to = Infinity) {
  const c = S.c, Lp = Math.hypot(hx - tx, hy - ty), w = S.G.inkWeight;
  from = Math.max(0, from); to = Math.min(Lp, to);
  if (!(Lp > 0) || to <= from) return;
  c.save(); c.translate(tx, ty); c.rotate(Math.atan2(hy - ty, hx - tx));
  if (S.G.boltStyle === 'line') { ink(S); seg(c, from, 0, to, 0); c.restore(); return; }
  if (from > 0 || to < Lp) { c.beginPath(); c.rect(from, -3 * w, to - from, 6 * w); c.clip(); }
  c.fillStyle = rgba(COL.ink); c.beginPath();
  if (kind === 'slug') {
    const bl = Math.min(Lp * 0.45, 2.2 * w), nose = 0.6 * w, hh = 0.72 * w, th = 0.2 * w, gap = 0.7 * w;
    c.moveTo(Lp, 0); c.lineTo(Lp - nose, hh); c.lineTo(Lp - bl, hh); c.lineTo(Lp - bl, -hh); c.lineTo(Lp - nose, -hh); c.closePath();
    c.rect(0, -th, Math.max(0, Lp - bl - gap), 2 * th);
  } else if (kind === 'pellet') {
    const r = 0.72 * w, th = 0.2 * w;
    c.arc(Lp - r, 0, r, 0, Math.PI * 2); c.rect(0, -th, Math.max(0, Lp - 2 * r), 2 * th);
  } else {
    const hl = Math.min(Lp * 0.3, 2.6 * w), hw = 0.72 * w, tw = 0.1 * w;
    c.moveTo(Lp, 0); c.lineTo(Lp - hl, hw); c.lineTo(0, tw); c.lineTo(0, -tw); c.lineTo(Lp - hl, -hw); c.closePath();
  }
  c.fill(); c.restore();
}
function drawDot(S, x, y, r = 6) { const c = S.c; c.fillStyle = rgba(COL.ink); c.beginPath(); c.arc(x, y, r, 0, Math.PI * 2); c.fill(); }

function drawFloor(S, r) {
  const c = S.c, G = S.G, y = D.floorY, x0 = S.X(0), x1 = S.X(LANE_UNITS), dir = S.mirror ? -1 : 1;
  ink(S, COL.leader, G.frameWeight);
  seg(c, x0, y, x1, y);
  for (const u of [0, G.bandClose, G.bandMid, LANE_UNITS]) seg(c, S.X(u), y, S.X(u), y + 10);
  const mid = (a, b) => (S.X(a) + S.X(b)) / 2;
  label(c, 'CLOSE', mid(0, G.bandClose), y + 30, LABEL_FONT(21), rgba(COL.label), 'center');
  label(c, 'MID', mid(G.bandClose, G.bandMid), y + 30, LABEL_FONT(21), rgba(COL.label), 'center');
  label(c, 'LONG', mid(G.bandMid, LANE_UNITS), y + 30, LABEL_FONT(21), rgba(COL.label), 'center');
  label(c, 'RANGE', S.mirror ? D.W - D.pad + 4 : D.pad - 4, y + 30, LABEL_FONT(21), rgba(COL.ink), S.mirror ? 'right' : 'left');
  if (!r || !(r.to > 0)) return;
  const over = r.to > LANE_UNITS, xe = S.X(Math.min(r.to, LANE_UNITS));
  ink(S, COL.blue, 5);
  seg(c, x0, y, xe - (over ? 10 : 0) * dir, y);
  if (over) { c.fillStyle = rgba(COL.blue); c.beginPath(); c.moveTo(xe + 4 * dir, y); c.lineTo(xe - 12 * dir, y - 9); c.lineTo(xe - 12 * dir, y + 9); c.closePath(); c.fill(); }
  else { c.lineWidth = 3; seg(c, xe, y - 10, xe, y + 10); }
  // The number sits in the bar itself, just short of its end, on a cut-out of the backing, so it reads as part of the ruler.
  const tx = xe - (over ? 18 : 9) * dir, align = dir > 0 ? 'right' : 'left';
  c.font = TITLE_FONT(19); const tw = c.measureText(r.label).width;
  c.fillStyle = COL.navy; c.fillRect(align === 'right' ? tx - tw - 6 : tx - 6, y - 12, tw + 12, 24);
  label(c, r.label, tx, y + 7, TITLE_FONT(19), rgba(COL.ink), align);
}

/* Readouts, top right. */
function readoutLabel(S, name, x) {                  // the readout's name, and the fast-forward mark while dead time is skipped
  const c = S.c;
  label(c, name, x - 12, 33, LABEL_FONT(22), rgba(COL.label), 'right');
  if (S.ff && S.G.ffMark) label(c, '» ×' + S.comp, x - 12 - c.measureText(name).width - 14, 33, LABEL_FONT(21), rgba(COL.ink), 'right');
}
function readoutBar(S, name, frac, hot) {
  const c = S.c, cells = 10, cw = 13, pitch = 17, h = 16, x1 = D.W - D.pad, x0 = x1 - (cells - 1) * pitch - cw, y = 17;
  for (let i = 0; i < cells; i++) {
    const f = clamp01(frac * cells - i);
    c.fillStyle = rgba(COL.unlit); c.fillRect(x0 + i * pitch, y, cw, h);
    if (f > 0) { c.fillStyle = rgba(hot ? COL.red : COL.blue); c.fillRect(x0 + i * pitch, y, cw * f, h); }
  }
  readoutLabel(S, name, x0);
}
function readoutRamp(S, name, frac, live) {           // live false: the gun cannot charge yet, so the ramp is drawn dim
  const c = S.c, w = 132, h = 22, x1 = D.W - D.pad, x0 = x1 - w, y1 = 35, y0 = y1 - h;
  const tri = () => { c.beginPath(); c.moveTo(x0, y1); c.lineTo(x1, y1); c.lineTo(x1, y0); c.closePath(); };
  if (frac > 0) { c.save(); tri(); c.clip(); c.fillStyle = rgba(COL.blue); c.fillRect(x0, y0, w * frac, h); c.restore(); }
  tri(); ink(S, live ? COL.blue : COL.unlit, 2); c.stroke();
  readoutLabel(S, name, x0);
}
function readoutPips(S, name, n, count, returning, o) {  // returning: 0..1 fill of the next pip, for racks that refill one at a time
  const c = S.c, pw = o.pw, pitch = o.pitch, h = 18, x1 = D.W - D.pad, x0 = x1 - (n - 1) * pitch - pw, y = 16;
  for (let i = 0; i < n; i++) {
    const x = x0 + i * pitch, f = i < count ? 1 : i === count ? clamp01(returning) : 0;
    c.fillStyle = rgba(COL.unlit); c.fillRect(x, y, pw, h);
    if (f > 0) { c.fillStyle = rgba(i < count ? COL.blue : COL.leader); c.fillRect(x, y + h * (1 - f), pw, h * f); }
  }
  readoutLabel(S, name, x0);
}
// Sequential refill, as Rounds does it: one round returns each reloadTime, counted from the first shot.
function sequentialAmmo(R, shots, t) {
  let fired = 0; for (const s of shots) if (t >= s) fired++;
  if (!fired) return { count: R.maxAmmo, progress: 0 };
  const since = t - shots[0], back = Math.min(fired, Math.floor(since / R.reloadTime + 1e-6));
  const count = R.maxAmmo - fired + back;
  return { count, progress: count < R.maxAmmo ? (since / R.reloadTime) % 1 : 0 };
}
// The catch, when it happens: the bottom glass's red triangle, with one word.
function drawCaution(S, word) {
  if (!word || !S.G.cautionWord) return;
  const c = S.c, x = D.pad, y = 14;
  c.strokeStyle = rgba(COL.red); c.lineWidth = 3; c.lineJoin = 'miter';
  c.beginPath(); c.moveTo(x + 12, y + 2); c.lineTo(x + 23, y + 21); c.lineTo(x + 1, y + 21); c.closePath(); c.stroke();
  label(c, word, x + 33, y + 21, LABEL_FONT(25), rgba(COL.ink));
}

/* ════════════════════════════════════════════════════════════════════════════
   4. FIRING REPLAYS
   Each scene first replays its weapon's own rules to get a schedule: when every shot leaves,
   where heat, spin and ammo stand at each step, and when the weapon locks out. Drawing then
   reads that schedule at the current time, so a prefab change moves the drawing.
   ════════════════════════════════════════════════════════════════════════════ */
// Trigger held from cold until the weapon locks out, then on until it has fully recovered.
// Ports Cooldown (with spin-up), Heat and Rounds(Magazine) at the game's fixed step.
function replayHold(g) {
  const cd = g.cooldown, H = g.heat, R = g.rounds;
  let clock = 0, next = 0, fired = false, spin = cd.spinUpTime > 0 ? 0 : 1, side = 0;
  let heat = 0, last = -100, over = false, ammo = R ? R.maxAmmo : 0, reloading = false, reloadFor = 0;
  const s = { shots: [], heat: [], spin: [], ammo: [], lockT: null, endT: null };
  for (let i = 0; i < 6000 && s.endT === null; i++) {
    if (s.lockT === null && clock >= next - DT / 2) {
      const gap = cd.spinUpTime > 0 ? lerp(cd.coldFireRate, cd.fireRate, spin) : cd.fireRate;
      next = ((!fired || clock > next + DT) ? clock : next) + gap; fired = true;
      s.shots.push({ t: clock, side }); side ^= 1;
      if (H) { heat = Math.min(heat + H.heatPerShot, H.maxHeat); last = clock; if (heat >= H.maxHeat) { over = true; s.lockT = clock; } }
      if (R && --ammo <= 0) { reloading = true; reloadFor = 0; s.lockT = clock; }
    }
    s.heat.push(heat); s.spin.push(spin); s.ammo.push(ammo);
    clock += DT;
    if (cd.spinUpTime > 0) spin = (fired && clock <= next + DT) ? Math.min(1, spin + DT / cd.spinUpTime) : Math.max(0, spin - DT / cd.spinDownTime);
    if (H && heat > 0 && clock >= last + (over ? H.overheatPenaltyTime : H.coolDownDelay) + DT / 2) {
      heat -= H.coolingRate * DT; if (heat <= H.coolingRate * DT / 2) heat = 0;
      if (over && heat <= 0) { over = false; s.endT = clock; }
    }
    if (R && reloading) { reloadFor += DT; if (reloadFor >= R.reloadTime - DT / 2) { reloading = false; ammo = R.maxAmmo; s.endT = Math.max(clock, next); } }
  }
  return s;
}
function finishHold(s, g, k) {
  const flight = (g.proj.maxDistance + k.boltLength) / g.proj.speed, lastShot = s.shots[s.shots.length - 1].t;
  s.len = s.endT;
  s.dead0 = Math.min(s.len, Math.max(s.lockT, lastShot + flight) + 0.25);   // dead time starts once the lane is clear
  return s;
}
const at = (arr, t) => arr[Math.max(0, Math.min(arr.length - 1, Math.floor(t / DT + 1e-6)))];

function rotateToward(hx, hy, dx, dy, max) {
  const ang = Math.atan2(hx * dy - hy * dx, hx * dx + hy * dy), a = Math.max(-max, Math.min(max, ang));
  const cs = Math.cos(a), sn = Math.sin(a);
  return [hx * cs - hy * sn, hx * sn + hy * cs];
}
// Missile.FixedUpdate: proportional navigation on the line of sight, a capped turn, a capped change of speed.
function flyMissile(t0, target, P, hitRadius) {
  const pts = []; let x = 0, y = 0, hx = 1, hy = 0, vx = P.initialSpeed, vy = 0, alive = 0, prev = null, hit = false;
  const maxTurn = P.homingTurnRate * Math.PI / 180 * DT;
  while (alive < P.maxLifetime) {
    const tg = target(t0 + alive), dx = tg.x - x, dy = tg.y - y, d = Math.hypot(dx, dy);
    pts.push([x, y, hx, hy]);
    if (d < hitRadius) { hit = true; break; }
    const lx = dx / d, ly = dy / d, speed = Math.hypot(vx, vy);
    let ex = lx, ey = ly;
    if (prev) {
      const losRate = (prev[0] * ly - prev[1] * lx) / DT, sp = speed > 0.1 ? speed : P.homingSpeed;
      const ax = hx * sp + -hy * P.navGain * sp * losRate * DT, ay = hy * sp + hx * P.navGain * sp * losRate * DT, al = Math.hypot(ax, ay);
      if (al * al > 0.01) { ex = ax / al; ey = ay / al; } else { ex = hx; ey = hy; }
    }
    prev = [lx, ly];
    [hx, hy] = rotateToward(hx, hy, ex, ey, maxTurn);
    const [ux, uy] = speed > 1e-4 ? rotateToward(vx / speed, vy / speed, ex, ey, maxTurn) : [ex, ey];
    const sp2 = Math.min(P.homingSpeed, speed + Math.max(-P.acceleration * DT, Math.min(P.acceleration * DT, P.homingSpeed - speed)));
    vx = ux * sp2; vy = uy * sp2;
    x += vx * DT; y += vy * DT; alive += DT;
  }
  return { t0, pts, endT: t0 + alive, hit };
}

// Display time and scene time differ only in dead time, which compressed timing fast-forwards.
const compressOf = id => KV.global.timing === 'compressed' ? KV[id].deadCompress : 1;
const dispLen = (s, c) => s.dead0 + (s.len - s.dead0) / c;
const toSim = (s, tau, c) => tau <= s.dead0 ? tau : s.dead0 + (tau - s.dead0) * c;
const toDisp = (s, t, c) => t <= s.dead0 ? t : s.dead0 + (t - s.dead0) / c;

// Railguns.FireBeam with DamageController.TakeDamage: the beam strikes nearest-first. A shield soaks what it can,
// the hull takes the rest, and a kill hands its overkill to the next target. A survivor stops the beam.
function fireBeam(damage, range, targets) {
  let remaining = damage, end = range; const hits = [];
  for (const tg of targets.filter(x => x.u <= range).sort((a, b) => a.u - b.u)) {
    const shield = Math.min(tg.shield, remaining), hull = Math.min(tg.hull, remaining - shield), killed = hull >= tg.hull;
    remaining = killed ? remaining - shield - hull : 0;
    hits.push({ ...tg, arrived: shield + hull + remaining, shieldTaken: shield, hullTaken: hull, killed, passedOn: remaining });
    if (remaining <= 0) { end = tg.u; break; }
  }
  return { hits, end, unspent: remaining };
}
const hash = i => { const x = Math.sin(i * 127.1 + 311.7) * 43758.5453; return x - Math.floor(x); };
// A hull that takes an impulse and does not thrust back: it leaves at impulse / mass and coasts under its linear drag.
// How far it has slid s seconds on; the whole slide comes to v0 / drag.
const coast = (v0, drag, s) => s <= 0 ? 0 : drag > 1e-4 ? v0 / drag * (1 - Math.exp(-drag * s)) : v0 * s;

const BUILD = {
  lasers: () => finishHold(replayHold(GAME.lasers), GAME.lasers, KV.lasers),
  turbo: () => finishHold(replayHold(GAME.turbo), GAME.turbo, KV.turbo),
  rippers: () => finishHold(replayHold(GAME.rippers), GAME.rippers, KV.rippers),
  scattergun() {
    const g = GAME.scattergun, k = KV.scattergun, s = finishHold(replayHold(g), g, k), R = g.proj.maxDistance, hull = HULLS.minion, yaws = pelletYaws(g);
    // The target's motion is a list of legs, one per blast that lands. impulse: Pellet.OnHit gives the hull each pellet's
    // knockback along its flight, so a leg starts at speed v and coasts under drag. steps: a leg is a short slide to a set place.
    const legs = [{ t: -1, u: k.targetStart, v: 0 }], leg = t => { let L = legs[0]; for (const x of legs) if (t >= x.t) L = x; return L; };
    const where = t => { const L = leg(t); return L.to === undefined ? L.u + coast(L.v, hull.drag, t - L.t) : lerp(L.u, L.to, k.shoveTime > 0 ? clamp01((t - L.t) / k.shoveTime) : 1); };
    s.hits = [];
    for (const sh of s.shots) {                       // each pull: where its pellets meet the target, which of them land, and what they do to it
      let fly = 0; for (let i = 0; i < 8; i++) fly = Math.min(where(sh.t + fly), R) / g.proj.speed;
      const t = sh.t + fly, pos = where(t), landed = yaws.map(yaw => pos <= R && Math.abs(pos * Math.tan(yaw)) <= k.targetRadius), n = landed.filter(Boolean).length;
      s.hits.push({ t, from: pos, landed, n });
      if (!n) continue;
      if (k.shove === 'steps') { legs.push({ t, u: pos, to: pos + n * k.shovePerPellet }); continue; }
      const L = leg(t), push = yaws.reduce((sum, yaw, i) => sum + (landed[i] ? Math.cos(yaw) : 0), 0) * g.proj.knockback / hull.mass;
      legs.push({ t, u: pos, v: L.v * Math.exp(-hull.drag * (t - L.t)) + push });
    }
    s.where = where; s.finalPos = where(s.len); s.perPellet = g.proj.knockback / hull.mass;
    s.shortT = (s.hits.find(h => h.n === 0) || { t: null }).t;   // the first pull that dies in front of the target
    return s;
  },
  railgun() {
    const g = GAME.railgun, k = KV.railgun, fireT = g.charge.chargeTime, len = fireT + g.cooldown.fireRate;
    const targets = [{ role: 'rock', rock: true, u: k.rockAt, name: 'field rock', hull: k.rockHull, shield: 0 },
                     { role: 'near target', u: k.targetNear, ...HULLS.minion }, { role: 'far target', u: k.targetFar, ...HULLS[k.farHull] }];
    const beam = fireBeam(g.damage, g.range, targets);
    const shows = Math.max(g.visual.fadeTime, beam.hits.some(h => h.killed) ? k.breakTime : 0, beam.hits.some(h => !h.killed) ? KV.global.hitHold : 0);
    const volume = k.rockHull / g.rock.healthPerUnitVolume;   // the rock's true size, for the facts table: a ball of that volume
    return { len, fireT, beam, targets, fragments: rockFragments(k.rockHull), rockVolume: volume, rockRadius: Math.cbrt(3 * volume / (4 * Math.PI)), dead0: Math.min(len, fireT + shows + 0.25) };
  },
  missiles() {
    const g = GAME.missiles, k = KV.missiles, hold = KV.global.hitHold, L = g.lock, comp = compressOf('missiles'), launches = [], locks = [];
    let t = 0.3;
    for (let i = 0; i < Math.min(k.salvo, g.rounds.maxAmmo); i++) {   // the sensor starts a lock only once the launcher can fire
      locks.push([t, t + L.lockOnTime]); launches.push(t + L.lockOnTime + k.pressDelay); t = launches[i] + g.cooldown.fireRate;
    }
    const lenMin = launches[0] + g.rounds.reloadTime * launches.length + 0.3;
    // The target weaves on the shown clock, so fast-forward does not whip it about. Its period is nudged until a
    // whole number of weaves fits the shown loop; the flights depend on the period, so this takes a few passes.
    const A = k.targetWeave, P0 = 2 * Math.PI * Math.max(A, 0.01) / k.targetDrift;
    // It crosses the firing line halfway through the first lock, so the reticle opens inside the lane.
    const cross = (locks[0][0] + locks[0][1]) / 2;
    const weave = P => tt => ({ x: k.targetDist, y: -A * Math.sin(2 * Math.PI * (tt - cross) / P) });
    const fly = P => { const fl = launches.map(t0 => flyMissile(t0, weave(P), g.proj, 1.5)); return { fl, dead0: Math.max(...fl.map(f => f.endT)) + hold + 0.25 }; };
    let P = P0, run = fly(P);
    for (let pass = 0; pass < 8; pass++) { const shown = run.dead0 + (lenMin - run.dead0) / comp; P = shown / Math.max(1, Math.round(shown / P0)); run = fly(P); }
    const cycles = Math.max(1, Math.round((run.dead0 + (lenMin - run.dead0) / comp) / P));
    const len = Math.max(lenMin - 0.25, run.dead0 + (cycles * P - run.dead0) * comp);   // the last hair of drift goes into the loop's tail
    return { len, dead0: Math.min(len, run.dead0), launches, locks, flights: run.fl, targetAt: weave(P), period: P };
  },
  grenades() {
    const g = GAME.grenades, k = KV.grenades, G = KV.global, P = g.proj, Wv = g.wave;
    const dist = Math.min(k.aimDistance, P.maxDistance), burn = P.launchSpeed * P.launchSpeed / (2 * P.brakingThrust);
    const flight = dist <= burn ? 2 * dist / P.launchSpeed : (dist + burn) / P.launchSpeed;     // Grenade.FlightTime
    const press = 0.45, det = press + Math.max(flight, P.armingTime), blastLife = Wv.maxRadius / Wv.expandSpeed;
    const enemy = { x: dist + 6, y: 2 }, friend = { x: dist - 6.4, y: -5.2 };    // both inside the blast, both outside the 4-unit proximity fuse
    for (const who of [enemy, friend]) who.hitT = det + Math.hypot(who.x - dist, who.y) / Wv.expandSpeed;
    // ConcussionWave.Sweep: as the front reaches a hull it gets impulse × Falloff(radius), once, straight out from the centre.
    const out = Math.hypot(enemy.x - dist, enemy.y), hull = HULLS.minion, kick = Wv.impulse * Math.pow(clamp01(1 - out / Wv.maxRadius), Wv.impulseFalloffPower);
    enemy.push = { out, dx: (enemy.x - dist) / out, dy: enemy.y / out, impulse: kick, speed: kick / hull.mass, drag: hull.drag, slide: kick / hull.mass / hull.drag };
    const len = press + g.rounds.reloadTime + 0.3;
    return { len, dead0: Math.min(len, Math.max(det + blastLife + G.blastHold, enemy.hitT + G.hitHold) + 0.25), press, det, blastLife, dist, burn, flight, enemy, friend };
  },
  mines() {
    const g = GAME.mines, k = KV.mines, P = g.proj, B = g.blast, v = g.chase.speed, drag = g.chase.drag, gap = k.pursuerGap, drop = 0.5;
    const slide = a => a >= P.armingTime ? P.dropGap : (2 * P.dropGap / P.armingTime) * a * (1 - a / (2 * P.armingTime));
    const mineU = a => v * a + slide(a);            // units behind the tail, a seconds after the drop; the mine stays put, the ship flies on
    let a = P.armingTime; while (a < P.fuseTime && gap - mineU(a) > P.proximityRadius) a += DT;
    const det = drop + a, detU = mineU(a), blastU = t => detU + v * (t - det);
    let b = 0; const blastLife = B.maxRadius / B.expandSpeed;
    while (b < blastLife && Math.abs(gap - blastU(det + b)) > B.expandSpeed * b) b += DT / 4;
    const stalled = b < blastLife, stall0 = det + b, stall1 = stall0 + B.stallSeconds;
    const lag = s => drag > 1e-4 ? v * s - (v / drag) * (1 - Math.exp(-drag * s)) : 0;        // a ship with no thrust, coasting under drag
    const lagMax = lag(B.stallSeconds), len = drop + g.rounds.reloadTime + 0.3, back1 = len - 0.4;
    const pursuerU = t => !stalled || t < stall0 ? gap : t < stall1 ? gap + lag(t - stall0) : gap + lagMax * (1 - clamp01((t - stall1) / (back1 - stall1)));
    const pursuerV = t => stalled && t >= stall0 && t < stall1 ? v * Math.exp(-drag * (t - stall0)) : v;
    // Streaks drift on the shown clock, so fast-forward does not whip them. They wrap over a span that divides the
    // shown loop's travel, so the loop closes without a jump.
    const comp = compressOf('mines'), dead0 = Math.min(len, stall1 + 0.5), travel = v * (dead0 + (len - dead0) / comp), streakWrap = travel / Math.max(1, Math.floor(travel / 72));
    const shots = []; for (let t = 0.12; t < stall1 + 0.3; t += g.pursuerGun.fireRate) if (!(stalled && B.stallsGuns && t >= stall0 && t < stall1)) shots.push({ t, u: pursuerU(t), rel: g.pursuerGun.speed + pursuerV(t) - v, world: g.pursuerGun.speed + pursuerV(t) });
    return { len, dead0, drop, det, detU, blastU, blastLife, stalled, stall0, stall1, mineU, pursuerU, shots, streakWrap };
  },
};
const SCH = {};
function rebuild() { for (const id of IDS) SCH[id] = BUILD[id](); }

/* ════════════════════════════════════════════════════════════════════════════
   5. SCENES
   Each scene: reach() for the floor bar, draw(S) for the lane, readout(S), caution(S), and two
   stills for the contact sheet. S.t is scene time in seconds, S.tau is shown time.
   S.X(units) and S.Y(units) map the lane to design px.
   ════════════════════════════════════════════════════════════════════════════ */
// Shots along the lane. Each is one flat mark that leaves the muzzle and runs out at the weapon's reach.
function drawBoltStream(S, lateral) {
  const g = GAME[S.id], len = S.k.boltLength, R = g.proj.maxDistance;
  for (const sh of S.s.shots) {
    const age = S.t - sh.t; if (age < 0) break;
    const d = g.proj.speed * age; if (d - len >= R) continue;
    for (const v of lateral(sh)) drawShot(S, SHOT_KIND[S.id], S.X(d - len), S.Y(v), S.X(d), S.Y(v), (len - d) * D.ppu, (R - d + len) * D.ppu);
  }
}
function pelletYaws(g) {                              // Scatterguns.Fire: pellets evenly spaced across the spread
  const half = g.spreadDegrees / 2 * Math.PI / 180;
  return Array.from({ length: g.pellets }, (_, i) => g.pellets > 1 ? lerp(-half, half, i / (g.pellets - 1)) : 0);
}
const boltReach = id => () => ({ to: GAME[id].proj.maxDistance, label: String(GAME[id].proj.maxDistance) });
const heatReadout = S => readoutBar(S, 'HEAT', at(S.s.heat, S.t) / GAME[S.id].heat.maxHeat, S.t >= S.s.lockT);
const lockedOut = S => S.t >= S.s.lockT;

const SCENES = {
  lasers: {
    reach: boltReach('lasers'),
    draw(S) { drawBoltStream(S, () => [0]); drawPlayer(S, S.X(0), S.Y(0)); },
    readout: heatReadout,
    caution: S => lockedOut(S) ? 'OVERHEAT' : null,
    stills: { shot: s => 2.2, catch: s => s.lockT + 1.6 },
  },

  turbo: {
    reach: boltReach('turbo'),
    draw(S) { const h = S.G.gunSpread / 2; drawBoltStream(S, () => [-h, h]); drawPlayer(S, S.X(0), S.Y(0)); },
    readout: heatReadout,
    caution: S => lockedOut(S) ? 'OVERHEAT' : null,
    stills: { shot: s => s.lockT - 0.36, catch: s => s.lockT + 1.2 },
  },

  rippers: {
    reach: boltReach('rippers'),
    draw(S) { const h = S.G.gunSpread / 2; drawBoltStream(S, sh => [sh.side ? h : -h]); drawPlayer(S, S.X(0), S.Y(0)); },
    readout(S) { const R = GAME.rippers.rounds; readoutPips(S, 'ROUNDS', R.maxAmmo, at(S.s.ammo, S.t), 0, { pw: 2, pitch: 4 }); },
    caution: S => lockedOut(S) ? 'RELOADING' : null,
    stills: { shot: s => 1.15, catch: s => s.lockT + 0.9 },
  },

  scattergun: {
    reach: boltReach('scattergun'),
    draw(S) {
      const g = GAME.scattergun, c = S.c, s = S.s, R = g.proj.maxDistance, len = S.k.boltLength, yaws = pelletYaws(g), wing = S.G.enemyLength / D.ppu;
      const shoulder = (SHIP_SHAPES[S.G.shipIcon] || SHIP_SHAPES.arrow)[1];   // the hull's leading edge runs from its nose to here
      drawEnemy(S, S.X(s.where(S.t)), S.Y(0), { idle: 1 });      // each blast that lands shoves it back
      for (let n = 0; n < s.shots.length; n++) {
        const age = S.t - s.shots[n].t, hit = s.hits[n]; if (age < 0) break;
        const d = g.proj.speed * age, a = d - len;
        yaws.forEach((yaw, i) => {
          const cs = Math.cos(yaw), sn = Math.sin(yaw);
          // a landed pellet stops on the target's edge, which runs back from the nose
          const stop = hit.landed[i] ? (hit.from + Math.min(wing * -shoulder[0], Math.abs(hit.from * Math.tan(yaw)) * -shoulder[0] / shoulder[1])) / cs : R;
          drawShot(S, 'pellet', S.X(a * cs), S.Y(a * sn), S.X(d * cs), S.Y(d * sn), -a * D.ppu, (Math.min(R, stop) - a) * D.ppu);
        });
      }
      drawPlayer(S, S.X(0), S.Y(0));
    },
    readout(S) { const R = GAME.scattergun.rounds; readoutPips(S, 'SHELLS', R.maxAmmo, at(S.s.ammo, S.t), 0, { pw: 13, pitch: 19 }); },
    caution: () => null,                              // falling short of the target speaks for itself   // from the first pull that falls short, through the reload
    stills: { shot: s => s.shots[1].t + 0.19, catch: s => s.shots[s.shots.length - 1].t + 0.29 },
  },

  railgun: {
    reach: () => ({ to: GAME.railgun.range, label: String(GAME.railgun.range) }),
    draw(S) {
      const g = GAME.railgun, s = S.s, y = S.Y(0), charging = S.t < s.fireT, age = S.t - s.fireT, beamOn = !charging && age < g.visual.fadeTime;
      if (beamOn) { ink(S, COL.ink, S.k.beamWidth); seg(S.c, S.X(0), y, S.X(s.beam.end), y); }
      for (const t of s.targets) {                    // the beam is instant, so everything it kills breaks on the frame it fires
        const h = s.beam.hits.find(x => x.role === t.role), x = S.X(t.u), rockR = S.k.rockSize, drift = S.tau - s.fireT;
        if (!charging && h && h.killed) {
          if (!t.rock) {                              // a ship flies apart from where its drift had it, and is gone until the loop restarts
            const w = S.G.idleSway > 0 ? idleWave(S, t.u, s.fireT) : { dx: 0, dy: 0 };
            if (age < S.k.breakTime) drawShatter(S, x + w.dx, y + w.dy, { length: S.G.enemyLength, color: COL.enemy[S.G.enemyRed], face: -1 }, age / S.k.breakTime);
          }
          else if (S.k.rockBreak === 'scatter') { if (age < S.k.breakTime) drawBreak(S, x, y, age / S.k.breakTime, COL.rock, rockR, t.u); }
          else for (const fr of s.fragments) {        // a rock leaves smaller rocks, which stay and drift
            const px = x + fr.ax * rockR * 0.5 + fr.dx * fr.speed * drift * D.ppu, py = y + fr.ay * rockR * 0.5 + fr.dy * fr.speed * drift * D.ppu;
            drawRock(S, px, py, rockR * fr.size, false, fr.seed, drift * (hash(fr.seed) - 0.5) * 1.6);
          }
          continue;
        }
        const lit = !charging && h && age < S.G.hitHold;
        if (t.rock) drawRock(S, x, y, rockR, lit); else drawEnemy(S, x, y, { hit: lit, idle: t.u });
      }
      drawPlayer(S, S.X(0), y, { plume: !charging });   // Railguns.CutsEngines: no thrust while charge is above zero
    },
    readout(S) { const charging = S.t < S.s.fireT; readoutRamp(S, 'CHARGE', charging ? S.t / GAME.railgun.charge.chargeTime : 0, charging); },
    caution: S => S.t < S.s.fireT ? 'ENGINES CUT' : null,
    stills: { shot: s => s.fireT + 0.1, catch: s => s.fireT * 0.6, breaking: s => s.fireT + 0.03, broken: s => s.fireT + 0.75 },
  },

  missiles: {
    reach: () => { const r = missileReach(GAME.missiles.proj); return { to: r, label: String(Math.round(r)) }; },
    hitNow: S => S.s.flights.some(f => f.hit && S.t >= f.endT && S.t < f.endT + S.G.hitHold),
    // All four brackets show from the start and close in as the lock builds. When it completes they pop out a fifth and
    // flash white, then hold closed.
    reticle(t, a, b) {
      const R = GAME.missiles.reticle, f = (t - b) / R.flashTime;
      if (t < b) return { scale: lerp(1, R.lockedScale, clamp01((t - a) / (b - a))), white: 0 };
      const pop = f < 1 ? smooth(1 - Math.abs(2 * f - 1)) : 0;
      return { scale: lerp(R.lockedScale, R.flashScale, pop), white: pop };
    },
    draw(S) {
      const c = S.c, s = S.s, G = S.G, tg = s.targetAt(S.tau), tx = S.X(tg.x), ty = S.Y(tg.y);
      drawRing(S, tx, ty, D.shield, COL.blue, G.frameWeight);          // its shield; a direct hit lights the hull and leaves this alone
      drawEnemy(S, tx, ty, { mid: true, hit: this.hitNow(S) });
      for (let i = 0; i < s.locks.length; i++) {      // the lock reticle, as LockOnIndicator shows it: on the target from the lock's start until the launch
        const [a, b] = s.locks[i]; if (S.t < a || S.t >= s.launches[i]) continue;
        const pose = this.reticle(S.t, a, b), half = S.k.reticle * pose.scale, arm = half * GAME.missiles.reticle.arm;
        ink(S, mix(COL.enemy[G.enemyRed], COL.ink, pose.white));
        for (const [sx, sy] of [[-1, -1], [1, -1], [1, 1], [-1, 1]]) { c.beginPath(); c.moveTo(tx + sx * half, ty + sy * (half - arm)); c.lineTo(tx + sx * half, ty + sy * half); c.lineTo(tx + sx * (half - arm), ty + sy * half); c.stroke(); }
      }
      for (const f of s.flights) {
        const age = S.t - f.t0; if (age < 0 || S.t >= f.endT) continue;
        const i = Math.min(f.pts.length - 1, Math.floor(age / DT)), p = f.pts[i], x = S.X(p[0]), y = S.Y(p[1]), L = 17, w = 6;
        ink(S, COL.blue, G.frameWeight); c.lineJoin = 'round';         // the path flown so far: the bend is the homing
        c.beginPath(); c.moveTo(S.X(f.pts[0][0]), S.Y(f.pts[0][1])); for (let j = 1; j <= i; j++) c.lineTo(S.X(f.pts[j][0]), S.Y(f.pts[j][1])); c.stroke();
        c.fillStyle = rgba(COL.ink); c.beginPath(); c.moveTo(x, y); c.lineTo(x - p[2] * L - p[3] * w, y - p[3] * L + p[2] * w); c.lineTo(x - p[2] * L + p[3] * w, y - p[3] * L - p[2] * w); c.closePath(); c.fill();
      }
      drawPlayer(S, S.X(0), S.Y(0));
    },
    readout(S) { const R = GAME.missiles.rounds, a = sequentialAmmo(R, S.s.launches, S.t); readoutPips(S, 'MISSILES', R.maxAmmo, a.count, a.progress, { pw: 26, pitch: 34 }); },
    caution(S) { return this.hitNow(S) ? 'SHIELD SKIPPED' : null; },
    stills: { shot: s => lerp(s.flights[0].t0, s.flights[0].endT, 0.72), catch: s => s.flights[0].endT + 0.3,
              locking: s => lerp(s.locks[0][0], s.locks[0][1], 0.35), locked: s => s.locks[0][1] + GAME.missiles.reticle.flashTime + 0.02 },
  },

  grenades: {
    reach: () => ({ to: GAME.grenades.proj.maxDistance, label: String(GAME.grenades.proj.maxDistance) }),
    flown(s, a) {                                     // Grenade: coast at launch speed, then brake onto the point
      const P = GAME.grenades.proj;
      if (a >= s.flight) return s.dist;
      if (s.dist <= s.burn) return P.launchSpeed * a - 0.5 * (P.launchSpeed * P.launchSpeed / (2 * s.dist)) * a * a;
      const coast = (s.dist - s.burn) / P.launchSpeed; if (a <= coast) return P.launchSpeed * a;
      const b = a - coast; return s.dist - s.burn + P.launchSpeed * b - 0.5 * P.brakingThrust * b * b;
    },
    draw(S) {
      const Wv = GAME.grenades.wave, s = S.s, G = S.G, cy = S.Y(0), wa = S.t - s.det, lit = who => S.t >= who.hitT && S.t < who.hitT + G.hitHold;
      // The blast shoves it straight out from the centre. impulse: the wave's own push on a hull that coasts; it runs on the
      // shown clock, so fast-forward does not whip it. look: a set distance, easing out.
      const p = s.enemy.push, kt = S.t - s.enemy.hitT;
      const slid = S.k.push === 'look' ? (kt <= 0 ? 0 : S.k.shove * (S.k.shoveTime > 0 ? 1 - Math.pow(1 - clamp01(kt / S.k.shoveTime), 3) : 1)) : coast(p.speed, p.drag, S.tau - s.enemy.hitT);
      drawEnemy(S, S.X(s.enemy.x + p.dx * slid), S.Y(s.enemy.y + p.dy * slid), { mid: true, hit: lit(s.enemy), idle: 2 });
      if (S.t >= s.press && S.t < s.det) drawDot(S, S.X(this.flown(s, S.t - s.press)), cy);
      if (wa >= 0 && wa < s.blastLife + G.blastHold) drawRing(S, S.X(s.dist), cy, Math.min(Wv.maxRadius, Wv.expandSpeed * wa) * D.ppu);
      drawPlayer(S, S.X(0), cy);
    },
    readout(S) { const R = GAME.grenades.rounds, a = sequentialAmmo(R, [S.s.press], S.t); readoutPips(S, 'CHARGES', R.maxAmmo, a.count, a.progress, { pw: 22, pitch: 30 }); },
    caution: () => null,                              // friendly fire is left for players to learn, so no friend is staged
    stills: { shot: s => s.press + 0.55, catch: s => s.det + s.blastLife + 0.3 },
  },

  mines: {
    get mirror() { return KV.mines.camera === 'ship'; },   // ship camera: the ship sits at the right edge and the scale runs aft
    reach: () => null,                                // nothing to bar: the mine has no reach, it is left behind
    stalledNow: S => S.s.stalled && S.t >= S.s.stall0 && S.t < S.s.stall1,
    // The pursuer sees the mine and breaks off its line just before the blast reaches it. Stalled, it has no control, so it
    // holds that heading and drifts on, slowing under drag. Once its engines return it steers back onto the line.
    swerve(S, t) {
      const s = S.s, k = S.k, yaw = k.swerveYaw * Math.PI / 180, drag = GAME.mines.chase.drag, t0 = s.stall0 - k.swerveLead, lead = k.swerve * 0.25;
      if (!s.stalled || t < t0) return { off: 0, yaw: 0 };
      if (t < s.stall0) { const p = k.swerveLead > 0 ? (t - t0) / k.swerveLead : 1; return { off: lead * p * p, yaw: yaw * p * p * (3 - 2 * p) }; }
      if (t < s.stall1) {
        const T = s.stall1 - s.stall0, q = drag > 1e-4 ? (1 - Math.exp(-drag * (t - s.stall0))) / (1 - Math.exp(-drag * T)) : (t - s.stall0) / T;
        return { off: lead + (k.swerve - lead) * q, yaw };
      }
      const r = clamp01((t - s.stall1) / 0.8), sm = r * r * (3 - 2 * r);
      return { off: k.swerve * (1 - sm), yaw: yaw * (1 - sm) - 0.7 * yaw * Math.sin(Math.PI * r) };
    },
    draw(S) {
      const g = GAME.mines, B = g.blast, G = S.G, k = S.k, c = S.c, s = S.s, y = S.Y(0), len = KV.lasers.boltLength, nose = 0, tail = engineReach(G, G.shipLength) / D.ppu;   // bolts end where the player's exhaust does
      // World camera: units on the floor scale, so the lane holds still and both ships fly across it. Ship camera: units aft of
      // the player's tail, so the player holds still and streaks drift past. aft(t, u) is the point u behind the tail at time t.
      const world = k.camera !== 'ship', v = g.chase.speed, tailAt = t => world ? k.dropAt + v * (t - s.drop) : 0, aft = (t, u) => world ? tailAt(t) - u : u;
      ink(S, COL.leader, G.frameWeight);              // streaks drifting aft: both ships are flying, and the mine stays where it was dropped
      for (let i = 0, n = world ? 0 : Math.round(k.streaks * s.streakWrap / 68); i < n; i++) {
        const u = ((i + 0.7 * hash(i)) / n * s.streakWrap + g.chase.speed * S.tau) % s.streakWrap - 7, v = (i % 2 ? 1 : -1) * (2 + hash(i + 40) * 5);   // kept off the firing line
        seg(c, S.X(u), S.Y(v), S.X(u + k.streakLength), S.Y(v));
      }
      for (const sh of s.shots) {                     // the pursuer's fire, in the Lasers' shape
        const age = S.t - sh.t; if (age < 0) break;
        if (sh.world * age > g.pursuerGun.maxDistance) continue;
        // a bolt flies level from wherever the pursuer was when it fired; one fired off the player's line during the swerve flies past
        const off = this.swerve(S, sh.t).off, yy = S.Y(off), onLine = Math.abs(off) <= ARROW_HALF * G.shipLength / D.ppu;
        if (world) {                                  // the bolt leaves where the pursuer's gun was, and stops at the player
          const from = aft(sh.t, sh.u), front = from + sh.world * age, b = onLine ? Math.min(front, tailAt(S.t) - tail) : front;
          drawShot(S, 'needle', S.X(front - len), yy, S.X(front), yy, (from - front + len) * D.ppu, (b - front + len) * D.ppu); continue;
        }
        const u = sh.u - nose - sh.rel * age, a = onLine ? Math.max(tail, u) : u, b = Math.min(sh.u - nose, u + len);
        drawShot(S, 'needle', S.X(u + len), yy, S.X(u), yy, (u + len - b) * D.ppu, (u + len - a) * D.ppu);
      }
      if (S.t >= s.drop && S.t < s.det) {             // the mine: a bigger dot as it leaves the tail, with a ring around it once it arms
        const ma = S.t - s.drop, mx = S.X(aft(S.t, s.mineU(ma)));
        if (k.dropFlash > 0 && ma < k.dropFlash) { const f = ma / k.dropFlash; drawRing(S, mx, y, lerp(10, 34, f), COL.ink, G.inkWeight * (1 - f)); }
        drawDot(S, mx, y, 7.5);
        if (ma >= g.proj.armingTime) drawRing(S, mx, y, 14, COL.ink, G.frameWeight);
      }
      const ba = S.t - s.det;                         // the blast stays where the mine was, so it falls aft with the mine
      if (ba >= 0 && ba < s.blastLife + G.blastHold) drawRing(S, S.X(aft(S.t, s.blastU(S.t))), y, Math.min(B.maxRadius, B.expandSpeed * ba) * D.ppu);
      const sw = this.swerve(S, S.t), stalled = this.stalledNow(S), look = k.stallLook, px = S.X(aft(S.t, s.pursuerU(S.t))), py = S.Y(sw.off);
      // it weaves while it chases; the weave fades out as it swerves, and back in once it has steered back onto its line
      const sw0 = s.stall0 - k.swerveLead, idleAmt = !s.stalled || S.t < sw0 ? 1 : S.t < s.stall0 ? 1 - (S.t - sw0) / Math.max(k.swerveLead, 1e-3) : clamp01((S.t - s.stall1 - 0.8) / 0.6);
      drawEnemy(S, px, py, { face: 1, plume: !stalled, angle: sw.yaw, dim: stalled && (look === 'dim' || look === 'both') ? k.stallDim : 0, idle: 3, idleAmt });
      if (stalled && (look === 'sparks' || look === 'both')) {   // ion arcs crawling over the stalled hull, jumping a dozen times a second
        const L = G.enemyLength, cx = px - L / 2;
        ink(S, COL.ink, 2.5);
        for (let i = 0; i < 2; i++) {
          const n = Math.floor(S.tau * 12) + i * 5, an = hash(n) * 6.28, ax = cx + Math.cos(an) * L * 0.7, ay = py + Math.sin(an) * L * 0.55;
          c.beginPath(); c.moveTo(ax - 6, ay + 3); c.lineTo(ax - 1, ay - 5); c.lineTo(ax + 1, ay + 3); c.lineTo(ax + 6, ay - 4); c.stroke();
        }
      }   // it chases, so it points the way the player does
      drawPlayer(S, S.X(tailAt(S.t)) + G.shipLength, y);
    },
    readout(S) { const R = GAME.mines.rounds, a = sequentialAmmo(R, [S.s.drop], S.t); readoutPips(S, 'MINES', R.maxAmmo, a.count, a.progress, { pw: 22, pitch: 30 }); },
    caution(S) { return this.stalledNow(S) ? (GAME.mines.blast.stallsGuns ? 'NO DAMAGE' : 'GUNS STILL LIVE') : null; },
    stills: { shot: s => s.det - 0.22, catch: s => s.det + s.blastLife + 0.15 },
  },
};

/* What drives each scene, for the table beside the focus view. */
const f2 = x => (Math.round(x * 100) / 100).toString();
const FACTS = {
  lasers: s => [['reach', '50 u'], ['bolt speed', '50 u/s'], ['fire rate', '2.5 /s'], ['heat', '15 per shot of 100, sheds 30 /s'], ['overheats', `shot ${s.shots.length}, at ${f2(s.lockT)} s`], ['locked out', `${f2(s.len - s.lockT)} s`]],
  turbo: s => [['reach', '45 u'], ['bolt speed', '65 u/s'], ['fire rate', '5 /s cold → 13.3 /s after 1.5 s'], ['bolts', '2 per shot'], ['heat', '8 per shot of 100, sheds 35 /s'], ['overheats', `shot ${s.shots.length}, at ${f2(s.lockT)} s`], ['locked out', `${f2(s.len - s.lockT)} s`]],
  railgun: s => [['reach', '60 u, instant'], ['charge', '1.0 s, fires at full'], ['recovery', '1.7 s'], ['cycle', `${f2(s.len)} s`], ['engines', 'cut for the whole charge'], ['damage', '75, pierces nearest-first'],
    ['rock here', `${KV.railgun.rockHull} health = ${f2(s.rockVolume)} u³ at 0.5 a unit, a ball ${f2(s.rockRadius)} u in radius: ${Math.round(s.rockRadius * D.ppu)} px at this scale, drawn at ${KV.railgun.rockSize}`],
    ['field rocks', '1 to 152 health, middle 20 to 25; about 87% break to one shot'],
    ...s.beam.hits.map(h => [h.role, `${h.name}, ${h.hull} ${h.rock ? 'health' : 'hull'}${h.shield ? ' + ' + h.shield + ' shield' : ''}: ${f2(h.arrived)} arrives, ${h.killed ? (h.rock ? `breaks into ${s.fragments.length || 'nothing'}, ` : 'killed, ') + f2(h.passedOn) + ' passes on' : 'survives, beam stops'}`]),
    ['beam ends', s.beam.end < GAME.railgun.range ? `at ${f2(s.beam.end)} u` : `at 60 u, ${f2(s.beam.unspent)} damage unspent`]],
  scattergun: s => [['reach', '18 u'], ['pellets', '8 across 20°'], ['pellet speed', '60 u/s'], ['fire rate', '2 /s'], ['magazine', '6 shells, 2 s reload'], ['cycle', `${f2(s.len)} s`], ['pellets landed', s.hits.map(h => h.n).join(', ')],
    ['shove', KV.scattergun.shove === 'steps' ? `${f2(KV.scattergun.shovePerPellet)} u a pellet, a look value` : `500 N·s a pellet on a 650 hull: ${f2(s.perPellet)} u/s each, 0.3 drag`],
    ['target at each pull', s.hits.map(h => f2(h.from)).join(', ') + ' u'], ['target at loop end', `${f2(s.finalPos)} u`]],
  rippers: s => [['reach', '30 u'], ['slug speed', '60 u/s'], ['fire rate', '20 /s, alternating sides'], ['magazine', '48 rounds, 1.5 s reload'], ['empties in', `${f2(s.lockT)} s`], ['cycle', `${f2(s.len)} s`]],
  missiles: s => [['reach', `${f2(missileReach(GAME.missiles.proj))} u`], ['lock', '0.85 s, in a 30° cone'], ['reticle', 'closes 1 → 0.4 over the lock, pops to 0.48 and flashes white for 0.13 s'], ['speed', '1 → 25 u/s at 20 u/s²'], ['turn', '60°/s'], ['rack', '2, one back every 10 s'], ['flights here', s.flights.map(f => f2(f.endT - f.t0) + ' s').join(', ')], ['loop', `${f2(s.len)} s real`]],
  grenades: s => [['lob', 'up to 25 u'], ['blast radius', '10 u'], ['flight', `${f2(s.flight)} s to ${f2(s.dist)} u`], ['blast', '15 u/s, 0.67 s'], ['push', '8000 N·s at the centre, falling to 0 at the rim'],
    ['enemy here', `${f2(s.enemy.push.out)} u out, ValisMinion, 650 mass: ${Math.round(s.enemy.push.impulse)} N·s, ${f2(s.enemy.push.speed)} u/s, ${f2(s.enemy.push.slide)} u slide at 0.3 drag` + (KV.grenades.push === 'look' ? `; shown as a ${f2(KV.grenades.shove)} u look value` : '')], ['rack', '3, one back every 10 s'], ['loop', `${f2(s.len)} s real`]],
  mines: s => [['drop', '1.5 u behind the hull'], ['arms', '0.5 s; trips at 4 u'], ['blast radius', '12 u'], ['stall', `2.5 s, engines${GAME.mines.blast.stallsGuns ? ' and guns' : ''}, no damage`], ['tripped here', `${f2(s.det - s.drop)} s after the drop`], ['rack', '3, one back every 10 s'], ['loop', `${f2(s.len)} s real`]],
};

/* ════════════════════════════════════════════════════════════════════════════
   6. RENDERING
   ════════════════════════════════════════════════════════════════════════════ */
function drawGlass(c, id, tau) {
  const s = SCH[id], comp = compressOf(id), def = SCENES[id];
  const S = { c, id, s, k: KV[id], G: KV.global, comp, tau, t: toSim(s, tau, comp), mirror: !!def.mirror };
  S.ff = comp > 1 && tau > s.dead0 + 1e-6;
  S.X = def.mirror ? u => D.W - D.laneX0 - u * D.ppu : u => D.laneX0 + u * D.ppu;   // mirrored: zero is the ship's tail, units run aft
  S.Y = v => D.laneY + v * D.ppu;
  c.fillStyle = COL.navy; c.fillRect(0, 0, D.W, D.H);
  c.save(); c.beginPath(); c.rect(0, 0, D.W, D.H); c.clip();
  drawFloor(S, def.reach(S));
  c.save(); c.beginPath(); c.rect(0, D.laneTop, D.W, D.floorY - 7 - D.laneTop); c.clip();    // the lane runs from under the readout to the floor; blasts are cut at both
  def.draw(S);
  c.restore();
  def.readout(S);
  drawCaution(S, def.caution(S));
  c.restore();
}
// Draw one glass into a canvas at any size, then the glass's scanlines over it.
function renderGlass(target, id, tau, ox = 0, oy = 0, bw = target.width, bh = target.height) {
  const t = target.getContext('2d'), scale = bw / D.W, G = KV.global;
  t.save(); t.setTransform(scale, 0, 0, scale, ox, oy); drawGlass(t, id, tau); t.restore();
  if (G.scanlines > 0) {
    t.fillStyle = `rgba(0,0,0,${G.scanlines})`;
    for (let y = 0; y < D.H; y += 4) t.fillRect(ox, oy + y * scale, bw, Math.max(1, 1.7 * scale));
  }
}

/* ════════════════════════════════════════════════════════════════════════════
   7. PAGE
   ════════════════════════════════════════════════════════════════════════════ */
const $ = id => document.getElementById(id);
const DPR = Math.min(2, window.devicePixelRatio || 1);
const state = { slot: 'primary', focus: 'lasers', paused: false, taus: {}, cells: {} };
for (const id of IDS) state.taus[id] = 0;

function sizeCanvas(cv, cssW, cssH) { cv.style.width = cssW + 'px'; cv.style.height = cssH + 'px'; const w = Math.round(cssW * DPR), h = Math.round(cssH * DPR); if (cv.width !== w || cv.height !== h) { cv.width = w; cv.height = h; } }

function buildGrid() {
  const grid = $('grid'); grid.textContent = '';
  for (const id of IDS) {
    const b = document.createElement('button'); b.className = 'cell'; b.setAttribute('aria-pressed', 'false');
    const cv = document.createElement('canvas'); cv.width = Math.round(393 * DPR); cv.height = Math.round(148 * DPR);
    const cap = document.createElement('div'); cap.className = 'cap';
    const n = document.createElement('span'); n.textContent = GAME[id].name; const sl = document.createElement('span'); sl.textContent = GAME[id].slot;
    cap.append(n, sl); b.append(cv, cap); b.addEventListener('click', () => focusOn(id)); grid.append(b);
    state.cells[id] = { b, cv };
  }
}

function knobRow(sect, key, onChange) {
  const def = KNOBS[sect][key], row = document.createElement('div'); row.className = 'knob';
  const top = document.createElement('div'); top.className = 'top';
  const name = document.createElement('code'); name.textContent = key;
  const doc = document.createElement('div'); doc.className = 'doc'; doc.textContent = def.doc;
  if (def.opts) {
    const sel = document.createElement('select'); sel.setAttribute('aria-label', key);
    for (const o of def.opts) { const op = document.createElement('option'); op.value = o; op.textContent = o; sel.append(op); }
    sel.value = KV[sect][key]; sel.addEventListener('change', () => { KV[sect][key] = sel.value; onChange(); });
    top.append(name); row.append(top, sel, doc);
  } else {
    const n = document.createElement('input'); n.type = 'number'; n.min = def.min; n.max = def.max; n.step = def.step; n.value = KV[sect][key]; n.setAttribute('aria-label', key + ' value');
    const r = document.createElement('input'); r.type = 'range'; r.min = def.min; r.max = def.max; r.step = def.step; r.value = KV[sect][key]; r.setAttribute('aria-label', key);
    const set = v => { v = Math.max(def.min, Math.min(def.max, Number(v))); if (!Number.isFinite(v)) return; KV[sect][key] = v; n.value = v; r.value = v; onChange(); };
    r.addEventListener('input', () => set(r.value)); n.addEventListener('change', () => set(n.value));
    top.append(name, n); row.append(top, r, doc);
  }
  return row;
}
function knobCount() { let n = 0; for (const sect in KNOBS) n += Object.keys(KNOBS[sect]).length; return n; }
function buildKnobs() {
  const g = $('kglobal'), sc = $('kscene'); g.textContent = ''; sc.textContent = '';
  for (const key in KNOBS.global) g.append(knobRow('global', key, knobsChanged));
  for (const key in KNOBS[state.focus]) sc.append(knobRow(state.focus, key, knobsChanged));
  $('kscenehead').textContent = GAME[state.focus].name + ' knobs';
  $('kcount').textContent = knobCount() + ' knobs in all';
}
function knobsChanged() { rebuild(); layoutFocus(); fillFacts(); }

function layoutFocus() {
  sizeCanvas($('full'), D.W, D.H);
  const w = KV.global.gameWidth, h = Math.round(w * D.H / D.W);
  sizeCanvas($('small'), w, h);
  $('smallcap').textContent = `Game scale, ${w} px wide`;
}
function fillFacts() {
  const id = state.focus, tb = $('facts'); tb.textContent = '';
  for (const [k, v] of FACTS[id](SCH[id])) { const tr = document.createElement('tr'), a = document.createElement('td'), b = document.createElement('td'); a.textContent = k; b.textContent = v; tr.append(a, b); tb.append(tr); }
}
function focusOn(id) {
  state.focus = id; state.slot = GAME[id].slot; state.taus[id] = 0;       // the console starts a weapon's loop from the top
  const order = SLOT_ORDER[state.slot];
  $('wname').textContent = GAME[id].name; $('wpos').textContent = `${order.indexOf(id) + 1} / ${order.length}`;
  $('wdesc').textContent = GAME[id].desc; $('wcatch').textContent = GAME[id].catchLine;
  $('tabPrimary').setAttribute('aria-pressed', state.slot === 'primary'); $('tabOrdnance').setAttribute('aria-pressed', state.slot === 'ordnance');
  for (const k of IDS) state.cells[k].b.setAttribute('aria-pressed', k === id);
  buildKnobs(); fillFacts();
}
function step(n) { const order = SLOT_ORDER[state.slot], i = order.indexOf(state.focus); focusOn(order[(i + n + order.length) % order.length]); }

function exportJson() { $('json').value = JSON.stringify(KV, null, 2); $('err').textContent = ''; $('json').select(); }
function importJson() {
  try {
    const data = JSON.parse($('json').value);
    for (const sect in KNOBS) for (const key in KNOBS[sect]) {
      const v = data?.[sect]?.[key], def = KNOBS[sect][key]; if (v === undefined) continue;
      if (def.opts) { if (def.opts.includes(v)) KV[sect][key] = v; }
      else if (Number.isFinite(Number(v))) KV[sect][key] = Math.max(def.min, Math.min(def.max, Number(v)));
    }
    $('err').textContent = ''; buildKnobs(); knobsChanged();
  } catch (e) { $('err').textContent = 'Could not read that JSON: ' + e.message; }
}
function resetAll() { for (const sect in KNOBS) for (const key in KNOBS[sect]) KV[sect][key] = DEFAULTS[sect][key]; buildKnobs(); knobsChanged(); }

let lastFrame = null;
function frame(now) {
  const dt = lastFrame === null ? 0 : Math.min(0.1, (now - lastFrame) / 1000); lastFrame = now;
  for (const id of IDS) {
    const L = dispLen(SCH[id], compressOf(id));
    if (!(state.paused && id === state.focus)) state.taus[id] += dt * KV.global.timeScale;
    state.taus[id] = ((state.taus[id] % L) + L) % L;
  }
  for (const id of IDS) renderGlass(state.cells[id].cv, id, state.taus[id]);
  const id = state.focus, s = SCH[id], comp = compressOf(id), L = dispLen(s, comp);
  renderGlass($('full'), id, state.taus[id]);
  renderGlass($('small'), id, state.taus[id]);
  if (document.activeElement !== $('scrub')) $('scrub').value = state.taus[id] / L;
  $('tread').textContent = `${state.taus[id].toFixed(2)} / ${L.toFixed(2)} s shown · ${toSim(s, state.taus[id], comp).toFixed(2)} / ${s.len.toFixed(2)} s real`;
  requestAnimationFrame(frame);
}

/* Stills. ?sheet lays out every scene twice, at its shot and at its catch, then any other stills a scene names;
   ?sheet=game does it at game scale.
   ?strip=<id> lays out one scene's loop as ten frames; &span=a,b takes them between two shown times instead.
   The page itself does not need these. */
function drawSheet(mode, stripId, span) {
  document.body.classList.add('sheet');
  const cv = $('sheet'), game = mode === 'game', w = game ? KV.global.gameWidth : D.W, h = Math.round(w * D.H / D.W), cap = game ? 18 : 26, gap = 14;
  const items = stripId
    ? Array.from({ length: 10 }, (_, i) => { const s = SCH[stripId], L = dispLen(s, compressOf(stripId)); return { id: stripId, tau: span ? lerp(span[0], span[1], i / 9) : (i + 0.5) / 10 * L, tag: '' }; })
    : [...IDS.flatMap(id => ['shot', 'catch'].map(tag => [id, tag])), ...IDS.flatMap(id => Object.keys(SCENES[id].stills).filter(tag => tag !== 'shot' && tag !== 'catch').map(tag => [id, tag]))]
        .map(([id, tag]) => { const s = SCH[id]; return { id, tau: toDisp(s, SCENES[id].stills[tag](s), compressOf(id)), tag }; });
  const cols = 2, rows = Math.ceil(items.length / cols);
  cv.width = gap + cols * (w + gap); cv.height = gap + rows * (h + cap + gap);
  cv.style.width = cv.width + 'px'; cv.style.height = cv.height + 'px';
  const c = cv.getContext('2d'); c.fillStyle = '#000'; c.fillRect(0, 0, cv.width, cv.height);
  items.forEach((it, i) => {
    const x = gap + (i % cols) * (w + gap), y = gap + Math.floor(i / cols) * (h + cap + gap), L = dispLen(SCH[it.id], compressOf(it.id));
    renderGlass(cv, it.id, it.tau, x, y, w, h);
    c.setTransform(1, 0, 0, 1, 0, 0);
    c.font = `${game ? 11 : 13}px ui-monospace, Consolas, monospace`; c.fillStyle = '#7f8b9a'; c.textAlign = 'left'; c.textBaseline = 'alphabetic';
    c.fillText(`${GAME[it.id].name}${it.tag ? ' · ' + it.tag : ''}   ${it.tau.toFixed(2)} s of ${L.toFixed(2)} s shown`, x + 2, y + h + cap - 7);
  });
  document.title = 'sheet-ready';
}

window.addEventListener('error', e => { document.title = 'ERROR ' + e.message; const p = document.createElement('pre'); p.className = 'err'; p.textContent = e.message + '\n' + (e.error && e.error.stack || ''); document.body.prepend(p); });

async function start() {
  rebuild();
  try { await Promise.all([document.fonts.load(LABEL_FONT(20)), document.fonts.load(TITLE_FONT(20))]); } catch (e) { /* the page still draws in a fallback face */ }
  const q = new URLSearchParams(location.search);
  if (q.has('timing')) KV.global.timing = q.get('timing') === 'real' ? 'real' : 'compressed';
  for (const pair of q.getAll('set')) {              // ?set=railgun.farHull:rival presets one knob, for stills
    const [path, v] = pair.split(':'), [sect, key] = path.split('.'), def = KNOBS[sect] && KNOBS[sect][key];
    if (def) KV[sect][key] = def.opts ? (def.opts.includes(v) ? v : KV[sect][key]) : Number(v);
  }
  if (q.has('sheet') || q.has('strip')) { rebuild(); drawSheet(q.get('sheet'), q.get('strip'), q.has('span') ? q.get('span').split(',').map(Number) : null); return; }
  buildGrid(); layoutFocus(); focusOn(q.get('focus') in GAME ? q.get('focus') : 'lasers');
  if (q.has('selftest')) selfTest();
  $('prev').addEventListener('click', () => step(-1)); $('next').addEventListener('click', () => step(1));
  $('tabPrimary').addEventListener('click', () => focusOn(SLOT_ORDER.primary[0])); $('tabOrdnance').addEventListener('click', () => focusOn(SLOT_ORDER.ordnance[0]));
  $('pause').addEventListener('click', () => { state.paused = !state.paused; $('pause').textContent = state.paused ? 'Play' : 'Pause'; });
  $('scrub').addEventListener('input', () => { const id = state.focus; state.taus[id] = Number($('scrub').value) * dispLen(SCH[id], compressOf(id)) * 0.9999; });
  $('export').addEventListener('click', exportJson); $('import').addEventListener('click', importJson); $('reset').addEventListener('click', resetAll);
  window.addEventListener('keydown', e => {
    if (/INPUT|TEXTAREA|SELECT/.test(e.target.tagName)) return;
    if (e.key === 'ArrowLeft') { step(-1); e.preventDefault(); } else if (e.key === 'ArrowRight') { step(1); e.preventDefault(); }
    else if (e.key === ' ') { $('pause').click(); e.preventDefault(); }
  });
  requestAnimationFrame(frame);
}
function selfTest() {                              // headless check: steps, export, import, reset, and the derived numbers
  const out = {};
  const seen = []; for (let i = 0; i < 6; i++) { seen.push(state.focus); step(1); } out.primarySteps = seen;
  focusOn('missiles'); const seen2 = []; for (let i = 0; i < 4; i++) { seen2.push(state.focus); step(-1); } out.ordnanceStepsBack = seen2;
  exportJson(); const exported = JSON.parse($('json').value); out.exportSections = Object.keys(exported); out.exportKnobCount = Object.values(exported).reduce((n, o) => n + Object.keys(o).length, 0);
  exported.lasers.boltLength = 5; exported.global.timing = 'real'; $('json').value = JSON.stringify(exported); importJson();
  out.afterImport = [KV.lasers.boltLength, KV.global.timing, $('err').textContent];
  resetAll(); out.afterReset = [KV.lasers.boltLength, KV.global.timing];
  const S = SCH, M = S.missiles, shownM = dispLen(M, compressOf('missiles'));
  out.derived = {
    lasers: { shots: S.lasers.shots.length, overheatAt: S.lasers.lockT, loop: S.lasers.len },
    turbo: { shots: S.turbo.shots.length, overheatAt: S.turbo.lockT, loop: S.turbo.len, shotTimes: S.turbo.shots.map(x => +x.t.toFixed(2)) },
    rippers: { shots: S.rippers.shots.length, emptyAt: S.rippers.lockT, loop: S.rippers.len },
    scattergun: { shots: S.scattergun.shots.length, emptyAt: S.scattergun.lockT, loop: S.scattergun.len, landed: S.scattergun.hits.map(h => h.n), targetAtPull: S.scattergun.hits.map(h => +h.from.toFixed(2)), finalPos: S.scattergun.finalPos, perPellet: S.scattergun.perPellet, shortT: S.scattergun.shortT },
    railgun: { fireAt: S.railgun.fireT, loop: S.railgun.len, beam: S.railgun.beam, fragments: S.railgun.fragments, rockVolume: S.railgun.rockVolume, rockRadius: S.railgun.rockRadius },
    missiles: { reach: missileReach(GAME.missiles.proj), launches: M.launches, flights: M.flights.map(f => [+(f.endT - f.t0).toFixed(2), f.hit]), loop: M.len, shown: shownM,
                weavePeriod: M.period, weavesPerLoop: shownM / M.period, seam: Math.abs(M.targetAt(shownM).y - M.targetAt(0).y),
                locks: M.locks, targetYAtLock: [M.targetAt(M.locks[0][0]).y, M.targetAt(M.locks[0][1]).y, M.targetAt(M.launches[0]).y],
                maxOffNoseDeg: Math.atan2(KV.missiles.targetWeave, KV.missiles.targetDist) * 180 / Math.PI },
    grenades: { burn: S.grenades.burn, flight: S.grenades.flight, det: S.grenades.det, enemyHit: S.grenades.enemy.hitT, friendHit: S.grenades.friend.hitT, push: S.grenades.enemy.push, loop: S.grenades.len },
    mines: { det: S.mines.det, detU: S.mines.detU, stall0: S.mines.stall0, stall1: S.mines.stall1, stalled: S.mines.stalled, streakWrap: S.mines.streakWrap, pursuerAtStallEnd: S.mines.pursuerU(S.mines.stall1 - 0.001), loop: S.mines.len },
  };
  out.shown = Object.fromEntries(IDS.map(id => [id, +dispLen(S[id], compressOf(id)).toFixed(2)]));
  const pre = document.createElement('pre'); pre.id = 'selftest'; pre.textContent = JSON.stringify(out); document.body.append(pre);
}
window.__rangeScenes = { GAME, KNOBS, KV, SCH, rebuild, missileReach };
start();
