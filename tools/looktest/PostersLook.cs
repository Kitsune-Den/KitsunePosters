// A hands-off look at poster versus graffiti lighting in the real game client (single player). Lives only in the
// test client's own data folder (G:\7d2d-posters-client\Mods\zz_PostersLook). With POSTERS_LOOK set to a folder it:
//   writes three flat grey test images into KitsunePosters' own Images folder (no alpha channel, an alpha channel
//   that is fully opaque, and an opaque centre in a see-through border),
//   starts Navezgane / PostersLook from the main menu and presses spawn,
//   builds a 4x4x4 concrete pillar on a concrete pad and covers all four sides with a checkerboard of 1x1 posters
//   and 1x1 graffiti (rows 1-2: the no-alpha image, row 3: the opaque-alpha image, row 4: the see-through one),
//   then for each hour in POSTERS_LOOK_HOURS (default 5,6,8,12,17,20,21,22) stands in front of each side in first
//   person, photographs it and measures the mean brightness in the middle of every image,
// writes look.log (and table.csv) and quits. A player's report said graffiti read much lighter than posters around
// 05:00, 06:00, 20:00 and 21:00; this measures graffiti / poster brightness per row, side and hour.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace PostersLook
{
    public class PostersLookMod : IModApi
    {
        public void InitMod(Mod _modInstance)
        {
            if (GameManager.IsDedicatedServer) return;
            string dir = Environment.GetEnvironmentVariable("POSTERS_LOOK");
            if (string.IsNullOrEmpty(dir)) return;
            Directory.CreateDirectory(dir);
            ModEvents.MainMenuOpened.RegisterHandler(OnMenu);
            var go = new GameObject("PostersLook");
            UnityEngine.Object.DontDestroyOnLoad(go);
            var look = go.AddComponent<Look>();
            look.Dir = dir;
            look.ImagesDir = Path.Combine(Path.GetDirectoryName(_modInstance.Path.TrimEnd('/', '\\')), "KitsunePosters", "Images");
            look.Hours = (Environment.GetEnvironmentVariable("POSTERS_LOOK_HOURS") ?? "5,6,8,12,17,20,21,22").Trim();
            string mode = Environment.GetEnvironmentVariable("POSTERS_LOOK_MODE");
            look.Sizes = mode == "sizes";
            look.Texts = mode == "languages";
            Log.Out($"[PostersLook] armed: pictures go to {dir}, images to {look.ImagesDir}");
        }

        private static void OnMenu(ref ModEvents.SMainMenuOpenedData _data) { Look.MenuOpen = true; }
    }

    public partial class Look : MonoBehaviour
    {
        public static bool MenuOpen;
        public string Dir;
        public string ImagesDir;
        public string Hours;
        public bool Sizes; // POSTERS_LOOK_MODE=sizes: measure the boards (Sizes.cs) instead of the lighting
        public bool Texts; // POSTERS_LOOK_MODE=languages: every text in 13 languages (Languages.cs)

        private static readonly string[] RowImage = { "lookgrey.png", "lookgrey.png", "lookgreyrgba.png", "lookgreya.png" };
        private static readonly string[] RowLabel = { "no-alpha", "no-alpha", "opaque-alpha", "see-through" };

        private struct Face
        {
            public string Name;
            public Vector3i WallDir;  // from a poster block toward the pillar
            public Vector3i[] Cells;  // block positions, row-major from the bottom
            public Vector3 Stand;     // where the player stands
        }

        private struct Cell
        {
            public Vector3i Pos;
            public int Row, Col;
            public bool Graffiti;
        }

        private EntityPlayerLocal me;
        private World world;
        private int shot;
        private float started;
        private bool done;
        private int fails;
        private readonly StringBuilder log = new StringBuilder();
        private readonly StringBuilder csv = new StringBuilder("hour,face,row,image,poster,graffiti,ratio,posterN,graffitiN\n");
        private readonly List<Face> faces = new List<Face>();
        private readonly Dictionary<Vector3i, Cell> cells = new Dictionary<Vector3i, Cell>();

        private void Start()
        {
            started = Time.realtimeSinceStartup;
            StartCoroutine(Run());
        }

        private void Update()
        {
            if (done) return;
            if (Time.realtimeSinceStartup - started > 900f)
            {
                Say("GAVE UP: 15 minutes passed");
                Finish("timeout");
            }
        }

        private void Say(string line)
        {
            Log.Out("[PostersLook] " + line);
            log.AppendLine(line);
            try { File.WriteAllText(Path.Combine(Dir, "look.log"), log.ToString()); } catch { }
        }

        private void Check(bool ok, string what)
        {
            if (!ok) fails++;
            Say((ok ? "  PASS " : "  FAIL ") + what);
        }

        private void Finish(string how)
        {
            if (done) return;
            done = true;
            StopAllCoroutines();
            try { File.WriteAllText(Path.Combine(Dir, "table.csv"), csv.ToString()); } catch { }
            try { File.WriteAllText(Path.Combine(Dir, "done.txt"), how); } catch { }
            Application.Quit();
        }

        private static bool MenuReady()
        {
            if (MenuOpen) return true;
            var ui = LocalPlayerUI.primaryUI;
            return ui != null && XUiC_MainMenu.ID != "" && ui.windowManager.IsWindowOpen(XUiC_MainMenu.ID);
        }

        // ---------- test images ----------

        private void WriteImages()
        {
            Directory.CreateDirectory(ImagesDir);
            var grey = new Color32(128, 128, 128, 255);
            const int n = 64;

            var rgb = new Texture2D(n, n, TextureFormat.RGB24, false);
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = grey;
            rgb.SetPixels32(px);
            rgb.Apply();
            File.WriteAllBytes(Path.Combine(ImagesDir, "lookgrey.png"), rgb.EncodeToPNG());

            var rgba = new Texture2D(n, n, TextureFormat.RGBA32, false);
            rgba.SetPixels32(px);
            rgba.Apply();
            File.WriteAllBytes(Path.Combine(ImagesDir, "lookgreyrgba.png"), rgba.EncodeToPNG());

            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool border = x < 8 || y < 8 || x >= n - 8 || y >= n - 8;
                    px[y * n + x] = border ? new Color32(128, 128, 128, 0) : grey;
                }
            rgba.SetPixels32(px);
            rgba.Apply();
            File.WriteAllBytes(Path.Combine(ImagesDir, "lookgreya.png"), rgba.EncodeToPNG());
            Destroy(rgb);
            Destroy(rgba);
            Say("test images written to " + ImagesDir);
        }

        // ---------- the run ----------

        private IEnumerator Run()
        {
            WriteImages();
            WriteSizesImage();
            Say("waiting for the main menu");
            while (!MenuReady()) yield return null;
            yield return new WaitForSecondsRealtime(4f);

            try
            {
                List<string> eyes = SDCSDataUtils.GetEyeColorNames();
                List<string> hair = new List<string>();
                foreach (var c in SDCSDataUtils.GetHairColorNames()) hair.Add(c.PrefabName);
                ProfileSDF.SaveProfile("PostersModel", "", false, "white", 1, eyes.Count > 0 ? eyes[0] : "Blue01",
                    "midpart_long", hair.Count > 0 ? hair[0] : "", "", "", "");
            }
            catch (Exception e) { Say("could not write the profile: " + e.Message); }

            GamePrefs.Set(EnumGamePrefs.GameWorld, "Navezgane");
            GamePrefs.Set(EnumGamePrefs.GameName, "PostersLook");
            var where = PathAbstractions.WorldsSearchPaths.GetLocation("Navezgane");
            GamePrefs.Set(EnumGamePrefs.GameWorldLocationType, (int)where.Type);
            string options = GameIO.GetSaveGameDir() + "/gameOptions.sdf";
            if (File.Exists(options)) GamePrefs.Instance.Load(options);
            GamePrefs.Set(EnumGamePrefs.GameMode, "GameModeSurvival");
            // No zombies: one walking in front of a board would spoil its reading.
            GamePrefs.Set(EnumGamePrefs.EnemySpawnMode, false);
            var err = SingletonMonoBehaviour<ConnectionManager>.Instance.StartServers("", true);
            Say("starting Navezgane / PostersLook: " + err);
            if (err != NetworkConnectionError.NoError) { Finish("could not start"); yield break; }

            while (true)
            {
                var ui = LocalPlayerUI.primaryUI;
                if (ui != null && XUiC_SpawnSelectionWindow.ID != "" && ui.windowManager.IsWindowOpen(XUiC_SpawnSelectionWindow.ID)
                    && SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
                {
                    GameManager.Instance.canSpawnPlayer = true;
                    ui.windowManager.Close(XUiC_SpawnSelectionWindow.ID);
                    Say("pressed spawn");
                }
                world = GameManager.Instance.World;
                me = world != null ? world.GetPrimaryPlayer() : null;
                if (me != null && me.Spawned) break;
                yield return null;
            }
            Say("player is in the world at " + me.position.ToString("F1"));
            yield return new WaitForSecondsRealtime(12f);
            me.PlayerUI.windowManager.CloseAllOpenModalWindows();

            me.IsGodMode.Value = true;
            me.Buffs.AddBuff("god");
            GameStats.Set(EnumGameStats.TimeOfDayIncPerSec, 0);
            world.SetTimeJump(24000uL + 12000uL, true);

            if (!Sizes && !Texts)
            {
                yield return Build();
                if (done) yield break;
            }

            me.SetFirstPersonView(true, false);
            yield return new WaitForSecondsRealtime(2f);
            me.PlayerUI.windowManager.SetHUDEnabled(GUIWindowManager.HudEnabledStates.FullHide);

            if (Sizes || Texts)
            {
                yield return Sizes ? RunSizes() : RunLanguages();
                Say($"done: {fails} failed checks");
                Finish(fails == 0 ? "ok" : $"{fails} failed");
                yield break;
            }

            foreach (string h in Hours.Split(','))
            {
                if (!int.TryParse(h.Trim(), out int hour)) continue;
                world.SetTimeJump(24000uL + (ulong)hour * 1000uL, true);
                yield return new WaitForSecondsRealtime(6f);
                Say($"--- {hour:00}:00 (world time {world.worldTime}, hour {GameUtils.WorldTimeToHours(world.worldTime)})");
                foreach (var face in faces)
                    yield return Measure(face, hour);
            }

            Say($"done: {fails} failed checks");
            Finish(fails == 0 ? "ok" : $"{fails} failed");
        }

        private IEnumerator Build()
        {
            Vector3 at = me.position + LevelDir(me.position, 30f) * 18f;
            int fx = Utils.Fastfloor(at.x), fz = Utils.Fastfloor(at.z);
            int fy = world.GetHeight(fx, fz);
            BlockValue concrete = Block.GetBlockValue("concreteShapes:cube");
            for (int x = -12; x <= 12; x++)
                for (int z = -12; z <= 12; z++)
                {
                    world.SetBlockRPC(new Vector3i(fx + x, fy, fz + z), concrete);
                    for (int y = 1; y <= 9; y++) world.SetBlockRPC(new Vector3i(fx + x, fy + y, fz + z), BlockValue.Air);
                }
            yield return new WaitForSecondsRealtime(2f);
            // The pillar: x and z from -2 to 1, four high.
            for (int x = -2; x <= 1; x++)
                for (int z = -2; z <= 1; z++)
                    for (int y = 1; y <= 4; y++)
                        world.SetBlockRPC(new Vector3i(fx + x, fy + y, fz + z), concrete);
            Say($"pad and pillar built round {fx},{fy},{fz}");

            float eyeY = fy + 1.05f;
            AddFace("north", new Vector3i(0, 0, -1), c => new Vector3i(fx - 2 + c, 0, fz + 2), new Vector3(fx, eyeY, fz + 2 + 8f), fy);
            AddFace("south", new Vector3i(0, 0, 1), c => new Vector3i(fx + 1 - c, 0, fz - 3), new Vector3(fx, eyeY, fz - 2 - 8f), fy);
            AddFace("east", new Vector3i(-1, 0, 0), c => new Vector3i(fx + 2, 0, fz + 1 - c), new Vector3(fx + 2 + 8f, eyeY, fz), fy);
            AddFace("west", new Vector3i(1, 0, 0), c => new Vector3i(fx - 3, 0, fz - 2 + c), new Vector3(fx - 2 - 8f, eyeY, fz), fy);

            Block poster = Block.GetBlockByName("kitsunePoster1x1");
            Block graffiti = Block.GetBlockByName("kitsuneGraffiti1x1");
            Check(poster != null && graffiti != null, "kitsunePoster1x1 and kitsuneGraffiti1x1 exist");
            if (poster == null || graffiti == null) { Finish("no blocks"); yield break; }

            foreach (var face in faces)
            {
                int rot = RotationFacing(poster, face.WallDir);
                Say($"{face.Name}: rotation {rot} puts the board against the pillar");
                foreach (var pos in face.Cells)
                {
                    var cell = cells[pos];
                    BlockValue bv = (cell.Graffiti ? graffiti : poster).ToBlockValue();
                    bv.rotation = (byte)rot;
                    world.SetBlockRPC(pos, bv);
                }
            }
            yield return new WaitForSecondsRealtime(3f);

            int texted = 0;
            foreach (var cell in cells.Values)
            {
                var te = world.GetTileEntity(cell.Pos) as TileEntityComposite;
                var sign = te?.GetFeature<TEFeatureSignable>();
                if (sign == null) continue;
                sign.SetText(RowImage[cell.Row], true);
                texted++;
            }
            Check(texted == cells.Count, $"sign text set on {texted} of {cells.Count} boards");
            yield return new WaitForSecondsRealtime(6f);

            // Which material each kind ended up with, per row.
            var quads = Quads();
            Check(quads.Count == cells.Count, $"{quads.Count} of {cells.Count} boards show an image");
            for (int row = 0; row < 4; row++)
            {
                var seen = new SortedSet<string>();
                foreach (var kv in quads)
                {
                    if (!cells.TryGetValue(kv.Key, out var c) || c.Row != row) continue;
                    var m = kv.Value.sharedMaterial;
                    seen.Add($"{(c.Graffiti ? "graffiti" : "poster")} queue {m.renderQueue} {m.GetTag("RenderType", false)} {(m.IsKeywordEnabled("_ALPHABLEND_ON") ? "fade" : m.IsKeywordEnabled("_ALPHATEST_ON") ? "cutout" : "opaque")} gloss {m.GetFloat("_Glossiness"):F2}");
                }
                Say($"row {row + 1} ({RowLabel[row]}): {string.Join("; ", seen)}");
            }
        }

        private void AddFace(string name, Vector3i wallDir, Func<int, Vector3i> col, Vector3 stand, int fy)
        {
            var list = new List<Vector3i>();
            for (int row = 0; row < 4; row++)
                for (int c = 0; c < 4; c++)
                {
                    Vector3i p = col(c);
                    p.y = fy + 1 + row;
                    list.Add(p);
                    cells[p] = new Cell { Pos = p, Row = row, Col = c, Graffiti = (row + c) % 2 == 1 };
                }
            faces.Add(new Face { Name = name, WallDir = wallDir, Cells = list.ToArray(), Stand = stand });
        }

        // The board sits flush against the model's +Z face, so the rotation wanted is the one that turns +Z
        // toward the pillar.
        private static int RotationFacing(Block _block, Vector3i _wallDir)
        {
            Vector3 want = new Vector3(_wallDir.x, _wallDir.y, _wallDir.z);
            int best = 0;
            float bestDot = -2f;
            for (int r = 0; r < 4; r++)
            {
                BlockValue bv = _block.ToBlockValue();
                bv.rotation = (byte)r;
                float d = Vector3.Dot(_block.shape.GetRotation(bv) * Vector3.forward, want);
                if (d > bestDot) { bestDot = d; best = r; }
            }
            return best;
        }

        private Dictionary<Vector3i, MeshRenderer> Quads()
        {
            var map = new Dictionary<Vector3i, MeshRenderer>();
            foreach (var r in FindObjectsOfType<MeshRenderer>())
            {
                if (r.gameObject.name != "KitsunePosterQuad" || !r.enabled) continue;
                Vector3 w = r.bounds.center + Origin.position;
                var p = new Vector3i(Utils.Fastfloor(w.x), Utils.Fastfloor(w.y), Utils.Fastfloor(w.z));
                map[p] = r;
            }
            return map;
        }

        private IEnumerator Measure(Face face, int hour)
        {
            Vector3 toWall = new Vector3(face.WallDir.x, 0f, face.WallDir.z); // the player looks toward the pillar
            float yaw = Mathf.Atan2(toWall.x, toWall.z) * Mathf.Rad2Deg;
            me.SetPosition(face.Stand);
            me.SetRotation(new Vector3(0f, yaw, 0f));
            yield return new WaitForSecondsRealtime(2.5f);
            me.SetRotation(new Vector3(0f, yaw, 0f));
            yield return new WaitForSecondsRealtime(0.5f);

            Camera cam = me.playerCamera;
            float facing = Vector3.Dot(cam.transform.forward, toWall.normalized);

            yield return new WaitForEndOfFrame();
            Texture2D shotTex = ScreenCapture.CaptureScreenshotAsTexture();
            var quads = Quads();
            var sum = new double[4, 2];
            var count = new int[4, 2];
            foreach (var pos in face.Cells)
            {
                var cell = cells[pos];
                if (!quads.TryGetValue(pos, out var r)) continue;
                Vector3 sp = cam.WorldToScreenPoint(r.bounds.center);
                if (sp.z <= 0f) continue;
                float sx = sp.x * shotTex.width / cam.pixelWidth, sy = sp.y * shotTex.height / cam.pixelHeight;
                int half = Mathf.Max(2, Mathf.RoundToInt(shotTex.height / 160f));
                double lum = 0;
                int n = 0;
                for (int dy = -half; dy <= half; dy++)
                    for (int dx = -half; dx <= half; dx++)
                    {
                        int x = Mathf.RoundToInt(sx) + dx, y = Mathf.RoundToInt(sy) + dy;
                        if (x < 0 || y < 0 || x >= shotTex.width || y >= shotTex.height) continue;
                        Color c = shotTex.GetPixel(x, y);
                        lum += 0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b;
                        n++;
                    }
                if (n == 0) continue;
                int k = cell.Graffiti ? 1 : 0;
                sum[cell.Row, k] += lum / n;
                count[cell.Row, k]++;
            }
            shot++;
            string file = $"{shot:000}_{hour:00}h_{face.Name}.jpg";
            File.WriteAllBytes(Path.Combine(Dir, file), shotTex.EncodeToJPG(88));
            Destroy(shotTex);

            var line = new StringBuilder($"{hour:00}:00 {face.Name,-5} (facing {facing:F2}) {file}:");
            for (int row = 0; row < 4; row++)
            {
                double p = count[row, 0] > 0 ? sum[row, 0] / count[row, 0] : double.NaN;
                double g = count[row, 1] > 0 ? sum[row, 1] / count[row, 1] : double.NaN;
                double ratio = g / p;
                line.Append($"  r{row + 1} P {p:F3} G {g:F3} x{ratio:F2}");
                csv.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4:F4},{5:F4},{6:F3},{7},{8}",
                    hour, face.Name, row + 1, RowLabel[row], p, g, ratio, count[row, 0], count[row, 1]));
            }
            Say(line.ToString());
            if (facing < 0.9f) Say($"  NOTE the camera faced {facing:F2} of the way toward the {face.Name} side");
        }

        private Vector3 LevelDir(Vector3 from, float len)
        {
            Vector3 best = Vector3.forward;
            float bestRange = float.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                float lo = float.MaxValue, hi = float.MinValue;
                for (float st = 0f; st <= len; st += 1f)
                {
                    Vector3 p = from + d * st;
                    float h = world.GetHeight(Utils.Fastfloor(p.x), Utils.Fastfloor(p.z));
                    if (h < lo) lo = h;
                    if (h > hi) hi = h;
                }
                if (hi - lo < bestRange) { bestRange = hi - lo; best = d; }
            }
            return best;
        }
    }
}
