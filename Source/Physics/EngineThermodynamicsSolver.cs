using System;
using ROProceduralEngine.Data;
using ROProceduralEngine.Managers;

namespace ROProceduralEngine.Physics
{
    /// <summary>
    /// 1-Boyutlu İzentropik Yarı-Ampirik Roket Gaz Dinamiği, Teknoloji Eğrisi Verimleri (eta_c*, eta_F),
    /// Summerfield Akış Ayrılması, RP-1 TWR Kuru Kütle, EngineEconomics Üstel Ateşleme / Asimptotik Yanma Süresi
    /// ve TestLite Overburn Güvenilirlik Çözücüsü.
    /// </summary>
    public static class EngineThermodynamicsSolver
    {
        public const double UniversalGasConstant = 8314.462618; // J / (kmol * K)
        public const double StandardGravityG0 = 9.80665;        // m / s^2
        public const double SeaLevelPressurePa = 101325.0;      // Pa (1 atm - Dünya/RSS)

        /// <summary>
        /// Verilen motor tasarım parametrelerinden, aktif Teknoloji Çağından (TL0..TL8) ve
        /// ateşleme / kısma / yanma süresi seçimlerinden tüm performans, boyut, kütle ve maliyet çıktılarını hesaplar.
        /// </summary>
        public static EnginePerformanceResult Solve(
            float throatDiameterM,
            float expansionRatio,
            NozzleType nozzleType,
            float bellLengthFraction,
            float characteristicLengthLStarM,
            float chamberPressureMPa,
            PropellantMixtureType mixtureType,
            float mixtureRatioOF,
            EngineCycleType cycleType,
            float gimbalRangeDeg,
            int techLevel = TechLevelDatabase.DefaultSandboxTechLevel,
            int requestedIgnitions = -1,
            float requestedMinThrottlePct = -1f,
            float requestedBurnTimeSec = -1f)
        {
            int clampedTL = (int)Clamp(techLevel, TechLevelDatabase.MinTechLevel, TechLevelDatabase.MaxTechLevel);
            TechEraDefinition era = TechLevelDatabase.Get(clampedTL);
            PropellantDefinition prop = EnginePropellantDatabase.Get(mixtureType);

            TechRuleEnvelope rules = RP1TechManager.EvaluateRules(
                clampedTL, nozzleType, cycleType, mixtureType, chamberPressureMPa);

            // Aktif teknoloji çağı mühendislik tavanlarını kesin olarak uygula
            double dt = Clamp(throatDiameterM, 0.03, rules.MaxThroatDiameterM);
            double eps = Clamp(expansionRatio, 2.0, rules.MaxExpansionRatio);
            double bellFrac = Clamp(bellLengthFraction, 0.60, 1.10);
            double lStar = Clamp(characteristicLengthLStarM, 0.45, 3.00);
            double pcMPa = Clamp(chamberPressureMPa, rules.MinChamberPressureMPa, rules.MaxChamberPressureMPa);
            double pcPa = pcMPa * 1e6;
            float clampedGimbal = (float)Clamp(gimbalRangeDeg, 0.0, rules.MaxGimbalDeg);

            bool isRoMode = RP1TechManager.IsRssRoMode;
            bool isSingleComp = EnginePropellantDatabase.IsSingleComponentInCurrentMode(mixtureType, isRoMode);

            double ofMassRatio = isSingleComp
                ? 1.0
                : Clamp(mixtureRatioOF, prop.MinOFRatio, prop.MaxOFRatio);

            // 1. Ateşleme, Minimum Gaz Kolu ve Hedef Yanma Süresi Kısıtlamaları (Yalnızca RSS/RO modunda aktif!)
            int activeIgnitions;
            float activeMinThrottlePct;
            float minThrottleFraction;
            float activeBurnTimeSec;

            if (isRoMode)
            {
                activeIgnitions = requestedIgnitions < 0
                    ? rules.DefaultRecommendedIgnitions
                    : (int)Clamp(requestedIgnitions, rules.MinAllowedIgnitions, rules.MaxAllowedIgnitions);

                activeMinThrottlePct = requestedMinThrottlePct < 0f
                    ? Math.Max(rules.MinAllowedThrottlePct, GetDefaultThrottlePctForCycle(cycleType, clampedTL, rules.MinAllowedThrottlePct))
                    : (float)Clamp(requestedMinThrottlePct, rules.MinAllowedThrottlePct, 100.0);
                minThrottleFraction = (float)Clamp(activeMinThrottlePct * 0.01f, 0.05, 1.0);

                activeBurnTimeSec = requestedBurnTimeSec < 0f
                    ? rules.DefaultRecommendedBurnTimeSec
                    : (float)Clamp(requestedBurnTimeSec, rules.MinAllowedBurnTimeSec, rules.MaxAllowedBurnTimeSec);
            }
            else
            {
                // Stock KSP Modu: Sınırsız ateşleme, %0-%100 tam gaz kolu, sınırsız yanma süresi
                activeIgnitions = -1;
                activeMinThrottlePct = 0.0f;
                minThrottleFraction = 0.0f;
                activeBurnTimeSec = 0.0f;
            }

            // 2. O/F sapması ve Yanma Odası Basıncı (Dissosiyasyon baskılanması) düzeltmeleri
            double ofDelta = isSingleComp
                ? 0.0
                : (ofMassRatio - prop.NominalOFRatio) / Math.Max(0.1, prop.NominalOFRatio);

            double tcFactor = Math.Max(0.82, 1.0 - 0.55 * ofDelta * ofDelta);
            double pcDissociationBoost = isSingleComp
                ? 1.0
                : Math.Pow(Math.Max(0.3, pcMPa) / 7.0, 0.018);

            double tcK = prop.BaseChamberTempK * tcFactor * pcDissociationBoost;
            // Özgül gaz sabiti R = R_u / M (O/F yakıt-zengin tarafa kaydıkça mol kütlesi düşer, R büyür)
            double effectiveMolarMass = Math.Max(6.5, prop.EffectiveMolarMass * (1.0 + 0.14 * ofDelta));
            double rSpecific = (prop.SpecificGasConstantR > 1.0)
                ? prop.SpecificGasConstantR / (1.0 + 0.14 * ofDelta)
                : (UniversalGasConstant / effectiveMolarMass);
            double gamma = prop.Gamma;

            // 3. Teknoloji Seviyesine Bağlı Karakteristik Hız Verimi (eta_c*) ve c* Hesabı
            double lStarRatio = lStar / Math.Max(0.25, prop.RecommendedLStarMeters);
            double lStarEfficiency = lStarRatio >= 1.0
                ? Math.Min(1.005, 1.0 + 0.005 * Math.Tanh(lStarRatio - 1.0))
                : Math.Max(0.85, 1.0 - 0.12 * Math.Pow(1.0 - lStarRatio, 1.6));

            double etaCStar = prop.CStarEfficiency * lStarEfficiency * rules.EtaCStarTechFactor;

            double vandenkerckhove = Math.Sqrt(gamma * Math.Pow(2.0 / (gamma + 1.0), (gamma + 1.0) / (gamma - 1.0)));
            double cStarIdeal = Math.Sqrt(rSpecific * tcK) / vandenkerckhove;
            double cStar = cStarIdeal * etaCStar;

            // 4. Süpersonik Çıkış Mach Sayısı (M_e) ve Çıkış Statik Basıncı (P_e)
            double exitMach = SolveSupersonicExitMach(eps, gamma);
            double stagPressureRatio = Math.Pow(1.0 + 0.5 * (gamma - 1.0) * exitMach * exitMach, -gamma / (gamma - 1.0));
            double pePa = pcPa * stagPressureRatio;

            // 5. Teknoloji Seviyesine Bağlı Nozül Çıkış Verimi (eta_F) & Diverjans Verimi
            double lambdaDivergence = ComputeDivergenceEfficiency(nozzleType, eps, bellFrac);
            double boundaryLayerEff = Math.Max(0.955, 0.992 - 0.00022 * eps);
            double etaNozzleTotal = Clamp(boundaryLayerEff * rules.EtaNozzleTechFactor, 0.88, 1.015);

            // 6. Çevrim Tipi Türbin Kaybı (Gas Generator açık egzoz debisi)
            double cycleIspFactor = GetCycleIspEfficiencyFactor(cycleType, pcMPa);

            // 7. İtki Katsayısı (C_F) - Vakum ve Deniz Seviyesi (Summerfield & Aerospike Kompanzasyonlu)
            double momentumTerm = Math.Sqrt(
                (2.0 * gamma * gamma / (gamma - 1.0)) *
                Math.Pow(2.0 / (gamma + 1.0), (gamma + 1.0) / (gamma - 1.0)) *
                (1.0 - Math.Pow(pePa / pcPa, (gamma - 1.0) / gamma)));

            double cfVac = etaNozzleTotal * (lambdaDivergence * momentumTerm + eps * (pePa / pcPa));

            bool flowSeparated = false;
            double cfSL = ComputeAtmosphericThrustCoefficient(
                nozzleType, gamma, eps, pcPa, pePa, SeaLevelPressurePa,
                lambdaDivergence, etaNozzleTotal, momentumTerm, out flowSeparated);

            // 8. Özgül İtki (Isp), Kütle Debisi ve İtki Hesabı
            double ispVac = (cStar * cfVac / StandardGravityG0) * cycleIspFactor;
            double ispSL = Math.Max(10.0, (cStar * cfSL / StandardGravityG0) * cycleIspFactor);

            double rt = 0.5 * dt;
            double at = Math.PI * rt * rt;
            double ae = at * eps;
            double de = 2.0 * Math.Sqrt(ae / Math.PI);

            double massFlowKgS = (pcPa * at) / cStar;
            double thrustVacN = massFlowKgS * ispVac * StandardGravityG0;
            double thrustSLN = massFlowKgS * ispSL * StandardGravityG0;

            double thrustVacKN = thrustVacN * 1e-3;
            double thrustSLKN = thrustSLN * 1e-3;

            // 9. Fiziksel Geometri Boyutları
            double contractionRatio = Clamp(1.8 + 1.4 / Math.Pow(dt + 0.12, 0.55), 2.1, 5.5);
            double ac = at * contractionRatio;
            double dc = 2.0 * Math.Sqrt(ac / Math.PI);
            double chamberLen = Math.Max(0.12, (lStar / contractionRatio) * 1.18 + 0.35 * (dc - dt));

            double cone15Len = (0.5 * (de - dt)) / Math.Tan(15.0 * Math.PI / 180.0);
            double nozzleLen;
            if (nozzleType == NozzleType.Conical)
                nozzleLen = cone15Len;
            else if (nozzleType == NozzleType.Bell)
                nozzleLen = cone15Len * bellFrac;
            else
                nozzleLen = Math.Max(0.10, cone15Len * 0.40 * bellFrac);

            double powerheadHeight = ComputePowerheadHeight(dt, dc, cycleType, pcMPa);
            double gimbalHeight = clampedGimbal > 0.05f ? Math.Max(0.05, 0.16 * dc + 0.008 * clampedGimbal) : 0.03;
            double totalHeight = powerheadHeight + gimbalHeight + chamberLen + nozzleLen;
            double headDiamMult = cycleType == EngineCycleType.StagedCombustion ? 1.40 :
                                  cycleType == EngineCycleType.GasGenerator ? 1.34 :
                                  cycleType == EngineCycleType.Expander ? 1.24 : 1.08;
            double maxOuterDiam = Math.Max(de, dc * headDiamMult);

            // 10. Ekonomi, Ateşleme, Gaz Kolu ve Asimptotik Yanma Süresi Cezaları (Yalnızca RSS/RO modunda aktif!)
            double throttleMassMult = 1.0;
            double throttleCostMult = 1.0;
            float thermalLoadRatio = 0.0f;
            double burnMassMult = 1.0;
            double burnCostMult = 1.0;
            float overburnMarginSec = 9999.0f;
            double burnRelStressPenalty = 0.0;
            double ignitionExtraMassKg = 0.0;

            if (isRoMode)
            {
                EngineEconomics.ComputeThrottlePenalties(minThrottleFraction, out throttleMassMult, out throttleCostMult);

                EngineEconomics.ComputeBurnTimePenalties(
                    activeBurnTimeSec,
                    rules.MaxAllowedBurnTimeSec,
                    rules.CoolingType,
                    out thermalLoadRatio,
                    out burnMassMult,
                    out burnCostMult,
                    out overburnMarginSec,
                    out burnRelStressPenalty);

                ignitionExtraMassKg = EngineEconomics.ComputeIgnitionSystemMassKg(
                    activeIgnitions, massFlowKgS, cycleType, prop);
            }

            // 11. Teknoloji Seviyesine Bağlı TWR / Kuru Kütle Hesabı
            double structuralDryMassKg = ComputeStructuralDryMassKg(
                thrustVacKN, pcMPa, lStar, dt, de, nozzleLen,
                nozzleType, cycleType, prop, clampedGimbal,
                rules.DryMassTechMultiplier, rules.TurbopumpMassTechMultiplier);

            double totalDryMassKg = structuralDryMassKg * throttleMassMult * burnMassMult + ignitionExtraMassKg;
            double dryMassTons = Math.Max(0.004, totalDryMassKg * 1e-3);

            // 12. Üstel Ateşleme ve Asimptotik Yanma Süresi Donanım & Tooling Maliyeti
            double baseHardwareCost = EngineEconomics.ComputeBaseHardwareCostFunds(
                thrustVacKN, pcMPa, eps, nozzleType, cycleType, prop);

            double ignCostMult = 1.0;
            double costAfterIgnitions = baseHardwareCost;
            if (isRoMode)
            {
                costAfterIgnitions = EngineEconomics.ComputeIgnitionCost(
                    baseHardwareCost, activeIgnitions, cycleType, prop, out ignCostMult);
            }

            double finalHardwareCost = Math.Round(costAfterIgnitions * throttleCostMult * burnCostMult, 1);
            float toolingMult = EngineEconomics.ComputeRP1ToolingMultiplier(
                cycleType, prop, ignCostMult, burnCostMult, throttleCostMult);

            // 13. TestLite / RealFuels Güvenilirlik ve Ateşleme Parametreleri
            bool ullage = isRoMode;
            bool pressureFed = (cycleType == EngineCycleType.PressureFed);
            float ignRelStart, ignRelEnd, cycRelStart, cycRelEnd;
            ComputeTestLiteReliability(
                cycleType, nozzleType, prop, pcMPa, lStarRatio, era,
                burnRelStressPenalty, activeIgnitions,
                out ignRelStart, out ignRelEnd, out cycRelStart, out cycRelEnd);

            return new EnginePerformanceResult
            {
                ThroatDiameterM = (float)dt,
                ExitDiameterM = (float)de,
                ChamberDiameterM = (float)dc,
                PowerheadHeightM = (float)powerheadHeight,
                GimbalSectionHeightM = (float)gimbalHeight,
                ChamberLengthM = (float)chamberLen,
                NozzleLengthM = (float)nozzleLen,
                TotalEngineHeightM = (float)totalHeight,
                MaxOuterDiameterM = (float)maxOuterDiam,
                ThroatAreaM2 = (float)at,
                ExitAreaM2 = (float)ae,

                ExitMach = (float)exitMach,
                ExitPressurePa = (float)pePa,
                CharacteristicVelocityCStar = (float)cStar,
                EffectiveEtaCStar = (float)etaCStar,
                EffectiveEtaNozzle = (float)(etaNozzleTotal * lambdaDivergence),
                ThrustCoeffVac = (float)cfVac,
                ThrustCoeffSL = (float)cfSL,
                IspVacSec = (float)ispVac,
                IspSLSec = (float)ispSL,
                MassFlowRateKgPerSec = (float)massFlowKgS,
                ThrustVacKN = (float)thrustVacKN,
                ThrustSLKN = (float)thrustSLKN,
                MinThrottleFraction = minThrottleFraction,
                TechMinThrottleFloorPct = rules.MinAllowedThrottlePct,
                IsFlowSeparatedAtSL = flowSeparated,

                DryMassTons = (float)dryMassTons,
                BaseHardwareCostFunds = (float)Math.Round(baseHardwareCost, 1),
                HardwareCostFunds = (float)finalHardwareCost,
                IgnitionCostMultiplier = (float)ignCostMult,
                IgnitionExtraMassKg = (float)ignitionExtraMassKg,
                BurnTimeMassMultiplier = (float)burnMassMult,
                BurnTimeCostMultiplier = (float)burnCostMult,
                ToolingCostMultiplier = toolingMult,

                MaxIgnitions = activeIgnitions,
                MaxAllowedIgnitions = rules.MaxAllowedIgnitions,
                IsGroundOnlyIgnition = (activeIgnitions == 0),
                RequiresUllage = ullage,
                IsPressureFed = pressureFed,
                CoolingType = rules.CoolingType,
                RatedBurnTimeSec = activeBurnTimeSec,
                MaxAllowedBurnTimeSec = rules.MaxAllowedBurnTimeSec,
                BurnTimeThermalLoadRatio = thermalLoadRatio,
                OverburnMarginSec = overburnMarginSec,
                IgnitionReliabilityStart = ignRelStart,
                IgnitionReliabilityEnd = ignRelEnd,
                CycleReliabilityStart = cycRelStart,
                CycleReliabilityEnd = cycRelEnd
            };
        }

        private static float GetDefaultThrottlePctForCycle(EngineCycleType cycle, int tl, float minAllowedPct)
        {
            if (tl <= 1 || minAllowedPct >= 99.5f)
                return 100.0f;

            // Varsayılan olarak booster motorlarında gereksiz kısma maliyeti ödetmemek için makul orta-üst kısma seç
            switch (cycle)
            {
                case EngineCycleType.Expander:
                    return (float)Math.Max(minAllowedPct, tl >= 5 ? 45.0 : 70.0);
                case EngineCycleType.PressureFed:
                    return (float)Math.Max(minAllowedPct, tl >= 4 ? 60.0 : 85.0);
                default:
                    return (float)Math.Max(minAllowedPct, tl >= 6 ? 65.0 : 100.0);
            }
        }

        public static double SolveSupersonicExitMach(double expansionRatio, double gamma)
        {
            if (expansionRatio <= 1.0001)
                return 1.001;

            double gp1 = gamma + 1.0;
            double gm1 = gamma - 1.0;
            double exponent = gp1 / (2.0 * gm1);

            double mach = 1.0 + 1.2 * Math.Pow(expansionRatio - 1.0, 0.42);

            for (int i = 0; i < 32; i++)
            {
                double term = (2.0 / gp1) * (1.0 + 0.5 * gm1 * mach * mach);
                double f = (1.0 / mach) * Math.Pow(term, exponent) - expansionRatio;

                if (Math.Abs(f) < 1e-9)
                    break;

                double termPowMinus1 = Math.Pow(term, exponent - 1.0);
                double dTermdM = (2.0 / gp1) * gm1 * mach;
                double df = (-1.0 / (mach * mach)) * Math.Pow(term, exponent)
                            + (1.0 / mach) * exponent * termPowMinus1 * dTermdM;

                if (Math.Abs(df) < 1e-14)
                    break;

                double nextMach = mach - f / df;
                mach = nextMach <= 1.0001 ? 0.5 * (mach + 1.0001) : nextMach;
            }

            return mach;
        }

        private static double ComputeDivergenceEfficiency(NozzleType type, double eps, double bellFrac)
        {
            switch (type)
            {
                case NozzleType.Conical:
                    return 0.5 * (1.0 + Math.Cos(15.0 * Math.PI / 180.0));

                case NozzleType.Bell:
                    double baseRao = 0.993 - 0.00008 * Math.Min(eps, 120.0);
                    double shortBellPenalty = bellFrac < 0.80
                        ? 0.075 * Math.Pow(0.80 - bellFrac, 1.5)
                        : -0.004 * Math.Min(0.25, bellFrac - 0.80);
                    return Clamp(baseRao - shortBellPenalty, 0.955, 0.996);

                case NozzleType.Aerospike:
                    return Clamp(0.981 + 0.008 * (bellFrac - 0.80), 0.968, 0.989);

                default:
                    return 0.985;
            }
        }

        private static double ComputeAtmosphericThrustCoefficient(
            NozzleType type,
            double gamma,
            double eps,
            double pcPa,
            double pePa,
            double paPa,
            double lambdaDiv,
            double blEff,
            double momentumTerm,
            out bool flowSeparated)
        {
            flowSeparated = false;

            if (type == NozzleType.Aerospike)
            {
                if (paPa > pePa)
                {
                    double idealPressureRatio = Math.Min(0.95, paPa / pcPa);
                    double idealMomentum = Math.Sqrt(
                        (2.0 * gamma * gamma / (gamma - 1.0)) *
                        Math.Pow(2.0 / (gamma + 1.0), (gamma + 1.0) / (gamma - 1.0)) *
                        (1.0 - Math.Pow(idealPressureRatio, (gamma - 1.0) / gamma)));
                    return blEff * 0.965 * lambdaDiv * idealMomentum;
                }

                return blEff * (lambdaDiv * momentumTerm + eps * ((pePa - paPa) / pcPa));
            }

            double summerfieldRatio = 0.30;
            if (pePa < summerfieldRatio * paPa)
            {
                flowSeparated = true;
                double pSep = summerfieldRatio * paPa;
                if (pSep >= 0.85 * pcPa)
                    return 0.15;

                double machSep = Math.Sqrt((2.0 / (gamma - 1.0)) * (Math.Pow(pcPa / pSep, (gamma - 1.0) / gamma) - 1.0));
                double term = (2.0 / (gamma + 1.0)) * (1.0 + 0.5 * (gamma - 1.0) * machSep * machSep);
                double epsSep = (1.0 / Math.Max(1.01, machSep)) * Math.Pow(term, (gamma + 1.0) / (2.0 * (gamma - 1.0)));
                epsSep = Math.Min(eps, Math.Max(1.05, epsSep));

                double momSep = Math.Sqrt(
                    (2.0 * gamma * gamma / (gamma - 1.0)) *
                    Math.Pow(2.0 / (gamma + 1.0), (gamma + 1.0) / (gamma - 1.0)) *
                    (1.0 - Math.Pow(pSep / pcPa, (gamma - 1.0) / gamma)));

                double separatedWallDrag = (eps - epsSep) * (0.08 * paPa / pcPa);
                double cfSep = 0.92 * blEff * (lambdaDiv * momSep + epsSep * ((pSep - paPa) / pcPa) - separatedWallDrag);
                return Math.Max(0.15, cfSep);
            }

            return Math.Max(0.15, blEff * (lambdaDiv * momentumTerm + eps * ((pePa - paPa) / pcPa)));
        }

        public static double ClampChamberPressureForCycle(
            double pcMPa,
            EngineCycleType cycle,
            int techLevel = TechLevelDatabase.DefaultSandboxTechLevel)
        {
            float minP, maxP;
            TechLevelDatabase.GetEffectivePressureBounds(cycle, techLevel, out minP, out maxP);
            return Clamp(pcMPa, minP, maxP);
        }

        private static double GetCycleIspEfficiencyFactor(EngineCycleType cycle, double pcMPa)
        {
            switch (cycle)
            {
                case EngineCycleType.GasGenerator:
                    return Clamp(1.0 - (0.008 + 0.0015 * pcMPa), 0.960, 0.990);
                default:
                    return 1.0;
            }
        }

        private static double ComputePowerheadHeight(double dt, double dc, EngineCycleType cycle, double pcMPa)
        {
            switch (cycle)
            {
                case EngineCycleType.PressureFed:
                    return Math.Max(0.08, 0.28 * dc);
                case EngineCycleType.Expander:
                    return Math.Max(0.16, 0.52 * dc);
                case EngineCycleType.GasGenerator:
                    return Math.Max(0.20, 0.65 * dc * Math.Pow(pcMPa / 7.0, 0.10));
                case EngineCycleType.StagedCombustion:
                    return Math.Max(0.26, 0.85 * dc * Math.Pow(pcMPa / 15.0, 0.12));
                default:
                    return 0.5 * dc;
            }
        }

        /// <summary>
        /// Teknoloji seviyesine bağlı turbopompa/enjektör TWR çarpanını ve yapısal alaşım çarpanını
        /// birleştiren hibrit motor gövde kuru kütle modeli.
        /// </summary>
        private static double ComputeStructuralDryMassKg(
            double thrustVacKN,
            double pcMPa,
            double lStar,
            double dt,
            double de,
            double nozzleLen,
            NozzleType nozzleType,
            EngineCycleType cycle,
            PropellantDefinition prop,
            float gimbalRangeDeg,
            double dryMassTechMult,
            double turbopumpTechMult)
        {
            double kCycle;
            switch (cycle)
            {
                case EngineCycleType.PressureFed:
                    kCycle = 82.0;
                    break;
                case EngineCycleType.GasGenerator:
                    kCycle = 108.0;
                    break;
                case EngineCycleType.Expander:
                    kCycle = 128.0;
                    break;
                case EngineCycleType.StagedCombustion:
                    kCycle = 148.0;
                    break;
                default:
                    kCycle = 115.0;
                    break;
            }

            double fuelPumpFactor = (prop != null ? prop.PumpMassMultiplier : 1.0)
                                    * (prop != null ? prop.ExoticMassMultiplier : 1.0);

            double pcFactor = cycle == EngineCycleType.PressureFed
                ? Math.Pow(Math.Max(0.4, pcMPa) / 1.2, -0.18)
                : Math.Pow(pcMPa / 7.0, 0.16);

            double lStarFactor = Math.Pow(lStar / 1.05, 0.28);

            // Pompalı çevrimlerde turbopompa/enjektör teknoloji eğrisi TWR'ı doğrudan ölçekler
            double headTechFactor = cycle == EngineCycleType.PressureFed
                ? dryMassTechMult
                : (0.45 * dryMassTechMult + 0.55 * turbopumpTechMult);

            double coreMassKg = kCycle
                                * Math.Pow(Math.Max(1.0, thrustVacKN) / 100.0, 0.85)
                                * pcFactor
                                * lStarFactor
                                * fuelPumpFactor
                                * headTechFactor;

            double slantHeight = Math.Sqrt(nozzleLen * nozzleLen + Math.Pow(0.5 * (de - dt), 2.0));
            double nozzleSurfaceAreaM2 = Math.PI * 0.5 * (de + dt) * slantHeight;

            double arealDensityKgM2 = 16.5 * Math.Pow(pcMPa / 7.0, 0.22);
            if (nozzleType == NozzleType.Aerospike)
                arealDensityKgM2 *= 1.48;

            double nozzleMassKg = nozzleSurfaceAreaM2 * arealDensityKgM2 * dryMassTechMult;

            double gimbalMassKg = gimbalRangeDeg > 0.05f
                ? coreMassKg * 0.045 * Math.Pow(gimbalRangeDeg / 5.0, 0.65)
                : 0.0;

            return coreMassKg + nozzleMassKg + gimbalMassKg;
        }

        private static void ComputeTestLiteReliability(
            EngineCycleType cycle,
            NozzleType nozzleType,
            PropellantDefinition prop,
            double pcMPa,
            double lStarRatio,
            TechEraDefinition era,
            double burnRelStressPenalty,
            int activeIgnitions,
            out float ignStart,
            out float ignEnd,
            out float cycStart,
            out float cycEnd)
        {
            bool selfIgniting = prop != null && (prop.IsHypergolic || prop.IsMonopropellant);
            bool isExotic = prop != null && prop.IsExoticToxic;

            double hypergolicBonus = selfIgniting ? 0.024 : 0.0;
            // Harici rampa piroteknik ateşleme (0 relight) uçuş valf senkronizasyon riskini hafif azaltır
            double groundOnlyBonus = activeIgnitions == 0 ? 0.012 : 0.0;
            // Egzotik korozif/cüruflu yakıtlar (Flor / Pentaboran / Al-Slurry) erken arıza riskini hafif artırır
            double exoticPenalty = isExotic ? 0.022 : 0.0;
            double highPcPenalty = Math.Max(0.0, (pcMPa - 12.0) * 0.003);
            double combustionInstabilityPenalty = lStarRatio < 0.85 ? (0.85 - lStarRatio) * 0.08 : 0.0;

            double baseIgn = cycle == EngineCycleType.PressureFed ? 0.965 :
                             cycle == EngineCycleType.Expander ? 0.950 :
                             cycle == EngineCycleType.GasGenerator ? 0.930 : 0.910;

            ignStart = (float)Clamp(baseIgn + hypergolicBonus + groundOnlyBonus + era.ReliabilityBonus - highPcPenalty - exoticPenalty * 0.5, 0.68, 0.995);
            ignEnd = (float)Clamp(ignStart + 0.058, 0.885, 0.9994);

            cycStart = (float)Clamp(ignStart - 0.010 - combustionInstabilityPenalty - exoticPenalty - burnRelStressPenalty, 0.62, 0.992);
            cycEnd = (float)Clamp(cycStart + 0.068 - burnRelStressPenalty * 0.45, 0.840, 0.9990);
        }

        private static double Clamp(double val, double min, double max)
        {
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }
    }
}
