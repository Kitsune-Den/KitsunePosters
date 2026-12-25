# KitsunePosters

Craftable poster blocks for 7 Days to Die that display any image from a URL. Press E on a placed poster, paste an image link, and the poster shows it. No server-side image packs, no 69-image vanilla pool, no 255-paint cap: every player decorates with their own images and the server owner does nothing.

## How it works

The poster block is a sign under the hood (`TEFeatureSignable`), so the URL rides vanilla's own sign text: synced to every client and saved with the world, with zero custom netcode. A Harmony postfix on `TEFeatureSignable.RefreshTextMesh` spots an http(s) URL in the sign text on a `kitsunePoster*` block, downloads the image client side, hides the text mesh, and parents a textured quad to the text anchor. Ordinary signs are untouched.

- Session + disk cache (`<user game data>/KitsunePosters/`), keyed by URL hash. Each image downloads once per machine, ever.
- Caps: 5 MB per image, 4096px max dimension, 15 s timeout, PNG/JPG only. Failures show the sign text again so the URL can be fixed, and the URL is not retried that session.
- Dedicated servers skip the rendering (no renderer there); the server syncs sign text like always and enforces the allowlist.

## Languages

Every text players see is in the game's 13 languages. The source is `tools/loc/<language>.json`; `python tools/build_localization.py` checks the files against `english.json` and writes `Config/Localization.csv`, so edit the JSON, not the CSV. Text the code shows goes through `PosterText`. Reasons a picture can't be shared, and `[blocked: host]`, travel and are logged in English; each client translates them when it shows them. A new reason needs a constant and a key in `PosterText.ReasonKeys`. Console output stays in English. `POSTERS_LOOK_MODE=languages sh tools/look-test.sh` shows all of it in the real client, one language after another.

## Local image files

A sign text token that is a bare image file name (`cat.png`, also `local:cat.png` or `file:cat.png`; PNG/JPG, no spaces) names a file on the player's own machine instead of a URL (`PosterLocal`). It is looked up, ignoring case, in `<user game data>/KitsunePosters/Images/` first (created at startup, survives mod updates), then in `Images/` inside the mod folder, so a server pack can ship pictures with the mod. Paths are refused outright (no separators, no `..`, no drive letters), so a sign can never name a file outside those two folders.

- Internally the key is `local:<lower-case name>`, which is what tiling compares, so local posters tile like linked ones.
- In multiplayer the picture travels with the poster: see [Shared pictures](#shared-pictures). Files in the mod's own `Images/` (a server pack) stay bare names, since every client already has them.
- Local names skip the domain allowlist (they only show what is already on that player's disk) but obey the `kposters off` toggle.
- No disk cache (the file is the cache). Caps: 40 MB, and anything over 4096px is scaled down through a RenderTexture instead of refused.
- `kposters images` prints the folder and its files; `kposters reload` drops loaded local textures so replaced files show.

## Shared pictures

When a player saves a poster with a file from their own folder on it, the sign text is rewritten before it syncs: `cat.png` becomes `cat.png@3f9a0c12be47` (`PosterShare`, from a Harmony prefix on `TEFeatureSignable.SetText` that only fires for the local player's own sign-window edit). The suffix is the first 12 hex digits of the SHA-256 of the prepared bytes, so the token names one exact picture.

- **Preparing.** The client scales the image to 2048px max (1024px if the result is still over 4 MB) and re-encodes it: JPG at quality 90, or PNG when it has transparency.
- **Upload.** `NetPackageKitsunePosterImage` carries Offer / Need / Get / Chunk / Missing / Ready / Revoke. The client offers the hash and size; the server answers Need, or Missing with a reason (uploads off, removed, too big, out of space, more than 4 in flight from that player), and the client sends 16 KB chunks paced at about 640 KB/s so the game's own traffic isn't starved. The server only accepts chunks it asked for and drops the result unless it's a PNG/JPG whose hash matches, so nobody can slip a different picture in under someone else's code.
- **Storage.** The server keeps `<save game dir>/KitsunePosters/<hash>.img` plus `index.txt` (who, when, the shown name) and `removed.txt`. It moves and backs up with the world.
- **Download.** A client that meets a `name@hash` poster checks its cache (`<user game data>/KitsunePosters/Shared/<hash>.img`), then sends Get. The server streams the chunks, or parks the request if that picture is still uploading and sends it when it lands. Every client checks the hash again before using it. Once cached, a picture never downloads again on that machine.
- **Listen host.** On a host-and-play game the host's own posters go straight into the store; there's no upload.
- **Removal.** `kpadmin images remove <hash>` deletes the file, adds the hash to `removed.txt` and broadcasts Revoke: every client drops its cached copy and those posters fall back to showing their text. Players who were away get a Revoke for every removed hash when they spawn in (`ModEvents.PlayerSpawnedInWorld`), so an old cached copy can't bring it back.
- A client on an older version sees `cat.png@3f9a0c12be47` as text, the same way a missing file shows its name.

## Settings and commands

`Settings.xml` in the mod folder:

- `AllowedDomains`: comma-separated hosts posters may load from; `*` (the default) allows everything. An entry matches the host and its subdomains (`imgur.com` also allows `i.imgur.com`, but not `fakeimgur.com` or `imgur.com.evil.net`). The server's copy is authoritative: a disallowed URL is rewritten to `[blocked: <host>]` in the sign text itself before it ever syncs, and clients independently refuse to render URLs their own copy disallows (second gate, since the SetText patch rides a virtual method).
- `ShowRemoteImages`: per-machine default for whether poster images render at all.
- `AllowUploads` (server): take pictures players share from their own PCs, `true` by default. Off refuses new ones; pictures already stored keep showing.
- `UploadSpaceMB` (server): disk space for all shared pictures together, 500 by default.

Console command `kposters` (every player, runs on their own client):

- `kposters` shows the current settings, `kposters on|off` toggles images on this machine (saved, applies to loaded posters at once), `kposters reload` re-reads Settings.xml, `kposters allow <url>` tests the allowlist.

**Settings window** (for people who do not live in consoles): press E on any poster and pick "Poster settings", or type `kposters menu`. Everyone gets the poster-images on/off toggle for their own machine; the site allowlist and the "Players' own pictures" switch show for everyone and save only for admins (the server checks permission level 0 on every change and the window says so otherwise). On a dedicated server the window talks to the server through a small Ask/Set/Tell package, so remote admins manage the list in game.

Admin command `kpadmin` (permission 0, runs on the server):

- `kpadmin domains` / `domains add <site>` / `domains remove <site>` / `domains allowall` shows and edits the allowlist in game; changes persist to Settings.xml and apply immediately. Adding the first real site drops a lone `*` (that is what starting an allowlist means); URLs pasted as the site are reduced to their host.
- `kpadmin images` shows whether sharing is on and the space used; `images on|off` flips it (saved to Settings.xml); `images list` prints every shared picture as `name@hash` with its size, who shared it (name and Steam or other platform ID, the one `admin add` and `ban` take) and when; `images remove <hash>` (or the whole `name@hash` word) deletes one for good.
- `kpadmin wipe <x> <y> <z> [radius]` clears poster text at that spot or in a cube around it.
- `kpadmin info <x> <y> <z>` shows a poster's text, rotation, upright roll and tiling group.
- `kpadmin place / text / load` are testing helpers for driving posters from the server console; `place` takes an optional rotation (0-27). The in-game rotation test is `docs/testing/rotation-and-flip.md`.

## Tiling

Adjacent posters (same block, same facing, same URL) forming a complete rectangle show ONE image spread across them, seamlessly: each tiled cell fills its whole block face. "Same facing" means they look alike once uprighted (see Rotation), so a poster placed upside down tiles with its upright neighbours. The direction along the wall is worked out from the block's rotation quaternion (`PosterTiling.TryGetUStep`), the same one the game renders with, not from a table. An L-shape or ragged group falls back to each poster showing the full image. A tiled cell fills the whole 1m face, so a single-block poster whose board is smaller than its block (the small 2:3) opts out with `<property name="KitsuneTiling" value="false"/>` (`PosterTiling.OptsOutOfTiling`). Groups are computed from world state on every client, so nothing extra syncs; capped at 64 blocks. Editing or wiping one poster re-renders its neighbours and their groups.

## Rotation

The frameless board gives no hint which way is up, and R on a model block cycles rotations 0-10: four upright facings, the same four upside down (4-7), two flat and one sideways. On a wall the DLL turns the text anchor (and so the image and any sign text) right side up about the board's normal, whatever rotation was used (`PosterSurface.UprightRoll`): rotations 4-7 get 180 degrees, sideways ones 90. Posters lying flat on a floor or ceiling keep the block's own orientation. Multi-block posters get the full set too (the game rotates a multi-block's child blocks with it, as for vanilla's ~700 freely rotating multi-blocks); turned sideways, a portrait board hangs landscape and the image turns with it, so a 3:4 board shows a 4:3 image. Because of the uprighting, the upside-down variant of a facing looks exactly like the upright one, so rotation alone can't turn an image over; a 3:4 board has been reported upside down on a wall (cause not yet found).

The words `90`, `180` and `270` after the URL (like `fit`) turn the image clockwise; `flip` is the older word for `180`. The turn happens in the quad's UVs (`PosterSurface.Turned`), after the crop, so the board's shape stays and a quarter turn crops the turned picture to it. On a mural the whole picture turns: the word on any one member counts for all of them (`PosterTiling.GroupTurn`; if members disagree, the first from the top left wins). The DLL also compares the roll it worked out from the block's stored rotation against the model's actual rendered rotation; if they ever disagree it logs one `[KitsunePosters] ... renders needing ...` warning per poster with the block, rotation and both rolls, which is what to ask for in a bug report.

![Three 3:4 posters with the same link: the left one has "flip" after the URL](docs/images/flip-3by4.png)

## Pickup

E > Take (1 s) puts a poster back in your inventory; its text is not kept. Vanilla's `TEFeaturePickup` only allows that inside your own land claim (it was made for the combine station), so a postfix gives posters the usual pickup rule instead: anywhere you could place one (not another player's claim, not a trader), and a locked poster only for players allowed to edit it.

## Install

DLL mod: EAC off, and the mod goes on the server **and every client**. A client without the mod loaded can't join a server that has it: the settings window's `NetPackageKitsunePosters` is in the package list the server sends on connect, and a client that doesn't know a name in that list disconnects with "Unexpected data received. Server is either running an incompatible version or requires the client to install mods." (`auth_unknownnetpackage`, from `NetPackageManager.IdMappingsReceived`). The client log then has `[NET] Unknown package type NetPackageKitsunePosters`.

When both players swear they have it installed, the mod usually isn't loading on the joining PC. The game won't load a mod with code while EAC is on, and it only looks one folder deep: unzipping can produce `Mods/KitsunePosters-1.5.0/KitsunePosters/ModInfo.xml`, which it skips with nothing but a `[MODS]` warning. The `[MODS]` lines at the top of the client log say whether KitsunePosters loaded.

## Blocks

Nine frameless poster boards from the mod's own bundle, craftable from wood + paper: `kitsunePoster1x1`, `kitsunePoster2x2` and `kitsunePoster3x2` (multi-block, one tile entity, no seams), plus the movie-poster shapes. `kitsunePoster3by4`, `kitsunePoster9by16` and `kitsunePoster2by3` are one block wide, the board centred in a 1x2 volume; `kitsunePoster2by3Large` fills 2x3; `kitsunePoster2by3Small` (0.5 x 0.7 m) sits centred in a single block. `kitsunePoster1x1Offset` is the 1x1 model hung half a block up with `ModelOffset`; that turns with the block while the image stays upright, so the other rotations shift it down, left or right. The image fills the board's face, which the DLL measures off the board itself (`PosterSurface.TryGetBoardSize`), not the block dims, since the portrait boards don't fill their blocks. Every poster shows a 3 cm rim on all four sides (`PosterSurface.Rim`, the same number as `Rim` in `BuildPosters.cs`). The movie-poster shapes are built from the image outwards, so their faces keep the exact ratio (a 9:16 image fills the 9:16 poster uncropped); the block-sized boards (1x1, 2x2, 3x2, 2x3) keep 1 cm clear of the block edge instead, so the 3x2 and 2x3 faces are about 1.5% off 3:2 and 2:3. Tiling across neighbours is for the 1x1 and its offset twin only (offset ones tile when they are shifted the same way, `PosterTiling.ModelShift`); bigger walls, use the bigger posters.

The graffiti blocks (paper + glue) are the decal variant, in the block-sized shapes: `kitsuneGraffiti1x1`, `kitsuneGraffiti1x1Offset`, `kitsuneGraffiti2x2`, `kitsuneGraffiti3x2` and `kitsuneGraffiti2x3`. They have no rim and fill their blocks to the edge. Their board is a faint transparent ghost, and once an image loads the DLL hides the board entirely and keeps the image's PNG transparency, so the art sits straight on the wall like spray paint. The ghost's Fade-mode Standard material is what the image quad clones (color reset to white), so the one material drives both looks. Graffiti tiles with graffiti (same block type, 1x1 only), never with posters.

## Model pipeline (HouseCat-style)

`Workspace/UnityProject` is a Unity 2022.3.62f3 project whose editor script builds everything procedurally - thin board (scaled cube, flush against the block volume's +Z face, front facing -Z), TextMesh child for `TEFeatureSignable`, `T_Mesh` tag on the collider object (the project's TagManager defines the 7D2D tag order: Item, T_Mesh, B_Mesh, T_Mesh_B, T_Block, because bundles store tags as indexes):

```
"C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe" -batchmode -quit -projectPath Workspace\UnityProject -executeMethod BuildPosters.Build -logFile Workspace\unity-build.log
```

The bundle lands in `KitsunePosters/Resources/KitsunePosters.unity3d`; blocks reference it as `#@modfolder:Resources/KitsunePosters.unity3d?poster_1x1`. Prefabs are modelled round their centre. The game centres a multi-block's model across its width but hangs it from the middle of the BOTTOM block (`BlockShapeModelEntity.GetRotatedOffset` never looks at the height), so every tall block needs `ModelOffset` `0,<0.5 + (height - 1) / 2>,0`: `0,1,0` two high, `0,1.5,0` three high. It turns with the block. `POSTERS_LOOK_MODE=sizes sh tools/look-test.sh` measures all of this in the real client. If the board hangs on the wrong face in game, flip `BoardSide` in `BuildPosters.cs`.

## Status: 1.5.2 released, 1.6.0 waiting for release

Confirmed in game (2026-10-26 playtest): board renders frameless and faces the player, E/focus works (collider root tagged `T_Block`), images download, fill the board (centre crop) and shade with world lighting, imgur page/gallery/album links and giphy links resolve, long URLs fit the edit window.

Link handling, in order: fragment strip, imgur `imgur.com/<id>` to the direct image, imgur direct links that are previews or undecodable (`i.imgur.com/<id>_d.webp`, `.gif`, `.gifv`, `.mp4`; query dropped) to `i.imgur.com/<id>.png`, the original served as PNG/JPG, giphy (page / media / file forms) to the CDN's JPG still, and for anything else that downloads as HTML, one hop through the page's `og:image` with the allowlist re-checked. GIF/WebP cannot decode (Unity limit): giphy gets a still; animation is a post-1.0 feature by choice.

Found and fixed after the first settings-window playtest: the window's XML
controller attribute lacked the namespace (`controller="KitsunePosters.KitsunePosterSettings, KitsunePosters"`
is the required form; the game inserts `XUiC_` after the last dot and resolves
via `Type.GetType`). Without it the game logs ONE error at XUi parse time and
silently runs the window on a base controller: it opens and draws, but every
button is dead. Every button press now also logs a `[KitsunePosters]` line, so
a dead window is diagnosable from the log alone.

Confirmed in game (2026-10-28, Kitsune Cat Test server): the settings window's buttons work after the controller fix (presses log, the toggle persists to prefs); graffiti works in all three sizes - ghost pane while empty, one seamless image per multiblock, PNG transparency kept, board hidden; a 4000px imgur direct link loads within the caps. Dark art reads lighter in daylight because the decal is lit like the world (by design; it goes properly dark at night).

Not yet exercised on a client (logic dedi-verified): tiling wall image direction per facing (now derived from the block rotation; the old table had the two facings at rotation 1 and 3 mirrored), `kposters off/on` live re-render, chunk reload re-applying from cache, uprighting of rotated posters and E > Take (offline check of the rotation math for all 28 rotations only).

Verified on a live dedi via telnet: Settings.xml parsing, `kposters` and `kpadmin`, allowlist matching (subdomains pass; lookalikes, suffix spoofs and raw IPs blocked), the SetText prefix firing on a real server (disallowed URL rewritten to `[blocked: <host>]`), group detection with correct cells (incl. that multi-block posters don't try to tile), L-shape fallback, radius wipe, and all three blocks + the bundle parsing and placing clean.

Note for server owners: the mod raises the sign edit window's input cap from vanilla's 50 characters to 300 (URLs need it); this applies to all signs and writable crates.

## Build

```
dotnet build
```

References the game's own assemblies from `7d2d-v3.4-exp-ref` (override with `-p:GameManaged=...`). The DLL lands in `KitsunePosters/` next to `ModInfo.xml`; that folder is the installable mod.
