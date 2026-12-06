# #2014: sustained flight audio before and after

Real FMOD 2.04 Unity PlayMode batch output (`ASTRO_FMOD_OUTPUT=WAVWRITER`), stereo PCM 16-bit / 48 kHz. These WAVs are excerpts of `fmodoutput.wav`, not regenerated audio. The event sequence is ship directional thruster, engine, missile flight, grenade flight, grenade braking thruster; each plays, pauses, and resumes. The running periods are 0.7 s and the pause period is 0.7 s, except the grenade flight pause in 02 and 03 is 5 s to distinguish sustained reverb from a decay tail. The first test ends around 12 s in 01 and around 16 s in 02/03. The later UI tests are not included.

- [01-before.wav](01-before.wav): original banks and original pause bus call. The two grenade loops are audible throughout pause.
- [02-routing-only.wav](02-routing-only.wav): grenade loops routed to World/Weapons, before the separate World-only Reverb return was paused. The quieter wet loop persists across the full five-second pause.
- [03-fixed.wav](03-fixed.wav): complete fix, using the same clock/audio hold as the actual pause and pick screens. All five loops pause and resume.

Measured directly in the writer's PCM (rounded):

| Capture | Grenade flight interval | RMS | Peak sample |
| --- | --- | --- | --- |
| 01 original | 8.2–8.6 s, pause | -19.5 dBFS | 8484 |
| 02 routing-only | 8.2–12.6 s, pause | -41.9 dBFS | 1131 |
| 03 complete | 8.2–12.6 s, pause | silence (all samples zero) | 0 |
| 03 complete | 13.0–13.4 s, resumed | -19.6 dBFS | 8361 |

The actual Escape/Resume integration test (including a repeated pause), two mod station picks, and the overlapping clock/audio holds all passed in the final capture run. One separate armory fixture failed its existing control-enable assertion after a temporary fixture repair; it is tracked in #1947, not part of this change. The clips give an owner an independent ear check while the measured output proves the world sound no longer sustains during the pause.
