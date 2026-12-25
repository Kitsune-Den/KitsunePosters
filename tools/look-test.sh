#!/bin/sh
# Poster versus graffiti lighting in the real game client with nobody at the keyboard (single player, no ports).
#   sh tools/look-test.sh            this checkout's KitsunePosters (the DLL in KitsunePosters/)
#   POSTERS_BUILD=control sh tools/look-test.sh
#                                    the same, but with the DLL from POSTERS_CONTROL_REF (default HEAD) as a control
#   POSTERS_LOOK_HOURS=5,12,20 ...   other hours (default 5,6,8,12,17,20,21,22)
#   POSTERS_LOOK_MODE=sizes ...      measure every board's place, size, rim, turns and tiling instead of the light
#   POSTERS_LOOK_MODE=languages ...  every text in all 13 languages: names, E menu, settings window, item window
#   POSTERS_BUILD=old ...            like control, but the whole mod folder from POSTERS_CONTROL_REF, not only the DLL
# Builds the look driver (tools/looktest), puts it and the mod into the rig's own Mods (G:\7d2d-posters-client\Mods,
# which load before the Steam Mods; the Steam and AppData Mods are never touched), starts the game on that data
# folder, waits for it to quit, and copies look.log, table.csv and the pictures to G:\7d2d-posters-client\shots-<build>.
set -e
HERE="$(cd "$(dirname "$0")/.." && pwd)"
GAME="/g/SteamLibrary/steamapps/common/7 Days To Die"
RIG="/g/7d2d-posters-client"
BUILD="${POSTERS_BUILD:-fix}"
SHOTS="$RIG/shots"

# ONE game client at a time: every rig shares the Steam install.
if tasklist 2>/dev/null | grep -qi "7DaysToDie.exe"; then
  echo "STOPPED: a game client is already running (maybe another session's). Close it first."; exit 1
fi
if ! tasklist 2>/dev/null | grep -qi "steam.exe"; then
  echo "STOPPED: Steam is not running."; exit 1
fi

if [ ! -d "$RIG/Saves" ]; then
  mkdir -p "$RIG/Saves" "$RIG/Mods" "$RIG/logs"
  cp /g/7d2d-ashe-client/Saves/sdcs_profiles.sdf /g/7d2d-ashe-client/Saves/serveradmin.xml "$RIG/Saves/"
fi
mkdir -p "$RIG/Mods" "$RIG/logs"

# A failed build leaves the last good DLL in place, and the test would run old code without a word.
for d in . tools/looktest; do
  if ! (cd "$HERE/$d" && dotnet build -c Release -nologo -v q > "$RIG/logs/build.txt" 2>&1); then
    grep -E "error" "$RIG/logs/build.txt" | sort -u | head -5
    echo "STOPPED: $d did not build."; exit 1
  fi
done
rm -rf "$RIG/Mods/KitsunePosters" "$RIG/Mods/zz_PostersLook"
cp -r "$HERE/KitsunePosters" "$RIG/Mods/"
if [ "$BUILD" = "control" ]; then
  ref="${POSTERS_CONTROL_REF:-HEAD}"
  git -C "$HERE" show "$ref:KitsunePosters/KitsunePosters.dll" > "$RIG/Mods/KitsunePosters/KitsunePosters.dll"
  echo "control: KitsunePosters.dll from $ref"
fi
if [ "$BUILD" = "old" ]; then
  ref="${POSTERS_CONTROL_REF:-HEAD}"
  rm -rf "$RIG/Mods/KitsunePosters"
  git -C "$HERE" archive "$ref" KitsunePosters | tar -x -C "$RIG/Mods"
  echo "old: the whole mod from $ref"
fi
# The version in the log says which build ran.
sed -i "s/<Version value=\"\([^\"]*\)\"/<Version value=\"\1-$BUILD\"/" "$RIG/Mods/KitsunePosters/ModInfo.xml"
mkdir -p "$RIG/Mods/zz_PostersLook"
cp "$HERE/tools/looktest/bin/Release/PostersLook.dll" "$HERE/tools/looktest/ModInfo.xml" "$RIG/Mods/zz_PostersLook/"
md5sum "$HERE/KitsunePosters/KitsunePosters.dll" "$RIG/Mods/KitsunePosters/KitsunePosters.dll"

rm -rf "$SHOTS"; mkdir -p "$SHOTS"
rm -rf "$RIG/Saves/Navezgane/PostersLook"

ours() {
  powershell.exe -NoProfile -Command "(Get-CimInstance Win32_Process -Filter \"Name='7DaysToDie.exe'\" | Where-Object { \$_.CommandLine -like '*7d2d-posters-client*' }).ProcessId" 2>/dev/null </dev/null | tr -d '\r'
}

( cd "$GAME" && POSTERS_LOOK='G:\7d2d-posters-client\shots' POSTERS_LOOK_HOURS="${POSTERS_LOOK_HOURS:-5,6,8,12,17,20,21,22}" \
    POSTERS_LOOK_MODE="${POSTERS_LOOK_MODE:-light}" \
    ./7DaysToDie.exe -logfile "G:\7d2d-posters-client\logs\client.txt" \
    '-UserDataFolder=G:\7d2d-posters-client' -skipintro -SkipNewsScreen=true -noeac </dev/null & )
i=0
sleep 20
while [ ! -f "$SHOTS/done.txt" ] && [ $i -lt 200 ]; do
  [ -z "$(ours)" ] && { echo "the test client ended before it wrote a result"; break; }
  sleep 5; i=$((i+1))
done
sleep 8
pids=$(ours)
if [ -n "$pids" ]; then
  echo "the game did not quit by itself: closing it"
  for p in $pids; do taskkill //PID "$p" //F >/dev/null 2>&1 || true; done
  sleep 3
fi
rm -rf "$RIG/shots-$BUILD"; cp -r "$SHOTS" "$RIG/shots-$BUILD"; cp "$RIG/logs/client.txt" "$RIG/shots-$BUILD/client.txt" 2>/dev/null || true
echo "result: $(cat "$SHOTS/done.txt" 2>/dev/null || echo 'no result written')"
grep -n "Loaded Mod: KitsunePosters\|Loaded Mod: PostersLook" "$RIG/logs/client.txt" | head -5
grep -c "FAIL" "$SHOTS/look.log" 2>/dev/null || true
