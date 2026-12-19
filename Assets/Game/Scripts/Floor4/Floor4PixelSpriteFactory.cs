using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates and caches crisp FilterMode.Point 32-PPU pixel-art sprites at runtime for
/// Chapter 5: Floor 4 (Top-Down Lounge/Rooms/Toilets, Giant Hunched Boss articulated rig,
/// Destructible Domain furniture + splinter debris, Closet-slat POV, Police Officers, etc.).
/// </summary>
public static class Floor4PixelSpriteFactory
{
    private const float PPU = 32f;
    private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

    private static Sprite GetOrCreate(string key, int w, int h, System.Action<Color[]> draw, Vector2? pivot = null)
    {
        if (Cache.TryGetValue(key, out Sprite existing) && existing != null)
        {
            return existing;
        }

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = "F4_" + key,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] pixels = new Color[w * h];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.clear;

        draw(pixels);
        tex.SetPixels(pixels);
        tex.Apply();

        Sprite sprite = Sprite.Create(
            tex,
            new Rect(0, 0, w, h),
            pivot ?? new Vector2(0.5f, 0.5f),
            PPU
        );
        sprite.name = "F4_" + key;
        Cache[key] = sprite;
        return sprite;
    }

    private static void FillRect(Color[] px, int w, int h, int x0, int y0, int rw, int rh, Color c)
    {
        int x1 = Mathf.Min(w, x0 + rw);
        int y1 = Mathf.Min(h, y0 + rh);
        for (int y = Mathf.Max(0, y0); y < y1; y++)
        {
            int row = y * w;
            for (int x = Mathf.Max(0, x0); x < x1; x++)
            {
                px[row + x] = c;
            }
        }
    }

    private static void StrokeRect(Color[] px, int w, int h, int x0, int y0, int rw, int rh, Color c)
    {
        FillRect(px, w, h, x0, y0, rw, 1, c);
        FillRect(px, w, h, x0, y0 + rh - 1, rw, 1, c);
        FillRect(px, w, h, x0, y0, 1, rh, c);
        FillRect(px, w, h, x0 + rw - 1, y0, 1, rh, c);
    }

    private static void SetPx(Color[] px, int w, int h, int x, int y, Color c)
    {
        if (x < 0 || x >= w || y < 0 || y >= h) return;
        px[y * w + x] = c;
    }

    private static void FillCircle(Color[] px, int w, int h, float cx, float cy, float r, Color c)
    {
        float r2 = r * r;
        int minX = Mathf.Max(0, Mathf.FloorToInt(cx - r));
        int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(cx + r));
        int minY = Mathf.Max(0, Mathf.FloorToInt(cy - r));
        int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(cy + r));
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float dx = x - cx;
                float dy = y - cy;
                if (dx * dx + dy * dy <= r2) px[y * w + x] = c;
            }
        }
    }

    public static Sprite GetWhiteSquare()
    {
        return GetOrCreate("WhiteSquare", 4, 4, px =>
        {
            FillRect(px, 4, 4, 0, 0, 4, 4, Color.white);
        });
    }

    // ── Floor & Wall Tiles ─────────────────────────────────────────────────────────

    public static Sprite GetBathroomTile()
    {
        return GetOrCreate("BathroomTile", 32, 32, px =>
        {
            Color tileA = new Color(0.28f, 0.31f, 0.33f, 1f);
            Color tileB = new Color(0.23f, 0.26f, 0.28f, 1f);
            Color grout = new Color(0.14f, 0.15f, 0.17f, 1f);
            Color grime = new Color(0.18f, 0.16f, 0.14f, 1f);

            FillRect(px, 32, 32, 0, 0, 32, 32, grout);
            for (int ty = 0; ty < 4; ty++)
            {
                for (int tx = 0; tx < 4; tx++)
                {
                    Color c = ((tx + ty) % 2 == 0) ? tileA : tileB;
                    FillRect(px, 32, 32, tx * 8 + 1, ty * 8 + 1, 7, 7, c);
                }
            }
            FillRect(px, 32, 32, 5, 11, 3, 2, grime);
            FillRect(px, 32, 32, 22, 24, 4, 2, grime);
        });
    }

    public static Sprite GetCrimsonRugTile()
    {
        return GetOrCreate("CrimsonRugTile", 32, 32, px =>
        {
            Color baseRed = new Color(0.32f, 0.09f, 0.11f, 1f);
            Color trimGold = new Color(0.54f, 0.43f, 0.24f, 1f);
            Color darkTrim = new Color(0.18f, 0.05f, 0.06f, 1f);

            FillRect(px, 32, 32, 0, 0, 32, 32, baseRed);
            FillRect(px, 32, 32, 0, 0, 32, 2, darkTrim);
            FillRect(px, 32, 32, 0, 30, 32, 2, darkTrim);
            FillRect(px, 32, 32, 0, 3, 32, 2, trimGold);
            FillRect(px, 32, 32, 0, 27, 32, 2, trimGold);
            for (int x = 4; x < 32; x += 8)
            {
                FillRect(px, 32, 32, x, 14, 3, 4, new Color(0.39f, 0.12f, 0.14f, 1f));
            }
        });
    }

    public static Sprite GetDomainWallpaperTile()
    {
        return GetOrCreate("DomainWallpaper", 32, 32, px =>
        {
            Color bg = new Color(0.11f, 0.07f, 0.09f, 1f);
            Color stripe = new Color(0.16f, 0.09f, 0.11f, 1f);
            Color wainscot = new Color(0.18f, 0.12f, 0.10f, 1f);
            Color trim = new Color(0.28f, 0.18f, 0.14f, 1f);

            FillRect(px, 32, 32, 0, 0, 32, 32, bg);
            for (int x = 0; x < 32; x += 6)
            {
                FillRect(px, 32, 32, x, 8, 2, 24, stripe);
            }
            FillRect(px, 32, 32, 0, 0, 32, 8, wainscot);
            FillRect(px, 32, 32, 0, 8, 32, 2, trim);
            // Cracks
            SetPx(px, 32, 32, 11, 20, Color.black);
            SetPx(px, 32, 32, 12, 19, Color.black);
            SetPx(px, 32, 32, 12, 18, Color.black);
            SetPx(px, 32, 32, 13, 17, Color.black);
        });
    }

    public static Sprite GetDomainFloorboardTile()
    {
        return GetOrCreate("DomainFloorboard", 32, 16, px =>
        {
            Color woodDark = new Color(0.14f, 0.09f, 0.07f, 1f);
            Color woodMid = new Color(0.22f, 0.14f, 0.11f, 1f);
            Color woodTop = new Color(0.32f, 0.21f, 0.15f, 1f);

            FillRect(px, 32, 16, 0, 0, 32, 16, woodDark);
            FillRect(px, 32, 16, 0, 10, 32, 4, woodMid);
            FillRect(px, 32, 16, 0, 14, 32, 2, woodTop);
            for (int x = 0; x < 32; x += 8)
            {
                FillRect(px, 32, 16, x, 0, 1, 16, Color.black);
            }
        });
    }

    // ── Floor 4 Top-Down Props ─────────────────────────────────────────────────────

    public static Sprite GetUprightPiano()
    {
        return GetOrCreate("UprightPiano", 48, 32, px =>
        {
            Color body = new Color(0.12f, 0.08f, 0.07f, 1f);
            Color hi = new Color(0.23f, 0.16f, 0.13f, 1f);
            Color gold = new Color(0.68f, 0.56f, 0.28f, 1f);
            Color ivory = new Color(0.92f, 0.90f, 0.84f, 1f);

            FillRect(px, 48, 32, 4, 4, 40, 24, body);
            StrokeRect(px, 48, 32, 4, 4, 40, 24, hi);
            FillRect(px, 48, 32, 6, 22, 36, 4, hi);
            // Keyboard
            FillRect(px, 48, 32, 8, 10, 32, 6, ivory);
            for (int x = 10; x < 38; x += 4)
            {
                if (x != 22 && x != 34) FillRect(px, 48, 32, x, 13, 2, 3, Color.black);
            }
            // Pedals
            FillRect(px, 48, 32, 20, 5, 2, 3, gold);
            FillRect(px, 48, 32, 26, 5, 2, 3, gold);
        });
    }

    public static Sprite GetToiletProp()
    {
        return GetOrCreate("Toilet", 24, 28, px =>
        {
            Color porc = new Color(0.76f, 0.78f, 0.76f, 1f);
            Color shade = new Color(0.55f, 0.58f, 0.57f, 1f);
            Color water = new Color(0.22f, 0.27f, 0.29f, 1f);
            Color outline = new Color(0.16f, 0.18f, 0.19f, 1f);

            // Tank
            FillRect(px, 24, 28, 4, 18, 16, 8, porc);
            StrokeRect(px, 24, 28, 4, 18, 16, 8, outline);
            // Bowl
            FillCircle(px, 24, 28, 12, 10, 7f, outline);
            FillCircle(px, 24, 28, 12, 10, 6f, porc);
            FillCircle(px, 24, 28, 12, 10, 4f, shade);
            FillCircle(px, 24, 28, 12, 10, 2.5f, water);
        });
    }

    public static Sprite GetSinkProp(bool bloodStained = false)
    {
        string key = bloodStained ? "SinkBlood" : "Sink";
        return GetOrCreate(key, 28, 22, px =>
        {
            Color porc = new Color(0.74f, 0.76f, 0.75f, 1f);
            Color basin = new Color(0.48f, 0.51f, 0.52f, 1f);
            Color outline = new Color(0.16f, 0.17f, 0.18f, 1f);
            Color metal = new Color(0.62f, 0.65f, 0.68f, 1f);

            FillRect(px, 28, 22, 3, 4, 22, 14, porc);
            StrokeRect(px, 28, 22, 3, 4, 22, 14, outline);
            FillRect(px, 28, 22, 6, 7, 16, 8, basin);
            FillRect(px, 28, 22, 13, 14, 2, 5, metal);
            if (bloodStained)
            {
                Color blood = new Color(0.56f, 0.08f, 0.09f, 1f);
                FillCircle(px, 28, 22, 14, 10, 3f, blood);
                FillRect(px, 28, 22, 11, 8, 5, 2, new Color(0.38f, 0.05f, 0.06f, 1f));
            }
        });
    }

    public static Sprite GetCrackedMirror()
    {
        return GetOrCreate("CrackedMirror", 28, 20, px =>
        {
            Color frame = new Color(0.28f, 0.22f, 0.18f, 1f);
            Color glass = new Color(0.52f, 0.60f, 0.66f, 0.92f);
            Color sheen = new Color(0.75f, 0.82f, 0.88f, 0.95f);
            Color crack = new Color(0.12f, 0.14f, 0.16f, 1f);

            FillRect(px, 28, 20, 2, 2, 24, 16, frame);
            FillRect(px, 28, 20, 4, 4, 20, 12, glass);
            FillRect(px, 28, 20, 6, 12, 4, 2, sheen);
            FillRect(px, 28, 20, 8, 10, 3, 2, sheen);
            // Crack lines
            for (int i = 0; i < 8; i++) SetPx(px, 28, 20, 14 + i / 2, 4 + i, crack);
            for (int i = 0; i < 6; i++) SetPx(px, 28, 20, 15 - i, 10 + i / 2, crack);
        });
    }

    public static Sprite GetFloorLamp()
    {
        return GetOrCreate("FloorLamp", 20, 36, px =>
        {
            Color brass = new Color(0.62f, 0.49f, 0.25f, 1f);
            Color shade = new Color(0.86f, 0.72f, 0.44f, 1f);
            Color shadeRim = new Color(0.58f, 0.42f, 0.22f, 1f);

            FillRect(px, 20, 36, 5, 2, 10, 3, brass);
            FillRect(px, 20, 36, 9, 5, 2, 18, brass);
            FillRect(px, 20, 36, 3, 22, 14, 10, shade);
            StrokeRect(px, 20, 36, 3, 22, 14, 10, shadeRim);
        });
    }

    public static Sprite GetYellowSedativeVial()
    {
        return GetOrCreate("YellowSedativeVial", 16, 20, px =>
        {
            Color glass = new Color(0.75f, 0.82f, 0.85f, 0.85f);
            Color cap = new Color(0.85f, 0.84f, 0.80f, 1f);
            Color yellow = new Color(0.95f, 0.82f, 0.22f, 1f);
            Color label = new Color(0.92f, 0.90f, 0.82f, 1f);
            Color outline = new Color(0.10f, 0.10f, 0.12f, 1f);

            FillRect(px, 16, 20, 4, 2, 8, 12, glass);
            StrokeRect(px, 16, 20, 4, 2, 8, 12, outline);
            FillRect(px, 16, 20, 5, 3, 6, 5, yellow);
            FillRect(px, 16, 20, 5, 8, 6, 4, label);
            FillRect(px, 16, 20, 5, 14, 6, 4, cap);
            StrokeRect(px, 16, 20, 5, 14, 6, 4, outline);
        });
    }

    public static Sprite GetCrayonDrawing()
    {
        return GetOrCreate("CrayonDrawing", 24, 20, px =>
        {
            Color paper = new Color(0.90f, 0.86f, 0.76f, 1f);
            Color border = new Color(0.42f, 0.36f, 0.28f, 1f);
            Color red = new Color(0.78f, 0.18f, 0.18f, 1f);
            Color blue = new Color(0.24f, 0.42f, 0.75f, 1f);
            Color whiteCoat = new Color(0.72f, 0.72f, 0.76f, 1f);

            FillRect(px, 24, 20, 2, 2, 20, 16, paper);
            StrokeRect(px, 24, 20, 2, 2, 20, 16, border);
            // Stick figures
            FillRect(px, 24, 20, 6, 6, 2, 6, blue);
            FillRect(px, 24, 20, 11, 5, 2, 5, red);
            FillRect(px, 24, 20, 16, 6, 3, 8, whiteCoat);
            SetPx(px, 24, 20, 17, 15, red);
        });
    }

    public static Sprite GetTornPhoto()
    {
        return GetOrCreate("TornPhoto", 22, 18, px =>
        {
            Color sepia = new Color(0.68f, 0.58f, 0.44f, 1f);
            Color dark = new Color(0.26f, 0.20f, 0.15f, 1f);
            Color edge = new Color(0.92f, 0.88f, 0.80f, 1f);

            FillRect(px, 22, 18, 2, 2, 14, 14, edge);
            FillRect(px, 22, 18, 4, 4, 11, 10, sepia);
            FillRect(px, 22, 18, 6, 5, 3, 7, dark);
            FillRect(px, 22, 18, 10, 5, 3, 6, dark);
            // Jagged torn right edge
            SetPx(px, 22, 18, 16, 13, edge);
            SetPx(px, 22, 18, 17, 10, edge);
            SetPx(px, 22, 18, 16, 7, edge);
            SetPx(px, 22, 18, 17, 4, edge);
        });
    }

    public static Sprite GetCrimeBloodStain()
    {
        return GetOrCreate("CrimeBloodStain", 48, 36, px =>
        {
            Color deep = new Color(0.30f, 0.04f, 0.05f, 0.88f);
            Color mid = new Color(0.45f, 0.06f, 0.07f, 0.78f);
            FillCircle(px, 48, 36, 22, 18, 12f, mid);
            FillCircle(px, 48, 36, 26, 16, 9f, deep);
            FillCircle(px, 48, 36, 15, 13, 6f, deep);
            FillCircle(px, 48, 36, 36, 23, 4f, mid);
            FillCircle(px, 48, 36, 10, 24, 3f, mid);
        });
    }

    public static Sprite GetClawGougeDecal()
    {
        return GetOrCreate("ClawGouge", 48, 24, px =>
        {
            Color scar = new Color(0.05f, 0.03f, 0.04f, 0.92f);
            Color splinter = new Color(0.34f, 0.22f, 0.14f, 0.85f);
            for (int c = 0; c < 4; c++)
            {
                int yBase = 4 + c * 5;
                for (int x = 3; x < 45; x++)
                {
                    int y = yBase + (x / 16);
                    SetPx(px, 48, 24, x, y, scar);
                    SetPx(px, 48, 24, x, y + 1, scar);
                    if (x % 5 == 0) SetPx(px, 48, 24, x, y - 1, splinter);
                }
            }
        });
    }

    public static Sprite GetRoom403Closet()
    {
        return GetOrCreate("Room403Closet", 40, 48, px =>
        {
            Color wood = new Color(0.24f, 0.15f, 0.11f, 1f);
            Color dark = new Color(0.12f, 0.07f, 0.05f, 1f);
            Color trim = new Color(0.36f, 0.24f, 0.17f, 1f);
            Color brass = new Color(0.72f, 0.58f, 0.28f, 1f);
            Color glow = new Color(0.85f, 0.25f, 0.30f, 0.75f);

            FillRect(px, 40, 48, 2, 2, 36, 44, wood);
            StrokeRect(px, 40, 48, 2, 2, 36, 44, dark);
            StrokeRect(px, 40, 48, 5, 6, 14, 36, trim);
            StrokeRect(px, 40, 48, 21, 6, 14, 36, trim);
            // Vertical slats on upper panels
            for (int y = 26; y <= 38; y += 3)
            {
                FillRect(px, 40, 48, 7, y, 10, 1, dark);
                FillRect(px, 40, 48, 23, y, 10, 1, dark);
            }
            // Center crack glow
            FillRect(px, 40, 48, 19, 6, 2, 36, glow);
            // Knobs
            FillRect(px, 40, 48, 16, 21, 2, 3, brass);
            FillRect(px, 40, 48, 22, 21, 2, 3, brass);
        });
    }

    public static Sprite GetMemoryShard4Icon()
    {
        return GetOrCreate("MemoryShard4Icon", 32, 32, px =>
        {
            Color rim = new Color(0.96f, 0.94f, 0.96f, 1f);
            Color mid = new Color(0.82f, 0.24f, 0.30f, 1f);
            Color core = new Color(0.98f, 0.68f, 0.70f, 1f);
            Color deep = new Color(0.40f, 0.08f, 0.12f, 1f);

            for (int y = 2; y < 30; y++)
            {
                int halfW = y < 16 ? (y - 2) * 10 / 14 + 1 : (30 - y) * 10 / 14 + 1;
                int x0 = 16 - halfW;
                int x1 = 16 + halfW;
                for (int x = x0; x <= x1; x++)
                {
                    if (x == x0 || x == x1 || y == 2 || y == 29) SetPx(px, 32, 32, x, y, rim);
                    else if (x < 16) SetPx(px, 32, 32, x, y, mid);
                    else SetPx(px, 32, 32, x, y, deep);
                }
            }
            FillCircle(px, 32, 32, 15, 16, 3.5f, core);
        });
    }

    public static Sprite GetShadowMiasmaBarrier()
    {
        return GetOrCreate("ShadowBarrier", 48, 32, px =>
        {
            Color pitch = new Color(0.04f, 0.02f, 0.03f, 0.94f);
            Color vein = new Color(0.58f, 0.08f, 0.10f, 0.85f);
            FillRect(px, 48, 32, 2, 2, 44, 28, pitch);
            for (int x = 4; x < 44; x += 6)
            {
                FillRect(px, 48, 32, x, 4, 2, 24, vein);
            }
            FillRect(px, 48, 32, 6, 14, 36, 3, vein);
        });
    }

    // ── Giant Hunched Boss Multi-Part Articulated Rig (NO KNIFE — Massive Black Claws) ──

    public static Sprite GetBossTorso()
    {
        return GetOrCreate("BossTorso", 64, 88, px =>
        {
            Color voidBlack = new Color(0.05f, 0.04f, 0.06f, 1f);
            Color charcoal = new Color(0.11f, 0.09f, 0.12f, 1f);
            Color bone = new Color(0.24f, 0.19f, 0.22f, 1f);
            Color crimsonVein = new Color(0.52f, 0.07f, 0.09f, 1f);

            // Hunched back silhouette curving forward to the left (-X)
            FillCircle(px, 64, 88, 36, 56, 22f, voidBlack);
            FillCircle(px, 64, 88, 28, 64, 18f, voidBlack);
            FillRect(px, 64, 88, 22, 16, 28, 42, voidBlack);
            // Legs
            FillRect(px, 64, 88, 24, 0, 10, 22, voidBlack);
            FillRect(px, 64, 88, 38, 0, 10, 20, voidBlack);
            // Hunched spine ridge highlights
            FillCircle(px, 64, 88, 38, 60, 14f, charcoal);
            for (int i = 0; i < 6; i++)
            {
                int sx = 46 - i * 3;
                int sy = 44 + i * 6;
                FillRect(px, 64, 88, sx, sy, 5, 3, bone);
            }
            // Rib-like crimson scars on chest
            FillRect(px, 64, 88, 24, 46, 10, 2, crimsonVein);
            FillRect(px, 64, 88, 25, 40, 10, 2, crimsonVein);
            FillRect(px, 64, 88, 26, 34, 9, 2, crimsonVein);
        }, new Vector2(0.5f, 0.05f));
    }

    public static Sprite GetBossHead()
    {
        return GetOrCreate("BossHead", 36, 36, px =>
        {
            Color voidBlack = new Color(0.04f, 0.03f, 0.05f, 1f);
            Color paleAsh = new Color(0.18f, 0.15f, 0.17f, 1f);
            Color jaw = new Color(0.10f, 0.06f, 0.08f, 1f);

            FillCircle(px, 36, 36, 18, 20, 13f, voidBlack);
            FillRect(px, 36, 36, 10, 6, 15, 14, voidBlack);
            FillCircle(px, 36, 36, 17, 22, 9f, paleAsh);
            // Jagged jaw
            FillRect(px, 36, 36, 10, 9, 10, 4, jaw);
            for (int x = 11; x <= 19; x += 2)
            {
                SetPx(px, 36, 36, x, 12, new Color(0.65f, 0.60f, 0.56f, 1f));
            }
        }, new Vector2(0.65f, 0.5f));
    }

    public static Sprite GetBossGlowingEyes()
    {
        return GetOrCreate("BossGlowingEyes", 24, 12, px =>
        {
            Color glow = new Color(1.0f, 0.16f, 0.18f, 1f);
            Color core = new Color(1.0f, 0.78f, 0.72f, 1f);
            // Facing left (-X)
            FillRect(px, 24, 12, 4, 4, 5, 3, glow);
            FillRect(px, 24, 12, 5, 5, 2, 1, core);
            FillRect(px, 24, 12, 12, 5, 5, 3, glow);
            FillRect(px, 24, 12, 13, 6, 2, 1, core);
        });
    }

    public static Sprite GetBossArmSegment()
    {
        // Pivot at right/shoulder end (0.9, 0.5) so arm extends leftwards cleanly
        return GetOrCreate("BossArmSeg", 48, 18, px =>
        {
            Color voidBlack = new Color(0.04f, 0.03f, 0.05f, 1f);
            Color muscle = new Color(0.12f, 0.09f, 0.12f, 1f);
            Color vein = new Color(0.45f, 0.06f, 0.08f, 1f);

            FillRect(px, 48, 18, 2, 3, 44, 12, voidBlack);
            FillCircle(px, 48, 18, 6, 9, 6f, voidBlack);
            FillCircle(px, 48, 18, 42, 9, 7f, voidBlack);
            FillRect(px, 48, 18, 6, 6, 34, 5, muscle);
            FillRect(px, 48, 18, 10, 8, 26, 2, vein);
        }, new Vector2(0.90f, 0.5f));
    }

    public static Sprite GetBossClawHand()
    {
        // Oversized 4-clawed black hand (NO knife!), pivot near wrist (0.85, 0.5)
        return GetOrCreate("BossClawHand", 52, 40, px =>
        {
            Color voidBlack = new Color(0.04f, 0.03f, 0.05f, 1f);
            Color knuckle = new Color(0.16f, 0.12f, 0.15f, 1f);
            Color clawTip = new Color(0.68f, 0.12f, 0.14f, 1f);

            // Palm
            FillCircle(px, 52, 40, 38, 20, 10f, voidBlack);
            FillRect(px, 52, 40, 26, 11, 14, 18, voidBlack);
            FillRect(px, 52, 40, 30, 14, 8, 12, knuckle);

            // 4 long curved talons pointing left/down-left
            int[] yOffsets = { 30, 23, 15, 7 };
            for (int c = 0; c < 4; c++)
            {
                int yStart = yOffsets[c];
                for (int dx = 0; dx < 26; dx++)
                {
                    int x = 28 - dx;
                    int curve = (dx * dx) / 90;
                    int y = yStart - curve;
                    int thick = dx < 14 ? 4 : (dx < 21 ? 3 : 2);
                    Color col = dx > 18 ? clawTip : voidBlack;
                    FillRect(px, 52, 40, x, y, 2, thick, col);
                }
            }
        }, new Vector2(0.84f, 0.5f));
    }

    // ── Boss Domain Destructible Furniture (Intact + Broken + Debris Chunk) ────────

    public static Sprite GetDestructiblePropSprite(int variant, bool broken)
    {
        string key = $"Destr_{variant}_{(broken ? "B" : "I")}";
        return GetOrCreate(key, 40, 44, px =>
        {
            Color wood = new Color(0.28f, 0.17f, 0.12f, 1f);
            Color woodDark = new Color(0.14f, 0.08f, 0.06f, 1f);
            Color velvet = new Color(0.46f, 0.12f, 0.15f, 1f);
            Color brass = new Color(0.72f, 0.58f, 0.28f, 1f);
            Color bookA = new Color(0.50f, 0.16f, 0.14f, 1f);
            Color bookB = new Color(0.18f, 0.28f, 0.36f, 1f);

            if (broken)
            {
                // Splintered low wreckage pile on the floorboards
                FillRect(px, 40, 44, 4, 0, 32, 6, woodDark);
                FillRect(px, 40, 44, 7, 3, 12, 5, wood);
                FillRect(px, 40, 44, 21, 2, 11, 4, variant == 0 ? velvet : wood);
                FillRect(px, 40, 44, 14, 6, 4, 7, wood);
                FillRect(px, 40, 44, 24, 5, 3, 5, brass);
                return;
            }

            switch (variant % 4)
            {
                case 0: // Velvet Hotel Sofa
                    FillRect(px, 40, 44, 4, 2, 32, 16, velvet);
                    StrokeRect(px, 40, 44, 4, 2, 32, 16, woodDark);
                    FillRect(px, 40, 44, 4, 16, 32, 10, new Color(0.36f, 0.09f, 0.11f, 1f));
                    FillRect(px, 40, 44, 2, 0, 5, 18, wood);
                    FillRect(px, 40, 44, 33, 0, 5, 18, wood);
                    break;
                case 1: // Tall Hotel Bookshelf
                    FillRect(px, 40, 44, 6, 0, 28, 42, wood);
                    StrokeRect(px, 40, 44, 6, 0, 28, 42, woodDark);
                    for (int sy = 6; sy <= 32; sy += 10)
                    {
                        FillRect(px, 40, 44, 9, sy, 22, 8, woodDark);
                        FillRect(px, 40, 44, 10, sy + 1, 5, 6, bookA);
                        FillRect(px, 40, 44, 16, sy + 1, 4, 7, bookB);
                        FillRect(px, 40, 44, 22, sy + 1, 6, 5, brass);
                    }
                    break;
                case 2: // Hallway Side Table + Brass Lamp
                    FillRect(px, 40, 44, 6, 16, 28, 5, wood);
                    FillRect(px, 40, 44, 8, 0, 4, 16, woodDark);
                    FillRect(px, 40, 44, 28, 0, 4, 16, woodDark);
                    FillRect(px, 40, 44, 18, 21, 4, 10, brass);
                    FillRect(px, 40, 44, 12, 30, 16, 9, new Color(0.84f, 0.68f, 0.42f, 1f));
                    break;
                default: // Wooden Wall Panel + Framed Painting
                    FillRect(px, 40, 44, 4, 0, 32, 38, woodDark);
                    FillRect(px, 40, 44, 7, 3, 26, 32, wood);
                    StrokeRect(px, 40, 44, 10, 14, 20, 16, brass);
                    FillRect(px, 40, 44, 12, 16, 16, 12, new Color(0.16f, 0.14f, 0.19f, 1f));
                    break;
            }
        }, new Vector2(0.5f, 0f));
    }

    public static Sprite GetDebrisChunkSprite()
    {
        return GetOrCreate("DebrisChunk", 8, 6, px =>
        {
            FillRect(px, 8, 6, 0, 0, 8, 6, new Color(0.32f, 0.20f, 0.13f, 1f));
            FillRect(px, 8, 6, 1, 4, 6, 1, new Color(0.48f, 0.34f, 0.22f, 1f));
            StrokeRect(px, 8, 6, 0, 0, 8, 6, new Color(0.10f, 0.06f, 0.04f, 1f));
        });
    }

    public static Sprite GetHazardFloorZone()
    {
        return GetOrCreate("HazardFloorZone", 64, 16, px =>
        {
            Color crimson = new Color(0.88f, 0.10f, 0.12f, 0.72f);
            Color bright = new Color(1.0f, 0.34f, 0.28f, 0.95f);
            Color dark = new Color(0.38f, 0.03f, 0.04f, 0.55f);

            FillRect(px, 64, 16, 0, 0, 64, 16, dark);
            for (int x = 0; x < 64; x++)
            {
                for (int y = 2; y < 14; y++)
                {
                    if (((x + y) / 4) % 2 == 0) SetPx(px, 64, 16, x, y, crimson);
                }
            }
            FillRect(px, 64, 16, 0, 14, 64, 2, bright);
            FillRect(px, 64, 16, 0, 0, 64, 2, bright);
        });
    }

    public static Sprite GetGlowingPortalDoor()
    {
        return GetOrCreate("GlowingPortalDoor", 40, 64, px =>
        {
            Color outer = new Color(0.92f, 0.88f, 0.80f, 0.65f);
            Color inner = new Color(1.0f, 0.98f, 0.94f, 0.95f);
            Color frame = new Color(0.28f, 0.22f, 0.18f, 1f);

            FillRect(px, 40, 64, 2, 0, 36, 62, frame);
            FillRect(px, 40, 64, 6, 0, 28, 56, outer);
            FillRect(px, 40, 64, 10, 2, 20, 50, inner);
        }, new Vector2(0.5f, 0f));
    }

    // ── Ending Cutscene & Memory Review Actors ─────────────────────────────────────

    public static Sprite GetPoliceOfficerSprite(bool facingLeft = false)
    {
        string key = facingLeft ? "PoliceLeft" : "PoliceRight";
        return GetOrCreate(key, 32, 48, px =>
        {
            Color navy = new Color(0.11f, 0.16f, 0.30f, 1f);
            Color navyHi = new Color(0.18f, 0.26f, 0.45f, 1f);
            Color skin = new Color(0.86f, 0.72f, 0.60f, 1f);
            Color gold = new Color(0.92f, 0.78f, 0.26f, 1f);
            Color black = new Color(0.06f, 0.07f, 0.09f, 1f);

            // Boots & legs
            FillRect(px, 32, 48, 10, 2, 5, 14, black);
            FillRect(px, 32, 48, 17, 2, 5, 14, black);
            // Torso uniform
            FillRect(px, 32, 48, 8, 15, 16, 15, navy);
            FillRect(px, 32, 48, 9, 16, 14, 4, navyHi);
            // Belt
            FillRect(px, 32, 48, 8, 15, 16, 2, black);
            FillRect(px, 32, 48, 14, 15, 4, 2, gold);
            // Badge
            int badgeX = facingLeft ? 10 : 19;
            FillRect(px, 32, 48, badgeX, 24, 3, 3, gold);
            // Head
            FillRect(px, 32, 48, 10, 30, 12, 10, skin);
            // Eyes
            int eyeX = facingLeft ? 12 : 17;
            FillRect(px, 32, 48, eyeX, 34, 2, 2, black);
            // Police Cap
            FillRect(px, 32, 48, 8, 39, 16, 5, navy);
            FillRect(px, 32, 48, facingLeft ? 6 : 10, 38, 16, 2, black);
            FillRect(px, 32, 48, 14, 41, 4, 2, gold);
        }, new Vector2(0.5f, 0.05f));
    }

    public static Sprite GetGhostSilhouetteSprite(bool isChild = false)
    {
        string key = isChild ? "GhostChild" : "GhostAdult";
        int h = isChild ? 32 : 46;
        return GetOrCreate(key, 28, h, px =>
        {
            Color body = new Color(0.82f, 0.86f, 0.94f, 0.72f);
            Color core = new Color(0.95f, 0.96f, 1.0f, 0.88f);
            int headY = h - 10;
            FillCircle(px, 28, h, 14, headY, isChild ? 4.5f : 5.5f, core);
            FillRect(px, 28, h, 9, 6, 10, headY - 10, body);
            FillRect(px, 28, h, 11, 8, 6, headY - 12, core);
        }, new Vector2(0.5f, 0.05f));
    }

    public static Sprite GetHotelEntranceFacade()
    {
        return GetOrCreate("EntranceFacade", 96, 64, px =>
        {
            Color brick = new Color(0.18f, 0.14f, 0.15f, 1f);
            Color trim = new Color(0.28f, 0.24f, 0.22f, 1f);
            Color darkWin = new Color(0.08f, 0.10f, 0.14f, 1f);
            Color warmWin = new Color(0.86f, 0.70f, 0.36f, 1f);
            Color door = new Color(0.24f, 0.15f, 0.11f, 1f);

            FillRect(px, 96, 64, 0, 0, 96, 64, brick);
            FillRect(px, 96, 64, 0, 58, 96, 6, trim);
            FillRect(px, 96, 64, 0, 30, 96, 3, trim);
            // Entrance doorway
            FillRect(px, 96, 64, 38, 0, 20, 26, door);
            StrokeRect(px, 96, 64, 38, 0, 20, 26, trim);
            // Windows (upper Floor 4 center window softly lit)
            int[] wx = { 12, 68 };
            foreach (int x in wx)
            {
                FillRect(px, 96, 64, x, 10, 14, 14, darkWin);
                StrokeRect(px, 96, 64, x, 10, 14, 14, trim);
                FillRect(px, 96, 64, x, 38, 14, 14, darkWin);
                StrokeRect(px, 96, 64, x, 38, 14, 14, trim);
            }
            // Lit Floor 4 central window
            FillRect(px, 96, 64, 41, 38, 14, 14, warmWin);
            StrokeRect(px, 96, 64, 41, 38, 14, 14, trim);
        }, new Vector2(0.5f, 0f));
    }
}
