using UnityEngine;

namespace KitsunePosters
{
    /// <summary>
    /// Puts a downloaded image on a sign face: hides the sign's TextMesh and
    /// parents a textured quad to it. The quad dies with the sign's GameObject
    /// on chunk unload; RefreshTextMesh re-creates it on reload.
    /// </summary>
    public static class PosterSurface
    {
        private const string QuadName = "KitsunePosterQuad";

        // The quad sits this far in front of the text anchor, along the same
        // axis the text faces. If posters render inside the sign board in
        // game, flip the sign of this constant.
        private const float FaceOffset = -0.005f;

        private static Shader posterShader;

        // A tiled cell fills the whole 1m block face so adjacent cells meet
        // seamlessly and the image reads as one mural across the group.
        private const float TiledCellSize = 1f;

        // The rim of board round a poster's image, the same on all four sides.
        // Graffiti has no board to show, so its image fills the whole pane.
        // Must agree with Rim in BuildPosters.cs.
        public const float Rim = 0.03f;

        private static Vector2[] baseUv;

        // The prefab's text material (KitsunePosters/TextOccluded) ships with
        // no texture; it needs the LIVE font atlas, not a baked copy, or the
        // glyph UVs drift when the dynamic atlas rebuilds. Shared material:
        // one bind covers every poster in the world.
        private static Material textMaterial;
        private static Font textFont;

        public static void BindTextMaterial(SmartTextMesh[] _meshes)
        {
            foreach (var mesh in _meshes)
            {
                if (mesh == null)
                {
                    continue;
                }
                var tm = mesh.GetComponent<TextMesh>();
                var renderer = mesh.GetComponent<MeshRenderer>();
                if (tm == null || renderer == null || tm.font == null)
                {
                    continue;
                }
                var mat = renderer.sharedMaterial;
                if (mat == null || mat.shader == null || !mat.shader.name.EndsWith("TextOccluded"))
                {
                    continue; // vanilla sign or an older bundle: leave it alone
                }
                textMaterial = mat;
                textFont = tm.font;
                var atlas = tm.font.material != null ? tm.font.material.mainTexture : null;
                if (atlas != null && mat.mainTexture != atlas)
                {
                    mat.mainTexture = atlas;
                }
            }
        }

        /// <summary>Dynamic font atlases rebuild at runtime; follow them.</summary>
        public static void OnFontRebuilt(Font _font)
        {
            if (textMaterial != null && _font == textFont && _font.material != null)
            {
                textMaterial.mainTexture = _font.material.mainTexture;
            }
        }

        /// <summary>
        /// Degrees to turn the image about the board's normal so it reads right
        /// side up on a wall, whatever rotation the block was placed with (R
        /// cycles through upside-down and sideways variants that the frameless
        /// board gives no clue about). Floors and ceilings have no "up" to find
        /// and keep the block's own orientation.
        /// </summary>
        public static float UprightRoll(BlockValue _bv)
        {
            var shape = _bv.Block?.shape;
            if (shape == null)
            {
                return 0f;
            }
            // The text anchor carries no rotation of its own, so the block's
            // rotation IS the board's frame.
            return UprightRoll(shape.GetRotation(_bv));
        }

        /// <summary>The same, for a board frame given as a world rotation.</summary>
        public static float UprightRoll(Quaternion _board)
        {
            // World up as the board sees it.
            Vector3 up = Quaternion.Inverse(_board) * Vector3.up;
            if (Mathf.Abs(up.z) > 0.7f)
            {
                return 0f; // lying flat
            }
            // A roll of r takes the quad's up (0,1) to (-sin r, cos r).
            float deg = Mathf.Atan2(-up.x, up.y) * Mathf.Rad2Deg;
            return Mathf.Round(deg / 90f) * 90f;
        }

        /// <summary>
        /// The roll the board actually needs as rendered: the model root's
        /// world rotation, or NaN when there's no model to read.
        /// </summary>
        public static float RenderedRoll(SmartTextMesh[] _meshes)
        {
            foreach (var mesh in _meshes)
            {
                if (mesh != null && mesh.transform.parent != null)
                {
                    return UprightRoll(mesh.transform.parent.rotation);
                }
            }
            return float.NaN;
        }

        /// <summary>
        /// Turns the text anchor (and so the image quad on it) upright. Set on
        /// every refresh: the prefab's anchor has no rotation, and a pooled
        /// GameObject must not keep the last block's roll.
        /// </summary>
        public static void SetRoll(SmartTextMesh[] _meshes, float _roll)
        {
            var rot = Quaternion.AngleAxis(_roll, Vector3.forward);
            foreach (var mesh in _meshes)
            {
                if (mesh != null)
                {
                    mesh.transform.localRotation = rot;
                }
            }
        }

        public static void Apply(SmartTextMesh[] _meshes, Texture2D _tex, float _faceW, float _faceH, PosterLayout _layout, PosterFit _mode, float _roll, int _turn, bool _hideBoard = false)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(_roll, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(_roll, -90f)) < 1f)
            {
                // Turned sideways: the image's width runs along the board's height.
                (_faceW, _faceH) = (_faceH, _faceW);
            }
            // The picture's shape as it hangs: a quarter turn swaps its sides.
            bool quarter = (_turn & 1) == 1;
            float imageAspect = quarter ? (float)_tex.height / _tex.width : (float)_tex.width / _tex.height;
            float w, h;
            if (_layout.Tiled)
            {
                w = TiledCellSize;
                h = TiledCellSize;
            }
            else if (_mode == PosterFit.Fit)
            {
                // Whole image visible, board showing round it.
                w = _faceW;
                h = _faceW / imageAspect;
                if (h > _faceH)
                {
                    w = _faceH * imageAspect;
                    h = _faceH;
                }
            }
            else
            {
                w = _faceW;
                h = _faceH;
            }

            // Fill crops the image to the face's aspect (centre crop); a tiled
            // group crops to the whole group's aspect unless stretching. The
            // crop is in the hung picture's frame; SetQuadUv turns it.
            var crop = new Rect(0f, 0f, 1f, 1f);
            bool cover = _mode == PosterFit.Fill || (_layout.Tiled && _mode != PosterFit.Stretch);
            if (cover)
            {
                float faceAspect = _layout.Tiled ? (float)_layout.Cols / _layout.Rows : _faceW / _faceH;
                if (imageAspect > faceAspect)
                {
                    float f = faceAspect / imageAspect;
                    crop = new Rect((1f - f) / 2f, 0f, f, 1f);
                }
                else if (imageAspect < faceAspect)
                {
                    float f = imageAspect / faceAspect;
                    crop = new Rect(0f, (1f - f) / 2f, 1f, f);
                }
            }

            float uSize = crop.width / _layout.Cols;
            float vSize = crop.height / _layout.Rows;
            float u0 = crop.x + _layout.Col * uSize;
            float v0 = crop.y + _layout.Row * vSize;

            foreach (var mesh in _meshes)
            {
                if (mesh == null)
                {
                    continue; // destroyed with its chunk while we downloaded
                }
                SetTextVisible(mesh, false);
                if (_hideBoard)
                {
                    // Graffiti: the backing board disappears and the image sits
                    // on the wall as a decal (its PNG transparency preserved).
                    SetBoardVisible(mesh.transform, false);
                }
                var quad = FindOrCreateQuad(mesh.transform);
                quad.transform.localScale = new Vector3(w, h, 1f);
                SetQuadUv(quad, u0, v0, uSize, vSize, _turn);
                var renderer = quad.GetComponent<MeshRenderer>();
                var mat = renderer.material;
                mat.mainTexture = _tex;
                if (_hideBoard)
                {
                    SetGraffitiBlend(mat, !HasTransparency(_tex) ? GraffitiBlend.Opaque
                        : HasCutout(mesh.transform) ? GraffitiBlend.Cutout : GraffitiBlend.Fade);
                }
                renderer.enabled = true;
            }
        }

        // The poster board's gloss (BuildPosters.cs), so an opaque graffiti
        // image shades exactly like the same image on a poster.
        private const float PosterGloss = 0.08f;

        private enum GraffitiBlend { Opaque, Cutout, Fade }

        /// <summary>
        /// Graffiti quads clone the ghost board's Fade material. A Fade (queue
        /// 3000) material is drawn in the forward pass, after the game's
        /// deferred lighting, and receives no shadows: under a low sun, with
        /// tree and building shadows across the wall, graffiti read up to 1.86
        /// times as bright as the same image on a poster (measured with
        /// tools/look-test.sh, docs/testing/graffiti-lighting.md). Opaque and
        /// Cutout both go through the deferred pass with the posters, so an
        /// image with no see-through pixels goes opaque, exactly like a poster,
        /// and one with see-through pixels goes Cutout: lit the same, at the
        /// price of hard edges (a pixel is shown or not, at alpha 0.5). Fade is
        /// left only for a bundle too old to carry the cutout variants. The
        /// opaque variant of Standard is in every bundle (PosterBoard uses it).
        /// </summary>
        private static void SetGraffitiBlend(Material _mat, GraffitiBlend _blend)
        {
            switch (_blend)
            {
                case GraffitiBlend.Fade:
                    _mat.SetFloat("_Mode", 2f);
                    _mat.SetOverrideTag("RenderType", "Transparent");
                    _mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    _mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    _mat.SetInt("_ZWrite", 0);
                    _mat.DisableKeyword("_ALPHATEST_ON");
                    _mat.EnableKeyword("_ALPHABLEND_ON");
                    _mat.SetFloat("_Glossiness", 0f);
                    _mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    break;
                case GraffitiBlend.Cutout:
                    _mat.SetFloat("_Mode", 1f);
                    _mat.SetOverrideTag("RenderType", "TransparentCutout");
                    _mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    _mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                    _mat.SetInt("_ZWrite", 1);
                    _mat.DisableKeyword("_ALPHABLEND_ON");
                    _mat.EnableKeyword("_ALPHATEST_ON");
                    _mat.SetFloat("_Cutoff", 0.5f);
                    _mat.SetFloat("_Glossiness", PosterGloss);
                    _mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                    break;
                default:
                    _mat.SetFloat("_Mode", 0f);
                    _mat.SetOverrideTag("RenderType", "");
                    _mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    _mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                    _mat.SetInt("_ZWrite", 1);
                    _mat.DisableKeyword("_ALPHABLEND_ON");
                    _mat.DisableKeyword("_ALPHATEST_ON");
                    _mat.SetFloat("_Glossiness", PosterGloss);
                    _mat.renderQueue = -1; // the shader's own: Geometry, deferred
                    break;
            }
        }

        /// <summary>
        /// Whether this graffiti model came from a bundle that carries the
        /// cutout material (a disabled "CutoutMaterial" renderer, BuildPosters.cs).
        /// Without it the bundle has no _ALPHATEST_ON variant to switch to.
        /// </summary>
        private static bool HasCutout(Transform _anchor)
        {
            var holder = _anchor.parent != null ? _anchor.parent.Find("CutoutMaterial") : null;
            var renderer = holder != null ? holder.GetComponent<MeshRenderer>() : null;
            return renderer != null && renderer.sharedMaterial != null
                && renderer.sharedMaterial.IsKeywordEnabled("_ALPHATEST_ON");
        }

        private static readonly System.Collections.Generic.Dictionary<int, bool> transparency = new System.Collections.Generic.Dictionary<int, bool>();

        /// <summary>
        /// Whether any pixel is see-through, worked out once per texture. A JPG,
        /// or a PNG saved without alpha, decodes to a format with no alpha at
        /// all. Same threshold as PosterShare's PNG-or-JPG choice.
        /// </summary>
        private static bool HasTransparency(Texture2D _tex)
        {
            int id = _tex.GetInstanceID();
            if (transparency.TryGetValue(id, out bool known))
            {
                return known;
            }
            bool result = false;
            int alpha = _tex.format == TextureFormat.RGBA32 ? 3 : _tex.format == TextureFormat.ARGB32 ? 0 : -1;
            if (alpha >= 0)
            {
                if (_tex.isReadable)
                {
                    var bytes = _tex.GetPixelData<byte>(0);
                    for (int i = alpha; i < bytes.Length; i += 4)
                    {
                        if (bytes[i] < 250)
                        {
                            result = true;
                            break;
                        }
                    }
                }
                else
                {
                    result = true; // can't look: keep the Fade it always had
                }
            }
            transparency[id] = result;
            return result;
        }

        /// <summary>
        /// Points the quad at its part of the picture. Turning happens here and
        /// not on the transform, so a tiled mural turns as one picture and the
        /// sign text under a failed image stays readable.
        /// </summary>
        private static void SetQuadUv(GameObject _quad, float _u0, float _v0, float _uSize, float _vSize, int _turn)
        {
            var filter = _quad.GetComponent<MeshFilter>();
            var mesh = filter.mesh; // per-quad instance; never write the shared primitive mesh
            var uv = new Vector2[baseUv.Length];
            for (int i = 0; i < uv.Length; i++)
            {
                uv[i] = Turned(_u0 + baseUv[i].x * _uSize, _v0 + baseUv[i].y * _vSize, _turn);
            }
            mesh.uv = uv;
        }

        /// <summary>
        /// The picture's own point that hangs at (x, y) of the wall, both 0..1
        /// from the bottom left, after _turn quarter turns clockwise.
        /// </summary>
        private static Vector2 Turned(float _x, float _y, int _turn)
        {
            switch (_turn & 3)
            {
                case 1: return new Vector2(1f - _y, _x);
                case 2: return new Vector2(1f - _x, 1f - _y);
                case 3: return new Vector2(_y, 1f - _x);
                default: return new Vector2(_x, _y);
            }
        }

        public static void HideText(SmartTextMesh[] _meshes)
        {
            foreach (var mesh in _meshes)
            {
                if (mesh != null)
                {
                    SetTextVisible(mesh, false);
                }
            }
        }

        public static void ShowText(SmartTextMesh[] _meshes)
        {
            foreach (var mesh in _meshes)
            {
                if (mesh != null)
                {
                    SetTextVisible(mesh, true);
                }
            }
        }

        /// <summary>No URL on the sign: back to a plain text sign.</summary>
        public static void Clear(SmartTextMesh[] _meshes)
        {
            foreach (var mesh in _meshes)
            {
                if (mesh == null)
                {
                    continue;
                }
                SetTextVisible(mesh, true);
                SetBoardVisible(mesh.transform, true); // graffiti ghost board comes back
                var old = mesh.transform.Find(QuadName);
                if (old != null)
                {
                    Object.Destroy(old.gameObject);
                }
            }
        }

        private static void SetBoardVisible(Transform _anchor, bool _visible)
        {
            var board = _anchor.parent != null ? _anchor.parent.Find("Board") : null;
            var renderer = board != null ? board.GetComponent<MeshRenderer>() : null;
            if (renderer != null)
            {
                renderer.enabled = _visible;
            }
        }

        /// <summary>
        /// The board's own width and height (its scale; the prefab builds it
        /// from a unit cube). Movie-poster boards don't fill their block volume,
        /// so the face can't be read off the multi-block dims.
        /// </summary>
        public static bool TryGetBoardSize(SmartTextMesh[] _meshes, out float _w, out float _h)
        {
            foreach (var mesh in _meshes)
            {
                var board = mesh != null && mesh.transform.parent != null ? mesh.transform.parent.Find("Board") : null;
                if (board != null)
                {
                    _w = board.localScale.x;
                    _h = board.localScale.y;
                    return true;
                }
            }
            _w = _h = 0f;
            return false;
        }

        private static void SetTextVisible(SmartTextMesh _mesh, bool _visible)
        {
            var renderer = _mesh.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.enabled = _visible;
            }
        }

        private static GameObject FindOrCreateQuad(Transform _anchor)
        {
            var existing = _anchor.Find(QuadName);
            if (existing != null)
            {
                return existing.gameObject;
            }

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = QuadName;
            if (baseUv == null)
            {
                // The primitive's pristine UVs, captured BEFORE anything touches
                // .mesh (which would swap sharedMesh for the instance).
                baseUv = quad.GetComponent<MeshFilter>().sharedMesh.uv;
            }
            var collider = quad.GetComponent<Collider>();
            if (collider != null)
            {
                Object.Destroy(collider); // never block targeting the sign itself
            }
            quad.layer = _anchor.gameObject.layer;
            quad.transform.SetParent(_anchor, false);
            quad.transform.localPosition = new Vector3(0f, 0f, FaceOffset);
            quad.transform.localRotation = Quaternion.identity;

            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Prefer a clone of the board's own LIT material (Standard, shipped
            // in our bundle) so the image shades with the world instead of
            // glowing like a lightbox at night. Unlit fallback for safety.
            var board = _anchor.parent != null ? _anchor.parent.Find("Board") : null;
            var boardRenderer = board != null ? board.GetComponent<MeshRenderer>() : null;
            if (boardRenderer != null && boardRenderer.sharedMaterial != null)
            {
                var mat = new Material(boardRenderer.sharedMaterial);
                mat.color = Color.white; // the board's dark tint would crush the image
                renderer.material = mat;
            }
            else
            {
                renderer.material = new Material(PosterShader());
            }
            return quad;
        }

        private static Shader PosterShader()
        {
            if (posterShader != null)
            {
                return posterShader;
            }
            // Sprites/Default is unlit, tintable and double-sided, so quad
            // orientation can't hide the image entirely; the others are
            // fallbacks in case it was stripped from the build.
            foreach (var name in new[] { "Sprites/Default", "Unlit/Texture", "UI/Default" })
            {
                posterShader = Shader.Find(name);
                if (posterShader != null)
                {
                    Log.Out($"[KitsunePosters] Using shader '{name}' for posters.");
                    return posterShader;
                }
            }
            Log.Warning("[KitsunePosters] No unlit shader found; posters will render with the primitive default material.");
            var probe = GameObject.CreatePrimitive(PrimitiveType.Quad);
            posterShader = probe.GetComponent<MeshRenderer>().material.shader;
            Object.Destroy(probe);
            return posterShader;
        }
    }
}
