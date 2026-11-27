using System;
using System.Globalization;
using ROProceduralEngine.Data;
using ROProceduralEngine.Managers;
using UnityEngine;

namespace ROProceduralEngine.Physics
{
    /// <summary>
    /// Görev ihtiyacına (1. Kademe Kalkış, Yükseliş Ortalaması, Vakum Maksimum Isp,
    /// Kompakt Yüksek TWR, İnsanlı Yüksek Güvenilirlik ve Hedef İtki Boyutlandırma) göre
    /// aktif Teknoloji Çağı (TL0..TL8) sınırları içinde çok-değişkenli sayısal optimizasyon çözücüsü.
    /// </summary>
    public static class EngineOptimizationSolver
    {
        public static void OptimizeForMode(
            EngineOptimizationMode mode,
            int techLevel,
            NozzleType nozzle,
            EngineCycleType cycle,
            PropellantMixtureType mix,
            float dt,
            ref float eps,
            ref float bellFrac,
            ref float lStar,
            ref float pcMPa,
            ref float ofRatio,
            float gimbal,
            int activeIgnitions,
            float activeMinThrottlePct,
            ref float activeBurnTimeSec,
            out string statusSummary)
        {
            PropellantDefinition prop = EnginePropellantDatabase.Get(mix);
            bool isSingleComp = EnginePropellantDatabase.IsSingleComponentInCurrentMode(mix, RP1TechManager.IsRssRoMode);
            TechRuleEnvelope rules = RP1TechManager.EvaluateRules(techLevel, nozzle, cycle, mix, pcMPa);

            float pcMin = rules.MinChamberPressureMPa;
            float pcMax = rules.MaxChamberPressureMPa;
            float maxEps = rules.MaxExpansionRatio;
            float ofMin = (float)prop.MinOFRatio;
            float ofMax = (float)prop.MaxOFRatio;
            CultureInfo inv = CultureInfo.InvariantCulture;

            switch (mode)
            {
                case EngineOptimizationMode.SeaLevelLiftoff:
                {
                    if (nozzle != NozzleType.Conical)
                        bellFrac = 0.78f;

                    ofRatio = FindBestOF(dt, eps, nozzle, bellFrac, lStar, pcMPa, mix, cycle, gimbal, techLevel,
                        activeIgnitions, activeMinThrottlePct, activeBurnTimeSec, isSingleComp,
                        ofMin, ofMax, r => r.ThrustSLKN * (1.0 + 0.0012 * r.IspSLSec));

                    eps = FindBestExpansionRatio(dt, nozzle, bellFrac, lStar, pcMPa, mix, ofRatio, cycle, gimbal, techLevel,
                        activeIgnitions, activeMinThrottlePct, activeBurnTimeSec,
                        4.0f, maxEps, requireAttachedSL: true,
                        scoreFn: r => r.ThrustSLKN);

                    statusSummary = string.Format(inv, "SL Liftoff → ε {0:F1}:1 • O/F {1:F2}", eps, ofRatio);
                    break;
                }

                case EngineOptimizationMode.BoosterAscentAvg:
                {
                    if (nozzle != NozzleType.Conical)
                        bellFrac = 0.82f;

                    eps = FindBestExpansionRatio(dt, nozzle, bellFrac, lStar, pcMPa, mix, ofRatio, cycle, gimbal, techLevel,
                        activeIgnitions, activeMinThrottlePct, activeBurnTimeSec,
                        4.0f, maxEps, requireAttachedSL: true,
                        scoreFn: r =>
                        {
                            if (nozzle != NozzleType.Aerospike && r.ExitPressurePa < 34500f)
                                return -1e9;
                            return 0.28 * r.IspSLSec + 0.72 * r.IspVacSec;
                        });

                    ofRatio = FindBestOF(dt, eps, nozzle, bellFrac, lStar, pcMPa, mix, cycle, gimbal, techLevel,
                        activeIgnitions, activeMinThrottlePct, activeBurnTimeSec, isSingleComp,
                        ofMin, ofMax, r => 0.28 * r.IspSLSec + 0.72 * r.IspVacSec);

                    statusSummary = string.Format(inv, "Ascent Avg → ε {0:F1}:1 • O/F {1:F2}", eps, ofRatio);
                    break;
                }

                case EngineOptimizationMode.VacuumMaxIsp:
                {
                    if (nozzle != NozzleType.Conical)
                        bellFrac = 0.95f;

                    lStar = Mathf.Clamp((float)(prop.RecommendedLStarMeters * 1.12), 0.50f, 2.50f);

                    ofRatio = FindBestOF(dt, maxEps, nozzle, bellFrac, lStar, pcMPa, mix, cycle, gimbal, techLevel,
                        activeIgnitions, activeMinThrottlePct, activeBurnTimeSec, isSingleComp,
                        ofMin, ofMax, r => r.IspVacSec);

                    eps = FindBestExpansionRatio(dt, nozzle, bellFrac, lStar, pcMPa, mix, ofRatio, cycle, gimbal, techLevel,
                        activeIgnitions, activeMinThrottlePct, activeBurnTimeSec,
                        4.0f, maxEps, requireAttachedSL: false,
                        scoreFn: r => r.IspVacSec);

                    statusSummary = string.Format(inv, "Vac Max Isp → ε {0:F1}:1 • L* {1:F2}m • O/F {2:F2}", eps, lStar, ofRatio);
                    break;
                }

                case EngineOptimizationMode.HighTwrCompact:
                {
                    if (nozzle != NozzleType.Conical)
                        bellFrac = 0.68f;

                    lStar = Mathf.Clamp((float)(prop.RecommendedLStarMeters * 0.88), 0.50f, 2.50f);

                    pcMPa = FindBestPressure(dt, eps, nozzle, bellFrac, lStar, mix, ofRatio, cycle, gimbal, techLevel,
                        activeIgnitions, activeMinThrottlePct, activeBurnTimeSec,
                        pcMin, pcMax,
                        r => (r.ThrustVacKN / Math.Max(0.0005, r.DryMassTons * 9.80665)) * Math.Pow(r.IspVacSec / 300.0, 0.45));

                    eps = FindBestExpansionRatio(dt, nozzle, bellFrac, lStar, pcMPa, mix, ofRatio, cycle, gimbal, techLevel,
                        activeIgnitions, activeMinThrottlePct, activeBurnTimeSec,
                        4.0f, maxEps, requireAttachedSL: false,
                        scoreFn: r =>
                        {
                            double twr = r.ThrustVacKN / Math.Max(0.0005, r.DryMassTons * 9.80665);
                            return twr * Math.Pow(r.IspVacSec / 300.0, 0.55);
                        });

                    statusSummary = string.Format(inv, "Max TWR → Pc {0:F1}MPa • ε {1:F1}:1 • Bell {2:F2}x", pcMPa, eps, bellFrac);
                    break;
                }

                case EngineOptimizationMode.HighReliabilityCrewed:
                default:
                {
                    lStar = Mathf.Clamp((float)(prop.RecommendedLStarMeters * 1.18), 0.50f, 2.50f);
                    ofRatio = prop.IsMonopropellant ? 1.00f : (float)Math.Round(prop.NominalOFRatio, 2);

                    float safeTargetPc = Mathf.Lerp(pcMin, pcMax, 0.52f);
                    if (pcMin < 11.8f)
                        safeTargetPc = Mathf.Min(safeTargetPc, 11.8f);
                    pcMPa = (float)Math.Round(Mathf.Clamp(safeTargetPc, pcMin, pcMax), 2);

                    // Yeni Pc ile soğutma tavanını yeniden oku ve aşırı termal yük bölgesindeyse (%72+) güvenli marja çek
                    TechRuleEnvelope safeRules = RP1TechManager.EvaluateRules(techLevel, nozzle, cycle, mix, pcMPa);
                    if (activeBurnTimeSec > safeRules.MaxAllowedBurnTimeSec * 0.68f)
                    {
                        activeBurnTimeSec = Mathf.Clamp(
                            Mathf.Round(safeRules.MaxAllowedBurnTimeSec * 0.62f / 5f) * 5f,
                            safeRules.MinAllowedBurnTimeSec,
                            safeRules.MaxAllowedBurnTimeSec);
                    }

                    eps = FindBestExpansionRatio(dt, nozzle, bellFrac, lStar, pcMPa, mix, ofRatio, cycle, gimbal, techLevel,
                        activeIgnitions, activeMinThrottlePct, activeBurnTimeSec,
                        4.0f, Mathf.Min(maxEps, 48.0f), requireAttachedSL: (eps < 25f),
                        scoreFn: r => r.IgnitionReliabilityStart * r.CycleReliabilityStart * Math.Pow(r.RatedBurnTimeSec, 0.20) * Math.Pow(r.IspVacSec, 0.15));

                    statusSummary = string.Format(inv, "Crewed Safe → Pc {0:F1}MPa • Burn {1:F0}s", pcMPa, activeBurnTimeSec);
                    break;
                }
            }
        }

        public static float SolveThroatDiameterForTargetThrust(
            float targetThrustKN,
            bool matchSeaLevel,
            int techLevel,
            NozzleType nozzle,
            EngineCycleType cycle,
            PropellantMixtureType mix,
            float eps,
            float bellFrac,
            float lStar,
            float pcMPa,
            float ofRatio,
            float gimbal,
            int activeIgnitions,
            float activeMinThrottlePct,
            float activeBurnTimeSec,
            out string statusSummary)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            TechEraDefinition era = TechLevelDatabase.Get(techLevel);
            float minDt = 0.030f;
            float maxDt = era.MaxThroatDiameterM;
            float target = Mathf.Clamp(targetThrustKN, 0.5f, 50000f);

            Func<float, float> evalThrust = (testDt) =>
            {
                EnginePerformanceResult r = EngineThermodynamicsSolver.Solve(
                    testDt, eps, nozzle, bellFrac, lStar, pcMPa, mix, ofRatio, cycle, gimbal,
                    techLevel, activeIgnitions, activeMinThrottlePct, activeBurnTimeSec);
                return matchSeaLevel ? r.ThrustSLKN : r.ThrustVacKN;
            };

            float fLow = evalThrust(minDt);
            if (target <= fLow)
            {
                statusSummary = string.Format(inv, "Min Dt Limit ({0:F3}m → {1:F1} kN)", minDt, fLow);
                return minDt;
            }

            float fHigh = evalThrust(maxDt);
            if (target >= fHigh)
            {
                statusSummary = string.Format(inv, "TL{0} Max Dt Limit ({1:F2}m → {2:F0} kN)", techLevel, maxDt, fHigh);
                return maxDt;
            }

            float lo = minDt;
            float hi = maxDt;
            for (int i = 0; i < 20; i++)
            {
                float mid = 0.5f * (lo + hi);
                float fMid = evalThrust(mid);
                if (fMid < target)
                    lo = mid;
                else
                    hi = mid;
            }

            float solvedDt = (float)Math.Round(0.5f * (lo + hi), 3);
            solvedDt = Mathf.Clamp(solvedDt, minDt, maxDt);
            float achieved = evalThrust(solvedDt);

            statusSummary = string.Format(inv, "Sized Dt {0:F3}m → {1:F1} kN ({2})",
                solvedDt, achieved, matchSeaLevel ? "SL" : "Vac");
            return solvedDt;
        }

        private static float FindBestExpansionRatio(
            float dt, NozzleType nozzle, float bellFrac, float lStar, float pcMPa,
            PropellantMixtureType mix, float ofRatio, EngineCycleType cycle, float gimbal, int techLevel,
            int activeIgnitions, float activeMinThrottlePct, float activeBurnTimeSec,
            float minEps, float maxEps, bool requireAttachedSL,
            Func<EnginePerformanceResult, double> scoreFn)
        {
            if (maxEps <= minEps + 0.1f)
                return minEps;

            double bestScore = -1e18;
            float bestEps = minEps;

            const int CoarseSteps = 72;
            for (int i = 0; i <= CoarseSteps; i++)
            {
                float cand = Mathf.Lerp(minEps, maxEps, (float)i / CoarseSteps);
                EnginePerformanceResult r = EngineThermodynamicsSolver.Solve(
                    dt, cand, nozzle, bellFrac, lStar, pcMPa, mix, ofRatio, cycle, gimbal,
                    techLevel, activeIgnitions, activeMinThrottlePct, activeBurnTimeSec);

                if (requireAttachedSL && r.IsFlowSeparatedAtSL)
                    continue;

                double sc = scoreFn(r);
                if (sc > bestScore)
                {
                    bestScore = sc;
                    bestEps = cand;
                }
            }

            float span = (maxEps - minEps) / CoarseSteps;
            float fineLo = Mathf.Max(minEps, bestEps - span * 1.5f);
            float fineHi = Mathf.Min(maxEps, bestEps + span * 1.5f);
            const int FineSteps = 36;
            for (int i = 0; i <= FineSteps; i++)
            {
                float cand = Mathf.Lerp(fineLo, fineHi, (float)i / FineSteps);
                EnginePerformanceResult r = EngineThermodynamicsSolver.Solve(
                    dt, cand, nozzle, bellFrac, lStar, pcMPa, mix, ofRatio, cycle, gimbal,
                    techLevel, activeIgnitions, activeMinThrottlePct, activeBurnTimeSec);

                if (requireAttachedSL && r.IsFlowSeparatedAtSL)
                    continue;

                double sc = scoreFn(r);
                if (sc > bestScore)
                {
                    bestScore = sc;
                    bestEps = cand;
                }
            }

            return Mathf.Clamp((float)Math.Round(bestEps, 1), minEps, maxEps);
        }

        private static float FindBestOF(
            float dt, float eps, NozzleType nozzle, float bellFrac, float lStar, float pcMPa,
            PropellantMixtureType mix, EngineCycleType cycle, float gimbal, int techLevel,
            int activeIgnitions, float activeMinThrottlePct, float activeBurnTimeSec, bool isMonoprop,
            float minOF, float maxOF,
            Func<EnginePerformanceResult, double> scoreFn)
        {
            if (isMonoprop || maxOF <= minOF + 0.01f)
                return minOF;

            double bestScore = -1e18;
            float bestOF = 0.5f * (minOF + maxOF);
            const int Steps = 48;

            for (int i = 0; i <= Steps; i++)
            {
                float cand = Mathf.Lerp(minOF, maxOF, (float)i / Steps);
                EnginePerformanceResult r = EngineThermodynamicsSolver.Solve(
                    dt, eps, nozzle, bellFrac, lStar, pcMPa, mix, cand, cycle, gimbal,
                    techLevel, activeIgnitions, activeMinThrottlePct, activeBurnTimeSec);

                double sc = scoreFn(r);
                if (sc > bestScore)
                {
                    bestScore = sc;
                    bestOF = cand;
                }
            }

            return Mathf.Clamp((float)Math.Round(bestOF, 2), minOF, maxOF);
        }

        private static float FindBestPressure(
            float dt, float eps, NozzleType nozzle, float bellFrac, float lStar,
            PropellantMixtureType mix, float ofRatio, EngineCycleType cycle, float gimbal, int techLevel,
            int activeIgnitions, float activeMinThrottlePct, float activeBurnTimeSec,
            float minPc, float maxPc,
            Func<EnginePerformanceResult, double> scoreFn)
        {
            if (maxPc <= minPc + 0.05f)
                return minPc;

            double bestScore = -1e18;
            float bestPc = minPc;
            const int Steps = 40;

            for (int i = 0; i <= Steps; i++)
            {
                float cand = Mathf.Lerp(minPc, maxPc, (float)i / Steps);
                EnginePerformanceResult r = EngineThermodynamicsSolver.Solve(
                    dt, eps, nozzle, bellFrac, lStar, cand, mix, ofRatio, cycle, gimbal,
                    techLevel, activeIgnitions, activeMinThrottlePct, activeBurnTimeSec);

                double sc = scoreFn(r);
                if (sc > bestScore)
                {
                    bestScore = sc;
                    bestPc = cand;
                }
            }

            return Mathf.Clamp((float)Math.Round(bestPc, 2), minPc, maxPc);
        }
    }
}
