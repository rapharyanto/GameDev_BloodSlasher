using System.Collections.Generic;
using UnityEngine;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// Membuat ikon UI secara prosedural (tanpa file gambar): Runic Flintstone,
    /// Ancestral Blood Charm, Healing Brew, tas punggung, dan tombol pause.
    ///
    /// Semua ikon digambar ke buffer 256x256 lalu diperkecil ke 128x128, jadi
    /// tepinya tetap halus. Hasilnya Sprite yang bisa langsung dipakai Image.
    /// </summary>
    public static class MissionIcons
    {
        private const int Size = 128;
        private const int SS = 2;                 // supersampling
        private const int Buf = Size * SS;

        // Cache supaya tidak menggambar ulang setiap kali UI di-refresh.
        private static Sprite _flintstone, _charm, _potion, _backpack, _pause, _emptySlot;

        // Ikon yang dibuat dari prefab ASLI (Resources/Mission/Icon/*.png),
        // supaya popup "YOU RECEIVE ..." menampilkan aset yang sama dengan
        // yang muncul di dunia. Kalau gambarnya belum ada, ikon gambar-tangan
        // di bawah tetap dipakai sebagai cadangan.
        private static Sprite _assetFlintstone, _assetCharm, _assetPotion;
        private static bool _assetFlintstoneTried, _assetCharmTried, _assetPotionTried;

        private static Sprite LoadAssetIcon(string id, ref bool tried, ref Sprite cache)
        {
            if (cache != null) return cache;
            if (tried) return null;
            tried = true;
            cache = Resources.Load<Sprite>("Mission/Icon/" + id);
            return cache;
        }

        public static Sprite Flintstone
        {
            get
            {
                Sprite s = LoadAssetIcon("runic_flintstone", ref _assetFlintstoneTried, ref _assetFlintstone);
                if (s != null) return s;
                if (_flintstone == null) _flintstone = BuildFlintstone();
                return _flintstone;
            }
        }

        public static Sprite BloodCharm
        {
            get
            {
                Sprite s = LoadAssetIcon("ancestral_charm", ref _assetCharmTried, ref _assetCharm);
                if (s != null) return s;
                if (_charm == null) _charm = BuildCharm();
                return _charm;
            }
        }

        public static Sprite Potion
        {
            get
            {
                Sprite s = LoadAssetIcon("healing_potion", ref _assetPotionTried, ref _assetPotion);
                if (s != null) return s;
                if (_potion == null) _potion = BuildPotion();
                return _potion;
            }
        }

        public static Sprite Backpack { get { if (_backpack == null) _backpack = BuildBackpack(); return _backpack; } }
        public static Sprite PauseIcon { get { if (_pause == null) _pause = BuildPause(); return _pause; } }
        public static Sprite EmptySlot { get { if (_emptySlot == null) _emptySlot = BuildEmptySlot(); return _emptySlot; } }

        /// <summary>
        /// Panah penunjuk arah objective (menghadap ATAS). Diputar oleh
        /// MissionHud ke arah target di layar.
        /// </summary>
        public static Sprite ObjectiveArrow { get { if (_arrow == null) _arrow = BuildObjectiveArrow(); return _arrow; } }

        private static Sprite _arrow;

        // ==================================================================
        // Painter
        // ==================================================================

        private class Painter
        {
            public readonly Color[] px = new Color[Buf * Buf];

            public Painter()
            {
                for (int i = 0; i < px.Length; i++) px[i] = new Color(0f, 0f, 0f, 0f);
            }

            private static void Blend(ref Color dst, Color src, float a)
            {
                if (a <= 0f) return;
                float sa = src.a * Mathf.Clamp01(a);
                float outA = sa + dst.a * (1f - sa);
                if (outA <= 0.0001f) { dst = new Color(0, 0, 0, 0); return; }
                float r = (src.r * sa + dst.r * dst.a * (1f - sa)) / outA;
                float g = (src.g * sa + dst.g * dst.a * (1f - sa)) / outA;
                float b = (src.b * sa + dst.b * dst.a * (1f - sa)) / outA;
                dst = new Color(r, g, b, outA);
            }

            /// <summary>alpha = 1 di dalam bentuk, 0 di luar, dengan tepi halus 1.5 px.</summary>
            public void Paint(System.Func<float, float, float> signedDistanceInside, Color c, float feather = 1.5f)
            {
                for (int y = 0; y < Buf; y++)
                {
                    float fy = (y + 0.5f) / SS;
                    for (int x = 0; x < Buf; x++)
                    {
                        float fx = (x + 0.5f) / SS;
                        float d = signedDistanceInside(fx, fy);   // >0 = di dalam
                        if (d <= -feather) continue;
                        float a = Mathf.Clamp01(d / feather + 0.5f);
                        Blend(ref px[y * Buf + x], c, a);
                    }
                }
            }

            public void Circle(float cx, float cy, float r, Color c)
            {
                Paint((x, y) => r - Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)), c);
            }

            public void Ellipse(float cx, float cy, float rx, float ry, Color c)
            {
                Paint((x, y) =>
                {
                    float dx = (x - cx) / rx, dy = (y - cy) / ry;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    return (1f - d) * Mathf.Min(rx, ry);
                }, c);
            }

            public void Rect(float x0, float y0, float w, float h, Color c)
            {
                Paint((x, y) => Mathf.Min(Mathf.Min(x - x0, x0 + w - x), Mathf.Min(y - y0, y0 + h - y)) , c);
            }

            public void RoundRect(float x0, float y0, float w, float h, float radius, Color c)
            {
                Paint((x, y) =>
                {
                    float dx = Mathf.Abs(x - (x0 + w * 0.5f)) - (w * 0.5f - radius);
                    float dy = Mathf.Abs(y - (y0 + h * 0.5f)) - (h * 0.5f - radius);
                    float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
                    float dist = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
                    return -dist;
                }, c);
            }

            public void Line(Vector2 a, Vector2 b, float width, Color c)
            {
                float w2 = width * 0.5f;
                Paint((x, y) =>
                {
                    Vector2 p = new Vector2(x, y);
                    Vector2 ab = b - a;
                    float len2 = ab.sqrMagnitude;
                    float t = len2 < 0.0001f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                    Vector2 closest = a + ab * t;
                    return w2 - Vector2.Distance(p, closest);
                }, c);
            }

            public void Poly(Vector2[] pts, Color c)
            {
                Paint((x, y) =>
                {
                    if (!InsidePoly(pts, x, y)) return -1f;
                    // jarak kasar ke tepi: dipakai hanya untuk anti-alias
                    float best = float.MaxValue;
                    for (int i = 0; i < pts.Length; i++)
                    {
                        Vector2 a = pts[i];
                        Vector2 b = pts[(i + 1) % pts.Length];
                        Vector2 ab = b - a;
                        float len2 = ab.sqrMagnitude;
                        float t = len2 < 0.0001f ? 0f : Mathf.Clamp01(Vector2.Dot(new Vector2(x, y) - a, ab) / len2);
                        float d = Vector2.Distance(new Vector2(x, y), a + ab * t);
                        if (d < best) best = d;
                    }
                    return best;
                }, c);
            }

            public void RadialGlow(float cx, float cy, float r, Color c)
            {
                for (int y = 0; y < Buf; y++)
                {
                    float fy = (y + 0.5f) / SS;
                    for (int x = 0; x < Buf; x++)
                    {
                        float fx = (x + 0.5f) / SS;
                        float d = Mathf.Sqrt((fx - cx) * (fx - cx) + (fy - cy) * (fy - cy)) / r;
                        if (d >= 1f) continue;
                        float a = (1f - d) * (1f - d) * c.a;
                        Blend(ref px[y * Buf + x], new Color(c.r, c.g, c.b, 1f), a);
                    }
                }
            }

            private static bool InsidePoly(Vector2[] pts, float x, float y)
            {
                bool inside = false;
                for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
                {
                    if (((pts[i].y > y) != (pts[j].y > y)) &&
                        (x < (pts[j].x - pts[i].x) * (y - pts[i].y) / (pts[j].y - pts[i].y + 0.000001f) + pts[i].x))
                        inside = !inside;
                }
                return inside;
            }

            /// <summary>Perkecil buffer supersampled menjadi Sprite 128x128.</summary>
            public Sprite ToSprite(string name)
            {
                Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                tex.name = name;
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;

                Color[] outPx = new Color[Size * Size];
                int k = SS * SS;
                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        float r = 0, g = 0, b = 0, a = 0;
                        for (int sy = 0; sy < SS; sy++)
                        {
                            for (int sx = 0; sx < SS; sx++)
                            {
                                Color c = px[(y * SS + sy) * Buf + (x * SS + sx)];
                                r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                            }
                        }
                        if (a <= 0.0001f) outPx[y * Size + x] = new Color(0, 0, 0, 0);
                        else outPx[y * Size + x] = new Color(r / a, g / a, b / a, a / k);
                    }
                }
                tex.SetPixels(outPx);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        private static Color C(float r, float g, float b, float a = 1f)
        {
            return new Color(r, g, b, a);
        }

        // ==================================================================
        // Runic Flintstone — batu polos dengan urat api
        // ==================================================================

        private static Sprite BuildFlintstone()
        {
            Painter p = new Painter();

            Vector2[] rock =
            {
                new Vector2(30, 62), new Vector2(36, 88), new Vector2(56, 102),
                new Vector2(80, 100), new Vector2(98, 84), new Vector2(100, 58),
                new Vector2(86, 36), new Vector2(60, 28), new Vector2(38, 38)
            };

            // bayangan bawah
            p.Ellipse(64, 34, 40, 11, C(0.05f, 0.05f, 0.07f, 0.55f));

            // badan batu
            p.Poly(rock, C(0.40f, 0.40f, 0.44f));
            // sisi terang (atas kiri)
            Vector2[] rockLight =
            {
                new Vector2(33, 66), new Vector2(40, 88), new Vector2(58, 99),
                new Vector2(72, 92), new Vector2(60, 72), new Vector2(42, 58)
            };
            p.Poly(rockLight, C(0.55f, 0.55f, 0.60f));
            // sisi gelap (bawah kanan)
            Vector2[] rockDark =
            {
                new Vector2(74, 92), new Vector2(96, 82), new Vector2(98, 60),
                new Vector2(82, 40), new Vector2(64, 62)
            };
            p.Poly(rockDark, C(0.29f, 0.29f, 0.33f));

            // retakan bercahaya
            Color crack = C(0.13f, 0.11f, 0.12f);
            p.Line(new Vector2(44, 78), new Vector2(58, 66), 2.6f, crack);
            p.Line(new Vector2(58, 66), new Vector2(54, 50), 2.4f, crack);
            p.Line(new Vector2(70, 84), new Vector2(80, 70), 2.2f, crack);
            p.Line(new Vector2(80, 70), new Vector2(92, 66), 1.8f, crack);

            // bara api di dalam retakan
            Color ember = C(1f, 0.55f, 0.16f, 0.95f);
            Color emberHot = C(1f, 0.82f, 0.40f, 1f);
            p.RadialGlow(58, 66, 22, C(1f, 0.45f, 0.10f, 0.35f));
            p.Line(new Vector2(45, 77), new Vector2(57, 67), 1.6f, ember);
            p.Line(new Vector2(57, 67), new Vector2(54, 51), 1.5f, ember);
            p.Line(new Vector2(71, 83), new Vector2(80, 71), 1.3f, ember);
            p.Circle(57, 67, 2.2f, emberHot);
            p.Circle(54, 52, 1.8f, emberHot);
            p.Circle(80, 71, 1.5f, emberHot);

            // garis luar
            for (int i = 0; i < rock.Length; i++)
                p.Line(rock[i], rock[(i + 1) % rock.Length], 2.2f, C(0.16f, 0.16f, 0.19f));

            return p.ToSprite("Icon_Flintstone");
        }

        // ==================================================================
        // Ancestral Blood Charm — liontin darah
        // ==================================================================

        private static Sprite BuildCharm()
        {
            Painter p = new Painter();

            Color cord = C(0.16f, 0.12f, 0.11f);
            p.Line(new Vector2(42, 122), new Vector2(60, 88), 3.4f, cord);
            p.Line(new Vector2(86, 122), new Vector2(68, 88), 3.4f, cord);

            // manik tulang
            Color bone = C(0.86f, 0.82f, 0.72f);
            p.Circle(50, 104, 4.4f, bone);
            p.Circle(78, 104, 4.4f, bone);
            p.Circle(64, 96, 5.0f, bone);

            // liontin: tetes darah
            Vector2[] drop =
            {
                new Vector2(64, 92), new Vector2(80, 66), new Vector2(80, 46),
                new Vector2(70, 32), new Vector2(58, 32), new Vector2(48, 46),
                new Vector2(48, 66)
            };
            p.Poly(drop, C(0.78f, 0.44f, 0.16f));            // rim emas redup
            p.Ellipse(64, 52, 15.5f, 18f, C(0.48f, 0.05f, 0.09f));   // darah gelap
            p.Ellipse(62, 50, 12.5f, 14.5f, C(0.66f, 0.07f, 0.12f));
            p.Ellipse(60, 54, 7.5f, 9.5f, C(0.83f, 0.14f, 0.18f));
            // kilau
            p.Ellipse(58, 57, 3.4f, 5.0f, C(1f, 0.62f, 0.55f, 0.85f));
            p.Ellipse(70, 42, 2.4f, 2.0f, C(1f, 0.45f, 0.40f, 0.35f));

            // pinggiran emas
            for (int i = 0; i < drop.Length; i++)
                p.Line(drop[i], drop[(i + 1) % drop.Length], 1.7f, C(0.85f, 0.70f, 0.31f));

            return p.ToSprite("Icon_BloodCharm");
        }

        // ==================================================================
        // Healing Brew — botol ramuan
        // ==================================================================

        private static Sprite BuildPotion()
        {
            Painter p = new Painter();

            Color glass = C(0.72f, 0.85f, 0.82f, 0.55f);
            Color glassEdge = C(0.18f, 0.22f, 0.21f, 0.9f);

            // gabus
            p.RoundRect(54, 98, 20, 16, 4f, C(0.45f, 0.30f, 0.18f));
            p.Rect(50, 110, 28, 5, C(0.36f, 0.24f, 0.15f));

            // leher
            p.Rect(56, 82, 16, 20, glass);
            // badan botol
            p.RoundRect(40, 26, 48, 62, 16f, glass);

            // cairan hijau
            p.RoundRect(44, 30, 40, 42, 13f, C(0.20f, 0.72f, 0.36f));
            p.Ellipse(64, 66, 18f, 5f, C(0.42f, 0.90f, 0.55f, 0.9f));
            p.Ellipse(64, 36, 13f, 4f, C(0.12f, 0.45f, 0.22f, 0.6f));

            // highlight kaca
            p.Line(new Vector2(50, 40), new Vector2(50, 76), 4.5f, C(1f, 1f, 1f, 0.30f));
            p.Line(new Vector2(78, 42), new Vector2(78, 72), 2.0f, C(1f, 1f, 1f, 0.16f));

            // garis luar
            p.Line(new Vector2(56, 82), new Vector2(56, 100), 1.6f, glassEdge);
            p.Line(new Vector2(72, 82), new Vector2(72, 100), 1.6f, glassEdge);
            p.Line(new Vector2(40, 60), new Vector2(40, 42), 1.6f, glassEdge);
            p.Line(new Vector2(88, 60), new Vector2(88, 42), 1.6f, glassEdge);

            return p.ToSprite("Icon_Potion");
        }

        // ==================================================================
        // Backpack — tas punggung (kosong -> terisi)
        // ==================================================================

        private static Sprite BuildBackpack()
        {
            Painter p = new Painter();

            Color leather = C(0.42f, 0.28f, 0.18f);
            Color leatherLight = C(0.55f, 0.38f, 0.24f);
            Color leatherDark = C(0.28f, 0.18f, 0.11f);
            Color stitch = C(0.90f, 0.80f, 0.62f, 0.85f);
            Color metal = C(0.78f, 0.72f, 0.52f);

            // tali bahu
            p.Line(new Vector2(44, 112), new Vector2(52, 96), 5f, leatherDark);
            p.Line(new Vector2(84, 112), new Vector2(76, 96), 5f, leatherDark);

            // badan tas
            p.RoundRect(30, 26, 68, 74, 14f, leather);
            // sisi terang
            p.RoundRect(34, 30, 26, 66, 10f, leatherLight);
            // tutup atas
            p.RoundRect(30, 78, 68, 26, 12f, leatherDark);
            p.RoundRect(34, 82, 60, 18, 9f, leatherLight);

            // jahitan
            for (int i = 0; i < 9; i++)
                p.Line(new Vector2(40 + i * 6.5f, 84), new Vector2(40 + i * 6.5f, 90), 1.2f, stitch);
            p.Line(new Vector2(36, 44), new Vector2(36, 66), 1.2f, stitch);
            p.Line(new Vector2(92, 44), new Vector2(92, 66), 1.2f, stitch);

            // kantung depan
            p.RoundRect(46, 34, 36, 34, 8f, leatherDark);
            p.RoundRect(49, 37, 30, 28, 6f, leather);
            // gesper
            p.Rect(60, 60, 10, 5, metal);
            p.Rect(62, 56, 6, 12, metal);

            // garis luar
            p.RoundRect(30, 26, 68, 74, 14f, C(0.15f, 0.10f, 0.06f, 0.55f));
            p.RoundRect(31.5f, 27.5f, 65, 71, 13f, leather);
            p.RoundRect(31.5f, 79.5f, 65, 20, 10f, leatherDark);

            return p.ToSprite("Icon_Backpack");
        }

        // ==================================================================
        // Tombol pause (tiga garis)
        // ==================================================================

        private static Sprite BuildPause()
        {
            Painter p = new Painter();
            Color cream = C(0.92f, 0.83f, 0.74f, 0.95f);
            p.RoundRect(34, 86, 60, 10, 5f, cream);
            p.RoundRect(34, 59, 60, 10, 5f, cream);
            p.RoundRect(34, 32, 60, 10, 5f, cream);
            return p.ToSprite("Icon_Pause");
        }

        // ==================================================================
        // Panah objective (menunjuk ke atas; diputar oleh HUD)
        // ==================================================================

        private static Sprite BuildObjectiveArrow()
        {
            Painter p = new Painter();

            Color edge = C(0.12f, 0.03f, 0.03f, 0.90f);
            Color fill = C(0.95f, 0.33f, 0.26f);
            Color shine = C(1f, 0.62f, 0.48f, 0.85f);

            // Bentuk panah standar: ujung di atas (y=122), ekor di bawah (y=16).
            Vector2[] outer =
            {
                new Vector2(64, 122), new Vector2(118, 62), new Vector2(80, 62),
                new Vector2(80, 16), new Vector2(48, 16), new Vector2(48, 62),
                new Vector2(10, 62)
            };

            // skala kecil di sekitar titik (64, 46) untuk isi di dalam garis tepi
            Vector2[] inner = new Vector2[outer.Length];
            Vector2 pivot = new Vector2(64f, 46f);
            for (int i = 0; i < outer.Length; i++)
                inner[i] = pivot + (outer[i] - pivot) * 0.80f;

            p.Poly(outer, edge);
            p.Poly(inner, fill);
            // kilau tipis di sisi kiri kepala panah
            p.Line(new Vector2(64, 112), new Vector2(44, 66), 3.2f, shine);

            return p.ToSprite("Icon_ObjectiveArrow");
        }

        private static Sprite BuildEmptySlot()
        {
            Painter p = new Painter();
            Color line = C(0.92f, 0.83f, 0.74f, 0.22f);
            Color fill = C(0f, 0f, 0f, 0.28f);
            p.RoundRect(8, 8, 112, 112, 14f, fill);
            p.RoundRect(8, 8, 112, 112, 14f, line);
            // potong tengah supaya jadi bingkai
            p.RoundRect(11, 11, 106, 106, 12f, C(0, 0, 0, 0));
            p.RoundRect(9, 9, 110, 110, 13f, fill);
            return p.ToSprite("Icon_EmptySlot");
        }
    }
}
