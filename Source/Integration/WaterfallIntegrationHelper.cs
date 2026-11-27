using System;
using System.Collections;
using System.Globalization;
using System.Reflection;
using ROProceduralEngine.Data;
using UnityEngine;

namespace ROProceduralEngine.Integration
{
    /// <summary>
    /// Aktif yakıt kombinasyonu ve karışım oranına (O/F) göre seçilen Waterfall alev profilini
    /// ve UI (Detailed Menu / 2D Blueprint) renk önizlemesini taşır.
    /// </summary>
    public struct WaterfallPlumeVisualInfo
    {
        public string ProfileLabel;
        public string MainTemplateName;
        public string GlowTemplateName;
        public float MainIntrinsicDiameterM;
        public Color PlumeOuterColor;
        public Color PlumeCoreColor;
        public bool IsWaterfallInstalled;
    }

    /// <summary>
    /// 17 farklı RealFuels yakıt kombinasyonu (Alkol, Kerolox, RG-1, Syntin, Hipergolikler,
    /// Kriyojenikler, Flor bazlılar, Zümrüt Yeşili Pentaboran, HTP/Hidrazin Monoprop ve Alüminyum Slurry)
    /// için Waterfall (ModuleWaterfallFX) dinamik alev şablonu, renk ve ölçekleme köprüsü.
    /// </summary>
    public static class WaterfallIntegrationHelper
    {
        private const BindingFlags AllFlags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private struct TemplateCandidate
        {
            public readonly string Name;
            public readonly float IntrinsicDiameterM;
            public readonly string RotationEuler;

            public TemplateCandidate(string name, float intrinsicDiameterM, string rotationEuler = "0, 0, 0")
            {
                Name = name;
                IntrinsicDiameterM = intrinsicDiameterM;
                RotationEuler = rotationEuler;
            }
        }

        private static bool _reflectionLookedUp;
        private static Type _waterfallModuleType;
        private static FieldInfo _wfConfigField;
        private static FieldInfo _wfTemplatesNodesField;
        private static FieldInfo _wfEffectsNodesField;
        private static FieldInfo _wfStartedField;
        private static MethodInfo _wfInitializeMethod;
        private static FieldInfo _wfLibraryField;

        private static void EnsureReflectionInitialized()
        {
            if (_reflectionLookedUp)
                return;

            _reflectionLookedUp = true;

            try
            {
                var assemblies = AssemblyLoader.loadedAssemblies;
                if (assemblies == null)
                    return;

                for (int i = 0; i < assemblies.Count; i++)
                {
                    Assembly asm = assemblies[i].assembly;
                    if (asm == null)
                        continue;

                    string asmName = asm.GetName().Name;
                    if (!string.Equals(asmName, "Waterfall", StringComparison.OrdinalIgnoreCase))
                        continue;

                    _waterfallModuleType = asm.GetType("Waterfall.ModuleWaterfallFX", false);
                    Type templatesStaticType = asm.GetType("Waterfall.WaterfallTemplates", false);

                    if (_waterfallModuleType != null)
                    {
                        _wfConfigField = _waterfallModuleType.GetField("config", AllFlags);
                        _wfTemplatesNodesField = _waterfallModuleType.GetField("templatesNodes", AllFlags);
                        _wfEffectsNodesField = _waterfallModuleType.GetField("effectsNodes", AllFlags);
                        _wfStartedField = _waterfallModuleType.GetField("started", AllFlags);
                        _wfInitializeMethod = _waterfallModuleType.GetMethod("Initialize", AllFlags, null, Type.EmptyTypes, null);
                    }

                    if (templatesStaticType != null)
                    {
                        _wfLibraryField = templatesStaticType.GetField("Library", AllFlags);
                    }
                    break;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ROProceduralEngine] Waterfall reflection lookup warning: " + ex.Message);
            }
        }

        public static bool IsWaterfallAvailable()
        {
            EnsureReflectionInitialized();
            return _waterfallModuleType != null;
        }

        public static WaterfallPlumeVisualInfo EvaluatePlumeVisuals(
            PropellantMixtureType mixtureType,
            float mixtureRatioOF,
            EngineCycleType cycleType,
            NozzleType nozzleType,
            float expansionRatio)
        {
            EnsureReflectionInitialized();
            PropellantDefinition propDef = EnginePropellantDatabase.Get(mixtureType);
            float ofNorm = propDef.IsMonopropellant
                ? 0.5f
                : Mathf.InverseLerp((float)propDef.MinOFRatio, (float)propDef.MaxOFRatio, mixtureRatioOF);

            bool isUpperBell = expansionRatio > 28f && nozzleType != NozzleType.Aerospike;

            TemplateCandidate mainCand;
            TemplateCandidate glowCand;
            string label;
            Color outerCol;
            Color coreCol;

            switch (mixtureType)
            {
                // =====================================================================
                // 1. ETHANOL75 / LOX (ALCOLOX - V-2 / REDSTONE SOLUK PEMBE-ALTIN ALEV)
                // =====================================================================
                case PropellantMixtureType.Ethanol75LOX:
                {
                    mainCand = expansionRatio > 18f && nozzleType != NozzleType.Aerospike
                        ? PickAvailable(
                            new TemplateCandidate("waterfall-ethalox-sustainer-1", 1.200f),
                            new TemplateCandidate("waterfall-alcolox-lower-2", 1.427f),
                            new TemplateCandidate("waterfall-alcolox-lower-1", 1.427f))
                        : PickAvailable(
                            new TemplateCandidate("waterfall-alcolox-lower-1", 1.427f),
                            new TemplateCandidate("waterfall-alcolox-lower-2", 1.427f),
                            new TemplateCandidate("waterfall-kerolox-lower-1", 0.500f));

                    glowCand = new TemplateCandidate("waterfall-nozzle-glow-orange-1", 1.200f);
                    label = "Alcolox (Pale Amber-Rose)";
                    outerCol = Color.Lerp(new Color(0.95f, 0.52f, 0.34f, 0.70f), new Color(0.98f, 0.72f, 0.45f, 0.74f), ofNorm);
                    coreCol = new Color(1.00f, 0.94f, 0.82f, 0.94f);
                    break;
                }

                // =====================================================================
                // 2. RG-1 / LOX & SYNTIN / LOX (RD-170 / SOYUZ-U2 YOĞUN HİDROKARBONLAR)
                // =====================================================================
                case PropellantMixtureType.RG1LOX:
                case PropellantMixtureType.SyntinLOX:
                {
                    bool isSyntin = (mixtureType == PropellantMixtureType.SyntinLOX);
                    mainCand = isUpperBell
                        ? PickAvailable(
                            new TemplateCandidate("waterfall-kerolox-upper-3", 0.609f),
                            new TemplateCandidate("waterfall-kerolox-upper-1", 0.504f))
                        : PickAvailable(
                            new TemplateCandidate("waterfall-kerolox-lower-RD170-1", 0.504f),
                            new TemplateCandidate("waterfall-kerolox-sustainer-2", 0.504f),
                            new TemplateCandidate("waterfall-kerolox-lower-4", 0.504f));

                    glowCand = new TemplateCandidate("waterfall-nozzle-glow-yellow-1", 1.200f);
                    label = isSyntin ? "Syntin/LOX ( Brilliant White-Gold)" : "RG-1/LOX (RD-170 Intense Gold)";
                    outerCol = isSyntin
                        ? Color.Lerp(new Color(1.00f, 0.62f, 0.18f, 0.80f), new Color(0.92f, 0.82f, 0.42f, 0.82f), ofNorm)
                        : Color.Lerp(new Color(1.00f, 0.50f, 0.14f, 0.78f), new Color(1.00f, 0.76f, 0.24f, 0.80f), ofNorm);
                    coreCol = new Color(1.00f, 0.98f, 0.86f, 0.98f);
                    break;
                }

                // =====================================================================
                // 3. HYDROLOX (LH2 / LOX - ŞEFFAF BUZ MAVİSİ UV)
                // =====================================================================
                case PropellantMixtureType.Hydrolox:
                {
                    bool isOxRich = mixtureRatioOF > 5.85f;
                    if (isUpperBell)
                    {
                        mainCand = PickAvailable(
                            new TemplateCandidate("rowaterfall-hydrolox-upper-1", 1.192f),
                            new TemplateCandidate("waterfall-hydrolox-upper-1", 1.200f));
                        label = "Hydrolox Vac (UV-Blue)";
                    }
                    else if (cycleType == EngineCycleType.StagedCombustion && !isOxRich)
                    {
                        mainCand = PickAvailable(
                            new TemplateCandidate("waterfall-hydrolox-rs25-1", 1.536f),
                            new TemplateCandidate("rowaterfall-hydrolox-ssme", 1.536f),
                            new TemplateCandidate("waterfall-hydrolox-lower-3", 1.536f));
                        label = "Hydrolox SSME (Ice-Blue)";
                    }
                    else
                    {
                        mainCand = PickAvailable(
                            isOxRich
                                ? new TemplateCandidate("waterfall-hydrolox-lower-2", 1.536f)
                                : new TemplateCandidate("waterfall-hydrolox-lower-3", 1.536f),
                            new TemplateCandidate("waterfall-hydrolox-lower-2", 1.536f));
                        label = isOxRich ? "Hydrolox (Warm Cryo-Blue)" : "Hydrolox (Deep Cryo-Blue)";
                    }

                    glowCand = isOxRich
                        ? PickAvailable(
                            new TemplateCandidate("rowaterfall-glow-hydrolox-red-blue", 1.200f),
                            new TemplateCandidate("waterfall-nozzle-glow-blue-1", 1.200f))
                        : PickAvailable(
                            new TemplateCandidate("rowaterfall-glow-hydrolox-blue", 1.200f),
                            new TemplateCandidate("waterfall-nozzle-glow-blue-1", 1.200f));

                    outerCol = Color.Lerp(new Color(0.16f, 0.56f, 1.00f, 0.68f), new Color(0.45f, 0.78f, 1.00f, 0.72f), ofNorm);
                    coreCol = Color.Lerp(new Color(0.75f, 0.92f, 1.00f, 0.92f), new Color(0.96f, 0.96f, 1.00f, 0.96f), ofNorm);
                    break;
                }

                // =====================================================================
                // 4. METHALOX (CH4 / LOX - MOR-EFLATUN / CAMGÖBEĞİ MACH ELMASLARI)
                // =====================================================================
                case PropellantMixtureType.Methalox:
                {
                    bool isFuelRich = mixtureRatioOF < 3.30f;
                    mainCand = isUpperBell
                        ? PickAvailable(
                            new TemplateCandidate("waterfall-methalox-upper-raptor-1", 1.200f),
                            new TemplateCandidate("waterfall-methalox-upper-1", 1.200f))
                        : PickAvailable(
                            isFuelRich
                                ? new TemplateCandidate("waterfall-methalox-lower-raptor-1", 1.200f)
                                : new TemplateCandidate("waterfall-methalox-lower-BE4-1", 1.200f),
                            new TemplateCandidate("waterfall-methalox-lower-raptor-1", 1.200f));

                    glowCand = isFuelRich
                        ? PickAvailable(
                            new TemplateCandidate("rowaterfall-glow-methalox-purple", 1.200f),
                            new TemplateCandidate("waterfall-nozzle-glow-blue-1", 1.200f))
                        : PickAvailable(
                            new TemplateCandidate("rowaterfall-glow-methalox-blue", 1.200f),
                            new TemplateCandidate("waterfall-nozzle-glow-blue-1", 1.200f));

                    label = isUpperBell ? "Methalox Vac (Violet-Blue)" : (isFuelRich ? "Methalox (Violet-Magenta)" : "Methalox (Indigo-Cyan)");
                    outerCol = Color.Lerp(new Color(0.64f, 0.28f, 0.98f, 0.74f), new Color(0.26f, 0.68f, 1.00f, 0.74f), ofNorm);
                    coreCol = Color.Lerp(new Color(0.94f, 0.78f, 1.00f, 0.95f), new Color(0.82f, 0.96f, 1.00f, 0.95f), ofNorm);
                    break;
                }

                // =====================================================================
                // 5. HİPERGOLİKLER (UDMH/NTO, AEROZINE50/NTO, MMH/MON3)
                // =====================================================================
                case PropellantMixtureType.UDMHNTO:
                {
                    bool isUpper = expansionRatio > 22f && nozzleType != NozzleType.Aerospike;
                    mainCand = isUpper
                        ? PickAvailable(
                            new TemplateCandidate("rowaterfall-hypergolic-udmh-nto-upper-1", 1.346f),
                            new TemplateCandidate("waterfall-hypergolic-UDMH-NTO-upper-1", 1.320f),
                            new TemplateCandidate("waterfall-hypergolic-aerozine50-upper-1", 1.290f))
                        : PickAvailable(
                            new TemplateCandidate("rowaterfall-hypergolic-rd275", 1.111f),
                            new TemplateCandidate("waterfall-hypergolic-UDMH-NTO-lower-1", 1.172f),
                            new TemplateCandidate("waterfall-hypergolic-aerozine50-lower-1", 1.200f));

                    glowCand = PickAvailable(
                        new TemplateCandidate("rowaterfall-glow-hypergolic-az50", 1.200f),
                        new TemplateCandidate("waterfall-nozzle-glow-orange-1", 1.200f));
                    label = isUpper ? "UDMH/NTO Vac (Red-Salmon)" : "UDMH/NTO RD-275 (Deep Amber)";
                    outerCol = Color.Lerp(new Color(0.96f, 0.34f, 0.18f, 0.75f), new Color(0.94f, 0.56f, 0.32f, 0.72f), ofNorm);
                    coreCol = new Color(1.00f, 0.88f, 0.70f, 0.95f);
                    break;
                }

                case PropellantMixtureType.MMHMON3:
                {
                    bool isUpper = expansionRatio > 20f && nozzleType != NozzleType.Aerospike;
                    mainCand = isUpper
                        ? PickAvailable(
                            new TemplateCandidate("waterfall-hypergolic-white-upper-1", 1.290f),
                            new TemplateCandidate("waterfall-hypergolic-aerozine50-upper-1", 1.290f))
                        : PickAvailable(
                            new TemplateCandidate("rowaterfall-hypergolic-superdraco", 1.427f),
                            new TemplateCandidate("waterfall-hypergolic-aerozine50-lower-1", 1.200f));

                    glowCand = PickAvailable(
                        new TemplateCandidate("rowaterfall-glow-hypergolic-white", 1.200f),
                        new TemplateCandidate("waterfall-nozzle-glow-white-1", 1.200f));
                    label = isUpper ? "MMH/MON3 OMS (Ghost White)" : "MMH/MON3 (SuperDraco Amber)";
                    outerCol = isUpper
                        ? new Color(0.85f, 0.86f, 0.96f, 0.68f)
                        : new Color(0.98f, 0.48f, 0.16f, 0.76f);
                    coreCol = new Color(1.00f, 0.98f, 0.95f, 0.95f);
                    break;
                }

                case PropellantMixtureType.Hypergolic:
                {
                    bool isUpper = expansionRatio > 22f && nozzleType != NozzleType.Aerospike;
                    bool isHighOF = mixtureRatioOF > 1.92f;
                    mainCand = isUpper
                        ? (isHighOF
                            ? PickAvailable(
                                new TemplateCandidate("waterfall-hypergolic-white-upper-1", 1.290f),
                                new TemplateCandidate("waterfall-hypergolic-aerozine50-upper-1", 1.290f))
                            : PickAvailable(
                                new TemplateCandidate("waterfall-hypergolic-aerozine50-upper-1", 1.290f),
                                new TemplateCandidate("waterfall-hypergolic-white-upper-1", 1.290f)))
                        : PickAvailable(
                            new TemplateCandidate("waterfall-hypergolic-aerozine50-lower-1", 1.200f),
                            new TemplateCandidate("waterfall-hypergolic-UDMH-NTO-lower-1", 1.172f));

                    glowCand = isHighOF
                        ? PickAvailable(
                            new TemplateCandidate("rowaterfall-glow-hypergolic-white", 1.200f),
                            new TemplateCandidate("waterfall-nozzle-glow-white-1", 1.200f))
                        : PickAvailable(
                            new TemplateCandidate("rowaterfall-glow-hypergolic-az50", 1.200f),
                            new TemplateCandidate("waterfall-nozzle-glow-white-1", 1.200f));

                    label = isUpper ? (isHighOF ? "AZ50/NTO Vac (Ghost White)" : "AZ50/NTO Vac (Salmon-Amber)") : "AZ50/NTO SL (Amber-Peach)";
                    outerCol = Color.Lerp(new Color(0.95f, 0.46f, 0.26f, 0.72f), new Color(0.84f, 0.80f, 0.92f, 0.68f), ofNorm);
                    coreCol = Color.Lerp(new Color(1.00f, 0.90f, 0.72f, 0.94f), new Color(1.00f, 0.99f, 1.00f, 0.95f), ofNorm);
                    break;
                }

                // =====================================================================
                // 6. EGZOTİK FLOR BAZLILAR (FLOX70/CH4, F2/H2, OF2/RP-1 - HF ELEKTRİK MAVİ-MOR)
                // =====================================================================
                case PropellantMixtureType.FLOX70CH4:
                case PropellantMixtureType.FluorineHydrolox:
                case PropellantMixtureType.OF2RP1:
                {
                    bool isPureF2H2 = (mixtureType == PropellantMixtureType.FluorineHydrolox);
                    mainCand = (expansionRatio > 18f || isPureF2H2)
                        ? PickAvailable(
                            new TemplateCandidate("waterfall-rf-hydroflourine-upper", 1.200f),
                            new TemplateCandidate("waterfall-methalox-upper-BE4-1", 1.200f),
                            new TemplateCandidate("waterfall-hydrolox-upper-1", 1.200f))
                        : PickAvailable(
                            new TemplateCandidate("waterfall-methalox-lower-BE4-1", 1.200f),
                            new TemplateCandidate("waterfall-rf-hydroflourine-upper", 1.200f),
                            new TemplateCandidate("waterfall-hydrolox-lower-3", 1.536f));

                    glowCand = PickAvailable(
                        new TemplateCandidate("rowaterfall-glow-rfstock-fluorine", 1.200f),
                        new TemplateCandidate("rowaterfall-glow-methalox-blue", 1.200f),
                        new TemplateCandidate("waterfall-nozzle-glow-blue-1", 1.200f));

                    label = isPureF2H2
                        ? "Hydrofluorine F2/H2 (UV Violet-Cyan)"
                        : (mixtureType == PropellantMixtureType.OF2RP1 ? "OF2/RP-1 (Electric Cyan-Gold)" : "FLOX70/CH4 (Fluorine Cyan)");
                    outerCol = isPureF2H2
                        ? new Color(0.42f, 0.78f, 1.00f, 0.78f)
                        : new Color(0.24f, 0.88f, 0.98f, 0.78f);
                    coreCol = new Color(0.92f, 0.98f, 1.00f, 0.97f);
                    break;
                }

                // =====================================================================
                // 7. EGZOTİK BOR / PENTABORAN (B5H9/LOX & B5H9/NTO - ZÜMRÜT YEŞİLİ BO2 ALEVİ!)
                // =====================================================================
                case PropellantMixtureType.PentaboraneLOX:
                case PropellantMixtureType.PentaboraneNTO:
                {
                    mainCand = PickAvailable(
                        new TemplateCandidate("rowaterfall-hypergolic-udmh-pentaborane-lower-1", 1.172f),
                        new TemplateCandidate("waterfall-hypergolic-UDMH-NTO-lower-1", 1.172f));

                    glowCand = PickAvailable(
                        new TemplateCandidate("rowaterfall-glow-pentaborane", 1.200f),
                        new TemplateCandidate("waterfall-nozzle-glow-white-1", 1.200f));

                    label = mixtureType == PropellantMixtureType.PentaboraneLOX
                        ? "Pentaborane/LOX (Emerald Green)"
                        : "Pentaborane/NTO (RD-270M Green)";
                    outerCol = Color.Lerp(new Color(0.10f, 0.90f, 0.34f, 0.82f), new Color(0.28f, 0.98f, 0.52f, 0.82f), ofNorm);
                    coreCol = new Color(0.84f, 1.00f, 0.88f, 0.97f);
                    break;
                }

                // =====================================================================
                // 8. MONOPROPELLANT AYRIŞMA (HTP BUHAR & HİDRAZİN AMONYAK JETİ)
                // =====================================================================
                case PropellantMixtureType.HTPMonoprop:
                {
                    mainCand = PickAvailable(
                        new TemplateCandidate("rowaterfall-cold-gas-1", 0.108f),
                        new TemplateCandidate("BDB_HTP_vernierVac", 0.180f),
                        new TemplateCandidate("waterfall-rcs-jet-1", 0.120f));

                    glowCand = PickAvailable(
                        new TemplateCandidate("rowaterfall-glow-cold-gas", 1.200f),
                        new TemplateCandidate("waterfall-nozzle-glow-white-1", 1.200f));

                    label = "HTP Decomposition (Superheated Steam)";
                    outerCol = new Color(0.76f, 0.86f, 0.94f, 0.55f);
                    coreCol = new Color(0.96f, 0.99f, 1.00f, 0.88f);
                    break;
                }

                case PropellantMixtureType.HydrazineMonoprop:
                {
                    mainCand = PickAvailable(
                        new TemplateCandidate("waterfall-hydrazine-monopropellant-upper-1", 1.200f),
                        new TemplateCandidate("rowaterfall-monopropellant-hydrazine-1", 0.108f),
                        new TemplateCandidate("waterfall-hypergolic-white-upper-1", 1.290f));

                    glowCand = PickAvailable(
                        new TemplateCandidate("rowaterfall-glow-hypergolic-white", 1.200f),
                        new TemplateCandidate("waterfall-nozzle-glow-white-1", 1.200f));

                    label = "Anhydrous Hydrazine (Pale Violet-White)";
                    outerCol = new Color(0.78f, 0.72f, 0.94f, 0.60f);
                    coreCol = new Color(0.98f, 0.96f, 1.00f, 0.92f);
                    break;
                }

                // =====================================================================
                // 9. ALÜMİNYUM KATKILI TRIPROPELLANT SLURRY (PARLAK AKKOR BEYAZ-ALTIN)
                // =====================================================================
                case PropellantMixtureType.AluminizedSlurry:
                {
                    mainCand = isUpperBell
                        ? PickAvailable(
                            new TemplateCandidate("rowaterfall-srm-vac-1", 2.057f),
                            new TemplateCandidate("rowaterfall-kerolox-triprop-lower-1", 0.508f),
                            new TemplateCandidate("waterfall-kerolox-upper-3", 0.609f))
                        : PickAvailable(
                            new TemplateCandidate("rowaterfall-kerolox-triprop-lower-1", 0.508f),
                            new TemplateCandidate("rowaterfall-hybrid-srm-1", 0.733f),
                            new TemplateCandidate("waterfall-kerolox-lower-RD170-1", 0.504f));

                    glowCand = PickAvailable(
                        new TemplateCandidate("rowaterfall-glow-srm", 1.200f),
                        new TemplateCandidate("waterfall-nozzle-glow-white-1", 1.200f));

                    label = "Aluminized Slurry (Incandescent Al2O3)";
                    outerCol = new Color(1.00f, 0.84f, 0.42f, 0.86f);
                    coreCol = new Color(1.00f, 1.00f, 0.96f, 1.00f);
                    break;
                }

                // =====================================================================
                // 10. KLASİK KEROLOX (RP-1 / LOX)
                // =====================================================================
                case PropellantMixtureType.Kerolox:
                default:
                {
                    bool isFuelRich = mixtureRatioOF < 2.38f;
                    if (expansionRatio > 34f && nozzleType != NozzleType.Aerospike)
                    {
                        mainCand = PickAvailable(
                            new TemplateCandidate("waterfall-kerolox-upper-3", 0.609f),
                            new TemplateCandidate("waterfall-kerolox-upper-1", 0.504f));
                        label = "Kerolox Vac (Gold-Blue)";
                    }
                    else if (expansionRatio > 20f && nozzleType != NozzleType.Aerospike)
                    {
                        mainCand = isFuelRich
                            ? PickAvailable(
                                new TemplateCandidate("waterfall-kerolox-sustainer-2-film-cooled", 0.504f),
                                new TemplateCandidate("waterfall-kerolox-sustainer-2", 0.504f))
                            : PickAvailable(
                                new TemplateCandidate("waterfall-kerolox-sustainer-2", 0.504f),
                                new TemplateCandidate("waterfall-kerolox-lower-4", 0.504f));
                        label = isFuelRich ? "Kerolox Film-Cooled (Crimson-Gold)" : "Kerolox Sustainer (Amber-Gold)";
                    }
                    else
                    {
                        mainCand = isFuelRich
                            ? PickAvailable(
                                new TemplateCandidate("waterfall-kerolox-lower-5-film-cooled", 0.504f),
                                new TemplateCandidate("waterfall-kerolox-lower-4", 0.504f))
                            : PickAvailable(
                                new TemplateCandidate("waterfall-kerolox-lower-4", 0.504f),
                                new TemplateCandidate("waterfall-kerolox-lower-1", 0.500f));
                        label = isFuelRich ? "Kerolox Rich (Deep Orange)" : "Kerolox Booster (Bright Gold)";
                    }

                    glowCand = isFuelRich
                        ? new TemplateCandidate("waterfall-nozzle-glow-orange-1", 1.200f)
                        : new TemplateCandidate("waterfall-nozzle-glow-yellow-1", 1.200f);

                    outerCol = Color.Lerp(new Color(0.98f, 0.36f, 0.10f, 0.78f), new Color(1.00f, 0.68f, 0.18f, 0.78f), ofNorm);
                    coreCol = Color.Lerp(new Color(1.00f, 0.84f, 0.45f, 0.96f), new Color(1.00f, 0.97f, 0.78f, 0.98f), ofNorm);
                    break;
                }
            }

            return new WaterfallPlumeVisualInfo
            {
                ProfileLabel = label,
                MainTemplateName = mainCand.Name,
                GlowTemplateName = glowCand.Name,
                MainIntrinsicDiameterM = mainCand.IntrinsicDiameterM,
                PlumeOuterColor = outerCol,
                PlumeCoreColor = coreCol,
                IsWaterfallInstalled = (_waterfallModuleType != null)
            };
        }

        public static WaterfallPlumeVisualInfo SyncWaterfallModule(
            Part part,
            EnginePerformanceResult perf,
            PropellantMixtureType mixtureType,
            float mixtureRatioOF,
            EngineCycleType cycleType,
            NozzleType nozzleType,
            float expansionRatio,
            string thrustTransformName,
            bool hasOpenGGDump,
            string ggExhaustTransformName,
            float ggDumpDiameterM)
        {
            WaterfallPlumeVisualInfo vis = EvaluatePlumeVisuals(
                mixtureType, mixtureRatioOF, cycleType, nozzleType, expansionRatio);

            if (part == null || _waterfallModuleType == null || _wfConfigField == null)
                return vis;

            PartModule wfMod = FindWaterfallModule(part);
            if (wfMod == null)
                return vis;

            try
            {
                float intrinsicMainDiam = vis.MainIntrinsicDiameterM > 0.05f
                    ? vis.MainIntrinsicDiameterM
                    : 1.200f;
                float exitDiam = Mathf.Max(0.06f, perf.ExitDiameterM);

                float mainScaleXY = (exitDiam * 0.96f) / Mathf.Max(0.08f, intrinsicMainDiam);
                float mainScaleZ = mainScaleXY;

                float mainPosZ = (nozzleType == NozzleType.Aerospike)
                    ? -perf.NozzleLengthM * 0.82f
                    : 0.0f;

                float glowScaleXY = (exitDiam * 0.93f) / 1.20f;
                float glowScaleZ = glowScaleXY * (nozzleType == NozzleType.Aerospike ? 0.55f : 1.75f);
                float glowPosZ = (nozzleType == NozzleType.Aerospike)
                    ? -perf.NozzleLengthM * 0.65f
                    : 0.0f;

                ConfigNode moduleNode = BuildWaterfallModuleConfigNode(
                    vis.MainTemplateName,
                    thrustTransformName,
                    mainPosZ,
                    mainScaleXY,
                    mainScaleZ,
                    vis.GlowTemplateName,
                    glowPosZ,
                    glowScaleXY,
                    glowScaleZ,
                    mixtureType,
                    hasOpenGGDump && cycleType == EngineCycleType.GasGenerator,
                    ggExhaustTransformName,
                    ggDumpDiameterM);

                _wfConfigField.SetValue(wfMod, moduleNode);
                if (_wfTemplatesNodesField != null)
                    _wfTemplatesNodesField.SetValue(wfMod, moduleNode.GetNodes("TEMPLATE"));
                if (_wfEffectsNodesField != null)
                    _wfEffectsNodesField.SetValue(wfMod, new ConfigNode[0]);

                if (HighLogic.LoadedSceneIsFlight && _wfStartedField != null && _wfInitializeMethod != null)
                {
                    object startedObj = _wfStartedField.GetValue(wfMod);
                    if (startedObj is bool && (bool)startedObj)
                    {
                        _wfInitializeMethod.Invoke(wfMod, null);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ROProceduralEngine] Waterfall sync warning: " + ex.Message);
            }

            return vis;
        }

        private static ConfigNode BuildWaterfallModuleConfigNode(
            string mainTemplateName,
            string thrustTransformName,
            float mainPosZ,
            float mainScaleXY,
            float mainScaleZ,
            string glowTemplateName,
            float glowPosZ,
            float glowScaleXY,
            float glowScaleZ,
            PropellantMixtureType mixtureType,
            bool addGasGenDumpPlume,
            string ggExhaustTransformName,
            float ggDumpDiameterM)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            var node = new ConfigNode("MODULE");
            node.AddValue("name", "ModuleWaterfallFX");
            node.AddValue("moduleID", "ROProcEngineWaterfall");
            node.AddValue("engineID", "basicEngine");
            node.AddValue("useRelativeScaling", "False");

            AddControllerNode(node, "atmosphereDepth", "atmosphere_density");
            AddControllerNode(node, "throttle", "thrust", "basicEngine");
            AddRandomControllerNode(node, "random", "random", 0f, 1f, 1f, 1f, 0);
            AddRandomControllerNode(node, "random1", "perlin", -0.5f, 0.5f, 0.5f, 10f, 17);
            AddRandomControllerNode(node, "Random2", "perlin", -0.5f, 0.5f, 0.5f, 10f, 40);
            AddRandomControllerNode(node, "randomshock1", "perlin", 0f, 1f, 1f, 12f, 101);
            AddRandomControllerNode(node, "randomshock2", "perlin", 0f, 1f, 1f, 14f, 202);
            AddRandomControllerNode(node, "randomshock3", "perlin", 0f, 1f, 1f, 16f, 303);
            AddRandomControllerNode(node, "randomshock4", "perlin", 0f, 1f, 1f, 18f, 404);

            ConfigNode mainTpl = node.AddNode("TEMPLATE");
            mainTpl.AddValue("templateName", mainTemplateName);
            mainTpl.AddValue("overrideParentTransform", thrustTransformName);
            mainTpl.AddValue("position", string.Format(inv, "0, 0, {0:F4}", mainPosZ));
            mainTpl.AddValue("rotation", "0, 0, 0");
            mainTpl.AddValue("scale", string.Format(inv, "{0:F4}, {0:F4}, {1:F4}", mainScaleXY, mainScaleZ));

            if (!string.IsNullOrEmpty(glowTemplateName))
            {
                ConfigNode glowTpl = node.AddNode("TEMPLATE");
                glowTpl.AddValue("templateName", glowTemplateName);
                glowTpl.AddValue("overrideParentTransform", thrustTransformName);
                glowTpl.AddValue("position", string.Format(inv, "0, 0, {0:F4}", glowPosZ));
                glowTpl.AddValue("rotation", "0, 0, 0");
                glowTpl.AddValue("scale", string.Format(inv, "{0:F4}, {0:F4}, {1:F4}", glowScaleXY, glowScaleZ));
            }

            if (addGasGenDumpPlume && !string.IsNullOrEmpty(ggExhaustTransformName) && ggDumpDiameterM > 0.01f)
            {
                TemplateCandidate ggCand = SelectGasGenExhaustTemplate(mixtureType);
                float ggScale = Mathf.Max(0.12f, (ggDumpDiameterM * 0.95f) / Mathf.Max(0.08f, ggCand.IntrinsicDiameterM));

                ConfigNode ggTpl = node.AddNode("TEMPLATE");
                ggTpl.AddValue("templateName", ggCand.Name);
                ggTpl.AddValue("overrideParentTransform", ggExhaustTransformName);
                ggTpl.AddValue("position", "0, 0, 0");
                ggTpl.AddValue("rotation", ggCand.RotationEuler);
                ggTpl.AddValue("scale", string.Format(inv, "{0:F4}, {0:F4}, {0:F4}", ggScale));
            }

            return node;
        }

        private static TemplateCandidate SelectGasGenExhaustTemplate(PropellantMixtureType mix)
        {
            switch (mix)
            {
                case PropellantMixtureType.Methalox:
                case PropellantMixtureType.FLOX70CH4:
                    return PickAvailable(
                        new TemplateCandidate("waterfall-methalox-vernier-1", 0.180f, "0, 0, 0"),
                        new TemplateCandidate("waterfall-methalox-upper-1", 1.200f, "0, 0, 0"));

                case PropellantMixtureType.Hydrolox:
                case PropellantMixtureType.FluorineHydrolox:
                    return PickAvailable(
                        new TemplateCandidate("waterfall-hydrolox-upper-1", 1.200f, "0, 0, 0"));

                case PropellantMixtureType.PentaboraneLOX:
                case PropellantMixtureType.PentaboraneNTO:
                    return PickAvailable(
                        new TemplateCandidate("rowaterfall-hypergolic-udmh-pentaborane-lower-1", 1.172f, "0, 0, 0"));

                case PropellantMixtureType.HTPMonoprop:
                case PropellantMixtureType.HydrazineMonoprop:
                    return PickAvailable(
                        new TemplateCandidate("rowaterfall-cold-gas-1", 0.108f, "0, 0, 0"),
                        new TemplateCandidate("waterfall-rcs-jet-1", 0.120f, "0, 0, 0"));

                case PropellantMixtureType.Hypergolic:
                case PropellantMixtureType.UDMHNTO:
                case PropellantMixtureType.MMHMON3:
                    return PickAvailable(
                        new TemplateCandidate("waterfall-hypergolic-vernier-upper-1", 0.140f, "0, 0, 0"),
                        new TemplateCandidate("waterfall-hypergolic-white-upper-1", 1.290f, "0, 0, 0"));

                default:
                    return PickAvailable(
                        new TemplateCandidate("waterfall-kerolox-exhaust-1", 0.180f, "-90, 0, 0"),
                        new TemplateCandidate("waterfall-kerolox-vernier-1", 0.180f, "0, 0, 0"));
            }
        }

        private static void AddControllerNode(ConfigNode parent, string name, string linkedTo, string engineId = null)
        {
            ConfigNode c = parent.AddNode("CONTROLLER");
            c.AddValue("name", name);
            c.AddValue("linkedTo", linkedTo);
            if (!string.IsNullOrEmpty(engineId))
                c.AddValue("engineID", engineId);
        }

        private static void AddRandomControllerNode(
            ConfigNode parent, string name, string noiseType,
            float minVal, float maxVal, float scale, float speed, int seed)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            ConfigNode c = parent.AddNode("CONTROLLER");
            c.AddValue("name", name);
            c.AddValue("linkedTo", "random");
            c.AddValue("noiseType", noiseType);
            c.AddValue("range", string.Format(inv, "{0:F2},{1:F2}", minVal, maxVal));
            c.AddValue("minimum", minVal.ToString("F2", inv));
            c.AddValue("scale", scale.ToString("F2", inv));
            c.AddValue("speed", speed.ToString("F1", inv));
            if (seed > 0)
                c.AddValue("seed", seed.ToString(inv));
        }

        private static TemplateCandidate PickAvailable(params TemplateCandidate[] candidates)
        {
            if (candidates == null || candidates.Length == 0)
                return new TemplateCandidate("waterfall-kerolox-lower-4", 0.504f);

            IDictionary lib = GetTemplateLibrary();
            if (lib != null && lib.Count > 0)
            {
                for (int i = 0; i < candidates.Length; i++)
                {
                    if (!string.IsNullOrEmpty(candidates[i].Name) && lib.Contains(candidates[i].Name))
                        return candidates[i];
                }
            }

            return candidates[0];
        }

        private static IDictionary GetTemplateLibrary()
        {
            if (_wfLibraryField == null)
                return null;

            try
            {
                return _wfLibraryField.GetValue(null) as IDictionary;
            }
            catch
            {
                return null;
            }
        }

        private static PartModule FindWaterfallModule(Part part)
        {
            if (part == null || part.Modules == null)
                return null;

            for (int i = 0; i < part.Modules.Count; i++)
            {
                PartModule pm = part.Modules[i];
                if (pm != null && pm.moduleName == "ModuleWaterfallFX")
                    return pm;
            }
            return null;
        }
    }
}
