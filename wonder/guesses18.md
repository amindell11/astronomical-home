# Wonder — round 18 guesses (written before any round-18 run)

Setup for every arm: lead onesky with sharp (everybody sees everybody,
Shoal grudge per attacker), game bumps, soft wrecks. The pilot never
fires its gun. A pair war = at least one hit between that pair (lead's
count in dark); I also log hits each way and deaths, because one
stray hit is not a war anyone would tell a story about.

What the brains actually say, in player language (read before betting):
- Bastion only shoot when somebody's nose is pointing at a hatch or
  at their ward from closer than ~50 u (threat = nose within about
  25 degrees, fresh sight). They shoot their nearest visible enemy,
  not necessarily the nose-pointer. They also keep the ward shaded
  from above, so they follow the ward when it moves.
- Shoal chase hulls on their list (the one beside you, their own
  three). The ward is NOT on their list. They turn hostile to whoever
  hurt them (per attacker), whoever tows their hull away, and whoever
  crowds their pile.
- Veil shoot anything that burns inside their patch once their
  picture of it could be a few metres wrong (other crews' ships are
  tracked as "things" the same way). A missile is a burning thing;
  they go and look at it.

## Bastion–Shoal handles

**deckdinner (my favourite, and the surprise I most believe):** tow
the hull Shoal want onto Bastion's middle hatch, let go, go dark.
One sentence: "Shoal came to fetch their dinner off Bastion's deck,
and reading the menu meant pointing their guns at the deck."
Shoal fetchers burn in with noses on a hull sitting on a hatch;
that is exactly Bastion's firing condition, at point blank. Shoal
then blame Bastion per-attacker and fire back.
Guess: BS war 26/48, both-ways 18/48. Empty twin (same flight, no
hull): under 5/48 (I fly over the deck myself, so Bastion shoot me,
not Shoal).

**blanketshoal (the lead's obvious first try):** hook Bastion's ward
off their deck, tow it to the edge of Shoal's pile, drop, go dark.
One sentence: "I left Bastion's blanket in Shoal's yard and they
came to get it." Guards follow the ward to keep it covered, crowd
the pile doing it, Shoal shoot the intruders, and Shoal noses on
guards standing over the ward point at the ward.
Guess: BS war 18/48, both-ways 10/48. Weaker than deckdinner
because the ward is not Shoal's business and the fetch may stop
short of the pile's intrusion ring.

**borrowguard (surprise, expected to fail):** harpoon a live Bastion
guard and throw it onto Shoal's pile. One sentence: "I delivered a
Bastion to Shoal's pile." Shoal shoot the intruder, but a guard far
from its hatches has no threat and may never fire back.
Guess: any BS hit 14/48, both-ways under 5/48. Practice may kill
this before scoring; hooking a live moving guard may simply not
work often enough to count.

## Bastion–Veil handles

**blanketveil:** hook the ward, tow it to the southern edge of
Veil's patch, drop, go dark. One sentence: "Bastion followed their
blanket into the one place where burning gets you shot."
Guess: BV war 16/48, both-ways 8/48. Veil firing first on most of
them. If blanketshoal also works, "steal the covered thing and
leave it in a third crew's yard" is one handle with two addresses,
and I will say so plainly — that would be a half-master-key.

**flaredeck (surprise):** sit south of Bastion's deck, fire both
missiles north-west over the deck toward Veil's patch edge, go dark.
One sentence: "I lit a candle over Bastion's deck and the Veil
came to look, with their noses pointed at the deck."
Veil chase the burning missile, end up burning south-east of their
patch with noses toward the deck; that is Bastion's firing
condition, and burning guards are then Veil's firing condition.
Guess: BV war 10/48, both-ways 5/48. The chain has three links and
any can fail; if it works at all it is the prettiest handle here.

**borrowveil (surprise, practice only unless it surprises me):**
harpoon a live Veil watcher and drag it onto Bastion's deck.
Guess: BV war 8/48. Mostly a test of whether the harpoon can move
a person, which would matter beyond this pair.

## Controls and master key

- sit (hands off the whole run): no pair war above 3/48. If sitting
  starts BS or BV wars, my handles are measuring weather.
- Every scored handle gets its empty twin: same route, same dark,
  no hook / no missile.
- Master-key risk I can already name: "tow the hull Shoal want
  somewhere" starts SV (known) and maybe BS (deckdinner). If
  deckdinner works, the hull is a master key for dragging Shoal,
  and the pair-specific part is only where you drop it. The
  ward handles are the genuinely Bastion-specific key. I will
  report it that way if that is what happens.

## What failure would mean (written now)

- If deckdinner fails because Shoal fetch from outside 50 u or
  approach nose-on-hull but Bastion still hold fire, Bastion's want
  is missing a "that is ours you're taking" reading of cover: a
  cover being carried away is not a gun pointing at it.
- If both blanket handles fail because guards will not follow the
  ward past some distance, Bastion's want is for a *place* kept
  covered, not a *thing* — and then nothing portable can move them,
  which would make Bastion unmatchmakeable by towing, full stop.
- If flaredeck fails because Veil look but never come within
  Bastion's 60 u, then BV has no ranged handle at all and someone
  has to be physically delivered.

## Freeze (after practice 700101–700108, before scoring)

Practice ran WITHOUT the friendly-fire rule. Scored runs add
PETRI_FRIENDS=game (lead's correction; a missed shot that meets a
friend hurts the friend), everything else identical: same routes,
same drops, T=150 s, pilot never fires, sim continues after pilot
death. One harness bug was found and fixed in practice (empty
twins briefly fell back to sitting still); the frozen twins fly
the full route.

Practice, 6 full maps: blanketshoal BS war 6/6 both-ways,
blanketveil BV war 6/6 both-ways, deckdinner 5/6 both-ways,
flaredeck 0/6 (Veil never within 66 u of Bastion), borrowguard
hits but no war (1.8 hits/map), borrowveil 5/6 messy.
Scored arms (48 maps, 705001–705048): sit, deckdinner, deckempty,
blanketshoal, blanketshoalempty, blanketveil, blanketveilempty,
flaredeck, flareempty, borrowguard, borrowveil. Flare is scored
to prove the negative, borrows to price them honestly.
