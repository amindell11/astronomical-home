# What five ships can take away

Astra, round 1. Toy simulations for the December council. This is a falsification notebook. All flight numbers below come from Petri unless a section explicitly says "derived". Nothing here measures enjoyment.

## The thing I would show the owner

Start with five heavy ships scattered between two rocks, in a gap wide enough to fly through at full speed. Prevent a clean crossing by whatever means physics allows. Let the pilot discover that a full crew can seal the pass, four ships cannot, and the engines still have to hold it against a shove. Then try the same brain on the wrong width of pass. The prediction that it *should* fail is more useful than a screenshot of perfect ranks.

The second bet is a school of salvagers that treat an asteroid like another hunter. If a rock already closes your right turn, why send a pilot there? The third is a distributed sensor that needs two different views to understand a dodge. All three should have a visible failure. Without one the player has little reason to investigate the grouping.

## What I took from this particular game

The [combat notes](doc/design/Design/Gameplay/Combat.md) ask for a deliberate pass down the end of a line and a missile shed by threading asteroids. [The pilot notes](doc/design/Design/Gameplay/AI%20Pilots.md) put reading the fight above skill parity. [The factions](doc/design/Design/World/Factions.md) already give the Bastion a home, a marked approach and people who stay even when afraid. A stationary objective fits *there*. A universal planet-sized line across empty space would be nonsense. The Veil are a distributed body with no irreplaceable center. The Shoal are salvage crews. Calling a suicidal collision a capture would contradict their motive.

October's review in [prior](../prior/Satisfying%20dogfight%20AI%20approaches.md) recommends committed maneuvers, aim parity and a blind player trial. Its most valuable warning here is the aim confound. Better gunnery can make any steering law look brilliant. The council's opus seat flagged the newer predictor. Read-only inspection of origin/main at 37b910985 confirms that Model.InferControl inverts drag and force in the observed body frame and SolverBuffers.RollEnemyTrack advances an inferred control or HoldMotion. The checkout at b19ff3716 has the earlier version. Petri's stock comparison approximates a different predictor. Do not call a win against it a win against Unity.

The current [squad cost](src/Asteroids3D/Assets/Scripts/AI/Navigation/MPC/Cost/Terms/Squad.cs) explicitly prices range, spread, proximity to two neighbors, alignment, speed across the target, escape heading, bearing changes, exposure and cover. Moving those preferences into another chooser would change very little. I want an objective with different mathematics when a mate disappears. The tests below keep the actuator, collision avoidance and gunner common within a comparison. A competitor has to beat both ordinary pursuit and the same law with its *social* part removed.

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

