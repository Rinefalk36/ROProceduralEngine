using System;
using System.Collections.Generic;

namespace ROProceduralEngine.Data
{
    /// <summary>
    /// KSP / RealFuels PROPELLANT düğümü için normalize edilmiş hacimsel kaynak oranı.
    /// </summary>
    public struct PropellantResourceRatio
    {
        public string ResourceName;
        public float VolumeRatio;
        public bool DrawGauge;
    }

    /// <summary>
    /// Bir RO/RealFuels yakıt kombinasyonunun stokiyometrik/optimal O/F oranını,
    /// yanma sıcaklığını (Tc), özgül gaz sabitini (R), izentropik üssünü (gamma),
    /// CRP kaynak adlarını, termal soğutma faktörünü ve teknoloji kilit gereksinimlerini tutar.
    /// </summary>
    public sealed class PropellantDefinition
    {
        public PropellantMixtureType MixtureType;
        public PropellantCategory Category;
        public string ShortCardTitle;
        public string CardSubtitle;
        public string DisplayName;

        // Community Resource Pack (CRP) / RealFuels resmi kaynak adları
        public string FuelResourceName;
        public string FallbackFuelResourceName;
        public string OxidizerResourceName;
        public string AdditiveResourceName; // Tripropellant / Slurry katkısı (örn. Aluminium)
        public double AdditiveMassFractionInFuel; // 1 kg toplam yakıt bulamacı içindeki katkı kütlesi (0..0.8)

        // CRP yedek yoğunlukları (ton / Litre)
        public double FallbackFuelDensityTonPerLiter;
        public double FallbackOxDensityTonPerLiter;
        public double FallbackAdditiveDensityTonPerLiter;

        // Stokiyometrik ve Optimal Kütle Karışım Oranları (O/F = m_ox / m_fuelTotal)
        public double StoichiometricOFRatio;
        public double NominalOFRatio;
        public double MinOFRatio;
        public double MaxOFRatio;

        // Termokimyasal Gaz Özellikleri (@ ~7 MPa referans yanma odası)
        public double BaseChamberTempK;       // T_c (K)
        public double EffectiveMolarMass;     // M (kg/kmol)
        public double SpecificGasConstantR;   // R = R_u / M (J / (kg*K))
        public double Gamma;                  // Özgül ısı oranı (Cp / Cv)
        public double CStarEfficiency;        // Baz yanma verimi

        // Mimari & Güvenilirlik Bayrakları
        public bool IsHypergolic;
        public bool IsMonopropellant;
        public bool IsTripropellant;
        public bool IsCryogenic;
        public bool IsExoticToxic;

        // Mühendislik, Kütle, Ekonomi ve Termal Soğutma Çarpanları
        public double RecommendedLStarMeters;
        public double PumpMassMultiplier;     // Örn. LH2 çok kademeli pompa (+%22)
        public double ExoticMassMultiplier;   // Flor/Slurry pasivasyon & aşınma zırhı kütlesi
        public double ExoticCostMultiplier;   // Egzotik yakıt üretim/test/malzeme maliyet çarpanı
        public double CoolingLimitFactor;     // Maksimum yanma süresi (MaxAllowedBurnTime) termal çarpanı

        // Teknoloji Ağacı Kilit Açma Kuralları (.cfg üzerinden geçersiz kılınabilir)
        public int DefaultUnlockTechLevel;
        public string[] SpecificUnlockTechNodes;
    }

    /// <summary>
    /// Genişletilmiş RealFuels & Realism Overhaul Yakıt Matrisi Veritabanı (17 Kombinasyon):
    /// Klasik Alkol/Hidrokarbon, Hipergolik, Kriyojenik, Flor/Bor Egzotik, Monopropellant ve Alüminyum Slurry.
    /// </summary>
    public static class EnginePropellantDatabase
    {
        public const double UniversalGasConstant = 8314.462618; // J / (kmol * K)

        private static readonly PropellantMixtureType[] OrderedMixtures = new[]
        {
            // 1. Klasik Hidrokarbon & Alkol
            PropellantMixtureType.Ethanol75LOX,
            PropellantMixtureType.Kerolox,
            PropellantMixtureType.RG1LOX,
            PropellantMixtureType.SyntinLOX,

            // 2. Depolanabilir Hipergolik
            PropellantMixtureType.UDMHNTO,
            PropellantMixtureType.Hypergolic,
            PropellantMixtureType.MMHMON3,

            // 3. Kriyojenik
            PropellantMixtureType.Hydrolox,
            PropellantMixtureType.Methalox,

            // 4. Egzotik Flor & Bor Bazlı
            PropellantMixtureType.FLOX70CH4,
            PropellantMixtureType.FluorineHydrolox,
            PropellantMixtureType.OF2RP1,
            PropellantMixtureType.PentaboraneLOX,
            PropellantMixtureType.PentaboraneNTO,

            // 5. Monopropellant & Metalize Tripropellant Slurry
            PropellantMixtureType.HTPMonoprop,
            PropellantMixtureType.HydrazineMonoprop,
            PropellantMixtureType.AluminizedSlurry
        };

        // Stock KSP modunda seçilebilen 3 temel yakıt seçeneği:
        // 1) Kerolox -> LiquidFuel + Oxidizer (LFO)
        // 2) HydrazineMonoprop -> MonoPropellant
        // 3) Ethanol75LOX -> LiquidFuel (Saf Sıvı Yakıt)
        private static readonly PropellantMixtureType[] StockOrderedMixtures = new[]
        {
            PropellantMixtureType.Kerolox,
            PropellantMixtureType.HydrazineMonoprop,
            PropellantMixtureType.Ethanol75LOX
        };

        private static readonly Dictionary<PropellantMixtureType, PropellantDefinition> Definitions =
            BuildDefaultDefinitions();

        public static IReadOnlyList<PropellantMixtureType> AllOrderedMixtures => OrderedMixtures;
        public static IReadOnlyList<PropellantMixtureType> StockMixtures => StockOrderedMixtures;

        /// <summary>
        /// Aktif oyun moduna (Stock KSP vs RSS/RO) göre yakıtın kısa kart başlığını döndürür.
        /// </summary>
        public static string GetShortTitle(PropellantMixtureType mix, bool isRssRoMode)
        {
            if (!isRssRoMode)
            {
                switch (mix)
                {
                    case PropellantMixtureType.HydrazineMonoprop:
                    case PropellantMixtureType.HTPMonoprop:
                        return "MonoPropellant";
                    case PropellantMixtureType.Ethanol75LOX:
                        return "LiquidFuel";
                    case PropellantMixtureType.Kerolox:
                    default:
                        return "LiquidFuel + Oxidizer";
                }
            }

            return Get(mix).ShortCardTitle;
        }

        /// <summary>
        /// Aktif oyun moduna (Stock KSP vs RSS/RO) göre yakıtın tam ekran/telemetri adını döndürür.
        /// </summary>
        public static string GetDisplayName(PropellantMixtureType mix, bool isRssRoMode)
        {
            if (!isRssRoMode)
            {
                switch (mix)
                {
                    case PropellantMixtureType.HydrazineMonoprop:
                    case PropellantMixtureType.HTPMonoprop:
                        return "MonoPropellant (Single Fuel)";
                    case PropellantMixtureType.Ethanol75LOX:
                        return "LiquidFuel (Pure LF)";
                    case PropellantMixtureType.Kerolox:
                    default:
                        return "LiquidFuel + Oxidizer (0.9 : 1.1)";
                }
            }

            return Get(mix).DisplayName;
        }

        /// <summary>
        /// Seçili yakıtın aktif oyun modunda tek bileşenli (O/F oranı sabit) olup olmadığını döndürür.
        /// </summary>
        public static bool IsSingleComponentInCurrentMode(PropellantMixtureType mix, bool isRssRoMode)
        {
            if (!isRssRoMode)
            {
                return mix == PropellantMixtureType.HydrazineMonoprop ||
                       mix == PropellantMixtureType.HTPMonoprop ||
                       mix == PropellantMixtureType.Ethanol75LOX;
            }

            return Get(mix).IsMonopropellant;
        }

        private static Dictionary<PropellantMixtureType, PropellantDefinition> BuildDefaultDefinitions()
        {
            var dict = new Dictionary<PropellantMixtureType, PropellantDefinition>();

            // =========================================================================
            // GRUP 1: KLASİK ALKOL & HİDROKARBONLAR
            // =========================================================================
            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.Ethanol75LOX,
                Category = PropellantCategory.ClassicHydrocarbon,
                ShortCardTitle = "Ethanol75 / LOX",
                CardSubtitle = "V-2/Redstone • Pale Flame",
                DisplayName = "Alcolox (Ethanol75 / LOX)",
                FuelResourceName = "Ethanol75",
                OxidizerResourceName = "LqdOxygen",
                FallbackFuelDensityTonPerLiter = 0.00084175,
                FallbackOxDensityTonPerLiter = 0.001141,
                StoichiometricOFRatio = 1.56,
                NominalOFRatio = 1.35,
                MinOFRatio = 1.05,
                MaxOFRatio = 1.75,
                BaseChamberTempK = 3180.0,
                EffectiveMolarMass = 23.60,
                SpecificGasConstantR = UniversalGasConstant / 23.60,
                Gamma = 1.210,
                CStarEfficiency = 0.952,
                IsHypergolic = false,
                IsCryogenic = false,
                RecommendedLStarMeters = 1.20,
                PumpMassMultiplier = 0.98,
                ExoticMassMultiplier = 1.00,
                ExoticCostMultiplier = 0.88,
                CoolingLimitFactor = 1.12, // Su içeriği rejeneratif/film soğutmayı kolaylaştırır
                DefaultUnlockTechLevel = 0,
                SpecificUnlockTechNodes = new[] { "start", "rocketryTesting", "postWarRocketry" }
            });

            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.Kerolox,
                Category = PropellantCategory.ClassicHydrocarbon,
                ShortCardTitle = "Kerolox (RP-1)",
                CardSubtitle = "RP-1/LOX • Bright Gold",
                DisplayName = "Kerolox (RP-1 / LOX)",
                FuelResourceName = "Kerosene",
                OxidizerResourceName = "LqdOxygen",
                FallbackFuelDensityTonPerLiter = 0.000807,
                FallbackOxDensityTonPerLiter = 0.001141,
                StoichiometricOFRatio = 3.42,
                NominalOFRatio = 2.56,
                MinOFRatio = 2.00,
                MaxOFRatio = 3.10,
                BaseChamberTempK = 3670.0,
                EffectiveMolarMass = 22.10,
                SpecificGasConstantR = UniversalGasConstant / 22.10,
                Gamma = 1.215,
                CStarEfficiency = 0.965,
                IsHypergolic = false,
                IsCryogenic = false,
                RecommendedLStarMeters = 1.15,
                PumpMassMultiplier = 1.00,
                ExoticMassMultiplier = 1.00,
                ExoticCostMultiplier = 1.00,
                CoolingLimitFactor = 1.00,
                DefaultUnlockTechLevel = 0,
                SpecificUnlockTechNodes = new[] { "start", "rocketryTesting", "earlyRocketry" }
            });

            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.RG1LOX,
                Category = PropellantCategory.ClassicHydrocarbon,
                ShortCardTitle = "RG-1 / LOX",
                CardSubtitle = "Naphtyl/LOX • RD-170 Gold",
                DisplayName = "Naphtyl Kerolox (RG-1 / LOX)",
                FuelResourceName = "RG-1",
                FallbackFuelResourceName = "Kerosene",
                OxidizerResourceName = "LqdOxygen",
                FallbackFuelDensityTonPerLiter = 0.000833,
                FallbackOxDensityTonPerLiter = 0.001141,
                StoichiometricOFRatio = 3.40,
                NominalOFRatio = 2.63,
                MinOFRatio = 2.10,
                MaxOFRatio = 3.15,
                BaseChamberTempK = 3705.0,
                EffectiveMolarMass = 21.85,
                SpecificGasConstantR = UniversalGasConstant / 21.85,
                Gamma = 1.214,
                CStarEfficiency = 0.972,
                IsHypergolic = false,
                IsCryogenic = false,
                RecommendedLStarMeters = 1.12,
                PumpMassMultiplier = 0.99,
                ExoticMassMultiplier = 1.00,
                ExoticCostMultiplier = 1.08,
                CoolingLimitFactor = 1.04,
                DefaultUnlockTechLevel = 3,
                SpecificUnlockTechNodes = new[] { "orbitalRocketry1960", "firstStagedCombustion", "orbitalRocketry1962" }
            });

            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.SyntinLOX,
                Category = PropellantCategory.ClassicHydrocarbon,
                ShortCardTitle = "Syntin / LOX",
                CardSubtitle = "C10H16/LOX • High-Energy",
                DisplayName = "Syntin (C10H16 / LOX)",
                FuelResourceName = "Syntin",
                FallbackFuelResourceName = "Kerosene",
                OxidizerResourceName = "LqdOxygen",
                FallbackFuelDensityTonPerLiter = 0.000851,
                FallbackOxDensityTonPerLiter = 0.001141,
                StoichiometricOFRatio = 3.32,
                NominalOFRatio = 2.50,
                MinOFRatio = 2.00,
                MaxOFRatio = 3.00,
                BaseChamberTempK = 3795.0,
                EffectiveMolarMass = 21.45,
                SpecificGasConstantR = UniversalGasConstant / 21.45,
                Gamma = 1.212,
                CStarEfficiency = 0.976,
                IsHypergolic = false,
                IsCryogenic = false,
                RecommendedLStarMeters = 1.10,
                PumpMassMultiplier = 0.99,
                ExoticMassMultiplier = 1.02,
                ExoticCostMultiplier = 1.38, // Sentetik siklopropan yakıt sentezi ve sertifikasyon bedeli
                CoolingLimitFactor = 0.96,
                DefaultUnlockTechLevel = 5,
                SpecificUnlockTechNodes = new[] { "orbitalRocketry1976", "stagedCombustion1972", "orbitalRocketry1981" }
            });

            // =========================================================================
            // GRUP 2: DEPOLANABİLİR HİPERGOLİKLER
            // =========================================================================
            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.UDMHNTO,
                Category = PropellantCategory.HypergolicStorable,
                ShortCardTitle = "UDMH / NTO",
                CardSubtitle = "RD-253/275 • Red-Amber",
                DisplayName = "Hypergolic (UDMH / NTO)",
                FuelResourceName = "UDMH",
                OxidizerResourceName = "NTO",
                FallbackFuelDensityTonPerLiter = 0.000791,
                FallbackOxDensityTonPerLiter = 0.001433,
                StoichiometricOFRatio = 3.06,
                NominalOFRatio = 2.60,
                MinOFRatio = 1.90,
                MaxOFRatio = 3.05,
                BaseChamberTempK = 3390.0,
                EffectiveMolarMass = 23.15,
                SpecificGasConstantR = UniversalGasConstant / 23.15,
                Gamma = 1.224,
                CStarEfficiency = 0.966,
                IsHypergolic = true,
                RecommendedLStarMeters = 0.95,
                PumpMassMultiplier = 0.98,
                ExoticMassMultiplier = 1.00,
                ExoticCostMultiplier = 1.04,
                CoolingLimitFactor = 0.98,
                DefaultUnlockTechLevel = 1,
                SpecificUnlockTechNodes = new[] { "earlyRocketry", "basicRocketryRP0", "orbitalRocketry1956" }
            });

            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.Hypergolic,
                Category = PropellantCategory.HypergolicStorable,
                ShortCardTitle = "Aerozine50/NTO",
                CardSubtitle = "Titan/Apollo • Peach-White",
                DisplayName = "Hypergolic (Aerozine50 / NTO)",
                FuelResourceName = "Aerozine50",
                OxidizerResourceName = "NTO",
                FallbackFuelDensityTonPerLiter = 0.000900,
                FallbackOxDensityTonPerLiter = 0.001433,
                StoichiometricOFRatio = 2.29,
                NominalOFRatio = 1.90,
                MinOFRatio = 1.50,
                MaxOFRatio = 2.35,
                BaseChamberTempK = 3370.0,
                EffectiveMolarMass = 23.40,
                SpecificGasConstantR = UniversalGasConstant / 23.40,
                Gamma = 1.225,
                CStarEfficiency = 0.970,
                IsHypergolic = true,
                RecommendedLStarMeters = 0.95,
                PumpMassMultiplier = 0.98,
                ExoticMassMultiplier = 1.00,
                ExoticCostMultiplier = 1.08,
                CoolingLimitFactor = 1.02,
                DefaultUnlockTechLevel = 2,
                SpecificUnlockTechNodes = new[] { "orbitalRocketry1958", "orbitalRocketry1959", "orbitalRocketry1960" }
            });

            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.MMHMON3,
                Category = PropellantCategory.HypergolicStorable,
                ShortCardTitle = "MMH / MON3",
                CardSubtitle = "OMS/Draco • Deep Space",
                DisplayName = "Space Hypergolic (MMH / MON3)",
                FuelResourceName = "MMH",
                OxidizerResourceName = "MON3",
                FallbackFuelDensityTonPerLiter = 0.000880,
                FallbackOxDensityTonPerLiter = 0.0014363,
                StoichiometricOFRatio = 2.50,
                NominalOFRatio = 2.16,
                MinOFRatio = 1.65,
                MaxOFRatio = 2.50,
                BaseChamberTempK = 3330.0,
                EffectiveMolarMass = 22.80,
                SpecificGasConstantR = UniversalGasConstant / 22.80,
                Gamma = 1.228,
                CStarEfficiency = 0.972,
                IsHypergolic = true,
                RecommendedLStarMeters = 0.90,
                PumpMassMultiplier = 0.97,
                ExoticMassMultiplier = 1.00,
                ExoticCostMultiplier = 1.15,
                CoolingLimitFactor = 1.08, // Düşük donma noktası ve uzun yörünge ömrü
                DefaultUnlockTechLevel = 3,
                SpecificUnlockTechNodes = new[] { "orbitalRocketry1962", "earlyDocking", "lunarLanding" }
            });

            // =========================================================================
            // GRUP 3: KRİYOJENİK YÜKSEK ÖZGÜL İTKİ
            // =========================================================================
            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.Hydrolox,
                Category = PropellantCategory.Cryogenic,
                ShortCardTitle = "Hydrolox",
                CardSubtitle = "LH2/LOX • Ice-Blue UV",
                DisplayName = "Hydrolox (LH2 / LOX)",
                FuelResourceName = "LqdHydrogen",
                OxidizerResourceName = "LqdOxygen",
                FallbackFuelDensityTonPerLiter = 0.00007085,
                FallbackOxDensityTonPerLiter = 0.001141,
                StoichiometricOFRatio = 7.94,
                NominalOFRatio = 5.85,
                MinOFRatio = 4.00,
                MaxOFRatio = 7.20,
                BaseChamberTempK = 3520.0,
                EffectiveMolarMass = 12.65,
                SpecificGasConstantR = UniversalGasConstant / 12.65,
                Gamma = 1.195,
                CStarEfficiency = 0.985,
                IsHypergolic = false,
                IsCryogenic = true,
                RecommendedLStarMeters = 0.90,
                PumpMassMultiplier = 1.22,
                ExoticMassMultiplier = 1.03,
                ExoticCostMultiplier = 1.38,
                CoolingLimitFactor = 1.25, // LH2 olağanüstü yüksek ısı kapasitesiyle (Cp) mükemmel soğutucudur
                DefaultUnlockTechLevel = 3,
                SpecificUnlockTechNodes = new[] { "prototypeHydrolox", "earlyHydrolox", "improvedHydrolox" }
            });

            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.Methalox,
                Category = PropellantCategory.Cryogenic,
                ShortCardTitle = "Methalox",
                CardSubtitle = "CH4/LOX • Violet-Cyan",
                DisplayName = "Methalox (CH4 / LOX)",
                FuelResourceName = "LqdMethane",
                OxidizerResourceName = "LqdOxygen",
                FallbackFuelDensityTonPerLiter = 0.00042561,
                FallbackOxDensityTonPerLiter = 0.001141,
                StoichiometricOFRatio = 3.99,
                NominalOFRatio = 3.45,
                MinOFRatio = 2.70,
                MaxOFRatio = 3.95,
                BaseChamberTempK = 3560.0,
                EffectiveMolarMass = 19.40,
                SpecificGasConstantR = UniversalGasConstant / 19.40,
                Gamma = 1.205,
                CStarEfficiency = 0.978,
                IsHypergolic = false,
                IsCryogenic = true,
                RecommendedLStarMeters = 1.05,
                PumpMassMultiplier = 1.07,
                ExoticMassMultiplier = 1.00,
                ExoticCostMultiplier = 1.15,
                CoolingLimitFactor = 1.15, // Koklaşmasız temiz rejeneratif soğutma
                DefaultUnlockTechLevel = 6,
                SpecificUnlockTechNodes = new[] { "orbitalRocketry1981", "stagedCombustion1981", "orbitalRocketry1998" }
            });

            // =========================================================================
            // GRUP 4: EGZOTİK FLOR & BOR (PENTABORANE) PROTOTİPLERİ
            // =========================================================================
            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.FLOX70CH4,
                Category = PropellantCategory.ExoticFluorineAndBorane,
                ShortCardTitle = "FLOX70 / CH4",
                CardSubtitle = "70% F2/LOX • Cyan-Violet",
                DisplayName = "Fluorine-Methalox (FLOX70 / CH4)",
                FuelResourceName = "LqdMethane",
                OxidizerResourceName = "FLOX70",
                FallbackFuelDensityTonPerLiter = 0.00042561,
                FallbackOxDensityTonPerLiter = 0.0013993,
                StoichiometricOFRatio = 4.65,
                NominalOFRatio = 4.20,
                MinOFRatio = 3.30,
                MaxOFRatio = 4.90,
                BaseChamberTempK = 4120.0,
                EffectiveMolarMass = 19.10,
                SpecificGasConstantR = UniversalGasConstant / 19.10,
                Gamma = 1.200,
                CStarEfficiency = 0.975,
                IsHypergolic = true, // %70 sıvı flor hidrokarbonlarla kendiliğinden tutuşur!
                IsCryogenic = true,
                IsExoticToxic = true,
                RecommendedLStarMeters = 1.02,
                PumpMassMultiplier = 1.09,
                ExoticMassMultiplier = 1.08, // Monel/Nikel flor pasivasyon kaplaması
                ExoticCostMultiplier = 1.68,
                CoolingLimitFactor = 0.80,   // Yüksek yanma sıcaklığı (4120 K) termal süre tavanını kısar
                DefaultUnlockTechLevel = 5,
                SpecificUnlockTechNodes = new[] { "orbitalRocketry1972", "hydrolox1972", "stagedCombustion1972" }
            });

            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.FluorineHydrolox,
                Category = PropellantCategory.ExoticFluorineAndBorane,
                ShortCardTitle = "F2 / H2",
                CardSubtitle = "LqdFluorine/LH2 • ~475s",
                DisplayName = "Hydrofluorine (LqdFluorine / LH2)",
                FuelResourceName = "LqdHydrogen",
                OxidizerResourceName = "LqdFluorine",
                FallbackFuelDensityTonPerLiter = 0.00007085,
                FallbackOxDensityTonPerLiter = 0.001505,
                StoichiometricOFRatio = 18.85,
                NominalOFRatio = 12.00,
                MinOFRatio = 7.50,
                MaxOFRatio = 15.50,
                BaseChamberTempK = 4480.0,
                EffectiveMolarMass = 11.80,
                SpecificGasConstantR = UniversalGasConstant / 11.80,
                Gamma = 1.190,
                CStarEfficiency = 0.982,
                IsHypergolic = true, // Saf F2 + LH2 kriyojenik hipergoliktir!
                IsCryogenic = true,
                IsExoticToxic = true,
                RecommendedLStarMeters = 0.92,
                PumpMassMultiplier = 1.24,
                ExoticMassMultiplier = 1.12, // HF korozyonuna dayanıklı saf nikel alaşım
                ExoticCostMultiplier = 2.05,
                CoolingLimitFactor = 0.74,   // 4480 K aşırı boğaz ısı akısı!
                DefaultUnlockTechLevel = 5,
                SpecificUnlockTechNodes = new[] { "hydrolox1972", "hydrolox1976", "materialsScienceSpaceStation" }
            });

            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.OF2RP1,
                Category = PropellantCategory.ExoticFluorineAndBorane,
                ShortCardTitle = "OF2 / RP-1",
                CardSubtitle = "Oxygen Difluoride • Dense",
                DisplayName = "Oxygen Difluoride (OF2 / RP-1)",
                FuelResourceName = "Kerosene",
                OxidizerResourceName = "OF2",
                FallbackFuelDensityTonPerLiter = 0.000807,
                FallbackOxDensityTonPerLiter = 0.001900,
                StoichiometricOFRatio = 4.15,
                NominalOFRatio = 3.75,
                MinOFRatio = 2.90,
                MaxOFRatio = 4.30,
                BaseChamberTempK = 4240.0,
                EffectiveMolarMass = 20.60,
                SpecificGasConstantR = UniversalGasConstant / 20.60,
                Gamma = 1.204,
                CStarEfficiency = 0.972,
                IsHypergolic = true,
                IsCryogenic = true,
                IsExoticToxic = true,
                RecommendedLStarMeters = 1.08,
                PumpMassMultiplier = 1.04,
                ExoticMassMultiplier = 1.10,
                ExoticCostMultiplier = 1.85,
                CoolingLimitFactor = 0.78,
                DefaultUnlockTechLevel = 5,
                SpecificUnlockTechNodes = new[] { "orbitalRocketry1972", "stagedCombustion1972", "materialsScienceSpaceStation" }
            });

            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.PentaboraneLOX,
                Category = PropellantCategory.ExoticFluorineAndBorane,
                ShortCardTitle = "B5H9 / LOX",
                CardSubtitle = "Pentaborane • Emerald Flame",
                DisplayName = "Pentaborane-LOX (B5H9 / LOX)",
                FuelResourceName = "Pentaborane",
                OxidizerResourceName = "LqdOxygen",
                FallbackFuelDensityTonPerLiter = 0.000618,
                FallbackOxDensityTonPerLiter = 0.001141,
                StoichiometricOFRatio = 2.78,
                NominalOFRatio = 2.15,
                MinOFRatio = 1.60,
                MaxOFRatio = 2.65,
                BaseChamberTempK = 4180.0,
                EffectiveMolarMass = 21.20,
                SpecificGasConstantR = UniversalGasConstant / 21.20,
                Gamma = 1.198,
                CStarEfficiency = 0.958, // B2O3 iki fazlı yoğuşma kaybı
                IsHypergolic = true, // Pentaboran oksijenle kendiliğinden tutuşur
                IsExoticToxic = true,
                RecommendedLStarMeters = 1.22,
                PumpMassMultiplier = 1.05,
                ExoticMassMultiplier = 1.07,
                ExoticCostMultiplier = 1.60,
                CoolingLimitFactor = 0.80,
                DefaultUnlockTechLevel = 3,
                SpecificUnlockTechNodes = new[] { "orbitalRocketry1962", "firstStagedCombustion", "stagedCombustion1964" }
            });

            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.PentaboraneNTO,
                Category = PropellantCategory.ExoticFluorineAndBorane,
                ShortCardTitle = "B5H9 / NTO",
                CardSubtitle = "RD-270M • Toxic Green",
                DisplayName = "Pentaborane-NTO (B5H9 / N2O4)",
                FuelResourceName = "Pentaborane",
                OxidizerResourceName = "NTO",
                FallbackFuelDensityTonPerLiter = 0.000618,
                FallbackOxDensityTonPerLiter = 0.001433,
                StoichiometricOFRatio = 3.49,
                NominalOFRatio = 3.05,
                MinOFRatio = 2.40,
                MaxOFRatio = 3.50,
                BaseChamberTempK = 3960.0,
                EffectiveMolarMass = 23.10,
                SpecificGasConstantR = UniversalGasConstant / 23.10,
                Gamma = 1.206,
                CStarEfficiency = 0.960,
                IsHypergolic = true,
                IsExoticToxic = true,
                RecommendedLStarMeters = 1.18,
                PumpMassMultiplier = 1.04,
                ExoticMassMultiplier = 1.08,
                ExoticCostMultiplier = 1.65,
                CoolingLimitFactor = 0.82,
                DefaultUnlockTechLevel = 4,
                SpecificUnlockTechNodes = new[] { "stagedCombustion1966", "stagedCombustion1967", "orbitalRocketry1966" }
            });

            // =========================================================================
            // GRUP 5: MONOPROPELLANT AYRIŞMA & METALİZE TRIPROPELLANT SLURRY
            // =========================================================================
            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.HTPMonoprop,
                Category = PropellantCategory.MonopropAndSlurry,
                ShortCardTitle = "HTP (H2O2)",
                CardSubtitle = "Catalytic Steam • Monoprop",
                DisplayName = "High-Test Peroxide (HTP Monoprop)",
                FuelResourceName = "HTP",
                OxidizerResourceName = "",
                FallbackFuelDensityTonPerLiter = 0.001431,
                StoichiometricOFRatio = 1.00,
                NominalOFRatio = 1.00,
                MinOFRatio = 1.00,
                MaxOFRatio = 1.00,
                BaseChamberTempK = 1220.0,
                EffectiveMolarMass = 22.40,
                SpecificGasConstantR = UniversalGasConstant / 22.40,
                Gamma = 1.265,
                CStarEfficiency = 0.965,
                IsHypergolic = true,
                IsMonopropellant = true,
                RecommendedLStarMeters = 0.75,
                PumpMassMultiplier = 0.85,
                ExoticMassMultiplier = 0.92, // Gümüş katalizör yataklı hafif soğuk oda
                ExoticCostMultiplier = 0.78,
                CoolingLimitFactor = 1.40,   // Düşük ayrışma sıcaklığı (1220 K) çok uzun yanmaya izin verir
                DefaultUnlockTechLevel = 0,
                SpecificUnlockTechNodes = new[] { "start", "rocketryTesting", "earlyFlightControl" }
            });

            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.HydrazineMonoprop,
                Category = PropellantCategory.MonopropAndSlurry,
                ShortCardTitle = "Hydrazine N2H4",
                CardSubtitle = "Shell-405 Iridium • Monoprop",
                DisplayName = "Anhydrous Hydrazine (N2H4 Monoprop)",
                FuelResourceName = "Hydrazine",
                OxidizerResourceName = "",
                FallbackFuelDensityTonPerLiter = 0.001004,
                StoichiometricOFRatio = 1.00,
                NominalOFRatio = 1.00,
                MinOFRatio = 1.00,
                MaxOFRatio = 1.00,
                BaseChamberTempK = 1380.0,
                EffectiveMolarMass = 14.80,
                SpecificGasConstantR = UniversalGasConstant / 14.80,
                Gamma = 1.275,
                CStarEfficiency = 0.970,
                IsHypergolic = true,
                IsMonopropellant = true,
                RecommendedLStarMeters = 0.75,
                PumpMassMultiplier = 0.88,
                ExoticMassMultiplier = 0.95,
                ExoticCostMultiplier = 1.12, // İridyum Shell-405 katalizör maliyeti
                CoolingLimitFactor = 1.35,
                DefaultUnlockTechLevel = 2,
                SpecificUnlockTechNodes = new[] { "orbitalRocketry1959", "improvedFlightControl", "earlyDocking" }
            });

            Register(dict, new PropellantDefinition
            {
                MixtureType = PropellantMixtureType.AluminizedSlurry,
                Category = PropellantCategory.MonopropAndSlurry,
                ShortCardTitle = "Al-LH2 / LOX",
                CardSubtitle = "Metallized Slurry • Triprop",
                DisplayName = "Aluminized Slurry (LH2 + Al / LOX)",
                FuelResourceName = "LqdHydrogen",
                OxidizerResourceName = "LqdOxygen",
                AdditiveResourceName = "Aluminium",
                AdditiveMassFractionInFuel = 0.38, // Yakıt bulamacının kütlece %38'i mikronize Alüminyum, %62'si jelleşmiş LH2
                FallbackFuelDensityTonPerLiter = 0.00007085,
                FallbackOxDensityTonPerLiter = 0.001141,
                FallbackAdditiveDensityTonPerLiter = 0.002770,
                StoichiometricOFRatio = 4.80,
                NominalOFRatio = 2.35,
                MinOFRatio = 1.60,
                MaxOFRatio = 3.40,
                BaseChamberTempK = 4350.0,
                EffectiveMolarMass = 13.45,
                SpecificGasConstantR = UniversalGasConstant / 13.45,
                Gamma = 1.185,
                CStarEfficiency = 0.954, // Al2O3 partikül hız/termal gecikme (two-phase lag) verimi
                IsHypergolic = false,
                IsCryogenic = true,
                IsTripropellant = true,
                IsExoticToxic = true,
                RecommendedLStarMeters = 1.30, // Alüminyum partikül tam yanması için uzun ikamet süresi gerekir
                PumpMassMultiplier = 1.26,     // Slurry jeli + kriyojenik pompalama
                ExoticMassMultiplier = 1.14,   // Seramik/Tungsten boğaz erozyon zırhı
                ExoticCostMultiplier = 1.90,
                CoolingLimitFactor = 0.72,     // Al2O3 cüruf aşınması maksimum yanma süresini sınırlar
                DefaultUnlockTechLevel = 6,
                SpecificUnlockTechNodes = new[] { "hydrolox1986", "hydrolox1998", "hydroloxNF", "materialsScienceNF" }
            });

            return dict;
        }

        private static void Register(Dictionary<PropellantMixtureType, PropellantDefinition> dict, PropellantDefinition def)
        {
            dict[def.MixtureType] = def;
        }

        public static PropellantDefinition Get(PropellantMixtureType type)
        {
            PropellantDefinition def;
            if (Definitions.TryGetValue(type, out def))
                return def;
            return Definitions[PropellantMixtureType.Kerolox];
        }

        public static List<PropellantDefinition> GetByCategory(PropellantCategory category)
        {
            var list = new List<PropellantDefinition>(6);
            for (int i = 0; i < OrderedMixtures.Length; i++)
            {
                PropellantDefinition def = Definitions[OrderedMixtures[i]];
                if (def.Category == category)
                    list.Add(def);
            }
            return list;
        }

        public static PropellantMixtureType ParseMixture(string name)
        {
            if (string.IsNullOrEmpty(name))
                return PropellantMixtureType.Kerolox;

            PropellantMixtureType parsed;
            if (Enum.TryParse(name, true, out parsed))
                return parsed;

            // Geriye dönük/esnek takma adlar
            if (string.Equals(name, "Aerozine50NTO", StringComparison.OrdinalIgnoreCase))
                return PropellantMixtureType.Hypergolic;
            if (string.Equals(name, "Alcolox", StringComparison.OrdinalIgnoreCase))
                return PropellantMixtureType.Ethanol75LOX;
            if (string.Equals(name, "Hydrofluorine", StringComparison.OrdinalIgnoreCase))
                return PropellantMixtureType.FluorineHydrolox;

            return PropellantMixtureType.Kerolox;
        }

        /// <summary>
        /// KSP PartResourceLibrary içinde yakıt kaynağının tanımlı olup olmadığını denetler;
        /// örneğin saf CRP kurulumunda RG-1 yoksa otomatik olarak Kerosene yedeğine düşer.
        /// </summary>
        public static string ResolveActiveFuelResourceName(PropellantDefinition def)
        {
            if (def == null)
                return "Kerosene";

            if (PartResourceLibrary.Instance != null && !string.IsNullOrEmpty(def.FallbackFuelResourceName))
            {
                if (PartResourceLibrary.Instance.GetDefinition(def.FuelResourceName) == null &&
                    PartResourceLibrary.Instance.GetDefinition(def.FallbackFuelResourceName) != null)
                {
                    return def.FallbackFuelResourceName;
                }
            }

            return def.FuelResourceName;
        }

        /// <summary>
        /// Monopropellant (1 bileşen), Bipropellant (2 bileşen) ve Tripropellant Slurry (3 bileşen)
        /// için kütle karışım oranını (O/F) KSP / RealFuels'ın beklediği normalize edilmiş
        /// hacimsel (Litre) oranlara (toplam = 1.0) dönüştürür.
        /// Stock KSP modunda (RealFuels/RO yüklü değilse) standart Stock tanklarla %100 uyumlu
        /// çalışması için LiquidFuel + Oxidizer (0.45 / 0.55) veya MonoPropellant (1.0) döndürür.
        /// </summary>
        public static void ComputeNormalizedPropellantRatios(
            PropellantDefinition def,
            double massOFRatio,
            List<PropellantResourceRatio> outRatios)
        {
            if (outRatios == null)
                return;

            outRatios.Clear();

            // STOCK KSP MODU: Standart Stock yakıt tanklarıyla (LiquidFuel+Oxidizer, MonoPropellant veya saf LiquidFuel) doğrudan çalış!
            if (!ROProceduralEngine.Managers.RP1TechManager.IsRssRoMode)
            {
                if (def != null && (def.IsMonopropellant || def.MixtureType == PropellantMixtureType.HydrazineMonoprop))
                {
                    outRatios.Add(new PropellantResourceRatio
                    {
                        ResourceName = "MonoPropellant",
                        VolumeRatio = 1.0f,
                        DrawGauge = true
                    });
                }
                else if (def != null && def.MixtureType == PropellantMixtureType.Ethanol75LOX)
                {
                    outRatios.Add(new PropellantResourceRatio
                    {
                        ResourceName = "LiquidFuel",
                        VolumeRatio = 1.0f,
                        DrawGauge = true
                    });
                }
                else
                {
                    // Stock KSP standart LiquidFuel : Oxidizer hacim oranı = 0.9 : 1.1 (Normalize: 0.45 : 0.55)
                    outRatios.Add(new PropellantResourceRatio
                    {
                        ResourceName = "LiquidFuel",
                        VolumeRatio = 0.45f,
                        DrawGauge = true
                    });
                    outRatios.Add(new PropellantResourceRatio
                    {
                        ResourceName = "Oxidizer",
                        VolumeRatio = 0.55f,
                        DrawGauge = false
                    });
                }
                return;
            }

            string resolvedFuel = ResolveActiveFuelResourceName(def);

            // 1. Monopropellant (HTP veya Anhydrous Hydrazine): Tek kaynak, hacim oranı = 1.0
            if (def.IsMonopropellant || string.IsNullOrEmpty(def.OxidizerResourceName))
            {
                outRatios.Add(new PropellantResourceRatio
                {
                    ResourceName = resolvedFuel,
                    VolumeRatio = 1.0f,
                    DrawGauge = true
                });
                return;
            }

            double rhoFuel = LookupDensity(resolvedFuel, def.FallbackFuelDensityTonPerLiter);
            double rhoOx = LookupDensity(def.OxidizerResourceName, def.FallbackOxDensityTonPerLiter);

            // 2. Tripropellant / Metalize Slurry (örn. (1 - f_add) kg LH2 + f_add kg Aluminium + O/F kg LOX)
            if (def.IsTripropellant && !string.IsNullOrEmpty(def.AdditiveResourceName) && def.AdditiveMassFractionInFuel > 0.001)
            {
                bool additiveExists = PartResourceLibrary.Instance == null ||
                                      PartResourceLibrary.Instance.GetDefinition(def.AdditiveResourceName) != null;

                if (additiveExists)
                {
                    double fAdd = Math.Min(0.85, Math.Max(0.01, def.AdditiveMassFractionInFuel));
                    double rhoAdd = LookupDensity(def.AdditiveResourceName, def.FallbackAdditiveDensityTonPerLiter);

                    double vCarrierFuel = (1.0 - fAdd) / rhoFuel;
                    double vAdditive = fAdd / rhoAdd;
                    double vOx = Math.Max(0.05, massOFRatio) / rhoOx;
                    double vTot = vCarrierFuel + vAdditive + vOx;

                    outRatios.Add(new PropellantResourceRatio
                    {
                        ResourceName = resolvedFuel,
                        VolumeRatio = (float)(vCarrierFuel / vTot),
                        DrawGauge = true
                    });
                    outRatios.Add(new PropellantResourceRatio
                    {
                        ResourceName = def.AdditiveResourceName,
                        VolumeRatio = (float)(vAdditive / vTot),
                        DrawGauge = true
                    });
                    outRatios.Add(new PropellantResourceRatio
                    {
                        ResourceName = def.OxidizerResourceName,
                        VolumeRatio = (float)(vOx / vTot),
                        DrawGauge = false
                    });
                    return;
                }
            }

            // 3. Standart Bipropellant (1 kg Yakıt + massOFRatio kg Oksitleyici)
            double vFuelBi = 1.0 / rhoFuel;
            double vOxBi = Math.Max(0.05, massOFRatio) / rhoOx;
            double vTotalBi = vFuelBi + vOxBi;

            outRatios.Add(new PropellantResourceRatio
            {
                ResourceName = resolvedFuel,
                VolumeRatio = (float)(vFuelBi / vTotalBi),
                DrawGauge = true
            });
            outRatios.Add(new PropellantResourceRatio
            {
                ResourceName = def.OxidizerResourceName,
                VolumeRatio = (float)(vOxBi / vTotalBi),
                DrawGauge = false
            });
        }

        private static double LookupDensity(string resourceName, double fallbackTonPerLiter)
        {
            if (!string.IsNullOrEmpty(resourceName) && PartResourceLibrary.Instance != null)
            {
                PartResourceDefinition res = PartResourceLibrary.Instance.GetDefinition(resourceName);
                if (res != null && res.density > 1e-9f)
                    return res.density;
            }
            return fallbackTonPerLiter > 1e-9 ? fallbackTonPerLiter : 0.001;
        }

        /// <summary>
        /// ROpE_TechAndRules.cfg içindeki PROPELLANT_RULE düğümlerinden gelen modifiye edici
        /// teknoloji seviyelerini ve düğüm isimlerini uygular.
        /// </summary>
        public static void ApplyConfigOverrides(ConfigNode rootConfig)
        {
            if (rootConfig == null)
                return;

            ConfigNode[] propNodes = rootConfig.GetNodes("PROPELLANT_RULE");
            if (propNodes == null)
                return;

            for (int i = 0; i < propNodes.Length; i++)
            {
                ConfigNode n = propNodes[i];
                string mixName = n.GetValue("name");
                PropellantMixtureType mix;
                if (string.IsNullOrEmpty(mixName) || !Enum.TryParse(mixName, true, out mix))
                    continue;

                PropellantDefinition def = Get(mix);
                int tl;
                if (int.TryParse(n.GetValue("unlockTechLevel"), out tl))
                    def.DefaultUnlockTechLevel = Math.Max(0, Math.Min(8, tl));

                string nodesCsv = n.GetValue("unlockNodes");
                if (!string.IsNullOrEmpty(nodesCsv))
                {
                    string[] split = nodesCsv.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int s = 0; s < split.Length; s++)
                        split[s] = split[s].Trim();
                    def.SpecificUnlockTechNodes = split;
                }
            }
        }
    }
}
