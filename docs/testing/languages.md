# Test: all 13 languages

```
POSTERS_LOOK_MODE=languages sh tools/look-test.sh
POSTERS_LOOK_MODE=languages POSTERS_BUILD=old POSTERS_CONTROL_REF=v1.5.2 sh tools/look-test.sh
```

Runs the real client by itself (single player) and switches through every language in one session. It writes `look.log`, `window-<language>.jpg` and `item-<language>.jpg` to `G:\7d2d-posters-client\shots-<build>`. The second line is the control, English only.

For each language it checks:

- every key of the mod is translated;
- the poster's E menu shows names, not keys;
- each reason a picture can't be shared comes out in that language;
- the settings window opens, and each status line, hint and label keeps at least 70% of its letter size;
- a blocked board shows its `[blocked: site]` note in that language, with every letter in the board's font;
- all four descriptions fit the item window at 70% letter size or more.

It also checks that a link followed by a wide space and wide digits (Japanese keyboard) reads like a normal one.

`python tools/build_localization.py --check` covers the files themselves: missing keys, placeholders, long dashes, words that must stay as typed (`fit`, `90`), and a CSV that is out of date.

Not covered: whether the translations read well to a native speaker, a second player, and the pop-up messages on screen (only their text is checked).

## Results

2026-12-25, game V3.5.0 (b16): 0 failed checks in all 13 languages. The smallest text is one status line at 73% of its size (Spanish, French, Polish, Brazilian Portuguese and both Chinese).

The released 1.5.2 as the control fails on the E menu, which shows `blockcommand_TEFeatureSignable:kposters`.
