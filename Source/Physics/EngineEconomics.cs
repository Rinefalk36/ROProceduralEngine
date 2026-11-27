using System;
using System.Globalization;
using ROProceduralEngine.Data;
using UnityEngine;

namespace ROProceduralEngine.Physics
{
    /// <summary>
    /// Ateşleme sayısı üstel maliyet modeli (Cost_ign = BaseCost * alpha^(n-1)),
    /// ilave ateşleme kartuşu / inert gaz tüpü kuru kütle cezası,
    /// derin kısma (deep-throttle) valf karmaşıklığı ve soğutma yanma süresi (burn time)
    /// sert sınırına yaklaştıkça fırlayan asimptotik kütle/maliyet/overburn modellerini barındırır.
    /// </summary>
    public static class EngineEconomics
    {
        // ROpE_TechAndRules.cfg (ECONOMICS düğümü) üzerinden özelleştirilebilir katsayılar
        public static double AlphaPumpedNonHypergolic = 1.28;   // Pompalı TEA-TEB / piroteknik kartuşlu çevrimler
        public static double AlphaExpanderCryo = 1.18;          // Kıvılcım/meşale ateşlemeli Expander üst kademe
        public static double AlphaPumpedHypergolic = 1.14;      // Pompalı hipergolik pürj/valf tekrarı
        public static double AlphaPressureFedHypergolic = 1.045;// Basınç beslemeli hipergolik/monoprop solenoid valf
        public static double AlphaPressureFedNonHyper = 1.16;   // Basınç beslemeli piroteknik/meşale ateşleme

        public static double GroundOnlyCostFactor = 0.88;       // 0 relight (harici rampa ateşlemesi) indirim çarpanı
        public static double CartridgeUnitBaseMassKg = 3.40;    // 100 kg/s referans debide birim ateşleme tüpü/kartuş kütlesi

        public static double BurnMassAsymptoteKappa = 0.86;     // Yanma süresi kütle asimptotu keskinliği
        public static double BurnCostAsymptoteKappa = 0.90;     // Yanma süresi maliyet asimptotu keskinliği
        public static double DeepThrottleMaxCostPremium = 0.34; // Maksimum kısma derinliği enjektör/servo maliyet farkı

        /// <summary>
        /// Seçili çevrim ve yakıt kimyasına göre ateşleme üstel maliyet tabanını (alpha) döndürür.
        /// </summary>
        public static double GetIgnitionCostAlpha(EngineCycleType cycle, PropellantDefinition prop)
        {
            bool selfIgniting = prop != null && (prop.IsHypergolic || prop.IsMonopropellant);

            switch (cycle)
            {
                case EngineCycleType.PressureFed:
                    return selfIgniting ? AlphaPressureFedHypergolic : AlphaPressureFedNonHyper;

                case EngineCycleType.Expander:
                    return selfIgniting ? AlphaPumpedHypergolic : AlphaExpanderCryo;

                case EngineCycleType.GasGenerator:
                case EngineCycleType.StagedCombustion:
                default:
                    return selfIgniting ? AlphaPumpedHypergolic : AlphaPumpedNonHypergolic;
            }
        }

        /// <summary>
        /// 1. Üstel Ateşleme Maliyet Fonksiyonu:
        /// n == 0 (Ground-Only / Yalnızca Rampa): BaseCost * GroundOnlyCostFactor
        /// n >= 1: Cost_ignition = BaseCost * (alpha)^(n_ignitions - 1)
        /// </summary>
        public static double ComputeIgnitionCost(
            double baseCost,
            int ignitionCount,
            EngineCycleType cycle,
            PropellantDefinition prop,
            out double costMultiplier)
        {
            if (ignitionCount <= 0)
            {
                costMultiplier = GroundOnlyCostFactor;
                return baseCost * costMultiplier;
            }

            double alpha = GetIgnitionCostAlpha(cycle, prop);
            int exponent = ignitionCount - 1;
            // Aşırı yüksek RCS/OMS ateşleme sayılarında sayısal taşmayı önlemek için güvenli üst sınır
            costMultiplier = Math.Min(35.0, Math.Pow(alpha, exponent));
            return baseCost * costMultiplier;
        }

        /// <summary>
        /// 1b. İlave Ateşleme Kuru Kütle Cezası (kg):
        /// Her ek ateşleme için motor debisine (m_dot) ölçekli helyum/azot spin-up tüpü
        /// ve hipergolik TEA-TEB / piroteknik kartuş ağırlığı ekler.
        /// </summary>
        public static double ComputeIgnitionSystemMassKg(
            int ignitionCount,
            double massFlowKgPerSec,
            EngineCycleType cycle,
            PropellantDefinition prop)
        {
            if (ignitionCount <= 0)
            {
                // Harici yer ekipmanı (launch clamp pyro/spin) -> uçuş motorunda 0 kg dahili ateşleme ağırlığı
                return 0.0;
            }

            bool selfIgniting = prop != null && (prop.IsHypergolic || prop.IsMonopropellant);
            double flowScale = Math.Pow(Math.Max(0.5, massFlowKgPerSec) / 100.0, 0.62);

            double cycleCartMult;
            switch (cycle)
            {
                case EngineCycleType.PressureFed:
                    // Basınç beslemelide türbin spin-up tüpü yoktur; sadece pürj gazı veya kıvılcım/kartuş
                    cycleCartMult = selfIgniting ? 0.14 : 0.48;
                    break;
                case EngineCycleType.Expander:
                    cycleCartMult = selfIgniting ? 0.30 : 0.58;
                    break;
                case EngineCycleType.StagedCombustion:
                    // Ön-yanma odası + ana oda çift senkronize başlatma tüpleri
                    cycleCartMult = selfIgniting ? 0.62 : 1.32;
                    break;
                case EngineCycleType.GasGenerator:
                default:
                    cycleCartMult = selfIgniting ? 0.45 : 1.00;
                    break;
            }

            double unitMassKg = CartridgeUnitBaseMassKg * flowScale * cycleCartMult;
            // İlk dahili uçuş ateşlemesi baz valf/manifold ağırlığı + ilave her (n - 1) ateşleme için tam kartuş/tüp
            return unitMassKg * (0.55 + 1.05 * (ignitionCount - 1));
        }

        /// <summary>
        /// 2. Gaz Kolu (Throttle Floor) Kısma Derinliği Kütle ve Maliyet Çarpanı:
        /// %100 sabit itkide (1.0) ek ceza yoktur; derin kısmalı pintle/çift-orifis enjektör ve
        /// hassas akış kontrol servoları eklendikçe maliyet ve valf kütlesi artar.
        /// </summary>
        public static void ComputeThrottlePenalties(
            float minThrottleFraction,
            out double throttleMassMult,
            out double throttleCostMult)
        {
            double depth = Math.Max(0.0, Math.Min(0.92, 1.0 - minThrottleFraction));
            if (depth <= 0.005)
            {
                throttleMassMult = 1.0;
                throttleCostMult = 1.0;
                return;
            }

            // %10 minimum throttle (depth = 0.90) için ~+%6.5 gövde kütlesi ve ~+%34 üretim maliyeti
            throttleMassMult = 1.0 + 0.075 * Math.Pow(depth, 1.25);
            throttleCostMult = 1.0 + DeepThrottleMaxCostPremium * Math.Pow(depth / 0.90, 1.35);
        }

        /// <summary>
        /// 5. Ayarlanabilir Yanma Süresi (Rated Burn Time) Asimptotik Kütle, Maliyet ve TestLite Overburn Modeli:
        /// Hedeflenen yanma süresi aktif soğutma mimarisinin sert tavanına (maxAllowedBurnSec) yaklaştıkça
        /// ablatif et kalınlığı / soğutma ceketi kütlesi ve üretim maliyeti asimptotik olarak fırlar;
        /// TestLite overBurnTime toleransı ise dik şekilde daralır.
        /// </summary>
        public static void ComputeBurnTimePenalties(
            float requestedBurnSec,
            float maxAllowedBurnSec,
            CoolingArchitectureType coolingType,
            out float thermalLoadRatio,
            out double burnMassMult,
            out double burnCostMult,
            out float overburnMarginSec,
            out double cycleReliabilityStressPenalty)
        {
            float safeMax = Mathf.Max(20f, maxAllowedBurnSec);
            float clampedBurn = Mathf.Clamp(requestedBurnSec, 10f, safeMax);
            float r = Mathf.Clamp01(clampedBurn / safeMax);
            thermalLoadRatio = r;

            // Asimptotik bariyer fonksiyonu: r -> 1.0 iken payda küçülür ve ceza hızla tırmanır
            double denomMass = Math.Max(0.08, 1.0 - BurnMassAsymptoteKappa * r);
            double denomCost = Math.Max(0.06, 1.0 - BurnCostAsymptoteKappa * r);

            // r ≈ 0.35 nominal çalışma noktasında ~1.00x civarında normalize edilir, r -> 1.0 iken ~2.4x kütle ve ~3.8x maliyet!
            burnMassMult = 0.89 + (0.085 / Math.Pow(denomMass, 1.22));
            burnCostMult = 0.87 + (0.095 / Math.Pow(denomCost, 1.42));

            // Katı radyatif / ablatif soğutmada yanma süresi uzadıkça eriyen ablatör katmanı kütleyi biraz daha dik artırır
            if (coolingType == CoolingArchitectureType.SolidRadiativeOrAblative)
            {
                burnMassMult *= (0.96 + 0.16 * r * r);
            }

            // TestLite Overburn Marjı:
            // Güvenli bölgede (r <= 0.5) anma süresinin %38'i kadar medyan overburn toleransı varken,
            // sert tavana (r -> 1.0) dayandığında tolerans %6'ya (min 4 sn) düşer -> süre aşımında dik arıza/patlama!
            float overburnFraction = Mathf.Lerp(0.42f, 0.055f, Mathf.Pow(r, 1.55f));
            overburnMarginSec = Mathf.Max(4.0f, clampedBurn * overburnFraction);

            // Termal tavana (%80+) çok yaklaşıldığında çevrim güvenilirliğinde ısıl yorulma cezası
            cycleReliabilityStressPenalty = r > 0.78f
                ? 0.085 * Math.Pow((r - 0.78) / 0.22, 1.75)
                : 0.0;
        }

        /// <summary>
        /// Baz donanım üretim maliyetini (ateşleme, kısma ve yanma süresi çarpanları uygulanmadan önceki BaseCost) hesaplar.
        /// </summary>
        public static double ComputeBaseHardwareCostFunds(
            double thrustVacKN,
            double pcMPa,
            double eps,
            NozzleType nozzleType,
            EngineCycleType cycle,
            PropellantDefinition prop)
        {
            double cycleCostMult = cycle == EngineCycleType.StagedCombustion ? 2.15 :
                                   cycle == EngineCycleType.Expander ? 1.75 :
                                   cycle == EngineCycleType.GasGenerator ? 1.00 : 0.55;

            double nozzleCostMult = nozzleType == NozzleType.Aerospike ? 1.65 :
                                    nozzleType == NozzleType.Bell ? 1.05 : 0.88;

            double propCostMult = prop != null ? prop.ExoticCostMultiplier : 1.00;
            double pcMult = Math.Pow(Math.Max(0.5, pcMPa) / 7.0, 0.25);
            double epsMult = 1.0 + 0.003 * Math.Max(0.0, eps - 15.0);

            double rawBase = 420.0 * Math.Pow(Math.Max(1.0, thrustVacKN) / 100.0, 0.70);
            return rawBase * cycleCostMult * nozzleCostMult * propCostMult * pcMult * epsMult;
        }

        /// <summary>
        /// RP-1 ModuleTooling kalıplama ve yükseltme maliyet çarpanını hesaplar.
        /// Ateşleme sayısındaki üstel artış, egzotik yakıt ve asimptotik yanma süresi zorluğu RP-1 Tooling bedeline de yansır!
        /// </summary>
        public static float ComputeRP1ToolingMultiplier(
            EngineCycleType cycle,
            PropellantDefinition prop,
            double ignitionCostMult,
            double burnCostMult,
            double throttleCostMult)
        {
            double cycleToolMult = cycle == EngineCycleType.StagedCombustion ? 2.25 :
                                   cycle == EngineCycleType.Expander ? 1.80 :
                                   cycle == EngineCycleType.GasGenerator ? 1.25 : 0.70;

            double propMult = prop != null ? Math.Pow(prop.ExoticCostMultiplier, 0.75) : 1.0;
            // Üstel ateşleme ve termal süre çarpanları kalıp/sertifikasyon yatırımını katlar
            double lifecycleFactor = Math.Pow(Math.Max(0.85, ignitionCostMult), 0.72)
                                     * Math.Pow(Math.Max(0.90, burnCostMult), 0.68)
                                     * Math.Pow(Math.Max(1.0, throttleCostMult), 0.65);

            return (float)Math.Min(45.0, cycleToolMult * propMult * lifecycleFactor);
        }

        public static void ApplyConfigOverrides(ConfigNode rootConfig)
        {
            if (rootConfig == null)
                return;

            ConfigNode econ = rootConfig.GetNode("ECONOMICS");
            if (econ == null)
                return;

            CultureInfo inv = CultureInfo.InvariantCulture;
            double dVal;

            if (double.TryParse(econ.GetValue("alphaPumpedNonHypergolic"), NumberStyles.Float, inv, out dVal))
                AlphaPumpedNonHypergolic = Math.Max(1.01, Math.Min(3.0, dVal));
            if (double.TryParse(econ.GetValue("alphaExpanderCryo"), NumberStyles.Float, inv, out dVal))
                AlphaExpanderCryo = Math.Max(1.01, Math.Min(3.0, dVal));
            if (double.TryParse(econ.GetValue("alphaPumpedHypergolic"), NumberStyles.Float, inv, out dVal))
                AlphaPumpedHypergolic = Math.Max(1.01, Math.Min(3.0, dVal));
            if (double.TryParse(econ.GetValue("alphaPressureFedHypergolic"), NumberStyles.Float, inv, out dVal))
                AlphaPressureFedHypergolic = Math.Max(1.005, Math.Min(2.0, dVal));
            if (double.TryParse(econ.GetValue("groundOnlyCostFactor"), NumberStyles.Float, inv, out dVal))
                GroundOnlyCostFactor = Math.Max(0.50, Math.Min(1.0, dVal));
            if (double.TryParse(econ.GetValue("cartridgeUnitBaseMassKg"), NumberStyles.Float, inv, out dVal))
                CartridgeUnitBaseMassKg = Math.Max(0.1, Math.Min(50.0, dVal));
            if (double.TryParse(econ.GetValue("burnMassAsymptoteKappa"), NumberStyles.Float, inv, out dVal))
                BurnMassAsymptoteKappa = Math.Max(0.40, Math.Min(0.96, dVal));
            if (double.TryParse(econ.GetValue("burnCostAsymptoteKappa"), NumberStyles.Float, inv, out dVal))
                BurnCostAsymptoteKappa = Math.Max(0.40, Math.Min(0.97, dVal));
            if (double.TryParse(econ.GetValue("deepThrottleMaxCostPremium"), NumberStyles.Float, inv, out dVal))
                DeepThrottleMaxCostPremium = Math.Max(0.0, Math.Min(2.0, dVal));
        }
    }
}
