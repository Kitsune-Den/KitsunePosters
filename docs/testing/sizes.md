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

The same day, 1.5.2 as the control: every board two or three blocks high is off its blocks by 0.5 m (large 2:3: 1 m), down when upright, up when upside down, sideways when on its side. Rims are 3 cm on one pair of sides and 4 to 5.3 cm on the other (all but 1x1 and 2x2). Its failures on `90`, `180`, `270` and on `flip` in a wall are the features it doesn't have.
