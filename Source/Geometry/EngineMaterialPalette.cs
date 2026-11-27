using ROProceduralEngine.Data;
using UnityEngine;

namespace ROProceduralEngine.Geometry
{
    /// <summary>
    /// 17 farklı RealFuels yakıt kombinasyonuna (Klasik, Hipergolik, Kriyojenik, Flor, Pentaboran,
    /// Monopropellant, Alüminyum Slurry) ve motor güç çevrimine göre rejeneratif soğutma kanallı
    /// prosedürel metalik dokular ve KSP Specular materyalleri üretir.
    /// </summary>
    public sealed class EngineMaterialPalette
    {
        private static Texture2D _regenTubeTexture;
        private static Texture2D _brushedMetalTexture;

        // 4 Ana Alt-Grup Materyali (Her motor örneği için anlık renk/parlaklık güncellemesi destekler)
        public readonly Material PrimaryChamberBellMat;     // Ana Yanma Odası ve Rejeneratif Çan
        public readonly Material SecondaryDarkSkirtMat;     // Radyatif Niobyum/Ablatif Etek & Türbin Egzoz Borusu
        public readonly Material StructuralMachineryMat;    // Güç Başlığı, İtki Kafesi, Türbopompa ve Takviye Halkaları
        public readonly Material PropellantPlumbingMat;     // Yakıta Özgü Kriyojenik / Hipergolik / Egzotik Besleme Boruları

        public EngineMaterialPalette()
        {
            EnsureProceduralTextures();

            Shader specShader = Shader.Find("KSP/Specular");
            if (specShader == null)
                specShader = Shader.Find("Standard");

            PrimaryChamberBellMat = CreateMat(specShader, "ProcEngine_PrimaryBell", _regenTubeTexture);
            SecondaryDarkSkirtMat = CreateMat(specShader, "ProcEngine_DarkSkirt", _brushedMetalTexture);
            StructuralMachineryMat = CreateMat(specShader, "ProcEngine_Machinery", _brushedMetalTexture);
            PropellantPlumbingMat = CreateMat(specShader, "ProcEngine_Plumbing", _brushedMetalTexture);
        }

        /// <summary>
        /// Seçilen yakıt türü, güç çevrimi ve yanma odası basıncına göre metal alaşım ve izolasyon renklerini günceller.
        /// </summary>
        public void ApplyTheme(PropellantMixtureType mixture, EngineCycleType cycle, float chamberPressureMPa)
        {
            float pcNorm = Mathf.Clamp01((chamberPressureMPa - 1f) / 25f);
            PropellantDefinition prop = EnginePropellantDatabase.Get(mixture);

            // 1. Ana Rejeneratif Çan & Oda Alaşımı
            switch (mixture)
            {
                case PropellantMixtureType.Hydrolox:
                    // RL10 / RS-25 tarzı parlak gümüş-paslanmaz soğutma borulu çan
                    SetMatColors(PrimaryChamberBellMat,
                        new Color(0.70f, 0.73f, 0.77f, 1f),
                        new Color(0.90f, 0.93f, 0.98f, 1f), 0.78f);
                    break;

                case PropellantMixtureType.Methalox:
                    // Raptor / BE-4 tarzı modern Inconel-çelik ve hafif mavi yansımalı gövde
                    SetMatColors(PrimaryChamberBellMat,
                        new Color(0.54f, 0.57f, 0.62f, 1f),
                        new Color(0.82f, 0.88f, 0.95f, 1f), 0.74f);
                    break;

                case PropellantMixtureType.Ethanol75LOX:
                    // V-2 / Redstone erken dönem koyu zeytin-çelik kaynaklı oda
                    SetMatColors(PrimaryChamberBellMat,
                        new Color(0.42f, 0.44f, 0.41f, 1f),
                        new Color(0.70f, 0.72f, 0.68f, 1f), 0.54f);
                    break;

                case PropellantMixtureType.RG1LOX:
                case PropellantMixtureType.SyntinLOX:
                    // RD-170 / Soyuz-U2 yüksek basınçlı bronz-bakır astarlı Sovyet çelik alaşımı
                    SetMatColors(PrimaryChamberBellMat,
                        new Color(0.53f - 0.04f * pcNorm, 0.49f, 0.46f, 1f),
                        new Color(0.84f, 0.78f, 0.72f, 1f), 0.70f);
                    break;

                case PropellantMixtureType.Hypergolic:
                case PropellantMixtureType.UDMHNTO:
                case PropellantMixtureType.MMHMON3:
                    // AJ10 / RD-253 / OMS tarzı titanyum-bronz sıcak alaşım gövde
                    SetMatColors(PrimaryChamberBellMat,
                        new Color(0.52f, 0.47f, 0.42f, 1f),
                        new Color(0.78f, 0.70f, 0.58f, 1f), 0.60f);
                    break;

                case PropellantMixtureType.FLOX70CH4:
                case PropellantMixtureType.FluorineHydrolox:
                case PropellantMixtureType.OF2RP1:
                    // Pasive edilmiş Monel-400 / Saf Nikel-200 parlak soğuk gümüş-camgöbeği gövde
                    SetMatColors(PrimaryChamberBellMat,
                        new Color(0.62f, 0.69f, 0.74f, 1f),
                        new Color(0.86f, 0.96f, 1.00f, 1f), 0.82f);
                    break;

                case PropellantMixtureType.PentaboraneLOX:
                case PropellantMixtureType.PentaboraneNTO:
                    // RD-270M bor-karbür / refrakter koyu yeşilimsi titanyum alaşım
                    SetMatColors(PrimaryChamberBellMat,
                        new Color(0.44f, 0.49f, 0.45f, 1f),
                        new Color(0.74f, 0.86f, 0.76f, 1f), 0.66f);
                    break;

                case PropellantMixtureType.HTPMonoprop:
                case PropellantMixtureType.HydrazineMonoprop:
                    // Gümüş/İridyum katalizör yataklı parlak paslanmaz çelik gövde
                    SetMatColors(PrimaryChamberBellMat,
                        new Color(0.66f, 0.68f, 0.70f, 1f),
                        new Color(0.92f, 0.93f, 0.95f, 1f), 0.76f);
                    break;

                case PropellantMixtureType.AluminizedSlurry:
                    // Al2O3 cüruf aşınmasına dayanıklı tungsten-grafit zırhlı koyu metalik çan
                    SetMatColors(PrimaryChamberBellMat,
                        new Color(0.38f, 0.39f, 0.42f, 1f),
                        new Color(0.85f, 0.80f, 0.70f, 1f), 0.72f);
                    break;

                case PropellantMixtureType.Kerolox:
                default:
                    // Merlin / RD-180 / F-1 tarzı endüstriyel nikel-çelik alaşımı
                    SetMatColors(PrimaryChamberBellMat,
                        new Color(0.50f - 0.05f * pcNorm, 0.51f - 0.04f * pcNorm, 0.53f, 1f),
                        new Color(0.80f, 0.80f, 0.82f, 1f), 0.68f);
                    break;
            }

            // 2. Radyatif Etek (Niobium / Karbon-Karbon) ve Gaz Jeneratörü İsli Egzoz Alaşımı
            if (prop.IsHypergolic || cycle == EngineCycleType.PressureFed || mixture == PropellantMixtureType.AluminizedSlurry)
            {
                // Koyu Kolombiyum (Niobium) / Karbon-Karbon ablatif etek
                SetMatColors(SecondaryDarkSkirtMat,
                    new Color(0.20f, 0.18f, 0.17f, 1f),
                    new Color(0.38f, 0.34f, 0.30f, 1f), 0.34f);
            }
            else if (mixture == PropellantMixtureType.Methalox ||
                     mixture == PropellantMixtureType.FLOX70CH4 ||
                     mixture == PropellantMixtureType.FluorineHydrolox)
            {
                // Isıl mavileşmiş koyu Inconel / Nikel etek
                SetMatColors(SecondaryDarkSkirtMat,
                    new Color(0.18f, 0.21f, 0.26f, 1f),
                    new Color(0.45f, 0.54f, 0.66f, 1f), 0.48f);
            }
            else
            {
                // Merlin Vac / F-1 koyu grafit-antrasit türbin egzoz ve vakum eteği
                SetMatColors(SecondaryDarkSkirtMat,
                    new Color(0.17f, 0.18f, 0.20f, 1f),
                    new Color(0.42f, 0.43f, 0.46f, 1f), 0.40f);
            }

            // 3. Yapısal İtki Kafesi, Türbopompa Gövdesi ve Kuşak Halkaları
            Color machColor = cycle == EngineCycleType.StagedCombustion
                ? new Color(0.38f, 0.36f, 0.34f, 1f)   // Yüksek basınç dövme Inconel
                : cycle == EngineCycleType.Expander
                    ? new Color(0.60f, 0.63f, 0.67f, 1f) // Hafif alüminyum-titanyum kafes
                    : new Color(0.34f, 0.36f, 0.39f, 1f);
            SetMatColors(StructuralMachineryMat, machColor, new Color(0.75f, 0.76f, 0.78f, 1f), 0.62f);

            // 4. Yakıta Özgü Besleme Boruları
            switch (mixture)
            {
                case PropellantMixtureType.Hydrolox:
                    // Kriyojenik buz/köpük izolasyonlu beyaz-buz mavisi LH2/LOX hatları
                    SetMatColors(PropellantPlumbingMat,
                        new Color(0.82f, 0.88f, 0.94f, 1f),
                        new Color(0.65f, 0.72f, 0.80f, 1f), 0.42f);
                    break;

                case PropellantMixtureType.Methalox:
                    // Kriyojenik buz-camgöbeği çelik CH4/LOX manifoldları
                    SetMatColors(PropellantPlumbingMat,
                        new Color(0.58f, 0.70f, 0.78f, 1f),
                        new Color(0.80f, 0.90f, 0.96f, 1f), 0.68f);
                    break;

                case PropellantMixtureType.FLOX70CH4:
                case PropellantMixtureType.FluorineHydrolox:
                case PropellantMixtureType.OF2RP1:
                    // PTFE / Monel kaplı elektrik-camgöbeği flor oksitleyici hatları
                    SetMatColors(PropellantPlumbingMat,
                        new Color(0.36f, 0.78f, 0.88f, 1f),
                        new Color(0.75f, 0.98f, 1.00f, 1f), 0.78f);
                    break;

                case PropellantMixtureType.PentaboraneLOX:
                case PropellantMixtureType.PentaboraneNTO:
                    // Zümrüt-yeşili kodlu Sovyet Pentaboran (B5H9) yüksek enerjili yakıt hatları
                    SetMatColors(PropellantPlumbingMat,
                        new Color(0.26f, 0.66f, 0.40f, 1f),
                        new Color(0.62f, 0.95f, 0.72f, 1f), 0.72f);
                    break;

                case PropellantMixtureType.Hypergolic:
                case PropellantMixtureType.UDMHNTO:
                case PropellantMixtureType.MMHMON3:
                    // Eloksallı altın/kehribar hipergolik valf ve yakıt hatları
                    SetMatColors(PropellantPlumbingMat,
                        new Color(0.74f, 0.56f, 0.26f, 1f),
                        new Color(0.95f, 0.82f, 0.50f, 1f), 0.72f);
                    break;

                case PropellantMixtureType.HTPMonoprop:
                case PropellantMixtureType.HydrazineMonoprop:
                    // Parlak platin-gümüş katalitik ayrışma besleme hatları
                    SetMatColors(PropellantPlumbingMat,
                        new Color(0.78f, 0.80f, 0.83f, 1f),
                        new Color(0.95f, 0.96f, 0.98f, 1f), 0.75f);
                    break;

                case PropellantMixtureType.AluminizedSlurry:
                    // Sıcak altın-titanyum metalize tripropellant slurry manifoldları
                    SetMatColors(PropellantPlumbingMat,
                        new Color(0.80f, 0.66f, 0.42f, 1f),
                        new Color(1.00f, 0.92f, 0.72f, 1f), 0.76f);
                    break;

                case PropellantMixtureType.Ethanol75LOX:
                case PropellantMixtureType.RG1LOX:
                case PropellantMixtureType.SyntinLOX:
                case PropellantMixtureType.Kerolox:
                default:
                    // Bakır-pirinç / sıcak alaşımlı hidrokarbon/alkol besleme ve enjektör hatları
                    SetMatColors(PropellantPlumbingMat,
                        new Color(0.66f, 0.46f, 0.32f, 1f),
                        new Color(0.88f, 0.70f, 0.54f, 1f), 0.66f);
                    break;
            }
        }

        private static Material CreateMat(Shader shader, string name, Texture2D tex)
        {
            var m = new Material(shader) { name = name };
            if (tex != null)
                m.mainTexture = tex;
            return m;
        }

        private static void SetMatColors(Material mat, Color albedo, Color spec, float shininess)
        {
            if (mat == null) return;
            mat.color = albedo;
            if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", albedo);
            if (mat.HasProperty("_SpecColor"))
                mat.SetColor("_SpecColor", spec);
            if (mat.HasProperty("_Shininess"))
                mat.SetFloat("_Shininess", shininess);
            if (mat.HasProperty("_Opacity"))
                mat.SetFloat("_Opacity", 1.0f);
            if (mat.HasProperty("_BurnColor"))
                mat.SetColor("_BurnColor", Color.white);
        }

        private static void EnsureProceduralTextures()
        {
            if (_regenTubeTexture == null)
            {
                const int size = 128;
                _regenTubeTexture = new Texture2D(size, size, TextureFormat.RGBA32, true)
                {
                    name = "ProcEngine_RegenTubesTex",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear,
                    hideFlags = HideFlags.DontUnloadUnusedAsset
                };

                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    float v = (float)y / size;
                    float seam = 0.97f + 0.03f * Mathf.Cos(v * Mathf.PI * 2f * 8f);

                    for (int x = 0; x < size; x++)
                    {
                        float u = (float)x / size;
                        float tubeWave = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 32f));
                        float shade = Mathf.Lerp(0.80f, 1.0f, Mathf.Pow(tubeWave, 0.45f)) * seam;
                        byte rgb = (byte)Mathf.Clamp(Mathf.RoundToInt(shade * 255f), 0, 255);
                        byte gloss = (byte)Mathf.Clamp(Mathf.RoundToInt((0.55f + 0.38f * tubeWave) * 255f), 0, 255);
                        pixels[y * size + x] = new Color32(rgb, rgb, rgb, gloss);
                    }
                }
                _regenTubeTexture.SetPixels32(pixels);
                _regenTubeTexture.Apply(true, false);
            }

            if (_brushedMetalTexture == null)
            {
                const int size = 64;
                _brushedMetalTexture = new Texture2D(size, size, TextureFormat.RGBA32, true)
                {
                    name = "ProcEngine_BrushedTex",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear,
                    hideFlags = HideFlags.DontUnloadUnusedAsset
                };

                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float streak = 0.93f + 0.07f * Mathf.Sin((x * 3 + y * 11) * 0.35f);
                        byte rgb = (byte)Mathf.Clamp(Mathf.RoundToInt(streak * 255f), 0, 255);
                        byte gloss = (byte)Mathf.Clamp(Mathf.RoundToInt(0.68f * streak * 255f), 0, 255);
                        pixels[y * size + x] = new Color32(rgb, rgb, rgb, gloss);
                    }
                }
                _brushedMetalTexture.SetPixels32(pixels);
                _brushedMetalTexture.Apply(true, false);
            }
        }

        public void Dispose()
        {
            if (PrimaryChamberBellMat != null) Object.Destroy(PrimaryChamberBellMat);
            if (SecondaryDarkSkirtMat != null) Object.Destroy(SecondaryDarkSkirtMat);
            if (StructuralMachineryMat != null) Object.Destroy(StructuralMachineryMat);
            if (PropellantPlumbingMat != null) Object.Destroy(PropellantPlumbingMat);
        }
    }
}
