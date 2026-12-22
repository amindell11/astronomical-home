# Moments — a faction is how they answer a moment

Twelve moments a player causes or notices with no UI. One line per faction, bodies only. Wants used are only those already on the table: Shoal calf/claim/broke-flee; Bastion wall-that-lets-go/relief/witnessed ground; Veil cold spacing/two-view/catch-the-dead.

| # | Moment | Shoal | Bastion | Veil |
|---|---|---|---|---|
| 1 | **You hurt one** (smoking, worst hull) | Mates converge onto the player→wounded line; a travelling ball forms around the calf | Neighbours step to just in front of the wounded (relief shoulder); the front is re-knit, not thinned | Mates back off the wounded and widen from each other; the wounded is left forward alone as the front sensor |
| 2 | **You kill one** | Nearest ships converge on the wreck and screen *it* — somebody tows, the fight briefly orbits a corpse | The whole wall lets go at once and re-forms at a narrower rock gap it can still span | One ship dives to the death point and sits still in it; the rest spread wider and keep two views on you |
| 3 | **Your gun falls silent** (overheat/reload, in range) | Ranges shrink across the squad — a claim-rush while it's safe | Nothing moves. The wall refuses the gift in formation; stillness is the tell | The ring closes radius but keeps spacing — approach without crowding, a tightening noose of separate ships |
| 4 | **You turn tail** (nose away, range opening) | Everything sprints for your stern quarter; a cluster forms astern | The line advances to its held ground and *halts as one*, letting you leave | No centre chase: two flank shadows pace you abeam at range, keeping crossed bearings |
| 5 | **You vanish behind a rock** | Split to the rock's two exit tangents and wait there — both doors covered | The rock becomes a wall anchor: chain extends rock→nearest-rock across the gap you used | A pair splits to opposite sides of the rock until two independent views of you exist again |
| 6 | **You go limp** (engines cold, drifting, in view) | A slow appraisal creep — orbit tightens ship by ship, salvage manners | The wall recoils half a step intact, noses on you — a free kill smells like a foul | One ship comes very close alone; the rest hang back spread — a sampler and its witnesses |
| 7 | **You hit a rock** | A visible flinch outward; ranges loosen for a breath (damaged goods) | The line takes one step forward in unison — errors are paid for in ground | Spacing unchanged, but every nose snaps to you in the same tick — orientation synchrony |
| 8 | **You dash** | Scatter off the dash line, converge where the dash must end — net at the landing | Local doubling: ships thicken at the dash's impact point, braced side-on | Instant expansion — the ring's radius jumps and your dash crosses empty centre |
| 9 | **Your circle closes** (sustained orbit) | The calf-screen counter-rotates against your orbit — a treadmill | The wall pivots as one rigid gate swung on its rock hinge | One ship stops dead *outside* your circle and stays there, a fixed gun your orbit keeps re-meeting |
| 10 | **You charge one head-on** | The charged ship veers sideways dragging you laterally; cousins cross behind you | The charged ship holds dead still, nose-to-nose; neighbours slide in behind it — a wedge | The charged ship slips sideways into rock shadow; two others appear on your flanks — attention swapped |
| 11 | **You are smoking** (player near death) | Fire slackens; ships take tow corners around you — a pre-salvage box | A slow advance in step, nobody freelancing the execution | Firing almost stops; ships match your velocity alongside at spacing — an escort of a specimen |
| 12 | **You pass through their middle** | Both halves turn inward behind you — a net mouth closing after the fish | The wall folds at its hinge ships into a V behind you — a gate shut | Nobody moves station; all hulls rotate in place to keep views — a turret flock |

## The cut: keep #1 (hurt one), #5 (behind a rock), #4 (turn tail)

Cut criteria, in order: (i) all three pairwise answers differ in a 200 px thumbnail; (ii) the player can cause the moment on demand, repeatedly, in one fight — it is an experiment they can run; (iii) the wrong theory for each answer *loses* (wrong-but-winning audit).

- **#1 Hurt:** converge-ball (Shoal) vs relief-pair doubling at the front (Bastion) vs exile-and-widen (Veil) — centroid moves to the wound, stays on the line, or abandons it. Happens every few seconds. Wrong theories ("always finish the wounded" / "always spread fire") flip by faction — lead's u-dial already showed winning style flipping on this exact line.
- **#5 Rock:** door-pair at tangents (Shoal) vs plug-line between rocks (Bastion) vs split-pair for two views (Veil) — two points, one line, one circle-split. The wrong theory ("unseen = safe, shields back soon") loses three different ways: exits owned, your gap becomes *their* wall anchor, or you were never actually unseen by both.
- **#4 Tail:** astern cluster (Shoal) vs halted line (Bastion) vs abeam shadows (Veil) — chase, stop, pace. The wrong theory ("everything chases; kite forever") loses where there is anything but kills to win (Astra's relic, Neon's salvage), and pacing shadows are pre-positioned against the kite's next turn.

Why the famous one dies: **#2 Kill** is the most noticeable moment in any fight and I wanted it — but Shoal and Veil both *converge on the corpse*, thumbnail twins with different paperwork, and it happens too rarely per fight to teach by repetition. #3/#6/#11 lean on stillness or slackening (absences a blind player attributes to cooldowns), #7 is a flinch-scale signal, #8/#9/#10/#12 are sub-second or strategy-scale rather than glance-scale. They stay in the table as seasoning; the three above carry identity.

## The three, as geometry (buildable; no states, timers, or "then")

Notation from the board only, per ship *i* at solve time: `P̂` perceived player position (`perceive`), `V` perceived player velocity, `W` = alive mate (≠ *i*) with lowest hull fraction, `R` a rock, `Qᵢ` the point ship *i* pays distance to. Where two symmetric points exist, `Qᵢ` is the nearer to ship *i* — assignment by own position, no coordinator. Existing safety/spacing terms spread ships sharing a point.

**Moment #1 — hurt.** One shared segment `P̂→W`; a faction is a station `u` on it: `Q = P̂ + u·(W − P̂)`, term applies to mates of `W` only.
- Shoal `u = 0.55` — the calf screen (already built; lead's shield).
- Bastion `u = 0.9` — relief shoulder, just player-side of the wounded; front doubled, thumbnail reads as a pair, not a ball.
- Veil `u = 1.35` — beyond the wounded; mates use it as their front sensor and stay cold behind it (lead's hide, given to the faction whose bodies are disposable).
*Build this one tonight:* it is lead's existing wounded cost with `u` read from faction instead of variant — three brains, one line of difference each, control = term deleted.

**Moment #5 — behind a rock.** Active exactly when segment `ship→P̂` is currently blocked; `R` = the blocking rock.
- Shoal: `Qᵢ` = nearer of the two tangent points from `P̂` to circle(`R`, radius + 3), pushed 4 u outward along the tangent. One number: **4** (door stand-off).
- Bastion: `R₂` = nearest other rock to `R`; `Qᵢ` = projection of ship *i* onto segment `R→R₂`. One number: **0** (stand *on* the plug line) — Astra's conductance can later choose *which* `R₂`; the moment-answer is just "become the missing wall piece."
- Veil: `Qᵢ` = nearer of `P̂ ± perp(unit(R − P̂)) · 26`. One number: **26** (observer baseline). Two ships taking opposite points restore crossed bearings around the rock.

**Moment #4 — turn tail.** Line = player velocity line through `P̂` along `V̂ = V/|V|` (term vanishes as |V| → 0).
- Shoal: `Q = P̂ − V̂ · 10`. One number: **10** u astern — the claim station, inside harpoon habits.
- Bastion: `G` = segment between the two rocks nearest the mates' centroid; `Qᵢ` = projection of ship *i* onto `G`. One number: **0** u of pursuit past held ground.
- Veil: `Qᵢ` = nearer point on circle(`P̂`, own gun range × 0.8) at bearing `V̂` rotated ±**50°** — ahead-flank pacing stations. One authored number: the angle.

If any of these needs a memory, a phase, or a "then" to work in the build — throw that one out and tell me; that was the test.
