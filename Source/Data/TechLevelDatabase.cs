using System;
using System.Globalization;
using UnityEngine;

namespace ROProceduralEngine.Data
{
    /// <summary>
    /// Belirli bir tarihsel uzay çağının (TL0 - TL8) mühendislik, verim eğrileri (eta_c*, eta_F),
    /// maksimum yanma odası basıncı (Pc,max), TWR kütle çarpanları, ateşleme/gaz kolu sınırları
    /// ve soğutma yanma süresi (burn time) sert tavanlarını tanımlar.
    /// </summary>
    public sealed class TechEraDefinition
    {
        public int Level;
        public string ShortBadge;
        public string EraTitle;
        public string YearsRange;
        public string HistoricalExamples;

        // Fiziksel Mühendislik Tavanları
        public float MaxChamberPressureMPa;
        public float MaxExpansionRatio;
        public float MaxThroatDiameterM;
        public float MaxGimbalDeg;

        // Teknoloji Seviyesine Bağlı Verimlilik Eğrileri & TWR Metalürji Çarpanları
        public double CombustionEfficiencyFactor; // eta_c* teknoloji çarpanı
        public double NozzleEfficiencyFactor;     // eta_F nozül çıkış verim çarpanı
        public double DryMassMultiplier;          // Yapısal alaşım kuru kütle çarpanı
        public double TurbopumpMassMultiplier;    // Turbopompa/enjektör TWR kütle çarpanı (düşük TL = ağır, yüksek TL = eklemeli üretim)

        // Ateşleme, Gaz Kolu (Throttle Floor) ve Soğutma Yanma Süresi Sert Limitleri
        public int BaseMaxIgnitions;              // TL0 = 0 (Ground-Only), TL1 = 1, ... TL8 = 20
        public float MinThrottleFloorPct;         // TL0-TL1 = %100 sabit, TL3 = %70, TL6 = %30, TL8 = %10
        public float RadiativeHardBurnLimitSec;   // Basit basınç beslemeli / katı radyatif sert yanma tavanı (TL0 = 60s)
        public float RegenerativeHardBurnLimitSec;// Rejeneratif soğutmalı sert yanma tavanı (Erken = 180s, İleri = 600s-1200s)

        // Güvenilirlik Baz Bonusu
        public double BurnTimeMultiplier;
        public double ReliabilityBonus;

        // RP-1 ve Stock Teknoloji Ağacı Kilit Açma Düğümleri
        public string[] UnlockTechNodes;
        public string[] StockUnlockTechNodes;
    }

    /// <summary>
    /// Realism Overhaul / RealFuels / RP-1 tarihsel motor çağlarına (TL0: 1945 -> TL8: 2019+)
    /// kalibreli Teknoloji Seviyesi veritabanı. ROpE_TechAndRules.cfg tarafından çalışma anında genişletilebilir.
    /// </summary>
    public static class TechLevelDatabase
    {
        public const int MinTechLevel = 0;
        public const int MaxTechLevel = 8;
        public const int DefaultSandboxTechLevel = 7;

        // Mimari Kilit Açılma Seviyeleri (Tarihsel RO / RP-1 Kronolojisi)
        public static int BellNozzleUnlockTL = 1;         // 1952+ (Erken parabolik çan konturları)
        public static int AerospikeNozzleUnlockTL = 4;    // 1964+ (Rocketdyne J-2T-200K / 250K dönemi)

        public static int ExpanderCycleUnlockTL = 3;      // 1960+ (Pratt & Whitney RL10A-1)
        public static int StagedCombustionUnlockTL = 3;   // 1960+ (S1.5400 / NK-9 erken kapalı çevrim)

        private static readonly TechEraDefinition[] _eras = new[]
        {
            // TL0: 1945 - 1951 (II. Dünya Savaşı Sonrası Test Dönemi)
            new TechEraDefinition
            {
                Level = 0,
                ShortBadge = "TL0 '45",
                EraTitle = "Post-War Testing",
                YearsRange = "1945–1951",
                HistoricalExamples = "A-4 (V-2), WAC Corporal, Viking",
                MaxChamberPressureMPa = 3.2f,
                MaxExpansionRatio = 12.0f,
                MaxThroatDiameterM = 0.45f,
                MaxGimbalDeg = 2.0f,
                CombustionEfficiencyFactor = 0.935,
                NozzleEfficiencyFactor = 0.960,
                DryMassMultiplier = 1.38,
                TurbopumpMassMultiplier = 1.36,
                BaseMaxIgnitions = 0,               // Yalnızca rampa/yer ateşlemesi (0 relight)
                MinThrottleFloorPct = 100.0f,       // %100 sabit itki (No throttle)
                RadiativeHardBurnLimitSec = 60.0f,  // Katı radyatif / basit basınç beslemeli sert sınır: 60s
                RegenerativeHardBurnLimitSec = 95.0f,
                BurnTimeMultiplier = 0.65,
                ReliabilityBonus = -0.045,
                UnlockTechNodes = new[] { "start", "rocketryTesting", "postWarRocketry" },
                StockUnlockTechNodes = new[] { "start" }
            },

            // TL1: 1952 - 1955 (Erken Balistik Roketçilik)
            new TechEraDefinition
            {
                Level = 1,
                ShortBadge = "TL1 '52",
                EraTitle = "Early Rocketry",
                YearsRange = "1952–1955",
                HistoricalExamples = "Redstone NAA 75-110, RD-101/103, AJ10-27",
                MaxChamberPressureMPa = 5.0f,
                MaxExpansionRatio = 18.0f,
                MaxThroatDiameterM = 0.60f,
                MaxGimbalDeg = 4.0f,
                CombustionEfficiencyFactor = 0.955,
                NozzleEfficiencyFactor = 0.972,
                DryMassMultiplier = 1.24,
                TurbopumpMassMultiplier = 1.22,
                BaseMaxIgnitions = 1,               // Tek dahili ateşleme (1x)
                MinThrottleFloorPct = 100.0f,       // %100 sabit itki (Bas-çalıştır)
                RadiativeHardBurnLimitSec = 60.0f,
                RegenerativeHardBurnLimitSec = 140.0f,
                BurnTimeMultiplier = 0.75,
                ReliabilityBonus = -0.030,
                UnlockTechNodes = new[] { "earlyRocketry", "basicRocketryRP0", "basicRocketry" },
                StockUnlockTechNodes = new[] { "basicRocketry" }
            },

            // TL2: 1956 - 1959 (İlk Yörünge & Sputnik / ICBM Çağı)
            new TechEraDefinition
            {
                Level = 2,
                ShortBadge = "TL2 '56",
                EraTitle = "First Orbital / Sputnik",
                YearsRange = "1956–1959",
                HistoricalExamples = "RD-107/108, LR-79, LR-89, Vanguard AJ10",
                MaxChamberPressureMPa = 7.2f,
                MaxExpansionRatio = 28.0f,
                MaxThroatDiameterM = 0.78f,
                MaxGimbalDeg = 5.5f,
                CombustionEfficiencyFactor = 0.972,
                NozzleEfficiencyFactor = 0.983,
                DryMassMultiplier = 1.13,
                TurbopumpMassMultiplier = 1.12,
                BaseMaxIgnitions = 1,
                MinThrottleFloorPct = 85.0f,
                RadiativeHardBurnLimitSec = 90.0f,
                RegenerativeHardBurnLimitSec = 180.0f, // Erken dönem rejeneratif: max 180s
                BurnTimeMultiplier = 0.85,
                ReliabilityBonus = -0.018,
                UnlockTechNodes = new[]
                {
                    "orbitalRocketry1956", "orbitalRocketry1958", "orbitalRocketry1959",
                    "generalRocketry", "advRocketry"
                },
                StockUnlockTechNodes = new[] { "generalRocketry" }
            },

            // TL3: 1960 - 1963 (Erken Uzay Yarışı & İlk Kriyojenik/Kapalı Çevrimler)
            new TechEraDefinition
            {
                Level = 3,
                ShortBadge = "TL3 '60",
                EraTitle = "Early Space Race",
                YearsRange = "1960–1963",
                HistoricalExamples = "H-1, LR-87/91, RL10A-1, S1.5400 (11D33)",
                MaxChamberPressureMPa = 9.8f,
                MaxExpansionRatio = 45.0f,
                MaxThroatDiameterM = 0.98f,
                MaxGimbalDeg = 6.5f,
                CombustionEfficiencyFactor = 0.985,
                NozzleEfficiencyFactor = 0.990,
                DryMassMultiplier = 1.05,
                TurbopumpMassMultiplier = 1.04,
                BaseMaxIgnitions = 2,
                MinThrottleFloorPct = 70.0f,           // Tech 3: min %70 gaz kolu
                RadiativeHardBurnLimitSec = 110.0f,
                RegenerativeHardBurnLimitSec = 180.0f, // Erken dönem rejeneratif: max 180s
                BurnTimeMultiplier = 0.92,
                ReliabilityBonus = -0.008,
                UnlockTechNodes = new[]
                {
                    "orbitalRocketry1960", "orbitalRocketry1961", "orbitalRocketry1962", "orbitalRocketry1963",
                    "prototypeHydrolox", "earlyHydrolox", "firstStagedCombustion", "heavyRocketry"
                },
                StockUnlockTechNodes = new[] { "advRocketry", "propulsionSystems" }
            },

            // TL4: 1964 - 1971 (Apollo & Ay Yarışı Zirvesi)
            new TechEraDefinition
            {
                Level = 4,
                ShortBadge = "TL4 '64",
                EraTitle = "Apollo / Moon Race",
                YearsRange = "1964–1971",
                HistoricalExamples = "F-1, J-2, LMDE, NK-15/33, RD-253",
                MaxChamberPressureMPa = 15.5f,
                MaxExpansionRatio = 68.0f,
                MaxThroatDiameterM = 1.35f,
                MaxGimbalDeg = 8.0f,
                CombustionEfficiencyFactor = 0.995,
                NozzleEfficiencyFactor = 0.996,
                DryMassMultiplier = 1.00,
                TurbopumpMassMultiplier = 1.00,
                BaseMaxIgnitions = 3,
                MinThrottleFloorPct = 50.0f,
                RadiativeHardBurnLimitSec = 160.0f,
                RegenerativeHardBurnLimitSec = 380.0f,
                BurnTimeMultiplier = 1.00,
                ReliabilityBonus = 0.000,
                UnlockTechNodes = new[]
                {
                    "orbitalRocketry1964", "orbitalRocketry1965", "orbitalRocketry1966",
                    "orbitalRocketry1967", "orbitalRocketry1970",
                    "improvedHydrolox", "largeHydrolox", "hydrolox1968",
                    "stagedCombustion1964", "stagedCombustion1966", "stagedCombustion1967",
                    "stagedCombustion1969", "stagedCombustion1970", "heavierRocketry"
                },
                StockUnlockTechNodes = new[] { "heavyRocketry", "precisionPropulsion" }
            },

            // TL5: 1972 - 1980 (Uzay İstasyonları & Geç Soğuk Savaş)
            new TechEraDefinition
            {
                Level = 5,
                ShortBadge = "TL5 '72",
                EraTitle = "Space Station Era",
                YearsRange = "1972–1980",
                HistoricalExamples = "RS-27, RL10A-3-3A, Viking, RD-264",
                MaxChamberPressureMPa = 19.5f,
                MaxExpansionRatio = 90.0f,
                MaxThroatDiameterM = 1.45f,
                MaxGimbalDeg = 9.0f,
                CombustionEfficiencyFactor = 1.000,
                NozzleEfficiencyFactor = 1.000,
                DryMassMultiplier = 0.94,
                TurbopumpMassMultiplier = 0.93,
                BaseMaxIgnitions = 5,
                MinThrottleFloorPct = 40.0f,
                RadiativeHardBurnLimitSec = 220.0f,
                RegenerativeHardBurnLimitSec = 500.0f,
                BurnTimeMultiplier = 1.12,
                ReliabilityBonus = 0.008,
                UnlockTechNodes = new[]
                {
                    "orbitalRocketry1972", "orbitalRocketry1976",
                    "hydrolox1972", "hydrolox1976",
                    "stagedCombustion1972", "materialsScienceSpaceStation", "veryHeavyRocketry"
                },
                StockUnlockTechNodes = new[] { "heavierRocketry" }
            },

            // TL6: 1981 - 1997 (Uzay Mekiği & Energia Yüksek Basınç Çağı)
            new TechEraDefinition
            {
                Level = 6,
                ShortBadge = "TL6 '81",
                EraTitle = "Shuttle & Energia Era",
                YearsRange = "1981–1997",
                HistoricalExamples = "RS-25 SSME, RD-170/180, RD-0120, Vulcain, LE-7",
                MaxChamberPressureMPa = 24.5f,
                MaxExpansionRatio = 120.0f,
                MaxThroatDiameterM = 1.55f,
                MaxGimbalDeg = 10.5f,
                CombustionEfficiencyFactor = 1.006,
                NozzleEfficiencyFactor = 1.004,
                DryMassMultiplier = 0.89,
                TurbopumpMassMultiplier = 0.86,
                BaseMaxIgnitions = 7,
                MinThrottleFloorPct = 30.0f,           // Tech 6: min %30 gaz kolu
                RadiativeHardBurnLimitSec = 280.0f,
                RegenerativeHardBurnLimitSec = 680.0f, // Gelişmiş kanallı rejeneratif: 600s+
                BurnTimeMultiplier = 1.25,
                ReliabilityBonus = 0.015,
                UnlockTechNodes = new[]
                {
                    "orbitalRocketry1981", "orbitalRocketry1986", "orbitalRocketry1992",
                    "hydrolox1981", "hydrolox1986", "hydrolox1992",
                    "stagedCombustion1981", "stagedCombustion1986", "stagedCombustion1992"
                },
                StockUnlockTechNodes = new[] { "veryHeavyRocketry", "highPerformanceFuelSystems" }
            },

            // TL7: 1998 - 2018 (Modern Ticari Uzay & Yeniden Kullanılabilirlik)
            new TechEraDefinition
            {
                Level = 7,
                ShortBadge = "TL7 '98",
                EraTitle = "Commercial & Reusable",
                YearsRange = "1998–2018",
                HistoricalExamples = "Merlin 1D/Vac, RD-191, RS-68, RL10B-2, BE-4, Raptor V1",
                MaxChamberPressureMPa = 27.5f,
                MaxExpansionRatio = 145.0f,
                MaxThroatDiameterM = 1.60f,
                MaxGimbalDeg = 11.5f,
                CombustionEfficiencyFactor = 1.012,
                NozzleEfficiencyFactor = 1.008,
                DryMassMultiplier = 0.83,
                TurbopumpMassMultiplier = 0.79,        // Yüksek TWR kompozit ve CNC/3D imalat
                BaseMaxIgnitions = 12,
                MinThrottleFloorPct = 18.0f,           // İleri iniş motorları: %18
                RadiativeHardBurnLimitSec = 360.0f,
                RegenerativeHardBurnLimitSec = 920.0f,
                BurnTimeMultiplier = 1.40,
                ReliabilityBonus = 0.022,
                UnlockTechNodes = new[]
                {
                    "orbitalRocketry1998", "orbitalRocketry2004", "orbitalRocketry2009", "orbitalRocketry2014",
                    "hydrolox1998", "hydrolox2009",
                    "stagedCombustion1998", "stagedCombustion2004", "stagedCombustion2009", "stagedCombustion2014"
                },
                StockUnlockTechNodes = new[] { "experimentalRocketry", "aerospaceTech", "giganticRocketry" }
            },

            // TL8: 2019+ (Yakın Gelecek & Katmanlı İmalat / Full-Flow Zirvesi)
            new TechEraDefinition
            {
                Level = 8,
                ShortBadge = "TL8 '19+",
                EraTitle = "Modern & Near-Future",
                YearsRange = "2019–2050+",
                HistoricalExamples = "Raptor 2/3, BE-4U, RL10C-X, Additive Mfg Aerospike",
                MaxChamberPressureMPa = 30.0f,
                MaxExpansionRatio = 160.0f,
                MaxThroatDiameterM = 1.60f,
                MaxGimbalDeg = 12.0f,
                CombustionEfficiencyFactor = 1.018,
                NozzleEfficiencyFactor = 1.012,
                DryMassMultiplier = 0.77,
                TurbopumpMassMultiplier = 0.73,        // Eklemeli üretim (Additive Mfg) maksimum TWR
                BaseMaxIgnitions = 20,
                MinThrottleFloorPct = 10.0f,           // Derin kısılabilir (%10) itkili iniş motoru
                RadiativeHardBurnLimitSec = 450.0f,
                RegenerativeHardBurnLimitSec = 1250.0f,
                BurnTimeMultiplier = 1.60,
                ReliabilityBonus = 0.028,
                UnlockTechNodes = new[]
                {
                    "orbitalRocketryNF", "hydroloxNF", "stagedCombustionNF",
                    "colonization2051Orbital", "colonization2051Hydrolox", "colonization2051Staged",
                    "materialsScienceNF"
                },
                StockUnlockTechNodes = new[] { "experimentalRocketry", "colossalRocketry" }
            }
        };

        public static TechEraDefinition Get(int techLevel)
        {
            int clamped = Mathf.Clamp(techLevel, MinTechLevel, MaxTechLevel);
            return _eras[clamped];
        }

        public static int GetRequiredTechLevel(NozzleType nozzle)
        {
            switch (nozzle)
            {
                case NozzleType.Conical:
                    return 0;
                case NozzleType.Bell:
                    return BellNozzleUnlockTL;
                case NozzleType.Aerospike:
                    return AerospikeNozzleUnlockTL;
                default:
                    return 0;
            }
        }

        public static bool IsNozzleUnlocked(NozzleType nozzle, int techLevel)
        {
            return techLevel >= GetRequiredTechLevel(nozzle);
        }

        public static int GetRequiredTechLevel(EngineCycleType cycle)
        {
            switch (cycle)
            {
                case EngineCycleType.PressureFed:
                case EngineCycleType.GasGenerator:
                    return 0;
                case EngineCycleType.Expander:
                    return ExpanderCycleUnlockTL;
                case EngineCycleType.StagedCombustion:
                    return StagedCombustionUnlockTL;
                default:
                    return 0;
            }
        }

        public static bool IsCycleUnlocked(EngineCycleType cycle, int techLevel)
        {
            return techLevel >= GetRequiredTechLevel(cycle);
        }

        public static int GetRequiredTechLevel(PropellantMixtureType mix)
        {
            return EnginePropellantDatabase.Get(mix).DefaultUnlockTechLevel;
        }

        public static bool IsPropellantUnlocked(PropellantMixtureType mix, int techLevel)
        {
            return techLevel >= GetRequiredTechLevel(mix);
        }

        /// <summary>
        /// Seçili güç çevrimi ve teknoloji çağının kesişiminden oluşan gerçek yanma odası basınç (Pc) zarfını döndürür.
        /// </summary>
        public static void GetEffectivePressureBounds(
            EngineCycleType cycle, int techLevel, out float minMPa, out float maxMPa)
        {
            TechEraDefinition era = Get(techLevel);
            float cycleMin, cycleMax;

            switch (cycle)
            {
                case EngineCycleType.PressureFed:
                    cycleMin = 0.30f; cycleMax = 3.50f; break;
                case EngineCycleType.Expander:
                    cycleMin = 1.50f; cycleMax = 8.50f; break;
                case EngineCycleType.StagedCombustion:
                    cycleMin = 6.50f; cycleMax = 30.00f; break;
                case EngineCycleType.GasGenerator:
                default:
                    cycleMin = techLevel <= 1 ? 1.40f : 2.50f;
                    cycleMax = 14.50f;
                    break;
            }

            maxMPa = Mathf.Min(cycleMax, era.MaxChamberPressureMPa);
            minMPa = Mathf.Min(cycleMin, maxMPa);
        }

        public static int DetectMaxUnlockedTechLevel(out bool isCareerRestricted)
        {
            isCareerRestricted = false;

            if (HighLogic.CurrentGame == null)
                return MaxTechLevel;

            Game.Modes mode = HighLogic.CurrentGame.Mode;
            if (mode != Game.Modes.CAREER && mode != Game.Modes.SCIENCE_SANDBOX)
                return MaxTechLevel;

            if (ResearchAndDevelopment.Instance == null)
                return MaxTechLevel;

            isCareerRestricted = true;
            bool isRoMode = ROProceduralEngine.Managers.RP1TechManager.IsRssRoMode;
            int highestUnlocked = 0;

            for (int lvl = 1; lvl <= MaxTechLevel; lvl++)
            {
                TechEraDefinition era = _eras[lvl];
                string[] nodes = isRoMode ? era.UnlockTechNodes : era.StockUnlockTechNodes;
                if (nodes == null || nodes.Length == 0)
                    nodes = era.UnlockTechNodes;
                if (nodes == null)
                    continue;

                for (int i = 0; i < nodes.Length; i++)
                {
                    string nodeId = nodes[i];
                    if (!string.IsNullOrEmpty(nodeId) &&
                        ResearchAndDevelopment.GetTechnologyState(nodeId) == RDTech.State.Available)
                    {
                        highestUnlocked = lvl;
                        break;
                    }
                }
            }

            return highestUnlocked;
        }

        /// <summary>
        /// ROpE_TechAndRules.cfg içindeki TECH_LEVEL düğümlerinden okunan özelleştirmeleri uygular.
        /// </summary>
        public static void ApplyConfigOverrides(ConfigNode rootConfig)
        {
            if (rootConfig == null)
                return;

            CultureInfo inv = CultureInfo.InvariantCulture;

            int bellTL;
            if (int.TryParse(rootConfig.GetValue("bellNozzleUnlockTL"), out bellTL))
                BellNozzleUnlockTL = Mathf.Clamp(bellTL, 0, MaxTechLevel);

            int aeroTL;
            if (int.TryParse(rootConfig.GetValue("aerospikeNozzleUnlockTL"), out aeroTL))
                AerospikeNozzleUnlockTL = Mathf.Clamp(aeroTL, 0, MaxTechLevel);

            int expTL;
            if (int.TryParse(rootConfig.GetValue("expanderCycleUnlockTL"), out expTL))
                ExpanderCycleUnlockTL = Mathf.Clamp(expTL, 0, MaxTechLevel);

            int scTL;
            if (int.TryParse(rootConfig.GetValue("stagedCombustionUnlockTL"), out scTL))
                StagedCombustionUnlockTL = Mathf.Clamp(scTL, 0, MaxTechLevel);

            ConfigNode[] levelNodes = rootConfig.GetNodes("TECH_LEVEL");
            if (levelNodes == null)
                return;

            for (int i = 0; i < levelNodes.Length; i++)
            {
                ConfigNode n = levelNodes[i];
                int lvl;
                if (!int.TryParse(n.GetValue("level"), out lvl) || lvl < MinTechLevel || lvl > MaxTechLevel)
                    continue;

                TechEraDefinition era = _eras[lvl];

                string title = n.GetValue("eraTitle");
                if (!string.IsNullOrEmpty(title)) era.EraTitle = title;

                string years = n.GetValue("years");
                if (!string.IsNullOrEmpty(years)) era.YearsRange = years;

                string badge = n.GetValue("shortBadge");
                if (!string.IsNullOrEmpty(badge)) era.ShortBadge = badge;

                float fVal;
                double dVal;
                int iVal;

                if (float.TryParse(n.GetValue("maxChamberPressureMPa"), NumberStyles.Float, inv, out fVal))
                    era.MaxChamberPressureMPa = Mathf.Clamp(fVal, 0.5f, 60f);
                if (float.TryParse(n.GetValue("maxExpansionRatio"), NumberStyles.Float, inv, out fVal))
                    era.MaxExpansionRatio = Mathf.Clamp(fVal, 4f, 400f);
                if (float.TryParse(n.GetValue("maxThroatDiameterM"), NumberStyles.Float, inv, out fVal))
                    era.MaxThroatDiameterM = Mathf.Clamp(fVal, 0.05f, 5.0f);
                if (float.TryParse(n.GetValue("maxGimbalDeg"), NumberStyles.Float, inv, out fVal))
                    era.MaxGimbalDeg = Mathf.Clamp(fVal, 0f, 25f);

                if (double.TryParse(n.GetValue("etaCStarFactor"), NumberStyles.Float, inv, out dVal))
                    era.CombustionEfficiencyFactor = Math.Max(0.75, Math.Min(1.10, dVal));
                if (double.TryParse(n.GetValue("etaNozzleFactor"), NumberStyles.Float, inv, out dVal))
                    era.NozzleEfficiencyFactor = Math.Max(0.75, Math.Min(1.10, dVal));
                if (double.TryParse(n.GetValue("dryMassMultiplier"), NumberStyles.Float, inv, out dVal))
                    era.DryMassMultiplier = Math.Max(0.30, Math.Min(3.00, dVal));
                if (double.TryParse(n.GetValue("turbopumpMassMultiplier"), NumberStyles.Float, inv, out dVal))
                    era.TurbopumpMassMultiplier = Math.Max(0.30, Math.Min(3.00, dVal));

                if (int.TryParse(n.GetValue("baseMaxIgnitions"), out iVal))
                    era.BaseMaxIgnitions = Mathf.Clamp(iVal, 0, 100);
                if (float.TryParse(n.GetValue("minThrottleFloorPct"), NumberStyles.Float, inv, out fVal))
                    era.MinThrottleFloorPct = Mathf.Clamp(fVal, 5f, 100f);
                if (float.TryParse(n.GetValue("radiativeHardBurnLimitSec"), NumberStyles.Float, inv, out fVal))
                    era.RadiativeHardBurnLimitSec = Mathf.Clamp(fVal, 20f, 3600f);
                if (float.TryParse(n.GetValue("regenerativeHardBurnLimitSec"), NumberStyles.Float, inv, out fVal))
                    era.RegenerativeHardBurnLimitSec = Mathf.Clamp(fVal, 30f, 7200f);
                if (double.TryParse(n.GetValue("reliabilityBonus"), NumberStyles.Float, inv, out dVal))
                    era.ReliabilityBonus = Math.Max(-0.25, Math.Min(0.25, dVal));

                string nodesCsv = n.GetValue("unlockNodes");
                if (!string.IsNullOrEmpty(nodesCsv))
                {
                    string[] split = nodesCsv.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int s = 0; s < split.Length; s++)
                        split[s] = split[s].Trim();
                    era.UnlockTechNodes = split;
                }
            }
        }
    }
}
