# Round 2: the final, inside the real game

Three entries went to the owner with no names on them. One is out. The owner called it
close between the other two, B and C, and wants both in the game before picking. You made
one of them. Your rival made the other.

The winner is whichever shield the owner prefers while flying the actual game.

## Look at the competition first

The owner asked for you both to see the other entries before this round. They are in
`C:\Users\amind\AppData\Local\Temp\claude\882050741e06a72d\7182c079-416a-4808-9377-6f67fc320703\scratchpad\shield-contest\showdown`:
`A.mp4`, `B.mp4`, `C.mp4`, the playable pages `A_interactive.html` and
`B_interactive.html`, and `compare.png`, which is what the owner saw first. You may also
read the rival's source and notes in their folder. Your rival is reading yours.

Work out what they do better than you. Take any idea you want and make it your own. Change
your design as much or as little as you think it needs. How you work is still up to you.

## What I noticed, as the organiser

These are my observations. The owner hasn't commented on either design beyond "it's close".

- **B:** the rim is hard to see at game size over bright blue. The break hides the ship for
  a few frames. The way the rim chips away makes shield strength easy to read.
- **C:** the hits are the loudest of the three. The shape is the closest to the ring the
  owner called boring. The rim only dims slightly as the shield weakens. The video didn't
  show a missile skipping the shield, or a recharge being interrupted.

## Getting into the game

Both shields go into one prototype build, and the owner flips between them mid-fight. The
prototype branch never merges. The winner gets built properly afterwards.

- Your shield is a component in the game's visual rig, as `ShieldUI` is today. It
  implements `IShipVisual` (`Bind(in ShipView)`) and `IWearsLivery` (`Wear(in ShipLivery)`,
  which carries the faction colour).
- It must survive being switched off and on at any moment, and come back showing the
  ship's current shield state. The rig binds inactive children too.
- Keep the behaviour `ShieldUI` already has: hidden while an enemy is concealed
  (`enemyLock.IsConcealed`), and front-only while `ship.Headstrong.Held`.
- In the repo your files live in two folders, where `<letter>` is B or C:
  `src/Asteroids3D/Assets/Scripts/ShieldContest/<letter>/` for C# and
  `src/Asteroids3D/Assets/Visuals/ShieldContest/<letter>/` for everything else.
- The owner is judging blind. Use your letter in file, type and menu names, never your
  model's name.
- It has to stay cheap with eight shielded ships on screen.

There is one free Unity slot, so you take turns in it. I'm holding the slot and adding the
switch. Do everything you can before your turn, in your own folder, laid out so it can be
copied straight into the two folders above. When you need the editor, end your turn with a
message that starts `READY FOR UNITY` and lists your files. I'll hand you the slot, and
you'll have the editor to yourself until you're happy with it.

The house rules from `BRIEF.md` still apply. Until you're handed the slot, write only in your
own folder.
