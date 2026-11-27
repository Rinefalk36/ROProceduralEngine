using System;
using System.Collections.Generic;
using ROProceduralEngine.Data;
using UnityEngine;

namespace ROProceduralEngine.UI
{
    /// <summary>
    /// Modern "Detailed Menu" GUI penceresi için 9-slice yuvarlatılmış UI dokularını,
    /// tıklanabilir görsel kart illüstrasyonlarını (Nozzle, Power Cycle, Propellant)
    /// ve canlı 2D CAD motor kesit şemasını (Live Blueprint) prosedürel olarak çizer.
    /// </summary>
    public static class EngineDesignerIcons
    {
        // --- 9-Slice Modern UI Arka Plan Dokuları ---
        public static Texture2D WindowBgTex { get; private set; }
        public static Texture2D HeaderBgTex { get; private set; }
        public static Texture2D PanelBgTex { get; private set; }
        public static Texture2D CardNormalTex { get; private set; }
        public static Texture2D CardHoverTex { get; private set; }
        public static Texture2D CardActiveTex { get; private set; }
        public static Texture2D CardLockedTex { get; private set; }
        public static Texture2D WhiteSwatchTex { get; private set; }
        public static Texture2D BtnNormalTex { get; private set; }
        public static Texture2D BtnHoverTex { get; private set; }
        public static Texture2D BtnAccentTex { get; private set; }
        public static Texture2D BtnAccentHoverTex { get; private set; }
        public static Texture2D SliderTrackTex { get; private set; }
        public static Texture2D SliderFillTex { get; private set; }
        public static Texture2D SliderKnobTex { get; private set; }
        public static Texture2D InputFieldBgTex { get; private set; }
        public static Texture2D BadgeOkTex { get; private set; }
        public static Texture2D BadgeWarnTex { get; private set; }

        // --- Seçilebilir Şekil / Mimari İllüstrasyonları ---
        public static Texture2D NozzleBellIcon { get; private set; }
        public static Texture2D NozzleConicalIcon { get; private set; }
        public static Texture2D NozzleAerospikeIcon { get; private set; }

        public static Texture2D CyclePressureFedIcon { get; private set; }
        public static Texture2D CycleGasGeneratorIcon { get; private set; }
        public static Texture2D CycleStagedCombIcon { get; private set; }
        public static Texture2D CycleExpanderIcon { get; private set; }

        public static Texture2D PropKeroloxIcon { get; private set; }
        public static Texture2D PropHydroloxIcon { get; private set; }
        public static Texture2D PropMethaloxIcon { get; private set; }
        public static Texture2D PropHypergolicIcon { get; private set; }
        public static Texture2D PropStockLiquidFuelOnlyIcon { get; private set; }

        private static readonly Dictionary<PropellantMixtureType, Texture2D> _propellantIcons =
            new Dictionary<PropellantMixtureType, Texture2D>();

        public static Texture2D GetPropellantIcon(PropellantMixtureType mix, bool isRssRoMode = true)
        {
            EnsureInitialized();
            if (!isRssRoMode && mix == PropellantMixtureType.Ethanol75LOX && PropStockLiquidFuelOnlyIcon != null)
                return PropStockLiquidFuelOnlyIcon;

            Texture2D tex;
            if (_propellantIcons.TryGetValue(mix, out tex) && tex != null)
                return tex;
            return PropKeroloxIcon;
        }

        private static bool _initialized;

        public static void EnsureInitialized()
        {
            if (_initialized && WindowBgTex != null && NozzleBellIcon != null)
                return;

            BuildUiSkinTextures();
            BuildNozzleIllustrations();
            BuildCycleIllustrations();
            BuildPropellantIllustrations();

            _initialized = true;
        }

        #region 1. Modern Yuvarlatılmış 9-Slice UI Dokuları

        private static void BuildUiSkinTextures()
        {
            // Nötr koyu gri tonlar + tek sıcak (amber) vurgu rengi
            Color accent = new Color(0.86f, 0.60f, 0.30f, 1.0f);

            WindowBgTex = CreateRoundedBoxTex(32, 32, 6f,
                new Color(0.110f, 0.113f, 0.120f, 0.98f),
                new Color(0.200f, 0.205f, 0.220f, 1.0f), 1.0f);

            HeaderBgTex = CreateRoundedBoxTex(32, 32, 6f,
                new Color(0.110f, 0.113f, 0.120f, 1.0f),
                new Color(0.110f, 0.113f, 0.120f, 1.0f), 0.0f);

            PanelBgTex = CreateRoundedBoxTex(32, 32, 5f,
                new Color(0.095f, 0.098f, 0.105f, 1.0f),
                new Color(0.170f, 0.175f, 0.190f, 1.0f), 1.0f);

            CardNormalTex = CreateRoundedBoxTex(32, 32, 5f,
                new Color(0.145f, 0.148f, 0.158f, 1.0f),
                new Color(0.190f, 0.195f, 0.210f, 1.0f), 1.0f);

            CardHoverTex = CreateRoundedBoxTex(32, 32, 5f,
                new Color(0.170f, 0.173f, 0.185f, 1.0f),
                new Color(0.270f, 0.275f, 0.295f, 1.0f), 1.0f);

            CardActiveTex = CreateRoundedBoxTex(32, 32, 5f,
                new Color(0.175f, 0.165f, 0.150f, 1.0f),
                accent, 1.5f);

            CardLockedTex = CreateRoundedBoxTex(32, 32, 5f,
                new Color(0.120f, 0.122f, 0.130f, 1.0f),
                new Color(0.155f, 0.158f, 0.170f, 1.0f), 1.0f);

            WhiteSwatchTex = CreateRoundedBoxTex(16, 16, 3f, Color.white, Color.white, 0.0f);

            BtnNormalTex = CreateRoundedBoxTex(24, 24, 4f,
                new Color(0.165f, 0.168f, 0.178f, 1.0f),
                new Color(0.225f, 0.230f, 0.245f, 1.0f), 1.0f);

            BtnHoverTex = CreateRoundedBoxTex(24, 24, 4f,
                new Color(0.195f, 0.198f, 0.210f, 1.0f),
                new Color(0.300f, 0.305f, 0.325f, 1.0f), 1.0f);

            BtnAccentTex = CreateRoundedBoxTex(24, 24, 4f, accent, accent, 0.0f);
            BtnAccentHoverTex = CreateRoundedBoxTex(24, 24, 4f,
                new Color(0.92f, 0.67f, 0.36f, 1.0f), new Color(0.92f, 0.67f, 0.36f, 1.0f), 0.0f);

            SliderTrackTex = CreateRoundedBoxTex(8, 6, 2f,
                new Color(0.215f, 0.220f, 0.235f, 1.0f),
                new Color(0.215f, 0.220f, 0.235f, 1.0f), 0.0f);

            SliderFillTex = CreateRoundedBoxTex(8, 6, 2f, accent, accent, 0.0f);

            InputFieldBgTex = CreateRoundedBoxTex(24, 24, 4f,
                new Color(0.085f, 0.088f, 0.095f, 1.0f),
                new Color(0.190f, 0.195f, 0.210f, 1.0f), 1.0f);

            BadgeOkTex = CreateRoundedBoxTex(24, 24, 4f,
                new Color(0.130f, 0.160f, 0.140f, 1.0f),
                new Color(0.260f, 0.380f, 0.290f, 1.0f), 1.0f);

            BadgeWarnTex = CreateRoundedBoxTex(24, 24, 4f,
                new Color(0.210f, 0.150f, 0.115f, 1.0f),
                new Color(0.700f, 0.430f, 0.240f, 1.0f), 1.0f);

            // Sade düz slider tutamacı
            var knobCanvas = new PixelCanvas(20, 20, Color.clear);
            knobCanvas.FillCircle(10f, 10f, 7.5f, new Color(0f, 0f, 0f, 0.35f));
            knobCanvas.FillCircle(10f, 10f, 6.5f, new Color(0.93f, 0.93f, 0.94f, 1.0f));
            SliderKnobTex = knobCanvas.ToTexture("ProcUI_SliderKnob");
        }

        private static Texture2D CreateRoundedBoxTex(
            int w, int h, float radius, Color fillColor, Color borderColor, float borderThickness)
        {
            var c = new PixelCanvas(w, h, Color.clear);
            c.FillRoundedRect(0.5f, 0.5f, w - 1f, h - 1f, radius, fillColor, borderColor, borderThickness);
            return c.ToTexture("ProcUI_Box");
        }

        #endregion

        #region 2. Nozül Konturu İllüstrasyonları (Bell, Conical, Aerospike)

        private static void BuildNozzleIllustrations()
        {
            const int W = 128;
            const int H = 96;
            Color bg = Color.clear;
            Color grid = new Color(0.12f, 0.16f, 0.24f, 0.75f);
            Color wallBright = new Color(0.86f, 0.87f, 0.89f, 1f);
            Color wallInner = new Color(0.24f, 0.25f, 0.28f, 0.9f);
            Color ringCol = new Color(0.86f, 0.60f, 0.30f, 0.9f);

            // 1) RAO PARABOLIC BELL
            {
                var c = new PixelCanvas(W, H, bg);
                c.DrawBlueprintGrid(16, grid);
                float cx = W * 0.5f;

                // Plume (alt egzoz alevi)
                c.DrawPlume(cx, 18f, 27f, 4f, new Color(1.0f, 0.62f, 0.18f, 0.65f), new Color(1.0f, 0.90f, 0.55f, 0.85f));

                // Yanma odası + Rao parabolik çan duvarları (Y yukarı pozitif: H-12 -> 18)
                Func<float, float> bellR = (y) =>
                {
                    if (y > 72f) return Mathf.Lerp(15f, 11f, (y - 72f) / 14f);
                    if (y > 60f) return Mathf.Lerp(8.5f, 15f, 0.5f - 0.5f * Mathf.Cos(((y - 60f) / 12f) * Mathf.PI));
                    float t = (60f - y) / 42f; // 0 (boğaz) .. 1 (çıkış)
                    return 8.5f + 22.5f * Mathf.Pow(t, 0.62f);
                };
                c.DrawSymmetricNozzle(cx, 18f, 84f, bellR, wallInner, wallBright, 2.4f);

                // Çevresel takviye kuşakları
                foreach (float ry in new[] { 48f, 36f, 25f })
                {
                    float r = bellR(ry) + 1.5f;
                    c.DrawLine(cx - r, ry, cx + r, ry, 1.8f, ringCol);
                }
                NozzleBellIcon = c.ToTexture("ProcIcon_NozzleBell");
            }

            // 2) CONICAL (15°)
            {
                var c = new PixelCanvas(W, H, bg);
                c.DrawBlueprintGrid(16, grid);
                float cx = W * 0.5f;

                c.DrawPlume(cx, 18f, 25f, 3f, new Color(1.0f, 0.52f, 0.15f, 0.60f), new Color(1.0f, 0.85f, 0.45f, 0.80f));

                Func<float, float> coneR = (y) =>
                {
                    if (y > 72f) return Mathf.Lerp(15f, 11f, (y - 72f) / 14f);
                    if (y > 60f) return Mathf.Lerp(8.5f, 15f, (y - 60f) / 12f);
                    float t = (60f - y) / 42f;
                    return Mathf.Lerp(8.5f, 28.5f, t); // Tam doğrusal düz koni!
                };
                c.DrawSymmetricNozzle(cx, 18f, 84f, coneR, wallInner, wallBright, 2.4f);

                // Boyuna kaburga çizgileri
                c.DrawLine(cx - 4f, 59f, cx - 13f, 19f, 1.3f, ringCol);
                c.DrawLine(cx + 4f, 59f, cx + 13f, 19f, 1.3f, ringCol);
                c.DrawLine(cx, 59f, cx, 19f, 1.3f, ringCol);
                NozzleConicalIcon = c.ToTexture("ProcIcon_NozzleConical");
            }

            // 3) ANNULAR AEROSPIKE
            {
                var c = new PixelCanvas(W, H, bg);
                c.DrawBlueprintGrid(16, grid);
                float cx = W * 0.5f;

                // İrtifa kompanzasyonlu içe kıvrılan mavi/altın aerospike alevi
                c.DrawPlume(cx, 54f, 29f, 6f, new Color(0.22f, 0.68f, 1.0f, 0.55f), new Color(0.75f, 0.94f, 1.0f, 0.85f));

                // Üst halka (Annular) dağıtıcı gövde + yan mini odalar
                c.FillRoundedRect(cx - 28f, 56f, 56f, 24f, 5f, wallInner, wallBright, 2.0f);
                c.FillCircle(cx - 27f, 58f, 5.5f, ringCol);
                c.FillCircle(cx + 27f, 58f, 5.5f, ringCol);

                // Merkez İzentropik Kesik Tıkaç (Plug)
                for (int py = 26; py <= 56; py++)
                {
                    float t = (56f - py) / 30f; // 0 (üst kök) -> 1 (kesik uç)
                    float rPlug = Mathf.Lerp(6f, 21f, Mathf.Pow(1f - t, 1.45f));
                    c.DrawLine(cx - rPlug, py, cx + rPlug, py, 1.2f, new Color(0.32f, 0.42f, 0.56f, 1f));
                    c.FillCircle(cx - rPlug, py, 1.2f, wallBright);
                    c.FillCircle(cx + rPlug, py, 1.2f, wallBright);
                }
                c.DrawLine(cx - 6f, 26f, cx + 6f, 26f, 2.2f, new Color(1.0f, 0.58f, 0.22f, 1f));

                NozzleAerospikeIcon = c.ToTexture("ProcIcon_NozzleAerospike");
            }
        }

        #endregion

        #region 3. Güç Çevrimi Şematik İllüstrasyonları (4 Çevrim)

        private static void BuildCycleIllustrations()
        {
            const int W = 112;
            const int H = 84;
            Color bg = Color.clear;
            Color grid = new Color(0.11f, 0.15f, 0.22f, 0.7f);
            Color metal = new Color(0.84f, 0.85f, 0.87f, 1f);
            Color darkSkirt = new Color(0.28f, 0.29f, 0.32f, 1f);
            Color cyanPipe = new Color(0.62f, 0.68f, 0.75f, 1f);
            Color hotGas = new Color(1.00f, 0.56f, 0.20f, 1f);

            // 1) PRESSURE-FED (Açık Truss + Basınç Küresi + Koyu Radyatif Çan)
            {
                var c = new PixelCanvas(W, H, bg);
                c.DrawBlueprintGrid(14, grid);
                float cx = W * 0.5f;

                // Üst flanş + Üçgen Truss dikmeleri
                c.DrawLine(cx - 22f, 74f, cx + 22f, 74f, 2.5f, metal);
                c.DrawLine(cx - 20f, 74f, cx - 10f, 52f, 1.6f, metal);
                c.DrawLine(cx + 20f, 74f, cx + 10f, 52f, 1.6f, metal);
                c.DrawLine(cx - 8f, 74f, cx - 12f, 52f, 1.4f, metal);
                c.DrawLine(cx + 8f, 74f, cx + 12f, 52f, 1.4f, metal);

                // Küresel helyum regülatörü + Besleme hatları
                c.FillCircle(cx, 64f, 6.5f, cyanPipe);
                c.DrawBezier(new Vector2(cx - 6f, 64f), new Vector2(cx - 16f, 60f), new Vector2(cx - 7f, 50f), 1.8f, cyanPipe);
                c.DrawBezier(new Vector2(cx + 6f, 64f), new Vector2(cx + 16f, 60f), new Vector2(cx + 7f, 50f), 1.8f, cyanPipe);

                // Oda + Koyu radyatif çan
                DrawMiniEngineBell(c, cx, 12f, 52f, 18f, darkSkirt, metal);
                CyclePressureFedIcon = c.ToTexture("ProcIcon_CyclePF");
            }

            // 2) GAS GENERATOR (Türbopompa + Yan Açık Türbin Egzoz Bacası!)
            {
                var c = new PixelCanvas(W, H, bg);
                c.DrawBlueprintGrid(14, grid);
                float cx = W * 0.44f;

                DrawMiniEngineBell(c, cx, 12f, 54f, 18f, new Color(0.22f, 0.30f, 0.42f, 1f), metal);

                // Sağ yanda Türbopompa + GG Yanma Kutusu
                float px = cx + 22f;
                c.FillRoundedRect(px - 7f, 44f, 14f, 24f, 4f, new Color(0.20f, 0.26f, 0.36f, 1f), cyanPipe, 1.6f);
                c.FillCircle(px, 56f, 4.2f, cyanPipe); // Pompa çarkı

                // Pompa -> Ana Enjektör Besleme Borusu
                c.DrawBezier(new Vector2(px - 5f, 62f), new Vector2(cx + 8f, 74f), new Vector2(cx, 55f), 2.2f, cyanPipe);

                // Aşağı inen Açık Türbin Egzoz Bacası (Dump Pipe) + Küçük ikincil alev!
                c.DrawLine(px + 1f, 44f, px + 4f, 18f, 3.4f, hotGas);
                c.FillCircle(px + 4.5f, 12f, 3.2f, new Color(1f, 0.78f, 0.25f, 0.85f));

                CycleGasGeneratorIcon = c.ToTexture("ProcIcon_CycleGG");
            }

            // 3) STAGED COMBUSTION (Çift Preburner Kubbesi + Kalın Deveboynu Gooseneck Sıcak Gaz Boruları)
            {
                var c = new PixelCanvas(W, H, bg);
                c.DrawBlueprintGrid(14, grid);
                float cx = W * 0.5f;

                DrawMiniEngineBell(c, cx, 10f, 50f, 19f, new Color(0.24f, 0.32f, 0.45f, 1f), metal);

                // Sol & Sağ Preburner Kuleleri
                c.FillRoundedRect(cx - 31f, 44f, 13f, 23f, 5f, new Color(0.25f, 0.22f, 0.24f, 1f), hotGas, 1.6f);
                c.FillRoundedRect(cx + 18f, 44f, 13f, 23f, 5f, new Color(0.25f, 0.22f, 0.24f, 1f), hotGas, 1.6f);
                c.FillCircle(cx - 24.5f, 66f, 6.2f, hotGas);
                c.FillCircle(cx + 24.5f, 66f, 6.2f, hotGas);

                // İkiz Kalın Deveboynu (Gooseneck) Sıcak Gaz Transfer Kemerleri -> Ana Odaya
                c.DrawBezier(new Vector2(cx - 22f, 66f), new Vector2(cx - 12f, 80f), new Vector2(cx - 4f, 52f), 3.2f, hotGas);
                c.DrawBezier(new Vector2(cx + 22f, 66f), new Vector2(cx + 12f, 80f), new Vector2(cx + 4f, 52f), 3.2f, hotGas);

                CycleStagedCombIcon = c.ToTexture("ProcIcon_CycleSC");
            }

            // 4) EXPANDER CYCLE (Ceket Isı Eşanjörü Döngüsü + Yatay Türbin + Parlak Gümüş Çan)
            {
                var c = new PixelCanvas(W, H, bg);
                c.DrawBlueprintGrid(14, grid);
                float cx = W * 0.46f;

                DrawMiniEngineBell(c, cx, 10f, 52f, 19f, new Color(0.32f, 0.46f, 0.62f, 1f), new Color(0.88f, 0.95f, 1f, 1f));

                // Boğaz ısı eşanjörü kuşağı
                c.DrawLine(cx - 10f, 38f, cx + 10f, 38f, 2.6f, cyanPipe);

                // Yatay yüksek devirli türbopompa
                c.FillRoundedRect(cx + 14f, 53f, 18f, 10f, 4f, new Color(0.18f, 0.30f, 0.44f, 1f), cyanPipe, 1.6f);

                // Ceket -> Yatay Türbin -> Enjektör Tepesi Döngü Borusu
                c.DrawBezier(new Vector2(cx + 9f, 38f), new Vector2(cx + 26f, 42f), new Vector2(cx + 23f, 53f), 2.2f, cyanPipe);
                c.DrawBezier(new Vector2(cx + 20f, 63f), new Vector2(cx + 8f, 78f), new Vector2(cx, 54f), 2.5f, new Color(0.65f, 0.92f, 1f, 1f));

                CycleExpanderIcon = c.ToTexture("ProcIcon_CycleExp");
            }
        }

        private static void DrawMiniEngineBell(
            PixelCanvas c, float cx, float yBot, float yTop, float rExit, Color fill, Color stroke)
        {
            Func<float, float> prof = (y) =>
            {
                float norm = (y - yBot) / (yTop - yBot); // 0 (exit) .. 1 (top)
                if (norm > 0.72f) return 9.5f;
                if (norm > 0.55f) return Mathf.Lerp(5.8f, 9.5f, (norm - 0.55f) / 0.17f);
                float t = (0.55f - norm) / 0.55f;
                return 5.8f + (rExit - 5.8f) * Mathf.Pow(t, 0.65f);
            };
            c.DrawSymmetricNozzle(cx, yBot, yTop, prof, fill, stroke, 2.0f);
        }

        #endregion

        #region 4. Genişletilmiş 17 Yakıt Kombinasyonu Görsel Kartları

        private static void BuildPropellantIllustrations()
        {
            _propellantIcons.Clear();

            Color loxCol = new Color(0.24f, 0.68f, 0.98f, 1f);
            Color ntoCol = new Color(0.88f, 0.34f, 0.20f, 1f);
            Color fluorineCol = new Color(0.28f, 0.96f, 0.92f, 1f);
            Color boraneCol = new Color(0.18f, 0.90f, 0.42f, 1f);

            // 1. Klasik Hidrokarbon & Alkol
            _propellantIcons[PropellantMixtureType.Ethanol75LOX] = BuildPropBadge(
                "ProcIcon_PropEthanol",
                fuelCol: new Color(0.76f, 0.82f, 0.62f, 1f),
                oxCol: loxCol,
                flameOuter: new Color(0.95f, 0.56f, 0.52f, 0.78f),
                flameCore: new Color(1.00f, 0.92f, 0.86f, 0.95f),
                fuelRadius: 12.8f, oxRadius: 12.2f);

            PropKeroloxIcon = BuildPropBadge(
                "ProcIcon_PropKero",
                fuelCol: new Color(0.92f, 0.54f, 0.18f, 1f),
                oxCol: loxCol,
                flameOuter: new Color(1.00f, 0.55f, 0.12f, 0.85f),
                flameCore: new Color(1.00f, 0.93f, 0.60f, 1f),
                fuelRadius: 11.5f, oxRadius: 13.5f);
            _propellantIcons[PropellantMixtureType.Kerolox] = PropKeroloxIcon;

            _propellantIcons[PropellantMixtureType.RG1LOX] = BuildPropBadge(
                "ProcIcon_PropRG1",
                fuelCol: new Color(0.96f, 0.46f, 0.16f, 1f),
                oxCol: loxCol,
                flameOuter: new Color(1.00f, 0.50f, 0.10f, 0.88f),
                flameCore: new Color(1.00f, 0.95f, 0.68f, 1f),
                fuelRadius: 11.2f, oxRadius: 13.8f);

            _propellantIcons[PropellantMixtureType.SyntinLOX] = BuildPropBadge(
                "ProcIcon_PropSyntin",
                fuelCol: new Color(0.98f, 0.36f, 0.28f, 1f),
                oxCol: loxCol,
                flameOuter: new Color(1.00f, 0.46f, 0.16f, 0.88f),
                flameCore: new Color(1.00f, 0.96f, 0.78f, 1f),
                fuelRadius: 11.4f, oxRadius: 13.6f);

            // 2. Hipergolik Depolanabilir
            _propellantIcons[PropellantMixtureType.UDMHNTO] = BuildPropBadge(
                "ProcIcon_PropUDMH",
                fuelCol: new Color(0.84f, 0.62f, 0.24f, 1f),
                oxCol: ntoCol,
                flameOuter: new Color(0.96f, 0.38f, 0.16f, 0.84f),
                flameCore: new Color(1.00f, 0.86f, 0.54f, 1f),
                fuelRadius: 12.2f, oxRadius: 13.0f, drawSpark: true);

            PropHypergolicIcon = BuildPropBadge(
                "ProcIcon_PropHyper",
                fuelCol: new Color(0.88f, 0.72f, 0.24f, 1f),
                oxCol: ntoCol,
                flameOuter: new Color(0.98f, 0.42f, 0.18f, 0.82f),
                flameCore: new Color(1.00f, 0.88f, 0.52f, 1f),
                fuelRadius: 12.5f, oxRadius: 12.5f, drawSpark: true);
            _propellantIcons[PropellantMixtureType.Hypergolic] = PropHypergolicIcon;

            _propellantIcons[PropellantMixtureType.MMHMON3] = BuildPropBadge(
                "ProcIcon_PropMMH",
                fuelCol: new Color(0.94f, 0.78f, 0.34f, 1f),
                oxCol: new Color(0.92f, 0.42f, 0.24f, 1f),
                flameOuter: new Color(0.96f, 0.48f, 0.28f, 0.80f),
                flameCore: new Color(1.00f, 0.92f, 0.70f, 1f),
                fuelRadius: 12.2f, oxRadius: 12.8f, drawSpark: true);

            // 3. Kriyojenik
            PropHydroloxIcon = BuildPropBadge(
                "ProcIcon_PropHydro",
                fuelCol: new Color(0.84f, 0.95f, 1.00f, 1f),
                oxCol: loxCol,
                flameOuter: new Color(0.22f, 0.72f, 1.00f, 0.70f),
                flameCore: new Color(0.88f, 0.98f, 1.00f, 0.95f),
                fuelRadius: 16.0f, oxRadius: 10.5f);
            _propellantIcons[PropellantMixtureType.Hydrolox] = PropHydroloxIcon;

            PropMethaloxIcon = BuildPropBadge(
                "ProcIcon_PropMetha",
                fuelCol: new Color(0.36f, 0.88f, 0.92f, 1f),
                oxCol: new Color(0.34f, 0.56f, 0.98f, 1f),
                flameOuter: new Color(0.48f, 0.36f, 0.98f, 0.80f),
                flameCore: new Color(0.76f, 0.94f, 1.00f, 1f),
                fuelRadius: 13.0f, oxRadius: 13.0f);
            _propellantIcons[PropellantMixtureType.Methalox] = PropMethaloxIcon;

            // 4. Egzotik Flor & Bor (Pentaboran) Bazlı
            _propellantIcons[PropellantMixtureType.FLOX70CH4] = BuildPropBadge(
                "ProcIcon_PropFLOX70",
                fuelCol: new Color(0.36f, 0.88f, 0.92f, 1f),
                oxCol: fluorineCol,
                flameOuter: new Color(0.28f, 0.88f, 1.00f, 0.86f),
                flameCore: new Color(0.88f, 0.96f, 1.00f, 1f),
                fuelRadius: 12.5f, oxRadius: 13.2f, drawSpark: true);

            _propellantIcons[PropellantMixtureType.FluorineHydrolox] = BuildPropBadge(
                "ProcIcon_PropF2H2",
                fuelCol: new Color(0.86f, 0.96f, 1.00f, 1f),
                oxCol: fluorineCol,
                flameOuter: new Color(0.36f, 0.72f, 1.00f, 0.88f),
                flameCore: new Color(0.92f, 0.98f, 1.00f, 1f),
                fuelRadius: 15.8f, oxRadius: 10.6f, drawSpark: true);

            _propellantIcons[PropellantMixtureType.OF2RP1] = BuildPropBadge(
                "ProcIcon_PropOF2",
                fuelCol: new Color(0.92f, 0.54f, 0.18f, 1f),
                oxCol: new Color(0.45f, 0.88f, 1.00f, 1f),
                flameOuter: new Color(0.32f, 0.82f, 1.00f, 0.86f),
                flameCore: new Color(0.94f, 0.98f, 1.00f, 1f),
                fuelRadius: 11.4f, oxRadius: 13.5f, drawSpark: true);

            _propellantIcons[PropellantMixtureType.PentaboraneLOX] = BuildPropBadge(
                "ProcIcon_PropB5H9LOX",
                fuelCol: boraneCol,
                oxCol: loxCol,
                flameOuter: new Color(0.12f, 0.92f, 0.36f, 0.90f),
                flameCore: new Color(0.80f, 1.00f, 0.84f, 1f),
                fuelRadius: 12.5f, oxRadius: 12.8f);

            _propellantIcons[PropellantMixtureType.PentaboraneNTO] = BuildPropBadge(
                "ProcIcon_PropB5H9NTO",
                fuelCol: boraneCol,
                oxCol: ntoCol,
                flameOuter: new Color(0.16f, 0.95f, 0.38f, 0.92f),
                flameCore: new Color(0.84f, 1.00f, 0.86f, 1f),
                fuelRadius: 12.2f, oxRadius: 13.2f, drawSpark: true);

            // 5. Monopropellant Katalitik Ayrışma & Alüminyum Katkılı Tripropellant Slurry
            _propellantIcons[PropellantMixtureType.HTPMonoprop] = BuildMonopropBadge(
                "ProcIcon_PropHTP",
                monoCol: new Color(0.76f, 0.90f, 0.98f, 1f),
                catalystCol: new Color(0.82f, 0.86f, 0.92f, 1f),
                flameOuter: new Color(0.72f, 0.84f, 0.96f, 0.58f),
                flameCore: new Color(0.94f, 0.98f, 1.00f, 0.85f));

            _propellantIcons[PropellantMixtureType.HydrazineMonoprop] = BuildMonopropBadge(
                "ProcIcon_PropN2H4",
                monoCol: new Color(0.92f, 0.78f, 0.38f, 1f),
                catalystCol: new Color(0.85f, 0.76f, 0.62f, 1f),
                flameOuter: new Color(0.96f, 0.62f, 0.38f, 0.68f),
                flameCore: new Color(1.00f, 0.92f, 0.78f, 0.90f));

            PropStockLiquidFuelOnlyIcon = BuildMonopropBadge(
                "ProcIcon_PropStockLF",
                monoCol: new Color(0.92f, 0.54f, 0.18f, 1f),
                catalystCol: new Color(0.72f, 0.52f, 0.34f, 1f),
                flameOuter: new Color(1.00f, 0.55f, 0.12f, 0.82f),
                flameCore: new Color(1.00f, 0.93f, 0.60f, 0.96f));

            _propellantIcons[PropellantMixtureType.AluminizedSlurry] = BuildTripropBadge(
                "ProcIcon_PropAlSlurry",
                fuelCol: new Color(0.84f, 0.95f, 1.00f, 1f),
                metalCol: new Color(0.98f, 0.82f, 0.36f, 1f),
                oxCol: loxCol,
                flameOuter: new Color(1.00f, 0.76f, 0.24f, 0.94f),
                flameCore: new Color(1.00f, 0.99f, 0.92f, 1f));
        }

        private static Texture2D BuildMonopropBadge(
            string texName,
            Color monoCol, Color catalystCol,
            Color flameOuter, Color flameCore)
        {
            const int W = 112;
            const int H = 68;
            var c = new PixelCanvas(W, H, Color.clear);
            c.DrawBlueprintGrid(14, new Color(0.11f, 0.15f, 0.22f, 0.65f));
            float cx = W * 0.5f;

            c.DrawPlume(cx, 25f, 13f, 4f, flameOuter, flameCore);
            // Gümüş/İridyum katalizör yatağı ızgarası
            c.FillRoundedRect(cx - 12f, 25f, 24f, 9f, 3f,
                new Color(0.22f, 0.26f, 0.32f, 1f), catalystCol, 1.6f);

            // Tek merkez monopropellant tank küresi
            Vector2 pMono = new Vector2(cx, 48f);
            c.DrawLine(cx, 38f, cx, 33f, 2.4f, monoCol);
            c.FillCircle(pMono.x, pMono.y, 13.0f, new Color(monoCol.r * 0.35f, monoCol.g * 0.35f, monoCol.b * 0.35f, 1f));
            c.DrawRing(pMono.x, pMono.y, 13.0f, 2.2f, monoCol);
            c.FillCircle(pMono.x - 3.5f, pMono.y + 3.5f, 3.4f, new Color(1f, 1f, 1f, 0.45f));

            return c.ToTexture(texName);
        }

        private static Texture2D BuildTripropBadge(
            string texName,
            Color fuelCol, Color metalCol, Color oxCol,
            Color flameOuter, Color flameCore)
        {
            const int W = 112;
            const int H = 68;
            var c = new PixelCanvas(W, H, Color.clear);
            c.DrawBlueprintGrid(14, new Color(0.11f, 0.15f, 0.22f, 0.65f));
            float cx = W * 0.5f;

            c.DrawPlume(cx, 28f, 16f, 4f, flameOuter, flameCore);

            Vector2 pFuel = new Vector2(cx - 24f, 44f);
            Vector2 pMetal = new Vector2(cx, 50f);
            Vector2 pOx = new Vector2(cx + 24f, 44f);

            c.DrawLine(pFuel.x, pFuel.y - 4f, cx, 28f, 2.0f, fuelCol);
            c.DrawLine(pMetal.x, pMetal.y - 4f, cx, 28f, 2.0f, metalCol);
            c.DrawLine(pOx.x, pOx.y - 4f, cx, 28f, 2.0f, oxCol);

            c.FillCircle(pFuel.x, pFuel.y, 11.5f, new Color(fuelCol.r * 0.35f, fuelCol.g * 0.35f, fuelCol.b * 0.35f, 1f));
            c.DrawRing(pFuel.x, pFuel.y, 11.5f, 2.0f, fuelCol);

            c.FillCircle(pMetal.x, pMetal.y, 8.8f, new Color(metalCol.r * 0.38f, metalCol.g * 0.38f, metalCol.b * 0.38f, 1f));
            c.DrawRing(pMetal.x, pMetal.y, 8.8f, 2.0f, metalCol);

            c.FillCircle(pOx.x, pOx.y, 10.5f, new Color(oxCol.r * 0.35f, oxCol.g * 0.35f, oxCol.b * 0.35f, 1f));
            c.DrawRing(pOx.x, pOx.y, 10.5f, 2.0f, oxCol);

            return c.ToTexture(texName);
        }

        private static Texture2D BuildPropBadge(
            string texName,
            Color fuelCol, Color oxCol,
            Color flameOuter, Color flameCore,
            float fuelRadius, float oxRadius,
            bool drawSpark = false)
        {
            const int W = 112;
            const int H = 68;
            var c = new PixelCanvas(W, H, Color.clear);
            c.DrawBlueprintGrid(14, new Color(0.11f, 0.15f, 0.22f, 0.65f));

            float cx = W * 0.5f;

            // Alt kısımda karakteristik egzoz Mach elması / alev konisi
            c.DrawPlume(cx, 30f, 14f, 4f, flameOuter, flameCore);

            // Sol Yakıt Küresi & Sağ Oksitleyici Küresi (Gerçek hacimsel oranı yansıtır!)
            Vector2 pFuel = new Vector2(cx - 19f, 43f);
            Vector2 pOx = new Vector2(cx + 19f, 43f);

            c.DrawLine(pFuel.x, pFuel.y - 4f, cx, 29f, 2.2f, fuelCol);
            c.DrawLine(pOx.x, pOx.y - 4f, cx, 29f, 2.2f, oxCol);

            c.FillCircle(pFuel.x, pFuel.y, fuelRadius, new Color(fuelCol.r * 0.35f, fuelCol.g * 0.35f, fuelCol.b * 0.35f, 1f));
            c.DrawRing(pFuel.x, pFuel.y, fuelRadius, 2.2f, fuelCol);
            c.FillCircle(pFuel.x - fuelRadius * 0.28f, pFuel.y + fuelRadius * 0.28f, fuelRadius * 0.28f,
                new Color(1f, 1f, 1f, 0.45f));

            c.FillCircle(pOx.x, pOx.y, oxRadius, new Color(oxCol.r * 0.35f, oxCol.g * 0.35f, oxCol.b * 0.35f, 1f));
            c.DrawRing(pOx.x, pOx.y, oxRadius, 2.2f, oxCol);
            c.FillCircle(pOx.x - oxRadius * 0.28f, pOx.y + oxRadius * 0.28f, oxRadius * 0.28f,
                new Color(1f, 1f, 1f, 0.45f));

            if (drawSpark)
            {
                // Hipergolik kendiliğinden tutuşma yıldızı
                c.DrawLine(cx - 7f, 31f, cx + 7f, 31f, 1.8f, Color.white);
                c.DrawLine(cx, 24f, cx, 38f, 1.8f, Color.white);
            }

            return c.ToTexture(texName);
        }

        #endregion

        #region 5. Canlı 2D CAD Motor Kesit Şeması (Live Blueprint Preview)

        /// <summary>
        /// Oyuncunun anlık slider değerlerine göre motorun gerçek ölçekli 2D mühendislik kesitini çizer.
        /// </summary>
        public static void RenderLiveEngineBlueprint(
            ref Texture2D targetTex,
            EnginePerformanceResult perf,
            NozzleType nozzleType,
            EngineCycleType cycleType,
            PropellantMixtureType mixtureType,
            float expansionRatio,
            float bellLengthFraction,
            Color wfPlumeOuter,
            Color wfPlumeCore)
        {
            const int W = 196;
            const int H = 216;

            if (targetTex == null || targetTex.width != W || targetTex.height != H)
            {
                if (targetTex != null)
                    UnityEngine.Object.Destroy(targetTex);

                targetTex = new Texture2D(W, H, TextureFormat.RGBA32, false)
                {
                    name = "ProcUI_LiveBlueprint",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontUnloadUnusedAsset
                };
            }

            var c = new PixelCanvas(W, H, new Color(0.095f, 0.098f, 0.105f, 1f));
            c.DrawBlueprintGrid(16, new Color(0.14f, 0.145f, 0.155f, 0.8f));

            float cx = W * 0.5f;
            // Merkez eksen kesik çizgisi
            for (int y = 10; y < H - 10; y += 8)
                c.DrawLine(cx, y, cx, Mathf.Min(H - 10, y + 4), 1.0f, new Color(0.32f, 0.33f, 0.36f, 0.6f));

            float totalH = Mathf.Max(0.25f, perf.TotalEngineHeightM);
            float maxDiam = Mathf.Max(0.20f, Mathf.Max(perf.ExitDiameterM, perf.ChamberDiameterM * 1.35f));

            // Çizim alanına otomatik ölçekle (Aspect-ratio korumalı!)
            float availH = H - 46f;
            float availW = W - 38f;
            float pxPerMeter = Mathf.Min(availH / totalH, availW / maxDiam);

            float yTopPx = H - 16f;
            float headHPx = (perf.PowerheadHeightM + perf.GimbalSectionHeightM) * pxPerMeter;
            float chamHPx = perf.ChamberLengthM * pxPerMeter;
            float nozHPx = perf.NozzleLengthM * pxPerMeter;

            float yChamberTopPx = yTopPx - headHPx;
            float yThroatPx = yChamberTopPx - chamHPx;
            float yExitPx = yThroatPx - nozHPx;

            float rtPx = Mathf.Max(3.0f, 0.5f * perf.ThroatDiameterM * pxPerMeter);
            float rePx = Mathf.Max(4.5f, 0.5f * perf.ExitDiameterM * pxPerMeter);
            float rcPx = Mathf.Max(4.5f, 0.5f * perf.ChamberDiameterM * pxPerMeter);

            // 1. Waterfall Yakıt + O/F Uyumlu Egzoz Alevi Önizlemesi
            Color plumeOuter = perf.IsFlowSeparatedAtSL
                ? Color.Lerp(wfPlumeOuter, new Color(0.98f, 0.20f, 0.12f, 0.78f), 0.55f)
                : wfPlumeOuter;
            Color plumeCore = perf.IsFlowSeparatedAtSL
                ? new Color(1.0f, 0.82f, 0.62f, 0.85f)
                : wfPlumeCore;

            float plumeTopY = nozzleType == NozzleType.Aerospike
                ? Mathf.Max(18f, yThroatPx - 2f)
                : Mathf.Max(16f, yExitPx);

            c.DrawPlume(cx, plumeTopY, Mathf.Min(rePx * 0.92f, 68f), 4f, plumeOuter, plumeCore);

            // 2. Güç Başlığı (Çevrime Özgü Şematik Silüet)
            Color machFill = new Color(0.20f, 0.205f, 0.22f, 0.95f);
            Color machStroke = new Color(0.55f, 0.56f, 0.60f, 1f);
            c.FillRoundedRect(cx - rcPx * 0.85f, yChamberTopPx, rcPx * 1.70f, Mathf.Max(6f, headHPx * 0.88f),
                4f, machFill, machStroke, 1.5f);

            if (cycleType == EngineCycleType.StagedCombustion)
            {
                float pbW = Mathf.Clamp(rcPx * 0.52f, 5f, 22f);
                c.FillCircle(cx - rcPx * 1.05f, yChamberTopPx + headHPx * 0.55f, pbW, new Color(0.95f, 0.52f, 0.20f, 0.9f));
                c.FillCircle(cx + rcPx * 1.05f, yChamberTopPx + headHPx * 0.55f, pbW, new Color(0.95f, 0.52f, 0.20f, 0.9f));
            }
            else if (cycleType == EngineCycleType.GasGenerator)
            {
                float px = cx + rcPx * 1.08f;
                c.FillRoundedRect(px - 5f, yChamberTopPx + 2f, 10f, Mathf.Max(6f, headHPx * 0.65f),
                    3f, machFill, new Color(0.55f, 0.56f, 0.60f, 1f), 1.4f);
                if (expansionRatio <= 32f && nozzleType != NozzleType.Aerospike)
                {
                    float dumpX = cx + Mathf.Lerp(rtPx, rePx, 0.55f) + 6f;
                    float dumpY = Mathf.Lerp(yThroatPx, yExitPx, 0.55f);
                    c.DrawLine(px + 1f, yChamberTopPx + 2f, dumpX, dumpY, 2.2f, new Color(0.95f, 0.52f, 0.20f, 0.9f));
                    c.DrawPlume(dumpX, dumpY, 4.5f, Mathf.Max(4f, dumpY - 16f), wfPlumeOuter, wfPlumeCore);
                }
            }

            // 3. Oda + Boğaz + Nozül Konturu
            Color wallStroke = perf.IsFlowSeparatedAtSL
                ? new Color(1.0f, 0.60f, 0.42f, 1f)
                : new Color(0.84f, 0.85f, 0.87f, 1f);
            Color wallFill = new Color(0.24f, 0.245f, 0.265f, 0.92f);

            if (nozzleType == NozzleType.Aerospike)
            {
                c.FillRoundedRect(cx - rePx, yThroatPx, rePx * 2f, Mathf.Max(6f, chamHPx), 4f, wallFill, wallStroke, 1.8f);
                for (int py = Mathf.RoundToInt(yExitPx); py <= Mathf.RoundToInt(yThroatPx); py++)
                {
                    float t = Mathf.Clamp01((yThroatPx - py) / Mathf.Max(1f, nozHPx));
                    float rP = Mathf.Lerp(rePx * 0.22f, Mathf.Max(2f, rePx - rtPx * 0.6f), Mathf.Pow(1f - t, 1.45f));
                    c.DrawLine(cx - rP, py, cx + rP, py, 1.2f, wallFill);
                    c.FillCircle(cx - rP, py, 1.1f, wallStroke);
                    c.FillCircle(cx + rP, py, 1.1f, wallStroke);
                }
            }
            else
            {
                float logEps = Mathf.Log10(Mathf.Max(2f, expansionRatio));
                float curvePow = nozzleType == NozzleType.Conical
                    ? 1.0f
                    : Mathf.Clamp(0.68f - 0.08f * logEps + (bellLengthFraction - 0.80f) * 0.35f, 0.46f, 0.85f);

                Func<float, float> contourFn = (y) =>
                {
                    if (y >= yThroatPx)
                    {
                        float u = Mathf.Clamp01((y - yThroatPx) / Mathf.Max(1f, chamHPx));
                        if (u > 0.42f) return rcPx;
                        float s = 0.5f * (1f - Mathf.Cos((u / 0.42f) * Mathf.PI));
                        return Mathf.Lerp(rtPx, rcPx, s);
                    }
                    float t = Mathf.Clamp01((yThroatPx - y) / Mathf.Max(1f, nozHPx));
                    return rtPx + (rePx - rtPx) * Mathf.Pow(t, curvePow);
                };

                c.DrawSymmetricNozzle(cx, Mathf.Max(14f, yExitPx), yChamberTopPx, contourFn, wallFill, wallStroke, 2.1f);

                // Boğaz çapı (Dt) ölçü işaretçisi
                c.DrawLine(cx - rtPx - 6f, yThroatPx, cx - rtPx - 1f, yThroatPx, 1.4f, new Color(0.86f, 0.60f, 0.30f, 0.9f));
                c.DrawLine(cx + rtPx + 1f, yThroatPx, cx + rtPx + 6f, yThroatPx, 1.4f, new Color(0.86f, 0.60f, 0.30f, 0.9f));
            }

            c.CopyToTexture(targetTex);
        }

        #endregion

        #region Anti-Aliased SDF 2D Çizim Çekirdeği (PixelCanvas)

        private sealed class PixelCanvas
        {
            private readonly int _w;
            private readonly int _h;
            private readonly Color[] _buf;

            public PixelCanvas(int w, int h, Color clearColor)
            {
                _w = w;
                _h = h;
                _buf = new Color[w * h];
                for (int i = 0; i < _buf.Length; i++)
                    _buf[i] = clearColor;
            }

            public void DrawBlueprintGrid(int step, Color gridCol)
            {
                // Şeffaf zeminli kart ikonlarında ızgara çizme (sade görünüm)
                if (_buf.Length == 0 || _buf[0].a < 0.5f)
                    return;

                for (int x = step; x < _w; x += step)
                    for (int y = 0; y < _h; y++)
                        BlendPixel(x, y, gridCol);

                for (int y = step; y < _h; y += step)
                    for (int x = 0; x < _w; x++)
                        BlendPixel(x, y, gridCol);
            }

            public void FillRoundedRect(
                float x, float y, float w, float h, float r,
                Color fill, Color border, float borderThickness)
            {
                float cx = x + w * 0.5f;
                float cy = y + h * 0.5f;
                float hx = w * 0.5f - r;
                float hy = h * 0.5f - r;

                int x0 = Mathf.Max(0, Mathf.FloorToInt(x - 2f));
                int x1 = Mathf.Min(_w - 1, Mathf.CeilToInt(x + w + 2f));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(y - 2f));
                int y1 = Mathf.Min(_h - 1, Mathf.CeilToInt(y + h + 2f));

                for (int py = y0; py <= y1; py++)
                {
                    for (int px = x0; px <= x1; px++)
                    {
                        float dx = Mathf.Max(Mathf.Abs(px + 0.5f - cx) - hx, 0f);
                        float dy = Mathf.Max(Mathf.Abs(py + 0.5f - cy) - hy, 0f);
                        float outside = Mathf.Sqrt(dx * dx + dy * dy);
                        float inside = Mathf.Min(Mathf.Max(Mathf.Abs(px + 0.5f - cx) - hx, Mathf.Abs(py + 0.5f - cy) - hy), 0f);
                        float sdf = outside + inside - r;

                        if (sdf < 0.75f)
                        {
                            float outerAlpha = Mathf.Clamp01(0.5f - sdf);
                            if (fill.a > 0.001f)
                            {
                                Color fc = fill;
                                fc.a *= outerAlpha;
                                BlendPixel(px, py, fc);
                            }

                            if (borderThickness > 0.01f && border.a > 0.001f)
                            {
                                float innerEdge = sdf + borderThickness;
                                float bAlpha = outerAlpha * Mathf.Clamp01(innerEdge + 0.5f);
                                if (bAlpha > 0.005f)
                                {
                                    Color bc = border;
                                    bc.a *= bAlpha;
                                    BlendPixel(px, py, bc);
                                }
                            }
                        }
                    }
                }
            }

            public void FillCircle(float cx, float cy, float radius, Color col)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 1.5f));
                int x1 = Mathf.Min(_w - 1, Mathf.CeilToInt(cx + radius + 1.5f));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 1.5f));
                int y1 = Mathf.Min(_h - 1, Mathf.CeilToInt(cy + radius + 1.5f));

                for (int py = y0; py <= y1; py++)
                {
                    for (int px = x0; px <= x1; px++)
                    {
                        float d = Vector2.Distance(new Vector2(px + 0.5f, py + 0.5f), new Vector2(cx, cy)) - radius;
                        if (d < 0.75f)
                        {
                            Color c = col;
                            c.a *= Mathf.Clamp01(0.5f - d);
                            BlendPixel(px, py, c);
                        }
                    }
                }
            }

            public void DrawRing(float cx, float cy, float radius, float thickness, Color col)
            {
                float halfT = thickness * 0.5f;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - radius - halfT - 2f));
                int x1 = Mathf.Min(_w - 1, Mathf.CeilToInt(cx + radius + halfT + 2f));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - radius - halfT - 2f));
                int y1 = Mathf.Min(_h - 1, Mathf.CeilToInt(cy + radius + halfT + 2f));

                for (int py = y0; py <= y1; py++)
                {
                    for (int px = x0; px <= x1; px++)
                    {
                        float dist = Mathf.Abs(Vector2.Distance(new Vector2(px + 0.5f, py + 0.5f), new Vector2(cx, cy)) - radius) - halfT;
                        if (dist < 0.75f)
                        {
                            Color c = col;
                            c.a *= Mathf.Clamp01(0.5f - dist);
                            BlendPixel(px, py, c);
                        }
                    }
                }
            }

            public void DrawLine(float x0, float y0, float x1, float y1, float thickness, Color col)
            {
                Vector2 a = new Vector2(x0, y0);
                Vector2 b = new Vector2(x1, y1);
                float halfT = thickness * 0.5f;

                int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1) - halfT - 2f));
                int maxX = Mathf.Min(_w - 1, Mathf.CeilToInt(Mathf.Max(x0, x1) + halfT + 2f));
                int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1) - halfT - 2f));
                int maxY = Mathf.Min(_h - 1, Mathf.CeilToInt(Mathf.Max(y0, y1) + halfT + 2f));

                Vector2 ab = b - a;
                float abLenSq = ab.sqrMagnitude;

                for (int py = minY; py <= maxY; py++)
                {
                    for (int px = minX; px <= maxX; px++)
                    {
                        Vector2 p = new Vector2(px + 0.5f, py + 0.5f);
                        float t = abLenSq > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / abLenSq) : 0f;
                        float d = Vector2.Distance(p, a + ab * t) - halfT;
                        if (d < 0.75f)
                        {
                            Color c = col;
                            c.a *= Mathf.Clamp01(0.5f - d);
                            BlendPixel(px, py, c);
                        }
                    }
                }
            }

            public void DrawBezier(Vector2 p0, Vector2 p1, Vector2 p2, float thickness, Color col)
            {
                const int segs = 18;
                Vector2 prev = p0;
                for (int i = 1; i <= segs; i++)
                {
                    float t = (float)i / segs;
                    float omt = 1f - t;
                    Vector2 cur = omt * omt * p0 + 2f * omt * t * p1 + t * t * p2;
                    DrawLine(prev.x, prev.y, cur.x, cur.y, thickness, col);
                    prev = cur;
                }
            }

            public void DrawSymmetricNozzle(
                float cx, float yBot, float yTop,
                Func<float, float> radiusAtY,
                Color innerFill, Color wallStroke, float strokeWidth)
            {
                int iy0 = Mathf.Max(1, Mathf.RoundToInt(yBot));
                int iy1 = Mathf.Min(_h - 2, Mathf.RoundToInt(yTop));

                for (int py = iy0; py <= iy1; py++)
                {
                    float r = radiusAtY(py);
                    int lx = Mathf.Max(0, Mathf.RoundToInt(cx - r));
                    int rx = Mathf.Min(_w - 1, Mathf.RoundToInt(cx + r));
                    for (int px = lx; px <= rx; px++)
                    {
                        float radialFrac = Mathf.Abs(px - cx) / Mathf.Max(1f, r);
                        Color shaded = Color.Lerp(innerFill, new Color(innerFill.r * 1.45f, innerFill.g * 1.45f, innerFill.b * 1.45f, innerFill.a), radialFrac * 0.5f);
                        BlendPixel(px, py, shaded);
                    }
                }

                // Sol ve sağ parlak kesit duvar çizgileri
                Vector2 prevL = new Vector2(cx - radiusAtY(iy0), iy0);
                Vector2 prevR = new Vector2(cx + radiusAtY(iy0), iy0);
                for (int py = iy0 + 1; py <= iy1; py++)
                {
                    float r = radiusAtY(py);
                    Vector2 curL = new Vector2(cx - r, py);
                    Vector2 curR = new Vector2(cx + r, py);
                    DrawLine(prevL.x, prevL.y, curL.x, curL.y, strokeWidth, wallStroke);
                    DrawLine(prevR.x, prevR.y, curR.x, curR.y, strokeWidth, wallStroke);
                    prevL = curL;
                    prevR = curR;
                }

                float rTop = radiusAtY(iy1);
                DrawLine(cx - rTop, iy1, cx + rTop, iy1, strokeWidth * 0.85f, wallStroke);
            }

            public void DrawPlume(float cx, float yTop, float rTop, float yBot, Color outerCol, Color coreCol)
            {
                int iy0 = Mathf.Max(0, Mathf.RoundToInt(yBot));
                int iy1 = Mathf.Min(_h - 1, Mathf.RoundToInt(yTop));
                if (iy1 <= iy0) return;

                for (int py = iy0; py <= iy1; py++)
                {
                    float t = (float)(iy1 - py) / (iy1 - iy0); // 0 (nozül ağzı) -> 1 (alt uç)
                    float r = rTop * (1f - 0.55f * t * t);
                    float fade = Mathf.Pow(1f - t, 0.75f);

                    int lx = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1f));
                    int rx = Mathf.Min(_w - 1, Mathf.CeilToInt(cx + r + 1f));
                    for (int px = lx; px <= rx; px++)
                    {
                        float nr = Mathf.Abs(px + 0.5f - cx) / Mathf.Max(1f, r);
                        if (nr <= 1f)
                        {
                            Color c = Color.Lerp(coreCol, outerCol, Mathf.Pow(nr, 0.65f));
                            c.a *= fade * (1f - nr * nr);
                            BlendPixel(px, py, c);
                        }
                    }
                }
            }

            private void BlendPixel(int x, int y, Color src)
            {
                if (x < 0 || x >= _w || y < 0 || y >= _h || src.a <= 0.001f)
                    return;

                int idx = y * _w + x;
                Color dst = _buf[idx];
                float outA = src.a + dst.a * (1f - src.a);
                if (outA <= 1e-5f)
                {
                    _buf[idx] = Color.clear;
                    return;
                }

                Color res = (src * src.a + dst * dst.a * (1f - src.a)) / outA;
                res.a = outA;
                _buf[idx] = res;
            }

            public void CopyToTexture(Texture2D tex)
            {
                tex.SetPixels(_buf);
                tex.Apply(false, false);
            }

            public Texture2D ToTexture(string name)
            {
                var tex = new Texture2D(_w, _h, TextureFormat.RGBA32, false)
                {
                    name = name,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontUnloadUnusedAsset
                };
                tex.SetPixels(_buf);
                tex.Apply(false, false);
                return tex;
            }
        }

        #endregion
    }
}
