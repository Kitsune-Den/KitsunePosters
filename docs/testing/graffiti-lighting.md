# Test: graffiti versus poster lighting

Covers the report (Nexus, 2026-12-04) that graffiti images look much lighter than the same image on a poster, but only at certain hours (about 05:00, 06:00, 20:00 and 21:00). The test is hands-off and runs in the real game client.

## Running it

```
sh tools/look-test.sh                          # this checkout's KitsunePosters/KitsunePosters.dll
POSTERS_BUILD=control sh tools/look-test.sh    # the DLL from git HEAD (or POSTERS_CONTROL_REF) as a control
POSTERS_LOOK_HOURS=5,12,21 sh tools/look-test.sh
```

The rig is `G:\7d2d-posters-client`, client only, no ports. The script puts the mod and the driver (`tools/looktest`, mod `zz_PostersLook`, armed by env `POSTERS_LOOK`) in the rig's own `Mods`, so the Steam and AppData `Mods` are never touched. The rig's `ModInfo.xml` gets `-<POSTERS_BUILD>` (default `-fix`) on its version so the client log shows which build ran. It takes about 5 minutes. Results land in `G:\7d2d-posters-client\shots-<build>`: `look.log`, `table.csv`, one picture per side and hour, and the client log.

What the driver does: writes three flat grey test images into the mod's `Images` folder (`lookgrey.png` with no alpha channel, `lookgreyrgba.png` with an alpha channel that is fully opaque, and `lookgreya.png` with an opaque centre in a see-through border). Then it starts single player Navezgane with zombies off and builds a 4x4x4 concrete pillar on a pad. It covers all four sides with a checkerboard of `kitsunePoster1x1` and `kitsuneGraffiti1x1`: rows 1 and 2 show the no-alpha image, row 3 the opaque-alpha one, row 4 the see-through one. For each hour it stands 8 m in front of each side in first person, takes a picture and measures the mean brightness in the middle of every image. The log line gives poster (P), graffiti (G) and G/P per row. A ratio of 1.00 means they look the same.

## Result on V3.5 (b10), 2026-12-05

1.5.1 (control): graffiti read up to 1.86 times as bright as the posters beside it. The gap was biggest when the sun was low and tree shadows fell on the pillar (08:00 east, 21:00 west and south). In the pictures every poster takes the tree shadows and no graffiti does. That is the cause: graffiti drew every image with a see-through (Fade) material, and the game's see-through pass receives no shadows. Over all sides and hours, rows 1 to 3 were off by 11% on average and 53% at worst.

With the fix (`POSTERS_BUILD=cutout` run, zombies off), an opaque image on graffiti uses the poster's own material (render queue 2000, opaque, gloss 0.08), and the see-through `lookgreya.png` uses Standard Cutout (queue 2450, gloss 0.08), both from the log's material lines. Every row now reads 1.00 on almost every side and hour, the see-through row included. Rows 1 to 3 were off by 2.6% on average (11% in 1.5.1), and the see-through row by 3.2% (9%). What is left is a steady few percent on the bottom row at every hour, noon and 22:00 included, so it comes from where the cells sit, not from the time of day. On top of that come a few cells where the edge of a tree shadow fell on one kind and not the other (08:00 east, 21:00 west and south). An earlier run of the opaque-only fix, with zombies on, gave the same numbers for rows 1 to 3; a zombie stood in front of the north side at 17:00 in that one.

| 21:00, west side | |
|---|---|
| 1.5.1: the posters are dappled with tree shadow, the graffiti cells glow | ![1.5.1](../images/graffiti-lighting-1.5.1-21h-west.jpg) |
| Fix: the same shadows fall on every board. In the top row the see-through border is cut away to the concrete behind, and the cell on the right is bright because it sits in a patch of sun (the concrete round it is bright too) | ![fix](../images/graffiti-lighting-fix-21h-west.jpg) |

The price: Cutout shows a pixel or hides it, at alpha 0.5, so a PNG with soft or half-transparent edges gets hard edges, and a half-transparent picture (a faint overlay) shows fully or not at all. An image with no see-through pixels at all is unaffected. Fade is kept only as the fallback for a bundle without the cutout material (a graffiti model with no `CutoutMaterial` child).
