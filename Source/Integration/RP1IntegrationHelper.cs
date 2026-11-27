using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using ROProceduralEngine.Data;
using UnityEngine;

namespace ROProceduralEngine.Integration
{
    /// <summary>
    /// RealFuels (ModuleEnginesRF & ModuleEngineConfigs - literalZeroIgnitions & 1/2/3 bileşenli yakıtlar),
    /// TestLite (ModuleTestLite - ratedBurnTime, dik overBurnTime, reliabilityCurve & ignitionCurve)
    /// ve RP-1 (RP0.ModuleTooling / ToolingDatabase) ile çalışma zamanı senkronizasyon köprüsü.
    /// </summary>
    public static class RP1IntegrationHelper
    {
        private const BindingFlags AllInstanceFlags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        private static readonly List<PropellantResourceRatio> _propBuffer = new List<PropellantResourceRatio>(4);

        /// <summary>
        /// 1. RealFuels (ModuleEnginesRF / ModuleEngineConfigs) ve Stock ModuleEnginesFX parametrelerini senkronize eder.
        /// </summary>
        public static bool SyncRealFuelsAndEngineModule(
            Part part,
            EnginePerformanceResult perf,
            PropellantMixtureType mixtureType,
            float massOFRatio,
            string thrustTransformName)
        {
            PropellantDefinition propDef = EnginePropellantDatabase.Get(mixtureType);
            EnginePropellantDatabase.ComputeNormalizedPropellantRatios(propDef, massOFRatio, _propBuffer);

            FloatCurve atmoCurve = BuildAtmosphereCurve(perf.IspVacSec, perf.IspSLSec);
            bool isRoMode = ROProceduralEngine.Managers.RP1TechManager.IsRssRoMode;
            float maxMassFlowTonsPerSec = perf.MassFlowRateKgPerSec * 0.001f;
            float effectiveMinThrottle = isRoMode ? perf.MinThrottleFraction : 0.0f;
            float minThrustKN = isRoMode ? (perf.ThrustVacKN * effectiveMinThrottle) : 0.0f;

            // A) ModuleEngineConfigs (RealFuels aktif CONFIG düğümü + literalZeroIgnitions)
            bool mecHandlesMass = isRoMode && SyncModuleEngineConfigs(
                part, perf, propDef, _propBuffer, minThrustKN);

            // B) Doğrudan ModuleEngines / ModuleEnginesFX / ModuleEnginesRF senkronizasyonu
            ModuleEngines engineMod = part.FindModuleImplementing<ModuleEngines>();
            if (engineMod != null)
            {
                engineMod.thrustVectorTransformName = thrustTransformName;
                engineMod.maxThrust = perf.ThrustVacKN;
                engineMod.minThrust = minThrustKN;
                engineMod.atmosphereCurve = atmoCurve;
                engineMod.g = 9.80665f;
                engineMod.maxFuelFlow = maxMassFlowTonsPerSec;
                engineMod.minFuelFlow = isRoMode ? (maxMassFlowTonsPerSec * effectiveMinThrottle) : 0.0f;
                engineMod.throttleLocked = false;

                ConfigNode propContainer = BuildPropellantsConfigNode(_propBuffer, isRoMode && perf.IsPressureFed);

                engineMod.propellants.Clear();
                foreach (ConfigNode pNode in propContainer.GetNodes("PROPELLANT"))
                {
                    var p = new Propellant();
                    p.Load(pNode);
                    engineMod.propellants.Add(p);
                }
                engineMod.SetupPropellant();

                ApplyModuleEnginesRFFields(engineMod, perf, propDef);
            }

            return mecHandlesMass;
        }

        private static bool SyncModuleEngineConfigs(
            Part part,
            EnginePerformanceResult perf,
            PropellantDefinition propDef,
            List<PropellantResourceRatio> propRatios,
            float minThrustKN)
        {
            PartModule mec = FindModuleByName(part, "ModuleEngineConfigs");
            if (mec == null)
                return false;

            Type mecType = mec.GetType();

            // literalZeroIgnitions = true -> ignitions = 0 değerini sonsuz ateşleme yerine "Ground-Only (Yalnızca Rampa)" yapar!
            SetFieldOrPropertySafe(mec, mecType, "literalZeroIgnitions", true);

            FieldInfo origMassField = mecType.GetField("origMass", AllInstanceFlags);
            if (origMassField != null)
                origMassField.SetValue(mec, perf.DryMassTons);

            FieldInfo configsField = mecType.GetField("configs", AllInstanceFlags);
            FieldInfo activeConfigNameField = mecType.GetField("configuration", AllInstanceFlags);
            string activeCfgName = activeConfigNameField != null
                ? (activeConfigNameField.GetValue(mec) as string)
                : "ProceduralRO-Active";

            IList configsList = configsField != null ? (configsField.GetValue(mec) as IList) : null;
            if (configsList != null && configsList.Count > 0)
            {
                ConfigNode targetNode = null;
                foreach (object item in configsList)
                {
                    var cn = item as ConfigNode;
                    if (cn != null && (cn.GetValue("name") == activeCfgName || targetNode == null))
                        targetNode = cn;
                }

                if (targetNode != null)
                {
                    PopulateRFConfigNode(targetNode, activeCfgName, perf, propRatios, minThrustKN);

                    MethodInfo setCfgMethod = mecType.GetMethod(
                        "SetConfiguration",
                        AllInstanceFlags,
                        null,
                        new[] { typeof(string), typeof(bool) },
                        null);

                    if (setCfgMethod != null)
                    {
                        setCfgMethod.Invoke(mec, new object[] { targetNode.GetValue("name"), false });
                    }
                }
            }

            return origMassField != null;
        }

        private static void PopulateRFConfigNode(
            ConfigNode node,
            string configName,
            EnginePerformanceResult perf,
            List<PropellantResourceRatio> propRatios,
            float minThrustKN)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;

            node.SetValue("name", string.IsNullOrEmpty(configName) ? "ProceduralRO-Active" : configName, true);
            node.SetValue("minThrust", minThrustKN.ToString("F3", inv), true);
            node.SetValue("maxThrust", perf.ThrustVacKN.ToString("F3", inv), true);
            node.SetValue("ratedBurnTime", perf.RatedBurnTimeSec.ToString("F0", inv), true);
            node.SetValue("ratedContinuousBurnTime", perf.RatedBurnTimeSec.ToString("F0", inv), true);
            node.SetValue("heatProduction", "100", true);
            node.SetValue("massMult", "1.0", true);
            node.SetValue("cost", "0", true); // Maliyet IPartCostModifier (ModuleProceduralEngine) üzerinden tam aktarılır
            node.SetValue("ullage", perf.RequiresUllage ? "True" : "False", true);
            node.SetValue("pressureFed", perf.IsPressureFed ? "True" : "False", true);
            node.SetValue("ignitions", perf.MaxIgnitions.ToString(inv), true);

            node.RemoveNodes("PROPELLANT");
            ConfigNode props = BuildPropellantsConfigNode(propRatios, perf.IsPressureFed);
            foreach (ConfigNode p in props.GetNodes("PROPELLANT"))
                node.AddNode(p);

            node.RemoveNodes("atmosphereCurve");
            ConfigNode curveNode = node.AddNode("atmosphereCurve");
            curveNode.AddValue("key", string.Format(inv, "0 {0:F2}", perf.IspVacSec));
            curveNode.AddValue("key", string.Format(inv, "1 {0:F2}", perf.IspSLSec));
            curveNode.AddValue("key", "12 0.01");
        }

        private static void ApplyModuleEnginesRFFields(
            ModuleEngines engineMod,
            EnginePerformanceResult perf,
            PropellantDefinition propDef)
        {
            Type t = engineMod.GetType();
            if (t.Name != "ModuleEnginesRF")
                return;

            SetFieldOrPropertySafe(engineMod, t, "ullage", perf.RequiresUllage);
            SetFieldOrPropertySafe(engineMod, t, "pressureFed", perf.IsPressureFed);
            SetFieldOrPropertySafe(engineMod, t, "ignitions", perf.MaxIgnitions);
            SetFieldOrPropertySafe(engineMod, t, "reignitable", perf.MaxIgnitions > 1);
            SetFieldOrPropertySafe(engineMod, t, "ratedBurnTime", (double)perf.RatedBurnTimeSec);
            SetFieldOrPropertySafe(engineMod, t, "ratedContinuousBurnTime", (double)perf.RatedBurnTimeSec);
            if (propDef != null)
                SetFieldOrPropertySafe(engineMod, t, "chamberNominalTemp", propDef.BaseChamberTempK);

            // Editörde ve uçuş öncesi rampada kalan ateşleme sayısını senkronize tut
            if (HighLogic.LoadedSceneIsEditor || !engineMod.EngineIgnited)
            {
                SetFieldOrPropertySafe(engineMod, t, "ignitionsAvailable", perf.MaxIgnitions);
            }
        }

        /// <summary>
        /// 2. ModuleGimbal eksenini ve maksimum sapma açısını prosedürel GimbalPivot ile senkronize eder.
        /// </summary>
        public static void SyncGimbalModule(Part part, Transform gimbalPivot, float gimbalRangeDeg)
        {
            ModuleGimbal gimbal = part.FindModuleImplementing<ModuleGimbal>();
            if (gimbal == null)
                return;

            gimbal.gimbalTransformName = gimbalPivot.name;
            gimbal.gimbalRange = Mathf.Max(0f, gimbalRangeDeg);
            gimbal.gimbalRangeXP = gimbal.gimbalRange;
            gimbal.gimbalRangeXN = gimbal.gimbalRange;
            gimbal.gimbalRangeYP = gimbal.gimbalRange;
            gimbal.gimbalRangeYN = gimbal.gimbalRange;
            gimbal.enableRoll = false;
            gimbal.gimbalLock = gimbalRangeDeg < 0.05f;

            if (gimbal.gimbalTransforms == null)
                gimbal.gimbalTransforms = new List<Transform>();
            else
                gimbal.gimbalTransforms.Clear();

            gimbal.gimbalTransforms.Add(gimbalPivot);

            if (gimbal.initRots == null)
                gimbal.initRots = new List<Quaternion>();
            else
                gimbal.initRots.Clear();

            gimbal.initRots.Add(gimbalPivot.localRotation);
        }

        /// <summary>
        /// 3. TestLite (ModuleTestLite) ve TestFlight entegrasyonu:
        /// Kullanıcı tanımlı ratedBurnTime, soğutma sınırına yaklaştıkça daralan dik overBurnTime,
        /// veri birimi (0..10,000 DU) bazlı reliabilityCurve ve ignitionCurve eğrilerini canlı yazar.
        /// </summary>
        public static void SyncTestLiteModule(Part part, EnginePerformanceResult perf, string activeConfigName)
        {
            PartModule testLite = FindModuleByName(part, "ModuleTestLite");
            if (testLite != null)
            {
                Type tlType = testLite.GetType();
                double burnSec = Math.Max(15.0, perf.RatedBurnTimeSec);
                double overburnSec = Math.Max(4.0, perf.OverburnMarginSec);
                double dataRate = 640.0 / burnSec; // TestLite stealTF.cfg standardı (160s yanmada 4 DU/s)

                // Saniye başına arıza olasılığı: failChance = (1 - cycleReliability) / ratedBurnTime
                double failStart = Math.Max(1e-6, (1.0 - perf.CycleReliabilityStart) / burnSec);
                double failEnd = Math.Max(2e-7, (1.0 - perf.CycleReliabilityEnd) / burnSec);

                FloatCurve relCurve = BuildTestLiteKinkCurve((float)failStart, (float)failEnd);
                FloatCurve ignCurve = BuildTestLiteKinkCurve(perf.IgnitionReliabilityStart, perf.IgnitionReliabilityEnd);

                SetFieldOrPropertySafe(testLite, tlType, "configuration",
                    string.IsNullOrEmpty(activeConfigName) ? "ProceduralRO-Active" : activeConfigName);
                SetFieldOrPropertySafe(testLite, tlType, "ratedBurnTime", burnSec);
                SetFieldOrPropertySafe(testLite, tlType, "ratedContinuousBurnTime", burnSec);
                SetFieldOrPropertySafe(testLite, tlType, "overBurnTime", overburnSec);
                SetFieldOrPropertySafe(testLite, tlType, "dataRate", dataRate);
                SetFieldOrPropertySafe(testLite, tlType, "reliabilityCurve", relCurve);
                SetFieldOrPropertySafe(testLite, tlType, "ignitionCurve", ignCurve);

                // ModuleTestLite dahili arıza oranı ve MTBF metinlerini anında yenile
                try
                {
                    FieldInfo initField = tlType.GetField("initialised", AllInstanceFlags);
                    bool isInit = initField != null && initField.GetValue(testLite) is bool && (bool)initField.GetValue(testLite);

                    if (!isInit)
                    {
                        MethodInfo initMethod = tlType.GetMethod("Initialise", AllInstanceFlags, null, Type.EmptyTypes, null);
                        if (initMethod != null)
                            initMethod.Invoke(testLite, null);
                    }
                    else
                    {
                        MethodInfo updFail = tlType.GetMethod("updateFailureRate", AllInstanceFlags, null, Type.EmptyTypes, null);
                        MethodInfo updMtbf = tlType.GetMethod("updateMTBF", AllInstanceFlags, null, Type.EmptyTypes, null);
                        if (updFail != null) updFail.Invoke(testLite, null);
                        if (updMtbf != null) updMtbf.Invoke(testLite, null);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ROProceduralEngine] ModuleTestLite refresh warning: " + ex.Message);
                }

                return;
            }

            // Eski TestFlight uyumluluğu (TestFlightCore yüklüyse)
            PartModule tfInterop = FindModuleByName(part, "TestFlightInterop");
            if (tfInterop != null)
            {
                Type tfType = tfInterop.GetType();
                MethodInfo addVal = tfType.GetMethod("AddInteropValue", AllInstanceFlags);
                if (addVal != null)
                {
                    CultureInfo inv = CultureInfo.InvariantCulture;
                    addVal.Invoke(tfInterop, new object[] { "ratedBurnTime", perf.RatedBurnTimeSec.ToString("F0", inv), "ROProceduralEngine" });
                    addVal.Invoke(tfInterop, new object[] { "ignitionReliabilityStart", perf.IgnitionReliabilityStart.ToString("F4", inv), "ROProceduralEngine" });
                    addVal.Invoke(tfInterop, new object[] { "cycleReliabilityStart", perf.CycleReliabilityStart.ToString("F4", inv), "ROProceduralEngine" });
                }
            }
        }

        /// <summary>
        /// TestLite stealTF.cfg ile birebir aynı 3-anahtarlı (0 DU -> 2250 DU Kink -> 10000 DU)
        /// güvenilirlik / arıza eğrisini üretir.
        /// </summary>
        private static FloatCurve BuildTestLiteKinkCurve(float startVal, float endVal)
        {
            const float kinkH = 0.25f;
            const float kinkV = 0.75f;
            const float kinkW = 0.50f;

            float x1 = 0f;
            float y1 = startVal;

            float x2 = 1000f + kinkH * 5000f; // 2250 DU
            float y2 = startVal + (endVal - startVal) * kinkV;

            float x3 = 10000f;
            float y3 = endVal;

            float tanBase = (endVal - startVal) * 0.0001f * kinkW;
            float tanEndLinear = ((y3 - y2) / (x3 - x2)) * (1f - kinkW);
            float tan2 = tanBase + tanEndLinear;
            float tan1 = (y2 - y1) / Mathf.Max(1f, x2 - x1);

            var curve = new FloatCurve();
            curve.Add(x1, y1, tan1, tan1);
            curve.Add(x2, y2, tan2, tan2);
            curve.Add(x3, y3, 0f, 0f);
            return curve;
        }

        /// <summary>
        /// 4. RP-1 ModuleTooling entegrasyonu:
        /// Üstel ateşleme maliyeti, asimptotik yanma süresi zorluğu ve egzotik yakıt çarpanını
        /// RP-1'in ModuleTooling (ModuleToolingDiamLen) yatırım hesabına doğrudan yansıtır.
        /// </summary>
        public static float SyncRP1Tooling(
            Part part,
            EnginePerformanceResult perf,
            EngineCycleType cycleType,
            out bool isRP1ToolingPresent,
            out bool isCurrentlyTooled)
        {
            isRP1ToolingPresent = false;
            isCurrentlyTooled = false;

            PartModule toolingMod = FindToolingModule(part);
            if (toolingMod == null)
            {
                return EstimateStandaloneToolingCost(perf);
            }

            isRP1ToolingPresent = true;
            Type tType = toolingMod.GetType();

            float toolMult = Mathf.Max(0.5f, perf.ToolingCostMultiplier);

            SetFieldOrPropertySafe(toolingMod, tType, "toolingType",
                string.Format("ProcEngine_{0}", cycleType));
            SetFieldOrPropertySafe(toolingMod, tType, "untooledMultiplier", 0.35f * toolMult);
            SetFieldOrPropertySafe(toolingMod, tType, "finalToolingCostMultiplier", 1.15f * toolMult);

            SetFieldOrPropertySafe(toolingMod, tType, "diam1", perf.MaxOuterDiameterM);
            SetFieldOrPropertySafe(toolingMod, tType, "diameter", perf.MaxOuterDiameterM);
            SetFieldOrPropertySafe(toolingMod, tType, "length", perf.TotalEngineHeightM);

            MethodInfo isUnlockedMethod = tType.GetMethod("IsUnlocked", AllInstanceFlags);
            if (isUnlockedMethod != null && isUnlockedMethod.GetParameters().Length == 0)
            {
                object res = isUnlockedMethod.Invoke(toolingMod, null);
                if (res is bool)
                    isCurrentlyTooled = (bool)res;
            }

            MethodInfo getCostMethod = tType.GetMethod("GetToolingCost", AllInstanceFlags);
            if (getCostMethod != null && getCostMethod.GetParameters().Length == 0)
            {
                object costObj = getCostMethod.Invoke(toolingMod, null);
                if (costObj is float)
                    return (float)costObj;
            }

            return EstimateStandaloneToolingCost(perf);
        }

        private static float EstimateStandaloneToolingCost(EnginePerformanceResult perf)
        {
            float baseMult = 8.0f * Mathf.Max(0.6f, perf.ToolingCostMultiplier / 1.25f);
            float geomFactor = 1f + 0.65f * perf.MaxOuterDiameterM * perf.TotalEngineHeightM;
            return Mathf.Round(perf.BaseHardwareCostFunds * baseMult * Mathf.Pow(geomFactor, 0.35f));
        }

        private static ConfigNode BuildPropellantsConfigNode(
            List<PropellantResourceRatio> propRatios,
            bool isPressureFed)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            var root = new ConfigNode("PROPELLANTS_HOLDER");

            for (int i = 0; i < propRatios.Count; i++)
            {
                PropellantResourceRatio pr = propRatios[i];
                ConfigNode pNode = root.AddNode("PROPELLANT");
                pNode.AddValue("name", pr.ResourceName);
                pNode.AddValue("ratio", pr.VolumeRatio.ToString("F6", inv));
                pNode.AddValue("DrawGauge", pr.DrawGauge ? "True" : "False");
            }

            // Basınç beslemeli motorlarda RO standardı Helium basınçlandırma gazı
            if (isPressureFed && PartResourceLibrary.Instance != null &&
                PartResourceLibrary.Instance.GetDefinition("Helium") != null)
            {
                ConfigNode pressGas = root.AddNode("PROPELLANT");
                pressGas.AddValue("name", "Helium");
                pressGas.AddValue("ratio", "15.0");
                pressGas.AddValue("ignoreForIsp", "True");
            }

            return root;
        }

        private static FloatCurve BuildAtmosphereCurve(float ispVac, float ispSL)
        {
            var curve = new FloatCurve();
            float slope01 = ispSL - ispVac;
            curve.Add(0f, ispVac, 0f, slope01);
            curve.Add(1f, ispSL, slope01, -ispSL * 0.12f);
            curve.Add(10f, 0.01f, 0f, 0f);
            return curve;
        }

        private static PartModule FindModuleByName(Part part, string moduleClassName)
        {
            if (part == null || part.Modules == null)
                return null;

            int count = part.Modules.Count;
            for (int i = 0; i < count; i++)
            {
                PartModule pm = part.Modules[i];
                if (pm != null && pm.moduleName == moduleClassName)
                    return pm;
            }
            return null;
        }

        private static PartModule FindToolingModule(Part part)
        {
            if (part == null || part.Modules == null)
                return null;

            int count = part.Modules.Count;
            for (int i = 0; i < count; i++)
            {
                PartModule pm = part.Modules[i];
                if (pm == null) continue;

                Type t = pm.GetType();
                while (t != null && t != typeof(PartModule))
                {
                    if (t.Name == "ModuleTooling" || t.Name.StartsWith("ModuleTooling", StringComparison.Ordinal))
                        return pm;
                    t = t.BaseType;
                }
            }
            return null;
        }

        private static void SetFieldOrPropertySafe(object target, Type type, string memberName, object value)
        {
            try
            {
                FieldInfo fi = type.GetField(memberName, AllInstanceFlags);
                if (fi != null && fi.FieldType.IsAssignableFrom(value.GetType()))
                {
                    fi.SetValue(target, value);
                    return;
                }

                PropertyInfo pi = type.GetProperty(memberName, AllInstanceFlags);
                if (pi != null && pi.CanWrite && pi.PropertyType.IsAssignableFrom(value.GetType()))
                {
                    pi.SetValue(target, value, null);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning(string.Format("[ROProceduralEngine] Reflection atama uyarısı ({0}.{1}): {2}",
                    type.Name, memberName, ex.Message));
            }
        }
    }
}
