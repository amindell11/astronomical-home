# What five ships can take away

Astra, round 1. Toy simulations for the December council. This is a falsification notebook. All flight numbers below come from Petri unless a section explicitly says "derived". Nothing here measures enjoyment.

## First flight

Start with five heavy ships scattered between two rocks, in a gap wide enough to fly through at full speed. Prevent a clean crossing by whatever means physics allows. Let the pilot discover that a full crew can seal the pass, four ships cannot, and the engines still have to hold it against a shove. Then try the same brain on the wrong width of pass. The prediction that it *should* fail is more useful than a screenshot of perfect ranks.

The second bet is a school of salvagers that treat an asteroid like another hunter. If a rock already closes your right turn, why send a pilot there? The third is a distributed sensor that needs two different views to understand a dodge. All three should have a visible failure. Without one the player has little reason to investigate the grouping.

## What I took from this particular game

The combat notes ask for a deliberate pass down the end of a line and a missile shed by threading asteroids. The pilot notes put reading the fight above skill parity. The faction notes already give the Bastion a home, a marked approach and people who stay even when afraid. A stationary objective fits *there*. A universal planet-sized line across empty space would be nonsense. The Veil are a distributed body with no irreplaceable center. The Shoal are salvage crews. Calling a suicidal collision a capture would contradict their motive.

The earlier dogfight review recommends committed maneuvers, aim parity and a blind player trial. Its most valuable warning here is the aim confound. Better gunnery can make any steering law look brilliant. The council's opus seat flagged the newer predictor. In the newer implementation, Model.InferControl inverts drag and force in the observed body frame and SolverBuffers.RollEnemyTrack advances an inferred control or HoldMotion. Petri's stock comparison approximates a different predictor. Do not call a win against it a win against Unity.

The current squad cost in Squad.cs explicitly prices range, spread, proximity to two neighbors, alignment, speed across the target, escape heading, bearing changes, exposure and cover. Moving those preferences into another chooser would change very little. I want an objective with different mathematics when a mate disappears. The tests below keep the actuator, collision avoidance and gunner common within a comparison. A competitor has to beat both ordinary pursuit and the same law with its *social* part removed.

## Literature and what survived it

### First arrival is not interception

[Huang et al., CDC 2011, equation 7](https://skoge.folk.ntnu.no/prost/proceedings/cdc-ecc-2011/data/papers/1841.pdf) decompose the instantaneous decrease of an evader's Voronoi area into one contribution per pursuer. In their bounded convex polygon, equal speed, velocity-controlled game, only neighbors with a shared boundary have a gradient. The other pursuers get a separate pursuit rule. This matters here because our spare ships would be exactly those zero-gradient agents. [Pierson et al.](https://msl.stanford.edu/papers/pierson_intercepting_2017.pdf) give the facet integral form and show a symmetry trap when there are multiple evaders. [Dorothy et al.](https://arxiv.org/pdf/2111.09205) prove a confinement result for a faster pursuer, simple motion, no obstacles and point capture. [Weiwen Huang et al.](https://arxiv.org/abs/2502.02932) separate open-loop reachability from what a non-anticipating pursuer can enforce. The distinction is essential at a rock.

For constant speeds v and u, a point x is initially the evader's if |x-E|/v < |x-P|/u. Squaring yields a half-plane at equal speeds and an Apollonius circle otherwise. For a ship with linear drag d, constant world acceleration a and no cap, integrate v' = a - d v to get

    x(t) = x0 + B(t) v0 + C(t) a
    B = (1 - exp(-d t))/d,   C = (t - B)/d.

At 1.7 s and d=0.3, B is about 1.33 s and C about 1.23 s². The initial velocity of a Vanguard already moving at 25 contributes about 33 units. A Bulwark minion has 8.8 forward acceleration but only 3.13 to 3.85 sideways. Even a fixed-nose lateral burn buys it at most 4.7 units in that approximation. Speed cap, turning and collisions break the formula. A present-position Voronoi border is an especially poor guess here. I use the flight integrator to create futures. No capture theorem transfers.

[Shishika and Kumar](https://arxiv.org/abs/1909.03989) study a defender constrained to a perimeter. [Yan et al.](https://arxiv.org/abs/2403.06202) distinguish goal visibility from general motion around polygonal obstacles. The useful design move is to specify *what counts as a breach*. A passed checkpoint and a dead intruder can both occur. End the test on the earlier event. Otherwise the defender will get credit for chasing someone down on the wrong side of the line.

### What is being removed?

[Klyubin, Polani and Nehaniv](https://uhra.herts.ac.uk/id/eprint/300/1/901933.pdf) define empowerment as the maximum, over action distributions, of the mutual information between actions and subsequent sensations. In a deterministic finite channel with M distinct observable outcomes the conditional entropy vanishes. H(Y) is at most log2 M and is attained by assigning equal probability to one preimage per outcome. Counting sampled controls double-counts duplicate outcomes. A continuous position channel without observation resolution can even give an unbounded number. The word "empowerment" will not make a count of coarse trajectories a capacity estimate.

[Guckelsberger, Salge and Togelius, experiments II and III](https://arxiv.org/pdf/1806.01387) already made adversaries minimize another agent's empowerment. In one grid example the opponent pushes the player into lava, blocks the return and heals them to retain its own control. It is a beautiful negative control for a designer who assumes this will always kill the player. I want *remaining clean escapes under a stated sampling distribution*. There is no claim to calculate empowerment.

[Li and Cassandras](https://skoge.folk.ntnu.no/prost/proceedings/cdc-ecc05/pdffiles/papers/0968.pdf) optimize joint detection by finite-range sensors. [Zhong and Cassandras](https://people.bu.edu/cgc/Published/TACprint1011.pdf) extend coverage to obstacles and limited fields of view. Replace a point in the plane by one feasible flight b at a stated future time. Give it weight w_b and let q_ib be the soft coverage of ship i. If the sensors fail independently given b, the remaining mass is

    S = sum_b w_b product_i (1 - q_ib).
    S(without i) - S(with i) = sum_b w_b q_ib product_{j != i}(1 - q_jb).

Even if failures correlate, the product defines a smooth union objective. It then loses its probability interpretation. If q is binary this is exact weighted set union. Duplicating a covered route gives zero credit. A rock effectively removes a route before the crews act. Compute the other pilots' residual once per planning instant and the cost per candidate per time is linear in the number of futures, independent of the crew size. Maximizing this sum of marginals simultaneously from identical initial states *still* selects identical routes. Earlier shared plans, staggered solves and the physical spread of the starting positions matter. There is no theorem of convergence when every ship keeps changing its answer.

### Which material would five ships actually be?

[Ferrante et al.](https://iridia.ulb.ac.be/~mdorigo/Published_papers/All_Dorigo_papers/FerTurDorHue2013prl.pdf) found translation and rotation with propulsive agents linked by springs even without heading alignment. [Couzin et al.](https://case.edu/affil/sigmaxi/documents/collectiveMemoryAndSpatialSortingInAnimalGroups_CouzinKrauseJamesRuxtonFranks.pdf) modeled hysteresis in moving groups. [Muro et al.](https://pubmed.ncbi.nlm.nih.gov/21963347/) simulated wolves approaching prey and separating from packmates near it. These are useful warnings. A ring, rotation or persistent alignment is possible with no tactical cause. Seeing one in a trajectory is weak evidence.

[O'Hern et al.](https://arxiv.org/abs/cond-mat/0304421) study the onset of rigidity in packed repulsive particles. Finite systems jam at configuration-dependent densities. [Driscoll et al.](https://www.driscollphysicslab.org/papers/PNAS-2016-Driscoll-10813-7.pdf) change fracture from a localized crack to diffuse failure by reducing rigidity. A chain of five free centers in the plane has ten coordinates, three rigid motions and only four nearest-neighbor distance constraints. At least three internal motions remain. It is a hinged chain even if those four constraints are exact. The ship engines do not supply four magically stiff, unbreakable links. I reject the free lattice story.

There is, however, a finite-size transition that needs no fictitious bond. Inflate two rocks and every defending hull by the radius r of the intruder. Any continuous path of its center crossing an inflated chain must touch something. This is the open-belt connectivity observation in [Kumar, Lai and Arora, section 4.2](https://www.memphis.edu/cs/santosh-kumar/papers/barrier-coverage-mobi-com05.pdf). For circular rocks it applies to the pass between them, with a route around the outside still available. It is a statement about a frozen picture. It neither prevents contact nor stops the pilot pushing the chain apart.

Let W be the rock surface gap and r_i the defenders' radii. A necessary condition, attained for a straight configuration with adequate hull room, follows by projecting onto the line of centers.

    W - 2r <= sum_i 2 (r_i + r).

For W=25, r=1.2 and one Bulwark rival plus four minions, 22.6 <= 25.6. Remove a minion and it becomes 22.6 > 20.6. With five, all six links can have up to 0.5 units of overlapping exclusion on average. With four, at least one of five links must leave a gap of at least 0.4. These are pilot-center clearances. The geometry changes with the intruding ship. The center of a much smaller projectile still fits.


### From clearances to one ship's share of the work

Define g_ij = distance between centers minus both physical radii minus twice the intruder radius. The minimax path value B = min_paths max_edges g is nonpositive exactly when a chain joins the rocks. I measure B independently by Dijkstra with max instead of addition. It is a bad steering signal. In a generic configuration only the two objects adjacent to the worst gap have a first-order effect on B. A literal closed/open indicator is worse. All distant plans tie.

A smooth proxy is the resistance R from rock to rock when link ij has resistance exp(g_ij / s). I use C = s ln R, in world units. This borrows the broad-resistance idea from [Wu et al.](https://journals.aps.org/pre/abstract/10.1103/PhysRevE.71.045101) and the electrical formulation from [Ghosh, Boyd and Saberi](https://web.stanford.edu/~boyd/papers/pdf/eff_res_mtns06.pdf). Neither paper is about flying a line. Here is the finite-graph argument I need.

* Take a path of k edges attaining B. Its series resistance is at most k exp(B/s). Parallel alternatives cannot increase effective resistance.
* Grow the component of the left terminal along edges with g strictly below B. The right terminal is outside. Every one of the m edges crossing this cut has conductance at most exp(-B/s). Short all nodes on each side together to get an upper bound on conductance.
* Hence B - s ln m <= C <= B + s ln k. Decreasing s approaches the bottleneck value. At fixed s, using C as a certificate of closure is unjustified. Only B, using actual positions, certifies it.

Under a unit voltage, effective conductance G minimizes the sum of edge conductances times squared voltage drops over free internal potentials. The derivative of C with respect to g_ij is that edge's share of total power, G_ij (V_i - V_j)^2 / G. Those shares sum to one. Long gaps carrying the only route get attention. Idle links hardly matter. [Doyle and Snell](https://www.cs.cmu.edu/afs/cs/academic/class/15859n-f16/RelatedWork/DoyleSnell.pdf) give the energy principles. In [bridge.mjs](bridge.mjs) I eliminate internal nodes. Removing k adds G_ik G_kj / sum_l G_kl to each surviving conductance ij. Only additions, products and positive divisions are needed. The network is a price on predicted poses. There is no magnetic force in the game.

A cheaper alternative finds the least series resistance of one path. For each instant, remove the acting ship, find distances from each terminal once and try joining them through the candidate. The cost is the smaller of the existing path and min_i(L_i + R_iq) + min_j(R_qj + R_j). If the two partial walks overlap, removing the cycle can only lower cost and the existing-path alternative already covers it. This is exact for *one best series path*. It loses the reward for useful parallel paths. The code retains both versions to measure that difference.

### What did not survive the literature pass?

**An invisible faction.** [Vergassola, Villermaux and Shraiman](https://nemenmanlab.org/~ilya/images/3/3f/Vergassola-etal-07.pdf) select steps by expected reduction of search entropy. A hidden ship maximizing the player's uncertainty about position indefinitely can stay behind a rock. If the camera reports exact visible positions, the entropy of a visible ship's position given that display is zero to screen precision, regardless of the circuitous route it took. [Masters and Sardina](https://ijcai.org/proceedings/2017/610) instead hide the destination until late in an action. That needs two plausible destinations, both valuable. [Mizutani, Chahl and Srinivasan](https://www.nature.com/articles/423604a) reconstructed dragonfly motion consistent with camouflage against a fixed point. A pilot looking down at the arena sees lateral motion relative to the map, which defeats that optical argument. I dropped "maximize ignorance" before building it.

**A shared clock.** [Mirollo and Strogatz](https://epubs.siam.org/doi/10.1137/0150098) synchronize identical pulse-coupled oscillators under specific assumptions. [Degesys et al.](https://people.cs.georgetown.edu/~cnewport/teaching/cosc844-spring17/pubs/synch-desync.pdf) move phase toward the midpoint of neighboring events to spread transmissions. [Herbert-Read et al.](https://www.mbl.ku.dk/jfsteffensen/Publications/ProRoyalSocB_2016_Herbert-Read.pdf) observed alternating sailfish strikes. The injury left by one improved opportunities for others. In this game a single damaging hit resets the shield regeneration clock, and a pilot can benefit from somebody else's previous hit. But a Light Ripper fires every 0.1 s with a 2 s reload and Vanguard needs 4 quiet seconds. In the ideal continuous-contact limit a single accurate gun can suppress regeneration. Adding a pulse protocol could cost shots without changing this. I would reopen it for long reloads with demonstrably intermittent firing opportunities.

**A sensor that moves.** The Veil's own information is better posed. Wonder suggested making an unbroken communications path the prize. I tried two independent views instead. [Bishop et al.](https://www.csc.kth.se/~adrianb/docs/AOAgeometry2007.pdf) use bearing-only localization geometry. A bearing at range r measures the perpendicular component of displacement with Jacobian n^T/r. With additive angular error plus a constant position error, inverse transverse variance scales as a = 1/(1+(r/r0)^2) up to a common factor. For independent observations and isotropic prior b I, write

    J = b I + sum_i a_i n_i n_i^T
    det J = b² + b sum_i a_i + sum_{i<j} a_i a_j sin²(angle_i-angle_j).

Opposite views are collinear and give no new direction. A right angle maximizes the pair contribution when range is fixed. With peers' matrix M already accumulated, the increment in log determinant is log(1 + a_i n_i^T M^-1 n_i). This is the drop in log area of a local Gaussian uncertainty ellipse up to a factor of two. In Petri the actual sensors already see range. I use this only as a steering hypothesis. There is no fictional hidden improvement in accuracy, and a nice triangle that cannot change a fight is a failure.


## Experimental protocol

Petri ran 50 physics steps a second. The reference pilot was a Vanguard with lasers. A crew of five means one rival and four minions unless stated. Use [the sandbox guide](../petri/README.md) for the approximation boundary. Linear drag 0.3, angular drag 3, ship-specific speed and yaw caps, asymmetric thrust and speed-dependent strafe apply during every fight. The default gunner uses reaction delay, correlated aim error at the 1.8 setting and the ship's own facing. The controllers submit forces through thrust, strafe and yaw inputs. Even the most accurate pilot bot must physically turn. Player bots and sensor models are synthetic. Nothing in these data licenses a prediction about a human's win rate.

I used separate random streams for steering samples and pilot aim. The stock "today" brain is a comparison to a sandbox port. The convincing controls are paired changes within my own code. Comparisons use common map and bot seeds. They do not force later actions to match after state diverges. My headings below are deductions or measured Petri observations, not claims about the shipped game.

Within the [shared pilot](pilot.mjs), each ship solves 20 trial control sequences over nine 0.17 s dynamics steps, with two substeps for yaw, every eight ticks. Different ships decide on different ticks. They receive their own delayed sightings and previously broadcast teammate plans within 70 units. They never receive a teammate's target track. A rolled mate plan is time-shifted and extrapolated if it ends early. The controller charges for predicted rock and teammate contacts with a short buffer. Each agent can see the rough map locally. The melt yard assumes prior knowledge of its own approaches. The objective ranks rollouts. Gun decisions and binding motion constraints remain separate.

An early version of the common sandbox used the hidden pilot's actual past motion through rock and one random stream for everything. The lead fixed both before the main comparisons. In the later shared core the sight flag is sampled at 10 Hz but deposits samples at 50 Hz. For the strict rerun, [sight.mjs](sight.mjs) rejects any between-scan report that would already be hidden at capture. Both playable encounters use that version. A no-shooting drill mutes triggers and leaves aim wander and steering on. A “clean” passage in the pass script means no detected body contact or collision damage, not immunity from gunfire.

### Three objectives I would not ship as dogfighters

**Shoal, the unused way out.** In [laws.mjs](laws.mjs) I used 12 trial controls, including the inverse-dynamics estimate from consecutive visible samples. Branches differ in forward, reverse, lateral and yaw commands. A ship tests nominal contact proximity at three future instants. A branch that would already hit a rock has no value there. For separation d I used q = 1 / (1 + (d / 9)^4). These are samples of a response distribution. The soft distance is a proximity score, not a measured hit probability. The same branch can count at multiple times. The control turns the product over other ships into 1. The model does not know an actual future input.

**Veil, the independent view.** Same flight model, one projected target, prior b = .04 and r0 = 18, with blocked bearings worth zero. The control removes the other bearings from M. I measured the mean squared sine of the angle between two simultaneous views among ships within 30 units that reported sight. Each qualifying 0.2 s frame contributes one pair-average. This is a geometric diagnostic conditioned on two available ships. It says nothing about how long that situation lasts.

| Five enemies, seeds 301 through 316 | Team rule | Independent control |
|---|---:|---:|
| Shoal, pair statistic against kiting | .48 | .37 |
| Shoal, kiter clears encounter | 15/16 | 15/16 |
| Shoal, circler clears | 2/16 | 2/16 |
| Veil, pair statistic against kiting | .43 | .15 |
| Veil, kiter clears | 16/16 | 16/16 |
| Veil, circler clears | 12/16 | 13/16 |

The difference is visible to an instrument while the kiter keeps its solution. The lead and Wonder later gave the Veil an actual reconnaissance objective. The distinction matters. Here the only way to win was to kill. Raw data are [net_initial](net_initial.jsonl) and [views_initial](views_initial.jsonl).

**Bastion, the best impact on each route.** A normal inelastic collision in Petri takes fraction (1+e)m_i/(m_i+m_h) of the relative closing component off the pilot, with e=.3. For 800 against 215 the fraction is 1.0246. For equal masses it is .65. I forecast short ballistic closest approach to each branch, giving a closing ship the fraction above times relative speed times R²/(R²+miss²), where R is the sum of radii. Only the improvement over the strongest teammate counted. The control ignored teammates. In [mass_open](mass_open.jsonl), seeds 901 through 932, with and without .35 rocks, the kiter won 63 of 64 with either controller. It died once in the independent condition, timed out once in the team condition. Open-space circling did take more impact damage on average, 26.18 instead of 18.76, but every pilot died either way. A straight sprint through the group was already dangerous against independent pilots. I reject the claim that momentum alone creates purposeful group tactics. The useful collision turned out to be with a friend.

## Bastion at a pass

### An experiment that failed twice before it worked

In [pass.mjs](pass.mjs) the crew starts scattered over 16 units of depth at a pair of rocks. Enemies have eight seconds to assemble before the player advances, with no damage from guns during assembly. The first coarse controller oversteered. With five ships and a resistance scale .55, it covered the 25-unit opening only 28% of the final two seconds over six exploratory seeds. I searched the small [tuning grid](tune.jsonl) on seeds 1 through 8 and kept a .35-unit smoothing distance, .1 control noise and equal time weights. No further tuning on seeds 101 through 132.

* Across 32 new starts the five-person crew covered the pass for 86.7% of the last two seconds. Four covered it for 0%. In the five-person control suggested by Wonder, the rival seeks the center and each minion seeks the rival. That closed the pass for 0% too.
* The pilot survived a straight run through five with all guns live in 9/32. Picking the widest apparent opening instead worked 29/32. Firing at one minion and flying through the hole worked 32/32. The last pilot took 60.6 total damage on average. With enemy guns silent even a straight run worked 32/32 for 50.4 mean damage. Heavy mass taxes a crossing. It does not make a force field.
* The lead replayed the middle runs and found the median opening changed by under one unit. Two nearly identical lines give sharply different clearance numbers. The player needs to see something bigger. [Raw trials](pass_fresh.jsonl) and [width and preparation stress](pass_stress.jsonl) include the misses.

The lead proposed paying only for full closure and providing other passes. That proposal needed a mathematical repair. If the current controller cannot reach a closure within its horizon, every candidate earns zero. The optimizer carries a previous control forward on a tie. The resulting motion can be fast and meaningless. Literal binary pay failed. Retaining conductance at every opening also failed. The crew kept trying to fill a hole that could no longer be closed.

### One scalar that lets go

For a mapped opening j let D_j be the depth it protects ahead of the cargo along the approach. Let C_j be the smooth clearance above. Minimize

    min_j (C_j - D_j)

over openings that still separate the sighted pilot from the cargo **and** have enough total living hull diameter, inflated by the intruder radius, to close. A ship solves this in its own frame with its own estimate of which side the pilot is on. The lead's insight is the geometric feasibility test. The smooth lure is C, not a guessed victory probability or a fallback order. Both quantities use units of distance. The test is only necessary. It ignores arrival time.

The [yard](narrows.mjs) has three physical apertures 14 units apart with widths 25, 20 and 15. The relic slides laterally behind the last. Its pickup diameter, 3.6 units, is itself an opening with zero protected depth, perpendicular to the line from the estimated pilot to the relic. Its endpoints already refer to the pilot center, so they carry zero inflated radius. The same calculation covers them. This rewards blocking a direct pickup. It cannot certify a closed perimeter around the prize. I dropped the direct terminal-to-terminal resistor to avoid a practically flat score when every defender is far from the short pickup diameter.

Removing that last opening makes the score flat for the last pair. In [the first drill](nar_scout.jsonl) they drifted on leftover controls, sometimes straight out of the fight. Paying only the best single ship's distance to the prize left a second drifter. The goal diameter gives both a reason to move. There is no rule for a death, a retreat, a ship number or a final stand. The map and the destination do carry real design work.

| [Three-kill drill](cascade.jsonl), seeds 501 through 532 | Median crew depth 5 s after kill | Same score with impossible spans allowed |
|---|---:|---:|
| Four survivors | 12.10 | .17 |
| Three survivors | 28.20 | .08 |
| Two survivors | 37.44 | .12 |

The player shoots actual minions with lasers, waits nine seconds after each kill, then attacks again. Enemy guns are silent. Both narrower passes closed in 32/32 runs. In the first nine seconds after each of the first two kills, the rock pair with the smallest measured hole changed once, never twice. At eight seconds after kill three both survivors were within 2.48 units of the moving relic on all starts. The [thumbnail](thumbnail.png) is an unlabelled control comparison, not a blind human judgment.

A separate [rank experiment](rival_select.jsonl) used 16 starts per condition. A nonlethal wound to the rival or a minion left the crew at the first pass. Either kill moved it to the ordinary 20-unit pass. At exactly 22.7, a crew with the rival can span 23.0 while four minions can span 22.4. Killing the rival sent them past the second opening. A minion kill kept them there, although it was actually shut just 2% of late frames. This is a poor basis for a rank mechanic. The difference is tiny and the controller cannot exploit the theoretical slack.

### A convincing mistake and an inconvenient shortcut

In [feint.mjs](feint.mjs) the player races toward the outside of the right rock, then dashes back without crossing. Closest center approach to the defended plane is 2.69 units short. While the player remains behind the rock, each ship projects its last sample for up to 1.5 s. For part of a second all five judge the approach already breached. They disagree as separate views return. The group splits and recoils.

The strongest control changes only the side test to use the last observed position. Steering aim still uses the normal forecast. The maximum opening exceeded two units beyond a fit in 28/32 versus 0/32. The player never fired. All 64 pilots survived. The [strict sight rerun](exact_feint.jsonl) again gave 28/32 versus 0/32 with median peak openings 5.42 versus 0. The team shared intended motion but no target information in either version. Compare the [original trials](feint_live.jsonl) and [trajectory image](feint.png). This demonstrates a cause for a mistake. It does not show that using it is optimal.

In [live runs](live.jsonl) with 12 seconds until the relic reaches the furnace, the same 32 random starts gave three pickups for circling, none for kiting, 20 for killing the rival first and 30 for shooting a central minion while advancing. Outside the rocks gave 32/32, taking 40.3 damage on average. An immediate boost outside lowered that to 12.8. Without geometric feasibility the same five policies scored 1, 0, 26, 30, 32. A wrong reading, “they're stuck in place, go around,” keeps winning. The clock and objective beat kiting. The line barely affects the best answer. The Vanguard at top speed covers 14 units in .56 s and the defenders need several seconds to rebuild.

### How often does natural terrain offer this?

In [the census](terrain.jsonl) I used the stock procedural rocks, a roughly 60-unit approach with a clear target and no hand-picked formations. [The scanner](fieldcuts.mjs) keeps pairs on opposite sides whose joining segment crosses the approach in pilot-clear space and is not blocked by another inflated rock. Among 1,000 seeds at normal .35 density, 784 have a spannable pair. The deepest eligible cross section changes by over eight units on the first loss in 235. Only 106 of those moves are to another rock pair. Just **six** maps offer two successive shifts of that size between physical passes. The same number was two at .20 and 19 at .55. This estimates opportunity with the pilot stationary. It guarantees no behavior.

In [96 actual drills](random_drill.jsonl), 83 had an actual kill in both conditions at the same time and ship ID. Seventeen of those showed more than eight units of extra crew depth after five seconds. In [48 live randomized fields](random_live.jsonl), a pilot navigating to the prize while shooting at a visible ship got 32 pickups versus 31 in the control, navigation alone 30 versus 30, and shooting a central minion on the way through 36 versus 37. The natural-field version uses a fixed clear goal and the field's candidate pairs. It is not a replication of the moving belt. I would save the narrowing stands for a fortress with known approaches.


## A crew as the engine

The lead asked what these heavy ships could do when there were no rocks to hold. Wonder proposed an escort with a moving carrier. I tried removing its engine. A rival hull with zero thrust still has the original 800 mass, 1.6 radius, health, shield regeneration, drag, speed cap and ship collisions. Its gun is cold. Four minions start six to fifteen units away at random bearings spread around the hull. Take the rival to the five-unit receiving circle 50 units away. In a contest, the pilot can take it to an equally distant dock on the other side. There is no docking script. Crossing is measured by the center. The disabled body is the only coordination signal.

### Deriving the turn

Let x be the active ship, b the disabled one, g a unit vector pointing from b to its dock, r = |b-x|, n = (b-x)/r and c = n dot g. A normal impulse directed through the disabled hull is useful in proportion to c. For the initial hypothesis, charge a pilot for being far away and on the wrong side by maximizing

    U(x) = c / r = (b - x) dot g / |b - x|².
    grad_x U = (2 c n - g) / r².

Treat b and g as fixed during differentiation. The numerator has length one. A ship directly behind pushes straight toward the dock. From the side the same expression sends it the other way. In the stationary cargo frame put the positive x-axis along g. If θ is the bearing of the pusher about the load, the unit velocity becomes (cos 2θ, sin 2θ). In radial and tangential components these are cos θ and sin θ. Dividing gives dr/dθ = r cot θ and hence r = C |sin θ| on either half-plane. The paths are circles through the load. A pilot does not choose to flank or to shove.

I found a direct precedent after deriving the expression. [Igarashi, Kamiyama and Inami, ICRA 2010, sections III and VI](https://fileadmin.cs.lth.se/ai/Proceedings/ICRA2010/MainConference/data/papers/0366.pdf) derive the same dipole by blending orbit and push, test physical robots and compare against steering toward a point just behind the object. [Their project page](https://www.jst.go.jp/erato/igarashi/en/projects/push/) includes demonstration material. [Chen et al.](https://eprints.whiterose.ac.uk/id/eprint/106369/1/07055285.pdf) use local goal occlusion to transport a much larger body with a swarm. [Gelblum et al.](https://www.nature.com/articles/ncomms8729) found that newly attached ants can steer a group carrying a common load. The transferable idea is that the load itself tells the next contributor what happened. There is no evidence here that a ship thinks like an ant.

A pure dipole has a bad singular case. Directly in front, a pusher flies away forever from a stationary load. Very close to that line, the circle constant can be enormous. In [one ordinary run](haul.png) two minions did nearly all the work and one flew far off. Use the nonnegative directional score instead and soften the distance exponent so the turn still has room.

    U_a = (1 + c) / r^a
    grad_x U_a = ((a + (a+1)c) n - g) / r^(a+1).
    dr/dθ = a r (cos θ - 1) / sin θ
    r = C |cos(θ/2)|^(2a).

In the ideal stationary model this family can only decrease range. The exact forward line has zero gradient. Inertial steering, collisions and radio age break the ideal paths. I compared a=1 and a=1/2. The latter gives a unit direction after normalizing (1 + 3c)n - 2g. This is the **playable** law. I did not find an optimum, and performance changes with speed and hull shape.

[The flight code](dipole.mjs) asks the existing engines to approach the last reported load velocity plus nine units per second along that direction. It uses a 10 Hz local radio position and velocity report within 70 units, extrapolated for at most .6 s, and each tug samples at its own offset. It points the nose toward required acceleration. The gunner keeps its ordinary delayed estimate and wander, so a passing shot can still go off. A velocity controller turns requested acceleration into finite thrust and strafe commands. The sandbox integrates forces and resolves ordinary hull collisions. There is no extra force on the cargo, pusher assignment, formation target, shared path or repair procedure. The pressure can hurt an ally.

### What actually moves the hull?

Exploration varied the speed, pursuit direction, crew count and nose control. [The original 16-seed scan](flow_scout.jsonl) suggested nine units per second. In a separate sample of 64 starts, one pusher using the original dipole delivered 54 times in the open and 38 among rocks, two delivered 63 and 59, four delivered 63 and 61. Four did not provide twice the useful work of two. [Full stress data](flow_stress.jsonl).

In [a further 64 starts](bounded.jsonl), mean maximum separation of any crew member from the load fell from 33.45 to 17.87 in open space with a=1/2. Deliveries went from 64 to 63. The a=1 variant delivered 51. In the final [independent sample](confirm.jsonl), seeds 1701 through 1764, the following all used the same 20 second budget, throttle controller and initial positions.

| Four tugs and one disabled rival | Arrived, open | Arrived, .35 rocks | Mean elapsed seconds, open, including timeouts | Mean damage to cargo from crew, open |
|---|---:|---:|---:|---:|
| Bounded curve | 63/64 | 62/64 | 8.00 | 3.28 |
| Seek a point .85 contact distances behind | 38/64 | 36/64 | 15.03 | 12.60 |
| Seek the load center | 1/64 | 1/64 | 19.77 | 22.90 |

Only 1.69 of the four tugs, on average, actually touched the cargo before the bounded run ended in the open. The offset pilots averaged 3.70 and spent much more time pressing together. Concentrating more pilots at the load often spun it off course. See [the matched paths](bounded.png). The center-seeking control is intentionally weak. The more meaningful challenger is the offset aim, which is told the correct side and fails despite getting more pilots in contact.

In [the original drag and speed stress](flow_limits.jsonl) on .35 rock fields with the dipole, varying every cap between .75 and 1.5 times normal gave 47 or 48 deliveries of 48 at drag .3. At drag .1 it fell to 38 to 42. More momentum is harder to redirect. Longer radio intervals, a smaller delivery target and removing the tangential motion are tested separately in [flow_extra](flow_extra.jsonl). With a three-unit dock and .1 s radio periods, the original dipole delivered 48/48 versus 9/48 with only signed radial approach. Reversing or alternating pair resolution in [the collision-order check](flow_order.jsonl) changed full-speed player recoveries in open space from 32/48 to 32 and 30. A simple behind-point player got 7, 5 and 3.

### Why a pilot might care

Recovery has to be worth something. A crew bringing its captain home may be a chance to take a living witness, a surrender or information that goes with the pilot. These are proposals for an optional encounter. They do not change the established champion's passage. If blowing up the ship is the only goal, there is an embarrassingly good solution. The pilot who simply aimed lasers at the disabled ship destroyed it in 50/64 open trials and 46/64 rocky trials with the bounded curve. Do not make the hull indestructible just to protect the idea.

With the intact recovery objective, destroy either side's prize and neither collects it. I counted who got the load, hull destruction, pilot death and timeout separately. [The player policies](reclaim.mjs) include a strong controller that copies the original dipole, commands a relative approach speed of 25, steers through normal yaw and uses no gun or dash. “Gentle” uses 12. The behind-point control uses the same 25, with a different approach direction. The pilot sees through clear lines and extrapolates a recent cargo observation when hidden. Stock circle and kite use the common sandbox bots. These bots are controls, not estimates of a human.

| [Seeds 1801 through 1864](confirm_live.jsonl), 30 s | Recovered, open | Recovered, .35 rocks | Crew delivered, open | Pilot deaths, open |
|---|---:|---:|---:|---:|
| Curve around and push | 44 | 25 | 10 | 4 |
| Gentle curve | 33 | 29 | 30 | 0 |
| Aim at a point behind | 4 | 4 | 40 | 19 |
| Fly around to the back, then press | 18 | 10 | 34 | 12 |
| Circle and fire | 0 | 0 | 51 | 0 |
| Kite and fire | 0 | 0 | 47 | 0 |

Circle and kite never make a serious attempt to collect, so zero recoveries are partly in the test. A stronger comparison is what happens to the *same kiter* if we change only how the escorts push. The offset crew loses the rival to destruction 45 times in open space. The curve crew loses it 17. This is a real change in play under a fixed kill metric. It says little about a dedicated marksman.

The gun is a substantial part of the price. With [gun-owned yaw](nose.jsonl) the same full-pressure pilot recovered 0 and died 62 times in the open. With thrust-owned yaw it recovered 44 and died 4. A stationary observer saw the crew take 15.59 seconds with gun-owned yaw and 8.93 with [thrust-owned yaw](nose_free.jsonl), with timeouts included. The motor action and inability to fire are the same decision. Firing opportunistically at a target that happens to be straight ahead still uses Petri's imperfect gunner.

An illustrative seed, 1839, was chosen after looking at outcomes. All four escorts lived. At 13.50 s the disabled ship center passed 5.19995 units from the center of a five-unit dock. The pilot then took it all the way to the other dock in 5.94 s. Replay unchanged to 13.00 s and release the controls. The crew docks at 13.72 s. [Close-up](release.png), [the return trip](near-miss.png), [release-time sweep](coast_check.jsonl). Calling this a rehearsed bluff by the pilot would be false. The controller had the same pressure objective throughout.


## Would a person be able to do it?

A pressing robot that can only be beaten by another pressing robot is a bad result for this game. The time sensitivity is large enough to reverse the verdict.

I rounded thrust and strafe to keys, sampled the pilot's commands every 100 ms, held them, added an independent Gaussian mouse heading error with a 5 degree standard deviation on each update, and delayed the commands. The ordinary yaw servo still runs at 50 Hz. These are stress levels, not a model fitted to people. Command age is the added delay **plus** time since the last update. In [the first attack](delayed.jsonl) full-speed recoveries fell from 44/64 to 23 with quantization, noise and holding alone, to zero with another 100 ms delay. This exposed an unstable feedback loop. Facing the acceleration required *a moment ago* turns the main engine the wrong way on contact.

I tried [keeping the cursor on the load](keys_scan.jsonl), then [estimating contact a short time ahead](forecast_keys.jsonl). For steering only, project both centers by their current velocities. Aim still uses the current visible load. [On 64 new starts](keys_fresh.jsonl), with 100 ms added delay and the cursor on the load, projecting .25 s ahead took recoveries from 1 to 42 in open space and from 0 to 17 with rocks. At 200 ms extra delay every variant tested still recovered zero. The exact result depends on this particular pilot. It warns against requiring a precise steering reversal.

### Which physical contact helps?

The lead asked for a mechanical solution. I left the pilot's input and errors unchanged across each comparison. First I changed just the ordinary target radius and adjusted inertia by radius squared. In [32 exploratory starts](big_scan.jsonl), delayed full pressure with .25 s projection yielded zero for ordinary radii 1.6 through 4. Only a huge radius of 8 recovered 13. At that size the spawn distribution changes too. I would not inflate an entire hull fivefold.

[collar.mjs](collar.mjs) adds a solid rim whose contacts are the same for both sides. Shots still interact with the original inner hull. The physics runs after the common step in batches and on the next act call in the interactive version, before the next integration. The interactive player's command can therefore use a pose one physics tick earlier. The common contacts, gun hits and rock collisions remain enabled. The extra rim gets two alternating sweeps over nearby active ships and rocks. This is a toy rigid-body extension, not a claim that Petri or Unity ships already have that collider or that material. The round rim uses the inertia of a disk at unchanged mass. A single additional collision is computed as follows.

* With normal n pointing from the disabled body A to the other body B, let u be the relative contact-point velocity of B minus A. It includes angular velocity at the contact. Let a and b be the two lever arms, and × the planar scalar cross product.
* For a closing contact, j_n = -(1+e)(u·n) / (1/m_A + 1/m_B + (a×n)²/I_A + (b×n)²/I_B). Apply equal and opposite impulses with the associated torques. Recompute the relative velocity. Petri's ship restitution e is .3.
* For perpendicular unit tangent t use the same effective inverse mass with t substituted for n. Divide -u·t by that inverse mass and limit its magnitude to μ j_n. This is the standard Coulomb friction bound. There is no side selection or target assistance. Increasing μ lets a pilot transmit some tangential momentum before sliding off. [Baraff's notes on nonpenetration constraints](https://www.cs.cmu.edu/~baraff/sigcourse/notesd2.pdf) give the rigid-body impulse derivation. These trials use the simple sequential approximation, not a simultaneous solution for the whole pack.

The tested alternatives included a rounded box and a ring of six round lugs, both free to rotate. [fork.mjs](fork.mjs) tried two tip contacts on every active ship's nose, applying torque to the pusher when it hit off center. In that probe the tips interact only with the disabled body's rim. The guns and the rest of the ships use normal hull contacts. This isolates the grip effect. It is unsuitable as a drop-in physics patch. Most wide forks jam the crew even before a player arrives. At 2 units of forward reach with tips 1.65 units either side, only 1/24 unopposed deliveries succeeded. [Exploration](fork_scan.jsonl), [unopposed](fork_free.jsonl), [shape sweep](collar_scan.jsonl). The early rim scans count inner-hull contacts only in the pusher diagnostics. Their outcome codes use the full physics. Later rim runs count rim contacts too.

I retained the three-unit round rim with μ=.25. A larger radius and very sticky material often stalled the unopposed crew. The following are [fresh paired runs](grip_fresh.jsonl) on seeds 3001 through 3064, including a [no-intervention check](grip_watch.jsonl). Keys update every 100 ms and take another 200 ms to arrive. Mouse noise is unchanged. “Gentle” and “full” refer to the requested relative approach speed, 12 or 25. On each row the controller and its heading errors are identical between the two materials.

| Number out of 64, same three-unit rim | Smooth | μ=.25 |
|---|---:|---:|
| Full pressure, no lead, recovered | 0 | 2 |
| Full pressure, .25 s lead, recovered | 0 | 22 |
| Gentle pressure, no lead, recovered | 0 | 12 |
| Gentle pressure, .25 s lead, recovered | 0 | 32 |
| Unopposed crew delivered | 64 | 55 |

Among those 55 seeds where even the grippy crew delivered unopposed, the gentle pilot with .25 s lead still recovered 29. The benefit is not explained by the nine unopposed stalls. The pilot without prediction gained 11 recoveries on those same 55. A few surviving controls matter as much as the best cell.

* [A second sample](grip_order.jsonl) of 64 starts at 3101 with strict visibility, delayed gentle steering and .25 s lead got 26 versus 0 in open space. Reversing pair order gave 29 versus 0. Alternating gave 28 versus 0. At .35 rocks the corresponding scores were 12, 8 and 13 against zero for all three smooth controls.
* [Menu callback order](menu_test.jsonl) is slightly different. I exercised the actual playable brain with a pilot generating its commands before the previous contact was resolved. In the same second sample, the grippy pilot recovered 23/64 in open space and 16/64 in rocks, against 0 in both smooth controls. This is still a simulation. Only an actual flight can judge the feel.
* [One or four solver sweeps](grip_repeat.jsonl) instead of two gave 25 or 27 recoveries in open space. At μ=.15 it was 11 or 14. At μ=.4 it was 19 either way. The coefficient needs tuning in the actual physics engine.
* [The same noisy pilot with both materials](grip.png) shows how a miss of the orange circle can become a long recovery. This comparison uses the expanded contact geometry. The original 0.20-unit save did not.

I would fly both variants. A player picking a line a quarter second ahead can succeed in the model. I have no evidence yet that a person recognizes that action, can execute it, or enjoys it. Full pressure has an obvious physical cost, especially in rocks. A fight that requires continual sub-ship corrections could make the data look interesting and feel like wrestling the controls.

### The approach was doing more work than I realized

The main trials stage blue at (28, -25), already on the orange dock's side of the load. The initial intercept matters. In [48 runs from each of four quadrants](start_angle.jsonl), a full-pressure pilot approaching from the near side recovered 33 from below and 35 from above. Coming from the far side (x = -28) it recovered 3 and 4. With [delayed, gentle contact and grip](start_grip.jsonl), the scores were 18 and 17 versus zero twice.

In [64 fresh starts from behind](pass_back.jsonl) I sent blue past one shoulder until it had a two-unit lead, then asked it to use the identical delayed shove. Recoveries rose from 2 to 25 below the approach axis, and 2 to 27 above it. Spending a dash on that approach gave 21 and 24. The dash in this comparison is delayed and quantized to one of eight local directions. Inspecting the control exposed an important weakness. The plain dipole pilot can swing 70 units wide before it gets close enough to make contact. In [a stronger control](approach.jsonl), flying straight toward the load until within five units, then using that same gentle shove, scored 21 and 30. I cannot say overtaking beats that simple policy. The transferable advice is to close first and start steering for contact only once the load is near.

### Additional falsifications requested during the round

**Radio silence.** The first feint already used separate observations of the pilot. I also removed teammate plans, restricted peer sensing to direct sight and used linear motion for observed peers. This opened more than two units in [31/32 of the original starts](isolated.jsonl), then [32/32 fresh starts at 3201](feint_cover.jsonl), versus 0/32 on the last-sighted side rule both times. On those fresh starts the crew with motion broadcasts opened 27/32. Median peak opening was 12.69 units without radio, 5.28 with plans. A ship may lose a wingman behind a rock and underestimate the group's span. Holding the preflight span fixed at 25.6, restoring mate positions and omitting only their intended motion still produced [32/32 openings, median 9.03](isolated_control.jsonl). No messages about the pilot are required. [One more control](isolated_control.jsonl) kept the five-ship span fixed even while mates themselves were occluded. Without their plans, openings still appeared in 32/32 with median 9.33 units for direct peer visibility and 9.03 with all peer positions known. Losing sight of a teammate is not required for the effect. A sight system that continues reading the pilot through the rock would remove this particular mistake.

**Long kite.** Neon proposed backing away to 49 units, within the Vanguard laser's nominal reach, and the lead added it to the common tests. My [49-unit policy](range.mjs) uses the same target refresh, cost, range and trigger as Neon's. I initialized the entire encounter before bot targeting. Across 64 seeds starting at 8001, normal rocks, 90 s cap, the crew delivered [46 at 49 units and 39 at 38](range_stock.jsonl). With the contact rim it delivered [37 and 36](range_grip.jsonl). Every pilot survived. None recovered the prize. That says the prize makes survival insufficient. It does not demonstrate that the crew can kill a kiter.

### Cost and parts

I timed the entire decision call for nine enemies on one Node process at below-normal priority with the ordinary 50 Hz physics world. The timing test holds the population constant, keeps guns silent and restores health for timing only. The carry uses one disabled rival and eight active tugs. The pass uses all nine active defenders. The timings exclude rendering and include no Unity jobs or Burst measurements. [Raw samples](final_timing.json) include the cost with physics as well. Browser UI and input are outside the figures.

| Nine bodies, 650 timed ticks after 120 warmup ticks | Mean ms per tick | 95th percentile ms |
|---|---:|---:|
| Bounded push and aiming | .030 | .052 |
| Bounded push with the contact rim | .033 | .060 |
| Passes, 20 samples, 9 steps, one solve per ship every 8 ticks | .579 | 1.146 |
| Same planner and safety with chase | .207 | .447 |

A fuller 128 samples, 10 steps and one solve every two ticks averaged [14.26 ms for the pass rule versus 10.98 for chase](fullcost.json). Without pruning it was 48.46. Runtime varies with machine load. These cost timings rule out blindly multiplying the prototype's solves. In [the pruning implementation](narrows.mjs), removing the acting ship gives an upper bound on the remaining cost of a particular opening. The sum of possible conductances at either terminal bounds the best improvement through another. If the latter cannot win, I can skip it exactly. [verify.mjs](verify.mjs) checks matching costs on 4,000 random candidate poses. The [one-path approximation](timings.json) also runs cheaply, but the displayed yard uses the exact network.

The carry needs a tagged disabled body, two destinations, a local report, a direction formula and one approach speed. It drops the squad shape objective for the pushers. The contact variant adds one collider, a friction coefficient and rotational inertia. In a game engine I would first try an ordinary collider and material. The pass needs named or detected openings, a length scale, a coverage calculation and the local track used to decide which side is still worth defending. Neither needs a move table. Neither free-fight result supports removing the existing dogfighter until another objective is actually present.

### Decision

Fly the rescue first. The best test is to let a player who has seen none of this try it with both surfaces in randomized order, on the same terrain and starting layout. Ask what the crew was doing before showing the overlay. Did the player understand that killing the disabled pilot would lose the prize? Can they repeat a recovery without resting on the fire button? If they cannot, keep the rescue as an enemy action the player can interrupt and discard the requirement to take a hull home intact. The narrowing passes are a distinct fortress experiment. Their most transferable result is the mistake in cover. None of these laws learns from repeated habits. The pilot gets paid less for circling only because the objective keeps moving.

