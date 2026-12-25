// POSTERS_LOOK_MODE=sizes: measures every board in the real client instead of its lighting.
//   1. Each block in all 16 wall rotations (4 facings x upright, upside down and both sideways): the board has to sit
//      centred on the blocks it occupies (offset boards half a block off), with its image upright, the same rim on all
//      four sides, and a press of E on any corner of it has to land on that block.
//   2. "90", "180", "270" and "flip" on single boards and on murals, checked corner by corner against the picture.
//   3. Offset boards: ones shifted alike tile, ones shifted differently don't.
// And it photographs a wall with every size on it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PostersLook
{
    public partial class Look
    {
        private const string Pic = "looksizes.png";
        private const float Tol = 0.002f;

        // name, blocks wide and high, board width and height, rim, offset
        private static readonly (string name, int bw, int bh, float w, float h, float rim, bool offset)[] Boards =
        {
            ("kitsunePoster1x1", 1, 1, 0.98f, 0.98f, 0.03f, false),
            ("kitsunePoster1x1Offset", 1, 1, 0.98f, 0.98f, 0.03f, true),
            ("kitsunePoster2x2", 2, 2, 1.98f, 1.98f, 0.03f, false),
            ("kitsunePoster3x2", 3, 2, 2.98f, 1.98f, 0.03f, false),
            ("kitsunePoster3by4", 1, 2, 0.98f, 0.92f * 4f / 3f + 0.06f, 0.03f, false),
            ("kitsunePoster9by16", 1, 2, 0.98f, 0.92f * 16f / 9f + 0.06f, 0.03f, false),
            ("kitsunePoster2by3Small", 1, 1, 0.48f, 0.69f, 0.03f, false),
            ("kitsunePoster2by3", 1, 2, 0.98f, 1.44f, 0.03f, false),
            ("kitsunePoster2by3Large", 2, 3, 1.98f, 2.98f, 0.03f, false),
            ("kitsuneGraffiti1x1", 1, 1, 1f, 1f, 0f, false),
            ("kitsuneGraffiti1x1Offset", 1, 1, 1f, 1f, 0f, true),
            ("kitsuneGraffiti2x2", 2, 2, 2f, 2f, 0f, false),
            ("kitsuneGraffiti3x2", 3, 2, 3f, 2f, 0f, false),
            ("kitsuneGraffiti2x3", 2, 3, 2f, 3f, 0f, false),
        };

        private int fx, fy, fz;
        private readonly List<Vector3i> placed = new List<Vector3i>();

        private void WriteSizesImage()
        {
            // Four coloured quarters and a white edge: red top left, green top right, blue bottom left, yellow bottom right.
            const int n = 240;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool edge = x < 4 || y < 4 || x >= n - 4 || y >= n - 4;
                    bool right = x >= n / 2, top = y >= n / 2;
                    px[y * n + x] = edge ? new Color32(255, 255, 255, 255)
                        : top ? (right ? new Color32(40, 160, 60, 255) : new Color32(200, 40, 40, 255))
                              : (right ? new Color32(220, 190, 40, 255) : new Color32(40, 70, 200, 255));
                }
            var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(ImagesDir, Pic), tex.EncodeToPNG());
            Destroy(tex);
        }

        private IEnumerator RunSizes()
        {
            Vector3 at = me.position + LevelDir(me.position, 34f) * 20f;
            fx = Utils.Fastfloor(at.x); fz = Utils.Fastfloor(at.z); fy = world.GetHeight(fx, fz);
            BlockValue concrete = Block.GetBlockValue("concreteShapes:cube");
            for (int x = -14; x <= 14; x++)
                for (int z = -14; z <= 14; z++)
                {
                    world.SetBlockRPC(new Vector3i(fx + x, fy, fz + z), concrete);
                    for (int y = 1; y <= 10; y++) world.SetBlockRPC(new Vector3i(fx + x, fy + y, fz + z), BlockValue.Air);
                }
            yield return new WaitForSecondsRealtime(2f);
            me.SetPosition(new Vector3(fx, fy + 9f, fz));

            var there = Boards.Where(b => Block.GetBlockByName(b.name) != null).ToArray();
            Check(there.Length == Boards.Length, $"{there.Length} of {Boards.Length} blocks exist");

            yield return Rotations(there);
            yield return Turns();
            yield return Offsets();
            yield return Pictures(there);
        }

        // ---------- helpers ----------

        private static Vector3 V(Vector3i v) { return new Vector3(v.x, v.y, v.z); }

        private static Quaternion Rot(Block b, int r)
        {
            BlockValue bv = b.ToBlockValue();
            bv.rotation = (byte)r;
            return b.shape.GetRotation(bv);
        }

        /// The rotation whose +Z goes into the wall and whose +Y goes along _up.
        private static int FindRotation(Block b, Vector3 into, Vector3 up)
        {
            for (int r = 0; r < 24; r++)
            {
                Quaternion q = Rot(b, r);
                if (Vector3.Dot(q * Vector3.forward, into) > 0.99f && Vector3.Dot(q * Vector3.up, up) > 0.99f) return r;
            }
            return -1;
        }

        private static List<Vector3i> Cells(Block b, int r)
        {
            var l = new List<Vector3i>();
            if (!b.isMultiBlock) { l.Add(Vector3i.zero); return l; }
            for (int i = 0; i < b.multiBlockPos.Length; i++) l.Add(b.multiBlockPos.Get(i, b.blockID, r));
            return l;
        }

        private void Place(string name, int r, Vector3i pos)
        {
            BlockValue bv = Block.GetBlockValue(name);
            bv.rotation = (byte)r;
            world.SetBlockRPC(pos, bv);
            placed.Add(pos);
        }

        private bool Text(Vector3i pos, string text)
        {
            var sign = (world.GetTileEntity(pos) as TileEntityComposite)?.GetFeature<TEFeatureSignable>();
            if (sign == null) return false;
            sign.SetText(text, true);
            return true;
        }

        private IEnumerator Clear()
        {
            for (int i = placed.Count - 1; i >= 0; i--) world.SetBlockRPC(placed[i], BlockValue.Air);
            placed.Clear();
            yield return new WaitForSecondsRealtime(0.6f);
        }

        private Transform Model(Vector3i pos)
        {
            var chunk = world.GetChunkFromWorldPos(pos) as Chunk;
            return chunk?.GetBlockEntity(pos)?.transform;
        }

        private struct Seen
        {
            public bool Ok;
            public Vector3 BoardMin, BoardMax, ImgMin, ImgMax; // x along the wall to the viewer's right, y up, z into the wall
            public Vector2 TL, TR, BL, BR;                     // the picture's own point at each corner of the image
        }

        private Seen Look1(Vector3i pos, Vector3 into)
        {
            var s = new Seen();
            Transform root = Model(pos);
            Transform board = root == null ? null : root.Find("Board");
            if (board == null) return s;
            MeshFilter quad = root.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.gameObject.name == "KitsunePosterQuad");
            if (quad == null) return s;
            Vector3 right = Vector3.Cross(Vector3.up, into);
            Vector3 F(Vector3 world3)
            {
                Vector3 p = world3 + Origin.position;
                return new Vector3(Vector3.Dot(p, right), p.y, Vector3.Dot(p, into));
            }
            s.BoardMin = s.ImgMin = Vector3.one * 1e6f;
            s.BoardMax = s.ImgMax = Vector3.one * -1e6f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = F(board.TransformPoint(new Vector3((i & 1) - 0.5f, ((i >> 1) & 1) - 0.5f, ((i >> 2) & 1) - 0.5f)));
                s.BoardMin = Vector3.Min(s.BoardMin, p);
                s.BoardMax = Vector3.Max(s.BoardMax, p);
            }
            var verts = quad.sharedMesh.vertices;
            var uv = quad.sharedMesh.uv;
            var pts = verts.Select(v => F(quad.transform.TransformPoint(v))).ToArray();
            foreach (var p in pts) { s.ImgMin = Vector3.Min(s.ImgMin, p); s.ImgMax = Vector3.Max(s.ImgMax, p); }
            Vector3 mid = (s.ImgMin + s.ImgMax) / 2f;
            for (int i = 0; i < pts.Length; i++)
            {
                bool r = pts[i].x > mid.x, t = pts[i].y > mid.y;
                if (t && r) s.TR = uv[i]; else if (t) s.TL = uv[i]; else if (r) s.BR = uv[i]; else s.BL = uv[i];
            }
            s.Ok = true;
            return s;
        }

        // ---------- 1. rotations ----------

        private IEnumerator Rotations((string name, int bw, int bh, float w, float h, float rim, bool offset)[] boards)
        {
            Vector3[] facings = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            var worst = boards.ToDictionary(b => b.name, b => new float[4]); // position, size, rim, rays missed
            var bad = boards.ToDictionary(b => b.name, b => new List<string>());
            foreach (Vector3 into in facings)
            {
                Vector3 right = Vector3.Cross(Vector3.up, into);
                Vector3[] ups = { Vector3.up, Vector3.down, right, -right };
                foreach (Vector3 up in ups)
                {
                    var spots = new Vector3i[boards.Length];
                    var rots = new int[boards.Length];
                    for (int i = 0; i < boards.Length; i++)
                    {
                        Block b = Block.GetBlockByName(boards[i].name);
                        rots[i] = FindRotation(b, into, up);
                        if (rots[i] < 0) { bad[boards[i].name].Add($"no rotation for {into} {up}"); continue; }
                        var cells = Cells(b, rots[i]);
                        int low = cells.Min(c => c.y);
                        // One clear block under it: offset boards can hang lower than their own block.
                        spots[i] = new Vector3i(fx - 10 + (i % 4) * 6, fy + 2 - low, fz - 10 + (i / 4) * 6);
                        // A wall behind every cell: a tall board hung from its top block falls down without one.
                        var back = new Vector3i(Mathf.RoundToInt(into.x), 0, Mathf.RoundToInt(into.z));
                        foreach (var c in cells)
                            for (int y = fy + 1; y <= spots[i].y + c.y; y++)
                            {
                                var wp = new Vector3i(spots[i].x + c.x, y, spots[i].z + c.z) + back;
                                world.SetBlockRPC(wp, Block.GetBlockValue("concreteShapes:cube"));
                                placed.Add(wp);
                            }
                        Place(boards[i].name, rots[i], spots[i]);
                    }
                    yield return new WaitForSecondsRealtime(0.8f);
                    for (int i = 0; i < boards.Length; i++) if (rots[i] >= 0) Text(spots[i], Pic);
                    yield return new WaitForSecondsRealtime(0.8f);

                    for (int i = 0; i < boards.Length; i++)
                    {
                        if (rots[i] < 0) continue;
                        var b = boards[i];
                        string tag = $"rotation {rots[i]}";
                        var s = Look1(spots[i], into);
                        if (!s.Ok) { bad[b.name].Add(tag + ": no board or image"); continue; }

                        bool side = Mathf.Abs(up.y) < 0.5f;
                        float w = side ? b.h : b.w, h = side ? b.w : b.h;
                        var cells = Cells(Block.GetBlockByName(b.name), rots[i]).Select(c => V(spots[i] + c) + Vector3.one * 0.5f).ToList();
                        Vector3 centre = (cells.Aggregate(Vector3.positiveInfinity, Vector3.Min) + cells.Aggregate(Vector3.negativeInfinity, Vector3.Max)) / 2f;
                        if (b.offset) centre += up * 0.5f;
                        Vector3 got = (s.BoardMin + s.BoardMax) / 2f, size = s.BoardMax - s.BoardMin;
                        float dx = got.x - Vector3.Dot(centre, right), dy = got.y - centre.y;
                        float off = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                        float dsize = Mathf.Max(Mathf.Abs(size.x - w), Mathf.Abs(size.y - h));
                        // The board has to touch the wall side of its block, and stay inside the block.
                        float wall = Vector3.Dot(centre, into) + 0.5f - s.BoardMax.z;
                        float[] rims = { s.ImgMin.x - s.BoardMin.x, s.BoardMax.x - s.ImgMax.x, s.ImgMin.y - s.BoardMin.y, s.BoardMax.y - s.ImgMax.y };
                        float drim = rims.Max(r => Mathf.Abs(r - b.rim));
                        bool upright = s.TL.x < 0.5f && s.TL.y > 0.5f && s.TR.x > 0.5f && s.TR.y > 0.5f && s.BL.x < 0.5f && s.BL.y < 0.5f;

                        int missed = 0;
                        for (int c = 0; c < 4; c++)
                        {
                            Vector3 p = right * (got.x + ((c & 1) - 0.5f) * size.x * 0.9f) + Vector3.up * (got.y + ((c >> 1) - 0.5f) * size.y * 0.9f)
                                        + into * (s.BoardMin.z - 1f);
                            bool hit = Voxel.Raycast(world, new Ray(p, into), 3f, -555274245, 4095, 0f);
                            Vector3i at = Voxel.voxelRayHitInfo.hit.blockPos;
                            BlockValue hv = Voxel.voxelRayHitInfo.hit.blockValue;
                            if (hit && hv.ischild) at += hv.parent;
                            if (!hit || at != spots[i]) missed++;
                        }

                        var m = worst[b.name];
                        m[0] = Mathf.Max(m[0], off); m[1] = Mathf.Max(m[1], dsize); m[2] = Mathf.Max(m[2], drim); m[3] += missed;
                        if (off > Tol) bad[b.name].Add($"{tag} ({up}): off by {dx:F3} across, {dy:F3} up");
                        if (dsize > Tol) bad[b.name].Add($"{tag}: board {size.x:F3}x{size.y:F3}, wanted {w:F3}x{h:F3}");
                        if (drim > Tol) bad[b.name].Add($"{tag}: rims {string.Join("/", rims.Select(r => r.ToString("F3")))}, wanted {b.rim:F3}");
                        if (wall < -Tol || wall > 0.05f) bad[b.name].Add($"{tag}: {wall:F3} from the wall");
                        if (!upright) bad[b.name].Add($"{tag}: image not upright, top left shows {s.TL}");
                        if (missed > 0) bad[b.name].Add($"{tag}: {missed} of 4 corners don't aim at it");
                    }
                    yield return Clear();
                }
            }
            foreach (var b in boards)
            {
                var m = worst[b.name];
                Check(bad[b.name].Count == 0, $"{b.name}: 16 rotations, worst position {m[0]:F4}, size {m[1]:F4}, rim {m[2]:F4}, corners missed {m[3]}");
                foreach (string line in bad[b.name].Take(4)) Say("      " + line);
                if (bad[b.name].Count > 4) Say($"      and {bad[b.name].Count - 4} more");
            }
        }

        // ---------- 2. turns ----------

        /// The picture's own point that should hang at (x, y) of a face _aspect wide per high, for the square test picture.
        private static Vector2 Want(float x, float y, float aspect, int turn)
        {
            if (aspect > 1f) y = 0.5f + (y - 0.5f) / aspect; else x = 0.5f + (x - 0.5f) * aspect;
            // Turned clockwise: undo it by turning the point anticlockwise about the middle.
            var p = new Vector2(x - 0.5f, y - 0.5f);
            for (int i = 0; i < turn; i++) p = new Vector2(-p.y, p.x);
            return p + new Vector2(0.5f, 0.5f);
        }

        private float WorstCorner(Seen s, float x0, float y0, float x1, float y1, float aspect, int turn)
        {
            return Mathf.Max(
                Mathf.Max((s.TL - Want(x0, y1, aspect, turn)).magnitude, (s.TR - Want(x1, y1, aspect, turn)).magnitude),
                Mathf.Max((s.BL - Want(x0, y0, aspect, turn)).magnitude, (s.BR - Want(x1, y0, aspect, turn)).magnitude));
        }

        private void Wall(int from, int to, int height)
        {
            for (int x = from; x <= to; x++)
                for (int y = 1; y <= height; y++)
                    world.SetBlockRPC(new Vector3i(fx + x, fy + y, fz + 4), Block.GetBlockValue("concreteShapes:cube"));
        }

        // The wall stands at z = fz + 4 and is looked at toward +Z, so the viewer's right is +X.
        private Vector3i At(int x, int y) { return new Vector3i(fx + x, fy + y, fz + 3); }

        private IEnumerator Turns()
        {
            Wall(-13, 13, 9);
            yield return new WaitForSecondsRealtime(1f);
            Block p1 = Block.GetBlockByName("kitsunePoster1x1");
            int r = FindRotation(p1, Vector3.forward, Vector3.up);
            var words = new[] { ("", 0), (" 90", 1), (" 180", 2), (" flip", 2), (" 270", 3), (" fit 90", 1) };

            for (int i = 0; i < words.Length; i++)
            {
                Place("kitsunePoster1x1", r, At(-12 + i * 2, 1));
                Place("kitsunePoster3x2", r, At(-11 + i * 4, 3));
            }
            yield return new WaitForSecondsRealtime(1f);
            for (int i = 0; i < words.Length; i++) { Text(At(-12 + i * 2, 1), Pic + words[i].Item1); Text(At(-11 + i * 4, 3), Pic + words[i].Item1); }
            yield return new WaitForSecondsRealtime(1.5f);
            for (int i = 0; i < words.Length; i++)
            {
                var a = Look1(At(-12 + i * 2, 1), Vector3.forward);
                var b = Look1(At(-11 + i * 4, 3), Vector3.forward);
                bool fit = words[i].Item1.Contains("fit");
                float ea = a.Ok ? WorstCorner(a, 0, 0, 1, 1, 1f, words[i].Item2) : 9f;
                float eb = b.Ok ? WorstCorner(b, 0, 0, 1, 1, fit ? 1f : 2.92f / 1.92f, words[i].Item2) : 9f;
                Check(ea < Tol && eb < Tol, $"single boards, \"{words[i].Item1.Trim()}\": 1x1 out by {ea:F4}, 3x2 out by {eb:F4}");
            }
            yield return Photo("turns", new Vector3(fx + 0.5f, fy + 3f, fz - 9f));
            yield return Clear();

            // Murals: the word on one member only, then on all, on 2x2 and 3x2 walls of 1x1 boards; graffiti too.
            foreach (string kind in new[] { "kitsunePoster1x1", "kitsuneGraffiti1x1" })
            {
                int x0 = -12;
                var groups = new List<(int x, int cols, int rows, string text, int turn, bool all)>();
                foreach (var (cols, text, turn, all) in new[] { (2, "", 0, true), (2, " 90", 1, false), (3, " 90", 1, true), (3, " flip", 2, false), (3, " 270", 3, false) })
                {
                    groups.Add((x0, cols, 2, text, turn, all));
                    x0 += cols + 1;
                }
                foreach (var g in groups)
                    for (int c = 0; c < g.cols; c++) for (int y = 0; y < g.rows; y++) Place(kind, r, At(g.x + c, 1 + y));
                yield return new WaitForSecondsRealtime(1f);
                foreach (var g in groups)
                    for (int c = 0; c < g.cols; c++) for (int y = 0; y < g.rows; y++) Text(At(g.x + c, 1 + y), Pic + (g.all ? g.text : ""));
                yield return new WaitForSecondsRealtime(1f);
                // Last, so the members already hung have to turn with it.
                foreach (var g in groups) if (!g.all) Text(At(g.x + g.cols - 1, 1), Pic + g.text);
                yield return new WaitForSecondsRealtime(1f);
                foreach (var g in groups)
                {
                    float worst = 0f;
                    for (int c = 0; c < g.cols; c++)
                        for (int y = 0; y < g.rows; y++)
                        {
                            var s = Look1(At(g.x + c, 1 + y), Vector3.forward);
                            worst = Mathf.Max(worst, s.Ok ? WorstCorner(s, (float)c / g.cols, (float)y / g.rows, (c + 1f) / g.cols, (y + 1f) / g.rows, (float)g.cols / g.rows, g.turn) : 9f);
                        }
                    Check(worst < Tol, $"{kind} mural {g.cols}x{g.rows}, \"{g.text.Trim()}\" on {(g.all ? "every board" : "one board")}: out by {worst:F4}");
                }
                yield return Photo("murals_" + kind, new Vector3(fx, fy + 2f, fz - 8f));
                yield return Clear();
            }
        }

        // ---------- 3. offset boards ----------

        private IEnumerator Offsets()
        {
            foreach (string kind in new[] { "kitsunePoster1x1Offset", "kitsuneGraffiti1x1Offset" })
            {
                Block b = Block.GetBlockByName(kind);
                if (b == null) continue;
                int up = FindRotation(b, Vector3.forward, Vector3.up), down = FindRotation(b, Vector3.forward, Vector3.down);
                int left = FindRotation(b, Vector3.forward, Vector3.left), right = FindRotation(b, Vector3.forward, Vector3.right);
                // 2x2 murals, all shifted up, all shifted left; then an up beside a down, and a left beside a right.
                for (int c = 0; c < 2; c++)
                    for (int y = 0; y < 2; y++) { Place(kind, up, At(-12 + c, 2 + y)); Place(kind, left, At(-7 + c, 2 + y)); }
                Place(kind, up, At(-2, 3)); Place(kind, down, At(-1, 3));
                Place(kind, left, At(3, 3)); Place(kind, right, At(5, 3));
                Place(kind, left, At(9, 3)); Place(kind, right, At(9, 4));
                yield return new WaitForSecondsRealtime(1f);
                foreach (var p in placed.ToArray()) Text(p, Pic);
                yield return new WaitForSecondsRealtime(1.5f);
                foreach (var (x, how) in new[] { (-12, "up"), (-7, "left") })
                {
                    float worst = 0f;
                    for (int c = 0; c < 2; c++)
                        for (int y = 0; y < 2; y++)
                        {
                            var s = Look1(At(x + c, 2 + y), Vector3.forward);
                            worst = Mathf.Max(worst, s.Ok ? WorstCorner(s, c / 2f, y / 2f, (c + 1) / 2f, (y + 1) / 2f, 1f, 0) : 9f);
                        }
                    Check(worst < Tol, $"{kind}: 2x2 all shifted {how} make one picture (out by {worst:F4})");
                }
                foreach (var (p, what) in new[] { (At(-2, 3), "up beside down"), (At(-1, 3), "down beside up"), (At(9, 3), "left under right"), (At(9, 4), "right over left") })
                {
                    var s = Look1(p, Vector3.forward);
                    float e = s.Ok ? WorstCorner(s, 0, 0, 1, 1, 1f, 0) : 9f;
                    Check(e < Tol, $"{kind}: {what} keeps its own whole picture (out by {e:F4})");
                }
                yield return Photo("offsets_" + kind, new Vector3(fx - 1f, fy + 3f, fz - 8f));
                yield return Clear();
            }

            // Plain boards still tile whichever way up they were placed.
            Block p1 = Block.GetBlockByName("kitsunePoster1x1");
            Place("kitsunePoster1x1", FindRotation(p1, Vector3.forward, Vector3.up), At(0, 2));
            Place("kitsunePoster1x1", FindRotation(p1, Vector3.forward, Vector3.down), At(1, 2));
            yield return new WaitForSecondsRealtime(1f);
            Text(At(0, 2), Pic); Text(At(1, 2), Pic);
            yield return new WaitForSecondsRealtime(1f);
            var l = Look1(At(0, 2), Vector3.forward);
            var rr = Look1(At(1, 2), Vector3.forward);
            float el = l.Ok ? WorstCorner(l, 0, 0, 0.5f, 1, 2f, 0) : 9f, er = rr.Ok ? WorstCorner(rr, 0.5f, 0, 1, 1, 2f, 0) : 9f;
            Check(el < Tol && er < Tol, $"kitsunePoster1x1: upright beside upside down still make one picture (out by {el:F4}, {er:F4})");
            yield return Clear();
        }

        // ---------- pictures ----------

        private IEnumerator Pictures((string name, int bw, int bh, float w, float h, float rim, bool offset)[] boards)
        {
            foreach (string prefix in new[] { "kitsunePoster", "kitsuneGraffiti" })
            {
                int x = -12;
                foreach (var b in boards.Where(b => b.name.StartsWith(prefix)))
                {
                    Block block = Block.GetBlockByName(b.name);
                    int r = FindRotation(block, Vector3.forward, Vector3.up);
                    int lowX = Cells(block, r).Min(c => c.x);
                    Place(b.name, r, At(x - lowX, 1));
                    x += b.bw + 1;
                }
                // The same area in single blocks, to compare the 3x2 with.
                Block one = Block.GetBlockByName(prefix + "1x1");
                for (int c = 0; c < 3; c++)
                    for (int y = 0; y < 2; y++) Place(prefix + "1x1", FindRotation(one, Vector3.forward, Vector3.up), At(x + c, 1 + y));
                yield return new WaitForSecondsRealtime(1f);
                foreach (var p in placed.ToArray()) Text(p, Pic);
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Photo("sizes_" + prefix, new Vector3(fx - 6f, fy + 2f, fz - 4f));
                yield return Photo("sizes2_" + prefix, new Vector3(fx + 6f, fy + 2f, fz - 4f));
                yield return Clear();
            }
        }

        private IEnumerator Photo(string name, Vector3 stand)
        {
            // Feet on the pad: the eye is about 1.6 up.
            me.SetPosition(new Vector3(stand.x, fy + 1.05f, stand.z));
            me.SetRotation(Vector3.zero);
            yield return new WaitForSecondsRealtime(1.2f);
            me.SetRotation(Vector3.zero);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return new WaitForEndOfFrame();
            Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
            shot++;
            string file = $"{shot:000}_{name}.jpg";
            File.WriteAllBytes(Path.Combine(Dir, file), t.EncodeToJPG(88));
            Destroy(t);
            Say("picture " + file);
        }
    }
}
