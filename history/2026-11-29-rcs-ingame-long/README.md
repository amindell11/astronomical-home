# RCS jet looks in game, round 2: long and skinny

Gameplay at the flight camera's base zoom (ortho half-height 15), 1080p, 30 fps. The ships are the player Valis and a Bastion-dressed Bulwark rival, flown by a scripted pilot through the same moves in each take: strafe left and right, reverse, yaw each way with some thrust (they bank), then forward.

- `rcs-long-side-by-side.mp4`: today | long stub | long fan, at game scale.
- `rcs-long-closeup-2x.mp4`: a 2x crop of the frame centre, stacked (today, stub, fan).
- `rcs-long-{strafe,reverse,turn}-2x.png`: stills from the close-up.
- `rcs-long-stub-all14-lit.png`: all 14 chassis in the neutral lineup, every jet forced to full push, long stub.
- `RcsCompareScenario.cs` and `socket-check.cs` are the throwaway scenario and the socket check.

Jets: `prototype-long` sheets (64x256 frames). The full-push cell is 0.62 x 0.155 world units, about 2x today's puff. The top edge (nozzle end) sits exactly on the socket and the flame runs down the socket's -Y as the camera sees it. Roll jets cant out of the play plane, so their flame points outboard (along the hull side) instead. Today's analog behaviour stays: length scales with push, width with its square root, and the bands and glow fade with opacity (the white core stays). A frame is picked at random 12 times a second.

## Socket check (scratch branch only)

For each chassis, every RCS socket was tested against the hull's top-view silhouette (all hull mesh triangles projected to the play plane, 1 cm grid). The hull edge is the first point along the jet's flame direction where the silhouette ends. Sockets more than 0.02 u off that edge were moved along the push axis only, onto it. Moves over 0.25 u were not made: those sockets sit on a fuselage under a wing or beyond a wingtip, where the silhouette edge is not the visible edge, so they need eyes.

Format: socket: buried|floating distance (old x,y) -> (new x,y), in prefab-root units. `LEFT` means not moved.

### Bulwark
- BowLeft:buried 0.06 (-0.94,0.60)->(-1.00,0.60)
- BowRight:buried 0.06 (0.94,0.60)->(1.00,0.60)
- SternLeft:floating 0.14 (-0.67,-0.53)->(-0.53,-0.53)
- SternRight:floating 0.14 (0.67,-0.53)->(0.53,-0.53)
- BowForwardLeft:floating 0.05 (-0.68,1.24)->(-0.68,1.18)
- BowForwardRight:floating 0.05 (0.68,1.24)->(0.68,1.18)
- RollLeftTop:buried 0.11 (-0.82,0.41)->(-0.93,0.41)
- RollLeftBottom:buried 0.03 (-0.78,-0.17)->(-0.81,-0.17)
- RollRightTop:buried 0.11 (0.82,0.41)->(0.93,0.41)
- RollRightBottom:buried 0.03 (0.78,-0.17)->(0.81,-0.17)

### BulwarkElite
- BowLeft:floating 0.05 (-1.27,0.96)->(-1.22,0.96)
- BowRight:floating 0.05 (1.27,0.96)->(1.22,0.96)
- BowForwardLeft:buried 0.19 (-1.03,1.30)->(-1.03,1.49)
- BowForwardRight:buried 0.17 (1.03,1.30)->(1.03,1.47)
- RollLeftTop:buried 0.09 (-1.27,0.69)->(-1.36,0.69)
- RollLeftBottom:buried 0.06 (-1.10,-0.03)->(-1.16,-0.03)
- RollRightTop:buried 0.09 (1.27,0.69)->(1.36,0.69)
- RollRightBottom:buried 0.06 (1.10,-0.03)->(1.16,-0.03)

### BulwarkMinion
- BowLeft:buried 0.04 (-0.61,0.85)->(-0.66,0.85)
- BowRight:buried 0.04 (0.61,0.85)->(0.66,0.85)
- SternLeft:buried 0.25 (-0.46,-0.06)->(-0.71,-0.06)
- SternRight:buried 0.25 (0.46,-0.06)->(0.71,-0.06)
- RollLeftTop:buried 0.04 (-0.63,0.68)->(-0.67,0.68)
- RollLeftBottom:buried 0.03 (-0.59,0.22)->(-0.62,0.22)
- RollRightTop:buried 0.04 (0.63,0.68)->(0.67,0.68)
- RollRightBottom:buried 0.03 (0.59,0.22)->(0.62,0.22)

### BulwarkRival
- SternLeft:floating 0.07 (-0.60,-0.55)->(-0.53,-0.55)
- SternRight:floating 0.07 (0.60,-0.55)->(0.53,-0.55)
- BowForwardLeft:floating 0.15 (-0.60,1.41)->(-0.60,1.26)
- BowForwardRight:floating 0.15 (0.60,1.41)->(0.60,1.26)
- RollLeftTop:buried 0.06 (-0.84,0.35)->(-0.91,0.35)
- RollLeftBottom:buried 0.03 (-0.78,-0.17)->(-0.81,-0.17)
- RollRightTop:buried 0.06 (0.84,0.35)->(0.91,0.35)
- RollRightBottom:buried 0.03 (0.78,-0.17)->(0.81,-0.17)

### Crimson
- BowLeft:buried 0.03 (-0.64,0.43)->(-0.67,0.43)
- BowRight:buried 0.03 (0.64,0.43)->(0.67,0.43)
- SternLeft:buried 0.05 (-0.35,-0.70)->(-0.41,-0.70)
- SternRight:buried 0.05 (0.35,-0.70)->(0.41,-0.70)
- BowForwardLeft:floating 0.07 (-0.24,0.37)->(-0.24,0.30)
- BowForwardRight:floating 0.07 (0.24,0.37)->(0.24,0.30)
- RollLeftTop:buried 0.09 (-0.67,0.17)->(-0.76,0.17)
- RollLeftBottom:buried 0.08 (-0.57,-0.43)->(-0.65,-0.43)
- RollRightTop:buried 0.09 (0.67,0.17)->(0.76,0.17)
- RollRightBottom:buried 0.08 (0.57,-0.43)->(0.65,-0.43)

### Nightshade
- BowLeft:buried 0.04 (-0.50,0.32)->(-0.54,0.32)
- BowRight:buried 0.04 (0.50,0.32)->(0.54,0.32)
- SternLeft:buried 0.03 (-0.62,-0.33)->(-0.65,-0.33)
- SternRight:buried 0.03 (0.62,-0.33)->(0.65,-0.33)
- BowForwardLeft:floating 0.03 (-0.27,0.52)->(-0.27,0.49)
- BowForwardRight:floating 0.03 (0.27,0.52)->(0.27,0.49)
- RollLeftTop:buried 0.04 (-0.54,0.23)->(-0.58,0.23)
- RollLeftBottom:buried 0.07 (-0.56,-0.23)->(-0.63,-0.23)
- RollRightTop:buried 0.04 (0.54,0.23)->(0.58,0.23)
- RollRightBottom:buried 0.07 (0.56,-0.23)->(0.63,-0.23)

### NightshadeElite
- BowLeft:buried 0.06 (-0.94,0.24)->(-1.01,0.24)
- BowRight:buried 0.06 (0.94,0.24)->(1.01,0.24)
- SternLeft:buried 0.06 (-0.95,-0.59)->(-1.01,-0.59)
- SternRight:buried 0.06 (0.95,-0.59)->(1.01,-0.59)
- BowForwardLeft:floating 0.04 (-0.55,0.56)->(-0.55,0.52)
- BowForwardRight:floating 0.04 (0.55,0.56)->(0.55,0.52)
- RollLeftTop:buried 0.04 (-0.99,0.09)->(-1.04,0.09)
- RollLeftBottom:buried 0.05 (-0.98,-0.43)->(-1.04,-0.43)
- RollRightTop:buried 0.04 (0.99,0.09)->(1.04,0.09)
- RollRightBottom:buried 0.05 (0.98,-0.43)->(1.04,-0.43)

### NightshadeMinion
- BowLeft:buried 0.04 (-0.53,0.33)->(-0.57,0.33)
- BowRight:buried 0.04 (0.53,0.33)->(0.57,0.33)
- SternLeft:buried 0.04 (-0.55,-0.08)->(-0.59,-0.08)
- SternRight:buried 0.04 (0.55,-0.08)->(0.59,-0.08)
- RollLeftTop:buried 0.09 (-0.50,0.26)->(-0.59,0.26)
- RollLeftBottom:buried 0.11 (-0.50,-0.01)->(-0.61,-0.01)
- RollRightTop:buried 0.09 (0.50,0.26)->(0.59,0.26)
- RollRightBottom:buried 0.11 (0.50,-0.01)->(0.61,-0.01)

### NightshadeRival
- BowLeft:buried 0.04 (-0.50,0.31)->(-0.55,0.31)
- BowRight:buried 0.04 (0.50,0.31)->(0.55,0.31)
- RollLeftTop:buried 0.04 (-0.54,0.22)->(-0.58,0.22)
- RollLeftBottom:buried 0.06 (-0.56,-0.21)->(-0.63,-0.21)
- RollRightTop:buried 0.04 (0.54,0.22)->(0.58,0.22)
- RollRightBottom:buried 0.06 (0.56,-0.21)->(0.63,-0.21)

### Valis
- BowLeft:buried 0.20 (-0.53,0.29)->(-0.73,0.29)
- BowRight:buried 0.20 (0.53,0.29)->(0.73,0.29)
- SternLeft:LEFT floating 0.51
- SternRight:LEFT floating 0.51
- BowForwardLeft:buried 0.03 (-0.44,0.38)->(-0.44,0.41)
- BowForwardRight:buried 0.03 (0.44,0.38)->(0.44,0.41)
- RollLeftTop:floating 0.04 (-0.28,0.12)->(-0.24,0.12)
- RollRightTop:floating 0.04 (0.28,0.12)->(0.24,0.12)

### ValisElite
- BowLeft:LEFT buried 0.42
- BowRight:LEFT buried 0.42
- SternLeft:LEFT floating 0.60
- SternRight:LEFT floating 0.60
- BowForwardLeft:LEFT buried 0.40
- BowForwardRight:LEFT buried 0.40
- RollLeftTop:LEFT buried 1.19
- RollRightTop:LEFT buried 1.19

### ValisMinion
- BowLeft:buried 0.03 (-0.33,0.13)->(-0.36,0.13)
- BowRight:buried 0.03 (0.33,0.13)->(0.36,0.13)
- SternLeft:buried 0.03 (-0.48,-0.39)->(-0.51,-0.39)
- SternRight:buried 0.03 (0.48,-0.39)->(0.51,-0.39)
- RollLeftTop:buried 0.23 (-0.14,0.04)->(-0.38,0.04)
- RollLeftBottom:floating 0.05 (-0.14,-0.30)->(-0.09,-0.30)
- RollRightTop:buried 0.23 (0.14,0.04)->(0.38,0.04)
- RollRightBottom:floating 0.05 (0.14,-0.30)->(0.09,-0.30)

### ValisRival
- BowLeft:buried 0.03 (-0.31,0.44)->(-0.34,0.44)
- BowRight:buried 0.03 (0.31,0.44)->(0.34,0.44)
- SternLeft:LEFT floating 0.39
- SternRight:LEFT floating 0.39
- BowForwardLeft:floating 0.03 (-0.26,0.51)->(-0.26,0.48)
- BowForwardRight:floating 0.03 (0.26,0.51)->(0.26,0.48)
- RollLeftTop:LEFT buried 0.68
- RollLeftBottom:buried 0.09 (-0.22,-0.23)->(-0.31,-0.23)
- RollRightTop:LEFT buried 0.68
- RollRightBottom:buried 0.09 (0.22,-0.23)->(0.31,-0.23)

### Vanguard
- SternLeft:buried 0.03 (-0.53,-0.41)->(-0.56,-0.41)
- SternRight:buried 0.03 (0.53,-0.41)->(0.56,-0.41)
- RollLeftTop:buried 0.15 (-0.31,0.15)->(-0.46,0.15)
- RollLeftBottom:buried 0.23 (-0.31,-0.29)->(-0.55,-0.29)
- RollRightTop:buried 0.15 (0.31,0.15)->(0.46,0.15)
- RollRightBottom:buried 0.23 (0.31,-0.29)->(0.55,-0.29)
