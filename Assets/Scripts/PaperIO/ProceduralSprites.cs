using UnityEngine;

namespace PaperIO
{
    /// <summary>
    /// Runtime-generated crisp vector sprites so the game needs zero external art assets
    /// and maintains uniform density and clean 9-sliced UI corners.
    /// </summary>
    public static class ProceduralSprites
    {
        private static Sprite _roundedSquare;
        private static Sprite _uiRoundedPanel;
        private static Sprite _circle;
        private static Sprite _ring;
        private static Sprite _crown;
        private static Sprite _gridTile;
        private static Sprite _solidWhite;
        private static Sprite _emblemVisor;
        private static Sprite _emblemBolt;
        private static Sprite _emblemStar;
        private static Sprite _emblemDiamond;
        private static Sprite _coin;

        public static Sprite SolidWhite
        {
            get
            {
                if (_solidWhite == null)
                {
                    var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp
                    };
                    var px = new Color32[16];
                    for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                    tex.SetPixels32(px);
                    tex.Apply(false);
                    _solidWhite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                }
                return _solidWhite;
            }
        }

        public static Sprite RoundedSquare
        {
            get
            {
                if (_roundedSquare == null)
                    _roundedSquare = CreateRoundedRectSprite(128, 26f, false);
                return _roundedSquare;
            }
        }

        public static Sprite UIRoundedPanel
        {
            get
            {
                if (_uiRoundedPanel == null)
                    _uiRoundedPanel = CreateRoundedRectSprite(96, 18f, true);
                return _uiRoundedPanel;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (_circle == null)
                    _circle = CreateCircleSprite(96);
                return _circle;
            }
        }

        public static Sprite Ring
        {
            get
            {
                if (_ring == null)
                    _ring = CreateRingSprite(512, 0.968f, 0.996f);
                return _ring;
            }
        }

        public static Sprite Crown
        {
            get
            {
                if (_crown == null)
                    _crown = CreateCrownSprite(96);
                return _crown;
            }
        }

        public static Sprite GridTile
        {
            get
            {
                if (_gridTile == null)
                    _gridTile = CreateGridTileSprite(128);
                return _gridTile;
            }
        }

        public static Sprite EmblemVisor => _emblemVisor ??= CreateVisorSprite(96);
        public static Sprite EmblemBolt => _emblemBolt ??= CreateBoltSprite(96);
        public static Sprite EmblemStar => _emblemStar ??= CreateStarSprite(96);
        public static Sprite EmblemDiamond => _emblemDiamond ??= CreateDiamondSprite(96);
        public static Sprite Coin => _coin ??= CreateCoinSprite(96);

        private static Sprite CreateRoundedRectSprite(int size, float radiusPx, bool nineSlice)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[size * size];
            float half = size * 0.5f;
            float innerHalf = half - radiusPx - 1.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - innerHalf, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - innerHalf, 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radiusPx;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false);

            if (nineSlice)
            {
                float b = radiusPx + 4f;
                return Sprite.Create(
                    tex,
                    new Rect(0, 0, size, size),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    new Vector4(b, b, b, b));
            }

            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[size * size];
            float half = size * 0.5f;
            float r = half - 1.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float dy = y + 0.5f - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - r;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateRingSprite(int size, float innerNorm, float outerNorm)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[size * size];
            float half = size * 0.5f;
            float innerR = half * innerNorm;
            float outerR = half * outerNorm;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float dy = y + 0.5f - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float aOuter = Mathf.Clamp01(outerR - dist + 0.5f);
                    float aInner = Mathf.Clamp01(dist - innerR + 0.5f);
                    float alpha = Mathf.Min(aOuter, aInner);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateCrownSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    bool inside = false;

                    // Base band
                    if (nx >= 0.14f && nx <= 0.86f && ny >= 0.18f && ny <= 0.34f)
                        inside = true;

                    // Three crown peaks
                    if (ny >= 0.30f && ny <= 0.80f && nx >= 0.14f && nx <= 0.86f)
                    {
                        float t = (nx - 0.14f) / 0.72f;
                        // Peak profile at x=0, 0.5, 1.0
                        float pLeft = Mathf.Max(0f, 1f - Mathf.Abs(t - 0.08f) * 3.6f);
                        float pMid  = Mathf.Max(0f, 1f - Mathf.Abs(t - 0.50f) * 3.8f);
                        float pRight = Mathf.Max(0f, 1f - Mathf.Abs(t - 0.92f) * 3.6f);
                        float h = 0.34f + Mathf.Max(pLeft * 0.36f, Mathf.Max(pMid * 0.46f, pRight * 0.36f));
                        if (ny <= h) inside = true;
                    }

                    px[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateGridTileSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat
            };
            var px = new Color32[size * size];
            Color32 floor = Palette.ArenaFloor;
            Color32 line = Palette.ArenaGrid;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isLine = x < 3 || y < 3;
                    px[y * size + x] = isLine ? line : floor;
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false);
            // 128 px per unit -> 1 world unit per tile (FullRect required for SpriteDrawMode.Tiled)
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        }

        private static Sprite CreateVisorSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    bool hit = nx >= 0.14f && nx <= 0.86f && ny >= 0.48f && ny <= 0.72f;
                    px[y * size + x] = hit ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateBoltSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    bool top = ny >= 0.45f && ny <= 0.88f && nx >= 0.34f - (ny - 0.45f) * 0.25f && nx <= 0.62f - (ny - 0.45f) * 0.25f;
                    bool bot = ny >= 0.12f && ny <= 0.55f && nx >= 0.38f + (0.55f - ny) * 0.25f && nx <= 0.66f + (0.55f - ny) * 0.25f;
                    px[y * size + x] = (top || bot) ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateStarSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f) / size - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Atan2(dy, dx);
                    float starR = 0.24f + 0.14f * Mathf.Cos(a * 5f - Mathf.PI * 0.5f);
                    px[y * size + x] = r <= starR ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateDiamondSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = Mathf.Abs((y + 0.5f) / size - 0.5f);
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / size - 0.5f);
                    bool hit = (dx + dy) <= 0.36f;
                    px[y * size + x] = hit ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateCoinSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f) / size - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alphaF = Mathf.Clamp01((0.46f - dist) * size * 0.5f);
                    if (alphaF <= 0f)
                    {
                        px[y * size + x] = new Color32(255, 255, 255, 0);
                        continue;
                    }

                    bool rim = dist >= 0.35f;
                    bool centerBar = Mathf.Abs(dx) <= 0.06f && Mathf.Abs(dy) <= 0.21f;
                    byte shade = (rim || centerBar) ? (byte)255 : (byte)200;
                    px[y * size + x] = new Color32(shade, shade, shade, (byte)Mathf.RoundToInt(alphaF * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
