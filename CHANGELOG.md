# Changelog

## 1.6.0 (2026-12-25)

**Posters you already hung will move.** Every board two or more blocks tall was
hanging too low on its blocks, and now sits where the blocks are. Two-high boards
go up half a block and the big 2:3 goes up a whole block (hung upside down they
go down instead, and hung sideways they go left or right). If you lined one up by eye, take it down and hang it again.

**Update the server and every player together.** There are new blocks and models, so
1.5.2 and 1.6.0 don't mix.

- Fixed the position of the 2x2, 3x2, 3:4, 9:16 and both taller 2:3 posters, and of
  2x2 and 3x2 graffiti. The game hangs a tall model from the middle of its bottom
  block, and the mod wasn't making up for it.
- Every poster now has the same rim on all four sides, 3 cm, like the 1x1. It used
  to be wider at the sides than at the top, or the other way round.
- The 3x2 and large 2:3 posters now fill their blocks like the other sizes. An
  image that is exactly 3:2 or 2:3 loses about 1.5% of its shorter side on them;
  add `fit` to see all of it.
- Graffiti fills its blocks right to the edge, so a 3x2 is exactly as big as six
  1x1 side by side.
- New: type `90`, `180` or `270` after the link or file name to turn the image
  clockwise. `flip` still works and means `180`.
- Turning works on poster walls too: type it on any one poster of the wall and the
  whole picture turns. `flip` used to be ignored there, so a wall with `flip` on
  one of its posters will now show upside down.
- New: 2x3 graffiti.
- New: 1x1 poster and 1x1 graffiti with a half-block offset. They hang half a
  block up from the block you place. Turn the block upside down or sideways to
  shift them down, left or right; the image stays upright. Ones shifted the same
  way still merge into one picture.
- The names now say the size in blocks, with the shape after it where it helps:
  "Kitsune Poster 3x2 (3:2)".
- New: the mod speaks all 13 of the game's languages. Block names and descriptions,
  the settings window, the messages about shared pictures and the
  `[blocked: site]` note on a board all show in each player's own language.
  Console commands stay in English, like the game's own.
- Fixed the "Poster settings" entry in the E menu, which showed the code name
  `blockcommand_TEFeatureSignable:kposters` instead of its name.
- The wide space and wide digits of a Japanese keyboard now work between the link
  and `fit`, `90` and the rest.

## 1.5.2 (2026-12-07)

- Fixed graffiti looking much lighter than the same image on a poster when the
  sun is low (around 05:00 to 08:00 and 20:00 to 21:00). Graffiti drew every
  picture as see-through, and the game lights see-through things in a separate
  pass that takes no shadows: posters went dark under tree and building shadows
  while graffiti beside them stayed bright, up to almost twice as bright.
  Graffiti now takes the same shadows as posters.
- A graffiti picture with no transparency (any JPG, and most PNGs) is now lit
  exactly like a poster.
- A PNG with transparency is now cut out instead of blended: each pixel is either
  shown or hidden. Soft or half-transparent edges become hard edges, and a
  half-transparent picture shows fully or not at all.

## 1.5.1 (2026-12-03)

Runs on game V3.5. Nothing else changed.

- Game V3.5 removed `Log.Error(string)`, `Log.Error(string, object[])` and
  `Log.Exception(Exception)`. A DLL built against V3.4 throws `Method not found`
  when the game initialises the mod, so the mod loaded and then did nothing.
  Error logging now goes through `UnityEngine.Debug`, which reaches the same log
  sink on every version, so this one build serves V3.2, V3.4 and V3.5.

## 1.5.0 (2026-11-13)

- Posters can show image files from your own PC, no hosting needed. Drop a PNG or JPG into `%APPDATA%\7DaysToDie\KitsunePosters\Images`, then type its file name (`cat.png`) on a poster instead of a link. `fit`, `stretch`, `flip` and tiling work the same as with links. File names can't contain spaces.
- Local files can be up to 40 MB, and a picture bigger than 4096px is scaled down to fit instead of being refused, so photos straight off a phone or camera work.
- `kposters images` shows the folder and lists the files in it. `kposters reload` now also picks up files you added or replaced while the game was running.
- In multiplayer the picture is shared. Put a file name on a poster and your game sends the picture to the server, which keeps it with the world save and hands it to every other player when they come near the poster. The sign text becomes `cat.png@` plus a short code that names that exact picture, so replacing your file later doesn't change posters you already made. A big picture is shrunk to 2048px before it's sent.
- Server admins decide whether players can share pictures: the new "Players' own pictures" switch in the Poster settings window, or `kpadmin images on|off`. `kpadmin images list` shows every shared picture with who shared it and when, and `kpadmin images remove <code>` deletes one, takes it off every poster, and refuses it if anyone tries again. `UploadSpaceMB` in Settings.xml caps the space they take (500 MB by default).
- A server pack can still ship pictures for everyone in an `Images` folder inside the mod folder. Those stay plain file names, since every player already has them.

## 1.4.0 (2026-11-03)

- Add the word "flip" after a poster's link to turn its image upside down. It's for the 3:4 poster that was reported showing its image upside down on a wall: the uprighting makes every rotation of a poster on that wall look the same, so rotating it again couldn't put it right. "flip" works on any poster that isn't part of a tiled mural.
- The multi-block posters and graffiti now have advanced rotation like the 1x1 (2x2, 3x2 and the movie-poster shapes). Turned sideways, a portrait poster hangs landscape: the 3:4 board shows a 4:3 image the right way up.
- When a poster's model is turned differently from the rotation stored for its block, a likely cause of an upside-down image, the client log now gets one warning for that poster with both rotations, to help track the cause down.
- imgur image addresses copied by right-clicking an image (`i.imgur.com/<id>_d.webp`) now load: they were a small WebP preview the game can't decode, and are now swapped for the full image. imgur's GIF and video links get a still the same way.

## 1.3.0 (2026-11-01)

- 2:3 posters, the classic movie one-sheet ratio, in three sizes: small (0.5 x 0.75 m, fits in one block), regular (1 x 1.5 m, one block wide and two tall) and large (2 x 3 m). A 2:3 image fills them with nothing cropped. The small one doesn't tile.

## 1.2.0 (2026-11-01)

- Movie-poster shapes: two new poster boards at 3:4 and 9:16, one block wide and two tall. A 9:16 or 3:4 image fills them with nothing cropped.
- The 3x2 poster's and graffiti's image face is now exactly 3:2 (it was a hair wider), so 3:2 images fill it uncropped too.

## 1.1.0 (2026-10-31)

- Posters and graffiti always read right side up on a wall, whichever way they were rotated when placed. Rotating a poster onto a wall used to leave the image upside down (or sideways), and the blank board gave no way to tell beforehand.
- Posters can be picked up: E > Take returns the block to your inventory. Works anywhere you could place one; locked posters only for players allowed to edit them.
- Tiled murals on two of the four wall directions had their columns in reverse order; fixed. Posters placed upside down now tile with upright ones.

## 1.0.1 (2026-10-28)

- Fixed sign text (URLs and plain sign messages on poster and graffiti blocks) drawing on top of everything and showing through walls. Text now respects world geometry like any other object.

## 1.0.0 (2026-10-28)

First release.

- Three frameless poster boards (1x1, 2x2, 3x2), craftable from wood and paper.
- Press E on a placed poster, paste an image link, done: the image downloads on each player's machine, fills the board and is lit by the world. No server-side image packs, no image cap.
- Smart links: imgur pages, galleries and albums resolve to their image; giphy links show the GIF's still frame; anything else that returns a page is resolved through its og:image tag, one hop, allowlist checked.
- Fit modes: the image fills the board by default (centre crop); add the word "fit" or "stretch" after the link to change that.
- Tiling: identical 1x1 posters with the same link, forming a complete rectangle, show one image spread seamlessly across the wall.
- Safety: optional server-side domain allowlist (blocked URLs are rewritten in the sign text itself), per-machine "kposters off" toggle, 5 MB / 4096px / 15 s caps, session and disk caching, admin "kpadmin wipe" with radius.
- Graffiti blocks (1x1, 2x2, 3x2): near-invisible decals that show a transparent PNG straight on the wall, no board behind it. A faint ghost panel marks the empty block and disappears once the image loads. The 1x1 tiles into murals like the posters do.
- A clickable settings window on every poster's E menu: the image toggle for everyone, the allowlist with add/remove buttons for admins, working for remote admins over a small sync package.
- Raises the sign edit window's input cap from 50 to 300 characters (all signs), since image URLs need the room.
