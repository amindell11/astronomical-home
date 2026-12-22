// Numbers read from the game's assets on 2026-12-22. Forces are newtons, angles degrees, as authored.
const S = (mass, inertia, maxSpeed, maxYawRate, fwd, rev, yawTorque, minStrafe, maxStrafe, hull, shield, regenDelay, regenRate, radius) =>
  ({ mass, inertia, maxSpeed, maxYawRate, fwd, rev, yawTorque, minStrafe, maxStrafe, hull, shield, regenDelay, regenRate, radius, linearDrag: 0.3, angularDrag: 3 });
export const SHIPS = {
  Vanguard:         S(215, 210.8, 25, 185, 7700, 1600, 15417, 3872, 4840, 100, 50, 4, 10, 1.2),
  Crimson:          S(215, 190,   28, 265, 5544, 1150, 14354, 3996, 4928,  75, 35, 2, 18, 1.1),
  ValisMinion:      S(215, 100,   33, 145, 5400,  750,  6084, 1280, 1600,  35,  0, 0, 0, 1.0),
  ValisRival:       S(215, 130,   31, 175, 6825, 1170,  9545, 1976, 2470,  70, 40, 4, 10, 1.2),
  BulwarkMinion:    S(800, 289,   19, 110, 7040, 1375, 12964, 2502, 3080,  55,  0, 0, 0, 1.3),
  BulwarkRival:     S(800, 315,   20, 125, 8125, 1875, 16741, 3047, 3750, 125, 65, 5, 10, 1.6),
  NightshadeMinion: S(215, 203,   22, 210, 3680,  960,  7429, 1751, 2160,  20,  0, 0, 0, 1.0),
  NightshadeRival:  S(215, 203,   24, 215, 5700, 1500, 11408, 2724, 3360,  65, 35, 3.5, 12, 1.2),
};
// kind 'heat' locks out at max heat until it has cooled to zero; 'mag' reloads when empty; 'rail' charges, then hits instantly.
export const GUNS = {
  Lasers:        { kind: 'heat', dmg: 24,  rate: 0.4,   speed: 65, range: 58, heat: 15,   cool: 36, delay: 0.2 },
  TurboLasers:   { kind: 'heat', dmg: 4,   rate: 0.075, speed: 52, range: 40, heat: 5.25, cool: 38, delay: 0.1 },
  Rippers:       { kind: 'mag',  dmg: 6,   rate: 0.068, speed: 60, range: 30, ammo: 40, reload: 1.5, spread: 5 },
  LightLasers:   { kind: 'heat', dmg: 15,  rate: 0.5,   speed: 50, range: 50, heat: 15,   cool: 30, delay: 0.2 },
  LightRippers:  { kind: 'mag',  dmg: 4,   rate: 0.1,   speed: 60, range: 30, ammo: 24, reload: 2 },
  RivalRippers:  { kind: 'mag',  dmg: 6,   rate: 0.11,  speed: 60, range: 30, ammo: 32, reload: 1.8 },
  BastionTurbo:  { kind: 'heat', dmg: 3.5, rate: 0.12,  speed: 65, range: 45, heat: 8,    cool: 35, delay: 0.1 },
  VeilRail:      { kind: 'rail', dmg: 50,  rate: 2.2,   range: 60, charge: 1.3 },
};
export const AIM = {
  minion: { delay: 0.42, wander: 6.5, start: 14, tighten: 4.5 },
  rival:  { delay: 0.28, wander: 3.2, start: 7,  tighten: 3 },
};
export const FACTIONS = {
  shoal:   { minion: ['ValisMinion', 'LightRippers'],      rival: ['ValisRival', 'RivalRippers'] },
  bastion: { minion: ['BulwarkMinion', 'LightLasers'],     rival: ['BulwarkRival', 'BastionTurbo'] },
  veil:    { minion: ['NightshadeMinion', 'LightRippers'], rival: ['NightshadeRival', 'VeilRail'] },
};
