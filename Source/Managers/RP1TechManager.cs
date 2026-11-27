using System;
using ROProceduralEngine.Data;
using ROProceduralEngine.Physics;
using UnityEngine;

namespace ROProceduralEngine.Managers
{
    /// <summary>
    /// Aktif Teknoloji Seviyesi (TL0..TL8), RP-1 R&D teknoloji düğümleri, güç çevrimi,
    /// nozül konturu ve yakıt kombinasyonu kesişiminden doğan anlık mühendislik kuralları zarfı.
    /// </summary>
    public struct TechRuleEnvelope
    {
        public int ActiveTechLevel;
        public string EraSummaryLabel;

        // 1. Ateşleme Limitleri (0 = Ground-Only Harici Rampa Ateşlemesi)
        public int MinAllowedIgnitions;
        public int MaxAllowedIgnitions;
        public int DefaultRecommendedIgnitions;

        // 2. Gaz Kolu (Throttle Floor) Kademesi (%10..%100)
        public float MinAllowedThrottlePct;
        public bool IsThrottleLockedAt100;

        // 3. Verim Eğrileri & TWR / Basınç Sınırları
        public double EtaCStarTechFactor;
        public double EtaNozzleTechFactor;
        public float MinChamberPressureMPa;
        public float MaxChamberPressureMPa;
        public float MaxExpansionRatio;
        public float MaxThroatDiameterM;
        public float MaxGimbalDeg;
        public double DryMassTechMultiplier;
        public double TurbopumpMassTechMultiplier;

        // 5. Soğutma Mimarisi & Sert Yanma Süresi (Rated Burn Time) Sınırları
        public CoolingArchitectureType CoolingType;
        public string CoolingShortLabel;
        public float MinAllowedBurnTimeSec;
        public float MaxAllowedBurnTimeSec;
        public float DefaultRecommendedBurnTimeSec;
    }

    /// <summary>
    /// RP-1 Teknoloji Ağacını (<see cref="ResearchAndDevelopment.GetTechnologyState"/>) ve
    /// genişletilebilir ROpE_TechAndRules.cfg dosyasını okuyarak ateşleme tavanını, gaz kolu tabanını,
    /// verimlilik eğrilerini (eta_c*, eta_F, Pc_max, TWR), egzotik yakıt kilitlerini ve
    /// soğutma yanma süresi (burn time) sert limitlerini yöneten kural motoru.
    /// </summary>
    public static class RP1TechManager
    {
        private static bool _configLoaded;
        private static bool _envChecked;
        private static bool _isRssRoDetected;
        private static bool? _modeOverride;

        // RP-1 Özel İniş / Derin Kısma ve Yeniden Kullanılabilirlik Teknoloji Düğümleri
        private static readonly string[] EarlyLandingNodes = { "earlyLanding" };
        private static readonly string[] LunarDeepThrottleNodes = { "lunarLanding", "improvedLandingEngines" };
        private static readonly string[] ReusabilityNodes = { "reusability", "advancedLanding", "colonization2051EDL" };

        /// <summary>
        /// Oyunun RSS / Realism Overhaul / RealFuels / RP-1 ortamında mı yoksa Stock KSP ortamında mı çalıştığını döndürür.
        /// Stock modda ateşleme sınırı (Ignitions), minimum gaz kolu kilidi (Min Throttle), yanma süresi (Rated Burn Time)
        /// ve ullage kısıtlamaları devre dışı bırakılır; motor Stock LiquidFuel/Oxidizer (veya MonoPropellant) yakar.
        /// </summary>
        public static bool IsRssRoMode
        {
            get
            {
                if (_modeOverride.HasValue)
                    return _modeOverride.Value;

                if (!_envChecked)
                    DetectEnvironment();

                return _isRssRoDetected;
            }
        }

        /// <summary>
        /// Test veya .cfg (forceMode = RO | Stock | Auto) üzerinden çalışma modunu geçersiz kılmak için kullanılır.
        /// </summary>
        public static void SetModeOverride(bool? forceRssRoMode)
        {
            _modeOverride = forceRssRoMode;
        }

        private static void DetectEnvironment()
        {
            if (AssemblyLoader.loadedAssemblies == null)
                return;

            _envChecked = true;
            _isRssRoDetected = false;

            try
            {
                for (int i = 0; i < AssemblyLoader.loadedAssemblies.Count; i++)
                {
                    var loaded = AssemblyLoader.loadedAssemblies[i];
                    if (loaded == null || loaded.assembly == null)
                        continue;

                    string asmName = loaded.assembly.GetName().Name;
                    if (string.Equals(asmName, "RealFuels", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(asmName, "RealismOverhaul", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(asmName, "RP0", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(asmName, "TestLite", StringComparison.OrdinalIgnoreCase))
                    {
                        _isRssRoDetected = true;
                        break;
                    }
                }

                if (!_isRssRoDetected && GameDatabase.Instance != null && GameDatabase.Instance.IsReady())
                {
                    ConfigNode[] rfNodes = GameDatabase.Instance.GetConfigNodes("RFSETTINGS");
                    if (rfNodes != null && rfNodes.Length > 0)
                        _isRssRoDetected = true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ROProceduralEngine] Environment detection warning: " + ex.Message);
            }
        }

        /// <summary>
        /// GameDatabase hazır olduğunda ROpE_TechAndRules.cfg içindeki ROPROCEDURAL_TECH_CONFIG
        /// düğümlerini bir kez yükleyip tüm veritabanlarına uygular.
        /// </summary>
        public static void EnsureConfigLoaded()
        {
            if (_configLoaded)
                return;

            if (GameDatabase.Instance == null || !GameDatabase.Instance.IsReady())
                return;

            _configLoaded = true;
            DetectEnvironment();

            try
            {
                ConfigNode[] nodes = GameDatabase.Instance.GetConfigNodes("ROPROCEDURAL_TECH_CONFIG");
                if (nodes == null || nodes.Length == 0)
                    return;

                for (int i = 0; i < nodes.Length; i++)
                {
                    ConfigNode cfg = nodes[i];
                    string forceMode = cfg.GetValue("forceMode");
                    if (!string.IsNullOrEmpty(forceMode))
                    {
                        if (string.Equals(forceMode, "RO", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(forceMode, "RSSRO", StringComparison.OrdinalIgnoreCase))
                            _modeOverride = true;
                        else if (string.Equals(forceMode, "Stock", StringComparison.OrdinalIgnoreCase))
                            _modeOverride = false;
                    }

                    TechLevelDatabase.ApplyConfigOverrides(cfg);
                    EnginePropellantDatabase.ApplyConfigOverrides(cfg);
                    EngineEconomics.ApplyConfigOverrides(cfg);
                }

                Debug.Log(string.Format("[ROProceduralEngine] RP1TechManager loaded rules (Mode: {0}).",
                    IsRssRoMode ? "RSS/RO/RP-1" : "Stock KSP"));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ROProceduralEngine] RP1TechManager config parse warning: " + ex.Message);
            }
        }

        public static bool IsCareerOrScienceMode()
        {
            if (HighLogic.CurrentGame == null)
                return false;

            Game.Modes mode = HighLogic.CurrentGame.Mode;
            return (mode == Game.Modes.CAREER || mode == Game.Modes.SCIENCE_SANDBOX)
                   && ResearchAndDevelopment.Instance != null;
        }

        /// <summary>
        /// KSP / RP-1 R&D ağacında tek bir teknoloji düğümünün açık olup olmadığını denetler.
        /// </summary>
        public static bool IsTechNodeUnlocked(string techNodeId)
        {
            if (string.IsNullOrEmpty(techNodeId))
                return false;

            if (!IsCareerOrScienceMode())
                return true;

            return ResearchAndDevelopment.GetTechnologyState(techNodeId) == RDTech.State.Available;
        }

        public static bool HasAnyTechNodeUnlocked(string[] techNodeIds)
        {
            if (techNodeIds == null || techNodeIds.Length == 0)
                return false;

            if (!IsCareerOrScienceMode())
                return true;

            for (int i = 0; i < techNodeIds.Length; i++)
            {
                if (!string.IsNullOrEmpty(techNodeIds[i]) &&
                    ResearchAndDevelopment.GetTechnologyState(techNodeIds[i]) == RDTech.State.Available)
                {
                    return true;
                }
            }
            return false;
        }

        public static int DetectMaxUnlockedTechLevel(out bool isCareerRestricted)
        {
            EnsureConfigLoaded();
            return TechLevelDatabase.DetectMaxUnlockedTechLevel(out isCareerRestricted);
        }

        /// <summary>
        /// Bir yakıt kombinasyonunun seçili teknoloji seviyesinde ve aktif oyun modunda (Stock vs RSS/RO) açık olup olmadığını denetler.
        /// Stock KSP modunda yalnızca Stock yakıt seçenekleri (LiquidFuel+Oxidizer, MonoPropellant, LiquidFuel) açıktır;
        /// diğer tüm gerçek dünya / egzotik RealFuels yakıtları yalnızca RSS/RO paketinde seçilebilir.
        /// </summary>
        public static bool IsPropellantUnlocked(PropellantMixtureType mix, int activeTechLevel)
        {
            EnsureConfigLoaded();

            if (!IsRssRoMode)
            {
                return mix == PropellantMixtureType.Kerolox ||
                       mix == PropellantMixtureType.HydrazineMonoprop ||
                       mix == PropellantMixtureType.Ethanol75LOX;
            }

            PropellantDefinition prop = EnginePropellantDatabase.Get(mix);

            if (activeTechLevel < prop.DefaultUnlockTechLevel)
            {
                // Kariyer modunda oyuncu yakıtın özel RP-1 dalını (örn. prototypeHydrolox) erken açtıysa ve aktif TL yakınsa izin ver
                if (IsCareerOrScienceMode() &&
                    activeTechLevel >= Math.Max(0, prop.DefaultUnlockTechLevel - 1) &&
                    prop.SpecificUnlockTechNodes != null &&
                    prop.SpecificUnlockTechNodes.Length > 0 &&
                    HasAnyTechNodeUnlocked(prop.SpecificUnlockTechNodes))
                {
                    return true;
                }
                return false;
            }

            return true;
        }

        /// <summary>
        /// Aktif teknoloji seviyesi, R&D düğümleri, nozül, güç çevrimi ve yakıt tipine göre
        /// tüm ateşleme, gaz kolu (throttle floor), verim, basınç ve yanma süresi sert sınırlarını hesaplar.
        /// </summary>
        public static TechRuleEnvelope EvaluateRules(
            int techLevel,
            NozzleType nozzle,
            EngineCycleType cycle,
            PropellantMixtureType mix,
            float currentChamberPressureMPa = 7.0f)
        {
            EnsureConfigLoaded();

            int tl = Mathf.Clamp(techLevel, TechLevelDatabase.MinTechLevel, TechLevelDatabase.MaxTechLevel);
            TechEraDefinition era = TechLevelDatabase.Get(tl);
            PropellantDefinition prop = EnginePropellantDatabase.Get(mix);

            float pcMin, pcMax;
            TechLevelDatabase.GetEffectivePressureBounds(cycle, tl, out pcMin, out pcMax);
            float clampedPc = Mathf.Clamp(currentChamberPressureMPa, pcMin, pcMax);

            // STOCK KSP MODU: Ateşleme sayısı, gaz kolu tabanı ve yanma süresi kısıtlamaları kapalıdır!
            if (!IsRssRoMode)
            {
                return new TechRuleEnvelope
                {
                    ActiveTechLevel = tl,
                    EraSummaryLabel = string.Format("TL{0}: {1} (Stock Mode)", era.Level, era.EraTitle),

                    MinAllowedIgnitions = -1,
                    MaxAllowedIgnitions = -1,
                    DefaultRecommendedIgnitions = -1,

                    MinAllowedThrottlePct = 0.0f,
                    IsThrottleLockedAt100 = false,

                    EtaCStarTechFactor = era.CombustionEfficiencyFactor,
                    EtaNozzleTechFactor = era.NozzleEfficiencyFactor,
                    MinChamberPressureMPa = pcMin,
                    MaxChamberPressureMPa = pcMax,
                    MaxExpansionRatio = era.MaxExpansionRatio,
                    MaxThroatDiameterM = era.MaxThroatDiameterM,
                    MaxGimbalDeg = era.MaxGimbalDeg,
                    DryMassTechMultiplier = era.DryMassMultiplier,
                    TurbopumpMassTechMultiplier = era.TurbopumpMassMultiplier,

                    CoolingType = CoolingArchitectureType.MilledChannelRegenerative,
                    CoolingShortLabel = "Stock Unlimited",
                    MinAllowedBurnTimeSec = 0.0f,
                    MaxAllowedBurnTimeSec = 99999.0f,
                    DefaultRecommendedBurnTimeSec = 0.0f
                };
            }

            // Kariyer modunda RP-1 iniş ve yeniden kullanılabilirlik düğümlerini kontrol et (Sandbox'ta TL eşiğiyle simüle edilir)
            bool careerMode = IsCareerOrScienceMode();
            bool hasEarlyLanding = careerMode ? HasAnyTechNodeUnlocked(EarlyLandingNodes) : (tl >= 3);
            bool hasLunarDeepThrottle = careerMode ? HasAnyTechNodeUnlocked(LunarDeepThrottleNodes) : (tl >= 4);
            bool hasReusability = careerMode ? HasAnyTechNodeUnlocked(ReusabilityNodes) : (tl >= 7);

            // -------------------------------------------------------------------------
            // 1. ATEŞLEME (IGNITION) TAVANI HESABI (0 = Ground-Only Harici Rampa Ateşlemesi)
            // -------------------------------------------------------------------------
            int maxIgnitions = ComputeMaxAllowedIgnitions(tl, era, cycle, prop, hasReusability);
            int defaultIgnitions = maxIgnitions == 0
                ? 0
                : (cycle == EngineCycleType.Expander || (cycle == EngineCycleType.PressureFed && tl >= 2))
                    ? Mathf.Min(maxIgnitions, 3)
                    : 1;

            // -------------------------------------------------------------------------
            // 2. GAZ KOLU (THROTTLE FLOOR) KADEMESİ HESABI (%10 .. %100)
            // -------------------------------------------------------------------------
            float minThrottlePct = ComputeMinThrottleFloorPct(
                tl, era, cycle, prop, hasEarlyLanding, hasLunarDeepThrottle, hasReusability);

            // -------------------------------------------------------------------------
            // 5. SOĞUTMA MİMARİSİ VE SERT YANMA SÜRESİ (HARD BURN TIME LIMIT) HESABI
            // -------------------------------------------------------------------------
            CoolingArchitectureType coolingType;
            string coolingLabel;
            float maxBurnSec = ComputeHardBurnTimeLimitSec(
                tl, era, nozzle, cycle, prop, clampedPc, out coolingType, out coolingLabel);

            float minBurnSec = Mathf.Min(15.0f, maxBurnSec * 0.25f);
            // Önerilen güvenli tasarım yanma süresi: sert tavanın ~%55'i (asimptotik ceza bölgesinin hemen altı)
            float recommendedBurnSec = Mathf.Clamp(Mathf.Round(maxBurnSec * 0.55f / 5f) * 5f, minBurnSec, maxBurnSec);

            return new TechRuleEnvelope
            {
                ActiveTechLevel = tl,
                EraSummaryLabel = string.Format("TL{0}: {1} ({2})", era.Level, era.EraTitle, era.YearsRange),

                MinAllowedIgnitions = 0,
                MaxAllowedIgnitions = maxIgnitions,
                DefaultRecommendedIgnitions = defaultIgnitions,

                MinAllowedThrottlePct = minThrottlePct,
                IsThrottleLockedAt100 = (minThrottlePct >= 99.5f),

                EtaCStarTechFactor = era.CombustionEfficiencyFactor,
                EtaNozzleTechFactor = era.NozzleEfficiencyFactor,
                MinChamberPressureMPa = pcMin,
                MaxChamberPressureMPa = pcMax,
                MaxExpansionRatio = era.MaxExpansionRatio,
                MaxThroatDiameterM = era.MaxThroatDiameterM,
                MaxGimbalDeg = era.MaxGimbalDeg,
                DryMassTechMultiplier = era.DryMassMultiplier,
                TurbopumpMassTechMultiplier = era.TurbopumpMassMultiplier,

                CoolingType = coolingType,
                CoolingShortLabel = coolingLabel,
                MinAllowedBurnTimeSec = minBurnSec,
                MaxAllowedBurnTimeSec = maxBurnSec,
                DefaultRecommendedBurnTimeSec = recommendedBurnSec
            };
        }

        private static int ComputeMaxAllowedIgnitions(
            int tl,
            TechEraDefinition era,
            EngineCycleType cycle,
            PropellantDefinition prop,
            bool hasReusability)
        {
            bool selfIgniting = prop.IsHypergolic || prop.IsMonopropellant;

            // TL0 (1945-1951): Pompalı motorlar yalnızca harici yer/rampa ateşlemesi (0 relight)!
            // Basınç beslemeli / monopropellant basit valfli roketler tek (1x) ateşleme yapabilir.
            if (tl == 0)
            {
                return (cycle == EngineCycleType.PressureFed || selfIgniting)
                    ? Mathf.Max(1, era.BaseMaxIgnitions)
                    : era.BaseMaxIgnitions; // Varsayılan 0 (Ground-Only!)
            }

            // TL1 (1952-1955): Tek dahili ateşleme (1x), basınç beslemeli hipergolik/monoprop için 2x
            if (tl == 1)
            {
                if (cycle == EngineCycleType.PressureFed && selfIgniting)
                    return Mathf.Max(2, era.BaseMaxIgnitions + 1);
                return Mathf.Max(1, era.BaseMaxIgnitions);
            }

            int baseCap = era.BaseMaxIgnitions;
            int reuseBonus = hasReusability ? 4 : 0;

            switch (cycle)
            {
                case EngineCycleType.PressureFed:
                    if (selfIgniting)
                    {
                        // Hipergolik/Monoprop yörünge manevra motorları (AJ10 / SPS / OMS): yüksek yeniden ateşleme tavanı
                        return Mathf.Clamp(baseCap * 3 + 4, 3, 50);
                    }
                    return Mathf.Clamp(baseCap + 2, 1, 16);

                case EngineCycleType.Expander:
                    // RL10 sınıfı üst kademe kıvılcım ateşlemeli kriyojenik çevrim
                    return Mathf.Clamp(baseCap + 3 + reuseBonus, 2, 30);

                case EngineCycleType.StagedCombustion:
                    return Mathf.Clamp(Mathf.Max(1, baseCap - 1) + (selfIgniting ? 2 : 0) + reuseBonus, 1, 24);

                case EngineCycleType.GasGenerator:
                default:
                    return Mathf.Clamp(baseCap + (selfIgniting ? 2 : 0) + reuseBonus, 1, 24);
            }
        }

        private static float ComputeMinThrottleFloorPct(
            int tl,
            TechEraDefinition era,
            EngineCycleType cycle,
            PropellantDefinition prop,
            bool hasEarlyLanding,
            bool hasLunarDeepThrottle,
            bool hasReusability)
        {
            // TL0 ve TL1: Tüm motorlar %100 sabit itki (Bas-çalıştır, gaz kolu yok!)
            if (tl <= 1 || era.MinThrottleFloorPct >= 99.5f)
                return 100.0f;

            float eraFloor = era.MinThrottleFloorPct;

            // Çevrim mekanik kararlılık tabanı (Chugging / türbopompa kavitasyon sınırı)
            float cycleFloor;
            switch (cycle)
            {
                case EngineCycleType.PressureFed:
                    cycleFloor = hasLunarDeepThrottle ? 12.0f : (hasEarlyLanding ? 35.0f : 55.0f);
                    break;
                case EngineCycleType.Expander:
                    cycleFloor = hasLunarDeepThrottle ? 10.0f : 25.0f;
                    break;
                case EngineCycleType.StagedCombustion:
                    cycleFloor = hasReusability ? 18.0f : 35.0f;
                    break;
                case EngineCycleType.GasGenerator:
                default:
                    cycleFloor = hasReusability ? 20.0f : 38.0f;
                    break;
            }

            // Ay iniş motoru teknolojisi (LMDE - lunarLanding) açıldığında PressureFed/Expander derin kısma kilidi erken açılır
            if (hasLunarDeepThrottle && (cycle == EngineCycleType.PressureFed || cycle == EngineCycleType.Expander))
            {
                eraFloor = Mathf.Min(eraFloor, 15.0f);
            }

            float effectiveFloor = Mathf.Max(eraFloor, cycleFloor);
            return Mathf.Clamp((float)Math.Round(effectiveFloor), 10.0f, 100.0f);
        }

        private static float ComputeHardBurnTimeLimitSec(
            int tl,
            TechEraDefinition era,
            NozzleType nozzle,
            EngineCycleType cycle,
            PropellantDefinition prop,
            float pcMPa,
            out CoolingArchitectureType coolingType,
            out string coolingLabel)
        {
            double rawCeiling;

            // 1. Soğutma rejimi seçimi:
            // Basit Basınç Beslemeli (TL0-TL3 veya Monopropellant): Katı Radyatif / Ablatif (TL0-1 = max 60s)
            if (cycle == EngineCycleType.PressureFed && (tl <= 3 || prop.IsMonopropellant))
            {
                coolingType = CoolingArchitectureType.SolidRadiativeOrAblative;
                coolingLabel = "Solid Radiative / Ablative";
                rawCeiling = era.RadiativeHardBurnLimitSec;
            }
            else if (tl <= 3)
            {
                // Erken Dönem Lehimli Borulu Rejeneratif (TL0=95s, TL1=140s, TL2-TL3=180s)
                coolingType = CoolingArchitectureType.EarlyRegenerative;
                coolingLabel = "Early Tube Regenerative";
                rawCeiling = era.RegenerativeHardBurnLimitSec;
            }
            else
            {
                // Gelişmiş Frezelenmiş Bakır-Alaşım Kanallı Rejeneratif (TL4=380s -> TL6=680s -> TL8=1250s)
                coolingType = CoolingArchitectureType.MilledChannelRegenerative;
                coolingLabel = "Adv. Milled Regenerative";
                rawCeiling = era.RegenerativeHardBurnLimitSec;
            }

            // 2. Yakıt ısı akısı / soğutucu kapasitesi çarpanı (LH2 yüksek, Flor/Pentaboran/Al-Slurry erozyonlu düşük)
            rawCeiling *= prop.CoolingLimitFactor;

            // 3. Aerospike merkez tıkaç ucu yüksek ısı akısı çarpanı
            if (nozzle == NozzleType.Aerospike)
                rawCeiling *= 0.82;

            // 4. Çok yüksek yanma odası basıncında (Pc > 14 MPa) boğaz konvektif ısı transferi (Bartz denklemi ~ Pc^0.8) sınırı
            if (pcMPa > 14.0f)
            {
                rawCeiling *= Math.Pow(14.0 / pcMPa, 0.16);
            }

            // Erken dönem basit basınç beslemeli hidrokarbon/alkol/hipergolik için tam 60s sert sınırı koru
            if (coolingType == CoolingArchitectureType.SolidRadiativeOrAblative && tl <= 1 && !prop.IsMonopropellant)
            {
                rawCeiling = Math.Min(60.0, rawCeiling);
            }

            float rounded = (float)(Math.Round(rawCeiling / 5.0) * 5.0);
            return Mathf.Clamp(rounded, 25.0f, 2400.0f);
        }
    }
}
