# Test: board positions, sizes, rims, turns and tiling

```
POSTERS_LOOK_MODE=sizes sh tools/look-test.sh
POSTERS_LOOK_MODE=sizes POSTERS_BUILD=old POSTERS_CONTROL_REF=v1.5.2 sh tools/look-test.sh
```

Runs the real client by itself (single player, about three minutes, most of it loading) and writes `look.log` and pictures to `G:\7d2d-posters-client\shots-<build>`. The second line is the control: the released 1.5.2.

It checks, with a tolerance of 2 mm:

- every block in all 16 wall rotations (four walls, each upright, upside down and on both sides): the board is centred on the blocks it occupies (offset boards half a block off), has the right size and the same rim on all four sides, shows its image upright, and can be aimed at on all four corners;
- `90`, `180`, `270`, `flip` and `fit 90` on 1x1 and 3x2 boards, and on 2x2 and 3x2 walls of 1x1 posters and graffiti, with the word on one member or on all;
- offset boards shifted the same way make one picture, ones shifted differently don't.

It sets blocks and text through the game's own calls. Placing by hand, the sign window, floors, ceilings and a second player are not covered.

## Results

2026-12-25, game V3.5.0 (b16): 1.6.0 passes everything.
