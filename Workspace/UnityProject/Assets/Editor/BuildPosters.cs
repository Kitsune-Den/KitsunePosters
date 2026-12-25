using System.IO;
using UnityEditor;
using UnityEngine;

// Builds Resources/KitsunePosters.unity3d for the mod.
//   Unity.exe -batchmode -quit -projectPath <this project> -executeMethod BuildPosters.Build -logFile <log>
//
// Everything is procedural: a thin frameless board (scaled cube, flush against
// the block volume's +Z face, front facing -Z) with a TextMesh child on the
// front for TEFeatureSignable. The 7D2D tag-order rule applies: this project's
// tags are exactly Item, T_Mesh, B_Mesh, T_Mesh_B, T_Block (TagManager.asset),
// because bundles store tags as indexes into the game's own tag list.
//
// Orientation constants, should the in-game test disagree:
// - board on the wrong face of the block: flip BoardSide to -1
// - image/text on the back of the board: see FaceOffset in PosterSurface.cs
public static class BuildPosters
{
    private const string Dir = "Assets/Posters";
    private const string BundleName = "kitsuneposters.unity3d";
    private const float Thickness = 0.04f;
    private const float BoardSide = 1f; // +1: flush against +Z; -1: flush against -Z

    // Every board keeps 1 cm clear of its block edge and shows a 3 cm rim all
    // the way round the image (Rim here and in PosterSurface.cs must agree).
    private const float Gap = 0.01f;
    private const float Rim = 0.03f;

    // Board width and height in metres. Full() fills whole blocks, so the image
    // can be a hair off the exact ratio; Ratio() is for the movie-poster shapes
    // that don't fill their blocks anyway: the image is exactly that ratio and
    // the rim goes round it. All sit centred in their block volume
    // (MultiBlockDim and ModelOffset in blocks.xml).
    private static readonly (string name, Vector2 board)[] Sizes =
    {
        ("poster_1x1", Full(1, 1)),
        ("poster_2x2", Full(2, 2)),
        ("poster_3x2", Full(3, 2)),
        ("poster_3by4", Ratio(1f, 4f / 3f)),
        ("poster_9by16", Ratio(1f, 16f / 9f)),
        ("poster_2by3_small", Ratio(0.5f, 1.5f)),
        ("poster_2by3", Ratio(1f, 1.5f)),
        ("poster_2by3_large", Full(2, 3)),
    };

    private static Vector2 Full(float w, float h)
    {
        return new Vector2(w - 2f * Gap, h - 2f * Gap);
    }

    private static Vector2 Ratio(float w, float heightPerWidth)
    {
        float image = w - 2f * (Gap + Rim);
        return new Vector2(image + 2f * Rim, image * heightPerWidth + 2f * Rim);
    }

    // Graffiti has no rim to show, so pane and image fill the blocks to the
    // edge: a 3x2 is the same size as six 1x1 side by side.
    private static readonly (string name, Vector2 board)[] GraffitiSizes =
    {
        ("graffiti_1x1", new Vector2(1, 1)),
        ("graffiti_2x2", new Vector2(2, 2)),
        ("graffiti_3x2", new Vector2(3, 2)),
        ("graffiti_2x3", new Vector2(2, 3)),
    };

    public static void Build()
    {
        Directory.CreateDirectory(Dir);
        AssetDatabase.Refresh();

        // Dark mat: with the default fill mode the image covers it anyway, and
        // in fit mode the margins read as a frame mat, not a lightbox.
        var board = new Material(Shader.Find("Standard")) { name = "PosterBoard" };
        board.color = new Color(0.16f, 0.15f, 0.14f);
        board.SetFloat("_Glossiness", 0.08f);
        AssetDatabase.CreateAsset(board, Dir + "/PosterBoard.mat");

        // Ghost mat for graffiti: Standard in Fade mode, faint, so the empty
        // block can be found. PosterSurface clones the Board's material for the
        // image quad (color reset to white) and then switches it to opaque or
        // cutout for the picture it shows (see PosterSurface.SetGraffitiBlend);
        // Fade stays only as the fallback for a bundle without the cutout mat.
        // Fade keywords must be baked here or the bundle strips them.
        var ghost = new Material(Shader.Find("Standard")) { name = "GraffitiGhost" };
        ghost.SetFloat("_Mode", 2f); // Fade
        ghost.SetOverrideTag("RenderType", "Transparent");
        ghost.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        ghost.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        ghost.SetInt("_ZWrite", 0);
        ghost.DisableKeyword("_ALPHATEST_ON");
        ghost.EnableKeyword("_ALPHABLEND_ON");
        ghost.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        ghost.renderQueue = 3000;
        ghost.color = new Color(0.55f, 0.75f, 0.85f, 0.18f);
        ghost.SetFloat("_Glossiness", 0f);
        AssetDatabase.CreateAsset(ghost, Dir + "/GraffitiGhost.mat");

        // Cutout mat for graffiti: a see-through PNG drawn as Standard Cutout,
        // which the game lights in its deferred pass like the posters, shadows
        // included (Fade gets none). Nothing draws with it: each graffiti prefab
        // carries it on a disabled "CutoutMaterial" renderer, so the bundle
        // keeps Standard's _ALPHATEST_ON variants and the DLL can tell the
        // bundle has them. PosterSurface switches the quad's keywords to match.
        var cutout = new Material(Shader.Find("Standard")) { name = "GraffitiCutout" };
        cutout.SetFloat("_Mode", 1f); // Cutout
        cutout.SetOverrideTag("RenderType", "TransparentCutout");
        cutout.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
        cutout.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
        cutout.SetInt("_ZWrite", 1);
        cutout.EnableKeyword("_ALPHATEST_ON");
        cutout.DisableKeyword("_ALPHABLEND_ON");
        cutout.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        cutout.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        cutout.SetFloat("_Cutoff", 0.5f);
        cutout.SetFloat("_Glossiness", 0.08f);
        AssetDatabase.CreateAsset(cutout, Dir + "/GraffitiCutout.mat");

        // Sign text material: the built-in font material draws over everything
        // (ZTest Always), which leaks poster URLs through walls. Our shader is
        // the same alpha blend with a normal depth test; the DLL rebinds its
        // _MainTex to the live font atlas at runtime.
        var text = new Material(Shader.Find("KitsunePosters/TextOccluded")) { name = "PosterText" };
        AssetDatabase.CreateAsset(text, Dir + "/PosterText.mat");

        foreach (var (name, size) in Sizes)
        {
            MakePrefab(name, size, board, Thickness, text);
        }
        // Graffiti: near-flat ghost panes; the DLL hides them once an image shows.
        foreach (var (name, size) in GraffitiSizes)
        {
            MakePrefab(name, size, ghost, 0.02f, text, cutout);
        }
        WriteBundle();
    }

    private static void MakePrefab(string name, Vector2 size, Material mat, float thickness, Material textMat, Material cutoutMat = null)
    {
        var root = new GameObject(name);

        var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
        board.name = "Board";
        board.transform.SetParent(root.transform, false);
        board.transform.localPosition = new Vector3(0f, 0f, BoardSide * (0.5f - thickness / 2f));
        board.transform.localScale = new Vector3(size.x, size.y, thickness);
        var renderer = board.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Object.DestroyImmediate(board.GetComponent<Collider>());

        // KitsuneSleepyCat's lesson, learned in game: the aim ray only treats a
        // model collider as part of a block when the collider's OWN transform is
        // tagged T_Block (T_Mesh is the chunk-mesh tag and does nothing here).
        // One box on the root, tagged, Default layer - the proven pattern.
        // The collider stays a hand's width thick even on near-flat graffiti,
        // or the block could not be aimed at.
        root.tag = "T_Block";
        var box = root.AddComponent<BoxCollider>();
        float grip = Mathf.Max(thickness, 0.06f);
        box.center = new Vector3(0f, 0f, BoardSide * (0.5f - grip / 2f));
        box.size = new Vector3(size.x, size.y, grip);

        // TEFeatureSignable finds this TextMesh and drives it; our DLL parents
        // the image quad to it. TextMesh reads correctly from its -Z side,
        // which is the board's front.
        var textGo = new GameObject("TextFace");
        textGo.transform.SetParent(root.transform, false);
        textGo.transform.localPosition = new Vector3(0f, 0f, BoardSide * (0.5f - thickness) - 0.005f);
        var tm = textGo.AddComponent<TextMesh>();
        tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(0.88f, 0.85f, 0.8f); // light on the dark board
        textGo.GetComponent<MeshRenderer>().sharedMaterial = textMat;

        if (cutoutMat != null)
        {
            // Never drawn: carries the cutout material into the bundle (see Build).
            var holder = new GameObject("CutoutMaterial");
            holder.transform.SetParent(root.transform, false);
            holder.AddComponent<MeshFilter>();
            var mr = holder.AddComponent<MeshRenderer>();
            mr.sharedMaterial = cutoutMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.enabled = false;
        }

        PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}/{name}.prefab");
        Object.DestroyImmediate(root);
        Debug.Log($"[posters] prefab {name}: {size.x}x{size.y}");
    }

    private static void WriteBundle()
    {
        var outDir = Path.GetFullPath("../../KitsunePosters/Resources");
        Directory.CreateDirectory(outDir);
        var names = new System.Collections.Generic.List<string>();
        foreach (var (name, _) in Sizes)
        {
            names.Add($"{Dir}/{name}.prefab");
        }
        foreach (var (name, _) in GraffitiSizes)
        {
            names.Add($"{Dir}/{name}.prefab");
        }
        var build = new AssetBundleBuild { assetBundleName = BundleName, assetNames = names.ToArray() };
        var tmp = Path.GetFullPath("Temp/bundles");
        Directory.CreateDirectory(tmp);
        BuildPipeline.BuildAssetBundles(tmp, new[] { build }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        File.Copy(Path.Combine(tmp, BundleName), Path.Combine(outDir, "KitsunePosters.unity3d"), true);
        Debug.Log("[posters] bundle written to " + outDir);
    }
}
