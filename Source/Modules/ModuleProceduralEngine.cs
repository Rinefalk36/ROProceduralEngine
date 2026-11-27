using System;
using System.Globalization;
using System.Text;
using ROProceduralEngine.Data;
using ROProceduralEngine.Geometry;
using ROProceduralEngine.Integration;
using ROProceduralEngine.Managers;
using ROProceduralEngine.Physics;
using ROProceduralEngine.UI;
using UnityEngine;

namespace ROProceduralEngine.Modules
{
    /// <summary>
    /// RSS / RO / RP-1 uyumlu Ana Prosedürel Roket Motoru PartModule sınıfı.
    /// Sadeleştirilmiş sağ tık PAW menüsünü ("Detailed Menu" butonu + özet telemetri + dinamik kilitli
    /// UI_FloatRange yaşam döngüsü kontrolleri), RP-1 Teknoloji Ağacı (TL0..TL8) kural motorunu,
    /// 17 yakıtlı genişletilmiş RealFuels matrisini, üstel ateşleme / asimptotik yanma süresi ekonomisini,
    /// Waterfall renkli alev entegrasyonunu ve TestLite / RP-1 Tooling köprülerini yönetir.
    /// </summary>
    public class ModuleProceduralEngine : PartModule, IPartMassModifier, IPartCostModifier, IPartSizeModifier
    {
        private const string GroupTelemId = "ProcEngineTelem";
        private const string GroupTelemTitle = "RO / RP-1 Engine Summary";

        private const string GroupLifecycleId = "ProcEngineLifecycle";
        private const string GroupLifecycleTitle = "RO / RP-1 Tech & Lifecycle Limits";

        #region 1. Kalıcı Motor Tasarım Parametreleri (.craft Kaydı İçin Kalıcı, Sağ Tık PAW'da Gizli)

        [KSPField(isPersistant = true, guiActiveEditor = false, guiActive = false)]
        public int techLevel = -1;

        [KSPField(isPersistant = true, guiActiveEditor = false, guiActive = false)]
        public float throatDiameter = 0.240f;

        [KSPField(isPersistant = true, guiActiveEditor = false, guiActive = false)]
        public float expansionRatio = 16.0f;

        [KSPField(isPersistant = true, guiActiveEditor = false, guiActive = false)]
        public string nozzleTypeName = "Bell";

        [KSPField(isPersistant = true, guiActiveEditor = false, guiActive = false)]
        public float bellLengthFraction = 0.80f;

        [KSPField(isPersistant = true, guiActiveEditor = false, guiActive = false)]
        public float characteristicLengthLStar = 1.15f;

        [KSPField(isPersistant = true, guiActiveEditor = false, guiActive = false)]
        public float gimbalRange = 5.0f;

        [KSPField(isPersistant = true, guiActiveEditor = false, guiActive = false)]
        public string cycleTypeName = "GasGenerator";

        [KSPField(isPersistant = true, guiActiveEditor = false, guiActive = false)]
        public string propellantMixtureName = "Kerolox";

        [KSPField(isPersistant = true, guiActiveEditor = false, guiActive = false)]
        public float chamberPressureMPa = 9.70f;

        [KSPField(isPersistant = true, guiActiveEditor = false, guiActive = false)]
        public float mixtureRatioOF = 2.56f;

        #endregion

        #region 1b. Çalışma Anında Teknolojiye Göre Kısıtlanan (Clamped) PAW UI_FloatRange Kontrolleri

        [KSPField(isPersistant = true, guiActiveEditor = true, guiActive = true, guiName = "Cooling & Tech Envelope",
            groupName = GroupLifecycleId, groupDisplayName = GroupLifecycleTitle, groupStartCollapsed = false)]
        public string guiLifecycleSummary = "-";

        [KSPField(isPersistant = true, guiActiveEditor = true, guiActive = false,
            guiName = "Ignitions (0=Pad)", guiFormat = "F0",
            groupName = GroupLifecycleId, groupDisplayName = GroupLifecycleTitle)]
        [UI_FloatRange(scene = UI_Scene.Editor, minValue = 0f, maxValue = 12f, stepIncrement = 1f)]
        public float requestedIgnitions = -1f;

        [KSPField(isPersistant = true, guiActiveEditor = true, guiActive = false,
            guiName = "Min Throttle", guiUnits = "%", guiFormat = "F0",
            groupName = GroupLifecycleId, groupDisplayName = GroupLifecycleTitle)]
        [UI_FloatRange(scene = UI_Scene.Editor, minValue = 10f, maxValue = 100f, stepIncrement = 1f)]
        public float requestedMinThrottlePct = -1f;

        [KSPField(isPersistant = true, guiActiveEditor = true, guiActive = false,
            guiName = "Rated Burn Time", guiUnits = "s", guiFormat = "F0",
            groupName = GroupLifecycleId, groupDisplayName = GroupLifecycleTitle)]
        [UI_FloatRange(scene = UI_Scene.Editor, minValue = 15f, maxValue = 360f, stepIncrement = 5f)]
        public float requestedBurnTimeSec = -1f;

        #endregion

        #region 2. Sadeleştirilmiş Sağ Tık (PAW) Özet Telemetri Göstergeleri

        [KSPField(guiActiveEditor = true, guiActive = true, guiName = "Era / Tech Level",
            groupName = GroupTelemId, groupDisplayName = GroupTelemTitle, groupStartCollapsed = false)]
        public string guiEraSummary = "-";

        [KSPField(guiActiveEditor = true, guiActive = true, guiName = "Architecture",
            groupName = GroupTelemId, groupDisplayName = GroupTelemTitle)]
        public string guiArchitectureSummary = "-";

        [KSPField(guiActiveEditor = true, guiActive = true, guiName = "Dimensions (Ø × H)",
            groupName = GroupTelemId, groupDisplayName = GroupTelemTitle)]
        public string guiDimensions = "-";

        [KSPField(guiActiveEditor = true, guiActive = true, guiName = "Thrust (SL / Vac)",
            groupName = GroupTelemId, groupDisplayName = GroupTelemTitle)]
        public string guiThrustDisplay = "-";

        [KSPField(guiActiveEditor = true, guiActive = true, guiName = "Isp (SL / Vac)",
            groupName = GroupTelemId, groupDisplayName = GroupTelemTitle)]
        public string guiIspDisplay = "-";

        [KSPField(guiActiveEditor = true, guiActive = true, guiName = "Engine Dry Mass",
            groupName = GroupTelemId, groupDisplayName = GroupTelemTitle)]
        public string guiDryMassDisplay = "-";

        [KSPField(guiActiveEditor = true, guiActive = false, guiName = "Cost & Penalties",
            groupName = GroupTelemId, groupDisplayName = GroupTelemTitle)]
        public string guiCostDisplay = "-";

        // Detailed Menu sağ telemetri kartları tarafından okunan ek durum dizgileri
        [KSPField(guiActiveEditor = false, guiActive = false)]
        public string guiNozzleFlowStatus = "-";

        [KSPField(guiActiveEditor = false, guiActive = false)]
        public string guiReliabilityDisplay = "-";

        [KSPField(guiActiveEditor = false, guiActive = false)]
        public string guiToolingStatus = "-";

        // Config (.cfg) üzerinden özelleştirilebilir harici güç başlığı transform adı
        [KSPField]
        public string externalPowerheadTransform = "";

        #endregion

        // Çalışma zamanı durum değişkenleri
        private EngineGeometryBuilder _geometryBuilder;
        private ProceduralEngineDesignerWindow _designerWindow;
        private EnginePerformanceResult _latestResult;
        private TechRuleEnvelope _latestRules;
        private WaterfallPlumeVisualInfo _latestPlumeVisuals;
        private bool _isDirty = true;
        private bool _fireEventsOnDirty = true;
        private bool _isInitialized = false;
        private bool _mecHandlesMass = false;
        private bool _uiVisible = true;
        private bool _uiEventsSubscribed = false;
        private int _maxUnlockedCareerTechLevel = TechLevelDatabase.MaxTechLevel;
        private bool _isCareerTechRestricted = false;
        private PropellantMixtureType _lastMixtureType;

        private float _shadowPawIgnitions = -999f;
        private float _shadowPawThrottle = -999f;
        private float _shadowPawBurnTime = -999f;

        public EnginePerformanceResult CurrentPerformance => _latestResult;
        public TechRuleEnvelope CurrentTechRules => _latestRules;
        public WaterfallPlumeVisualInfo CurrentPlumeVisuals => _latestPlumeVisuals;
        public int ActiveTechLevel => Mathf.Clamp(techLevel < 0 ? TechLevelDatabase.DefaultSandboxTechLevel : techLevel,
            TechLevelDatabase.MinTechLevel, TechLevelDatabase.MaxTechLevel);
        public int MaxUnlockedTechLevel => _isCareerTechRestricted ? _maxUnlockedCareerTechLevel : TechLevelDatabase.MaxTechLevel;
        public bool IsCareerTechRestricted => _isCareerTechRestricted;
        public string LastOptimizerStatus { get; private set; } = "Ready • Choose mission profile or target thrust";
        public float LastToolingCost { get; private set; }
        public bool LastIsTooled { get; private set; }

        #region 3. Sağ Tık Menüsü "Detailed Menu" Açma Tuşu

        [KSPEvent(guiActiveEditor = true, guiActive = false, guiName = "Detailed Menu")]
        public void ToggleDetailedMenuEvent()
        {
            if (!HighLogic.LoadedSceneIsEditor)
                return;

            RefreshCareerTechCeiling();

            if (_designerWindow == null)
                _designerWindow = new ProceduralEngineDesignerWindow(this);

            _designerWindow.Toggle();
            RefreshPawMenuButtonTitle();
        }

        public void RefreshPawMenuButtonTitle()
        {
            BaseEvent evt = Events[nameof(ToggleDetailedMenuEvent)];
            if (evt != null)
            {
                evt.guiName = (_designerWindow != null && _designerWindow.IsOpen)
                    ? "Close Detailed Menu"
                    : "Detailed Menu";
            }

            if (part != null && HighLogic.LoadedSceneIsEditor)
            {
                PAWRangeController.RefreshPAW(part);
            }
        }

        private void OnPawLifecycleFieldChanged(BaseField field, object oldValueObj)
        {
            EnforceActiveTechLevelLimits(ActiveTechLevel, refreshPawIfChanged: true);
            _isDirty = true;
            _fireEventsOnDirty = true;

            if (_designerWindow != null)
            {
                _designerWindow.ClearLifecycleTextBuffers();
                _designerWindow.MarkBlueprintDirty();
            }

            SyncToSymmetryCounterparts();
        }

        #endregion

        #region 4. KSP Yaşam Döngüsü (OnLoad, OnStart, Update, OnGUI, OnDestroy)

        public override void OnLoad(ConfigNode node)
        {
            base.OnLoad(node);

            if (HighLogic.LoadedScene == GameScenes.LOADING)
            {
                try
                {
                    if (techLevel < 0)
                        techLevel = TechLevelDatabase.DefaultSandboxTechLevel;

                    if (_geometryBuilder == null)
                        _geometryBuilder = new EngineGeometryBuilder(part, externalPowerheadTransform);

                    RecalculateAndApplyAll(adjustEditorAttachNodes: false, fireEditorEvents: false);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ROProceduralEngine] Prefab OnLoad mesh build warning: " + ex.Message);
                }
            }

            if (HighLogic.LoadedSceneIsEditor || HighLogic.LoadedSceneIsFlight)
            {
                _isDirty = true;
            }
        }

        public override void OnStart(StartState state)
        {
            base.OnStart(state);

            RP1TechManager.EnsureConfigLoaded();
            RefreshCareerTechCeiling();

            if (techLevel < 0)
            {
                techLevel = _isCareerTechRestricted
                    ? _maxUnlockedCareerTechLevel
                    : TechLevelDatabase.DefaultSandboxTechLevel;
            }
            else if (HighLogic.LoadedSceneIsEditor && _isCareerTechRestricted)
            {
                techLevel = Mathf.Clamp(techLevel, TechLevelDatabase.MinTechLevel, _maxUnlockedCareerTechLevel);
            }
            else
            {
                techLevel = Mathf.Clamp(techLevel, TechLevelDatabase.MinTechLevel, TechLevelDatabase.MaxTechLevel);
            }

            _lastMixtureType = EnginePropellantDatabase.ParseMixture(propellantMixtureName);
            _geometryBuilder = new EngineGeometryBuilder(part, externalPowerheadTransform);

            if (HighLogic.LoadedSceneIsEditor)
            {
                _designerWindow = new ProceduralEngineDesignerWindow(this);
                if (!_uiEventsSubscribed)
                {
                    GameEvents.onHideUI.Add(OnHideUI);
                    GameEvents.onShowUI.Add(OnShowUI);
                    _uiEventsSubscribed = true;
                }
                RefreshPawMenuButtonTitle();
            }

            RecalculateAndApplyAll(adjustEditorAttachNodes: false, fireEditorEvents: false);
            CapturePawShadows();
            _isInitialized = true;
            _isDirty = false;
        }

        public void Update()
        {
            if (!_isInitialized)
                return;

            // PAW UI_FloatRange slider değişimlerini callback dışında da kesin yakala
            if (HighLogic.LoadedSceneIsEditor &&
                (Mathf.Abs(requestedIgnitions - _shadowPawIgnitions) > 1e-3f ||
                 Mathf.Abs(requestedMinThrottlePct - _shadowPawThrottle) > 1e-3f ||
                 Mathf.Abs(requestedBurnTimeSec - _shadowPawBurnTime) > 1e-3f))
            {
                _isDirty = true;
                _fireEventsOnDirty = true;
                if (_designerWindow != null)
                {
                    _designerWindow.ClearLifecycleTextBuffers();
                    _designerWindow.MarkBlueprintDirty();
                }
                SyncToSymmetryCounterparts();
            }

            if (!_isDirty)
                return;

            bool fireEvents = _fireEventsOnDirty;
            _isDirty = false;
            _fireEventsOnDirty = true;
            RecalculateAndApplyAll(adjustEditorAttachNodes: true, fireEditorEvents: fireEvents);
            CapturePawShadows();
        }

        private void CapturePawShadows()
        {
            _shadowPawIgnitions = requestedIgnitions;
            _shadowPawThrottle = requestedMinThrottlePct;
            _shadowPawBurnTime = requestedBurnTimeSec;
        }

        public void OnGUI()
        {
            if (HighLogic.LoadedSceneIsEditor && _designerWindow != null)
            {
                _designerWindow.DrawOnGUI(_uiVisible);
            }
        }

        public void OnDestroy()
        {
            if (_uiEventsSubscribed)
            {
                GameEvents.onHideUI.Remove(OnHideUI);
                GameEvents.onShowUI.Remove(OnShowUI);
                _uiEventsSubscribed = false;
            }

            if (_designerWindow != null)
            {
                _designerWindow.Dispose();
                _designerWindow = null;
            }

            if (_geometryBuilder != null)
            {
                _geometryBuilder.DisposeMeshes();
                _geometryBuilder = null;
            }
        }

        private void OnHideUI()
        {
            _uiVisible = false;
        }

        private void OnShowUI()
        {
            _uiVisible = true;
        }

        public void RefreshCareerTechCeiling()
        {
            _maxUnlockedCareerTechLevel = RP1TechManager.DetectMaxUnlockedTechLevel(out _isCareerTechRestricted);
        }

        #endregion

        #region 5. Detailed Menu (Designer GUI), RP-1 Kural Motoru, Optimizasyon & Simetri Köprüsü

        public void ApplyFromDesignerUI(
            int? newTechLevel = null,
            string nozzle = null,
            string cycle = null,
            string propellant = null,
            float? dt = null,
            float? eps = null,
            float? bellFrac = null,
            float? lStar = null,
            float? pcMPa = null,
            float? ofRatio = null,
            float? gimbal = null,
            int? ignitions = null,
            float? minThrottlePct = null,
            float? burnTimeSec = null)
        {
            RefreshCareerTechCeiling();

            if (newTechLevel.HasValue)
            {
                techLevel = Mathf.Clamp(newTechLevel.Value, TechLevelDatabase.MinTechLevel, MaxUnlockedTechLevel);
            }

            int tl = ActiveTechLevel;
            TechEraDefinition era = TechLevelDatabase.Get(tl);

            if (!string.IsNullOrEmpty(nozzle))
            {
                NozzleType reqNoz = ParseNozzle(nozzle);
                if (TechLevelDatabase.IsNozzleUnlocked(reqNoz, tl))
                    nozzleTypeName = nozzle;
            }

            if (!string.IsNullOrEmpty(cycle))
            {
                EngineCycleType reqCyc = ParseCycle(cycle);
                if (TechLevelDatabase.IsCycleUnlocked(reqCyc, tl))
                    cycleTypeName = cycle;
            }

            if (!string.IsNullOrEmpty(propellant))
            {
                PropellantMixtureType reqMix = EnginePropellantDatabase.ParseMixture(propellant);
                if (RP1TechManager.IsPropellantUnlocked(reqMix, tl))
                {
                    propellantMixtureName = propellant;
                    if (reqMix != _lastMixtureType)
                    {
                        _lastMixtureType = reqMix;
                        PropellantDefinition def = EnginePropellantDatabase.Get(reqMix);
                        mixtureRatioOF = (float)def.NominalOFRatio;
                        characteristicLengthLStar = (float)def.RecommendedLStarMeters;
                    }
                }
            }

            if (dt.HasValue)
                throatDiameter = Mathf.Clamp(dt.Value, 0.03f, era.MaxThroatDiameterM);

            if (eps.HasValue)
                expansionRatio = Mathf.Clamp(eps.Value, 4.0f, era.MaxExpansionRatio);

            if (bellFrac.HasValue)
                bellLengthFraction = Mathf.Clamp(bellFrac.Value, 0.60f, 1.05f);

            if (lStar.HasValue)
                characteristicLengthLStar = Mathf.Clamp(lStar.Value, 0.50f, 2.50f);

            if (pcMPa.HasValue)
            {
                EngineCycleType cyc = ParseCycle(cycleTypeName);
                chamberPressureMPa = (float)EngineThermodynamicsSolver.ClampChamberPressureForCycle(pcMPa.Value, cyc, tl);
            }

            if (ofRatio.HasValue)
            {
                PropellantDefinition def = EnginePropellantDatabase.Get(EnginePropellantDatabase.ParseMixture(propellantMixtureName));
                mixtureRatioOF = def.IsMonopropellant
                    ? 1.0f
                    : Mathf.Clamp(ofRatio.Value, (float)def.MinOFRatio, (float)def.MaxOFRatio);
            }

            if (gimbal.HasValue)
                gimbalRange = Mathf.Clamp(gimbal.Value, 0.0f, era.MaxGimbalDeg);

            if (ignitions.HasValue)
                requestedIgnitions = ignitions.Value;

            if (minThrottlePct.HasValue)
                requestedMinThrottlePct = minThrottlePct.Value;

            if (burnTimeSec.HasValue)
                requestedBurnTimeSec = burnTimeSec.Value;

            EnforceActiveTechLevelLimits(tl, refreshPawIfChanged: true);
            CapturePawShadows();

            _isDirty = true;
            _fireEventsOnDirty = true;
            if (_designerWindow != null)
                _designerWindow.MarkBlueprintDirty();

            SyncToSymmetryCounterparts();
        }

        /// <summary>
        /// Aktif teknoloji çağına (TL0..TL8) ve RP-1 R&D düğümlerine göre kilitli şekil/çevrim/yakıt
        /// seçeneklerini düzeltir ve hem geometrik hem yaşam döngüsü (ateşleme, gaz kolu, yanma süresi)
        /// slider sınırlarını PAW UI_FloatRange üzerinde çalışma anında kilitler.
        /// </summary>
        private void EnforceActiveTechLevelLimits(int tl, bool refreshPawIfChanged = true)
        {
            RP1TechManager.EnsureConfigLoaded();
            TechEraDefinition era = TechLevelDatabase.Get(tl);

            NozzleType curNoz = ParseNozzle(nozzleTypeName);
            if (!TechLevelDatabase.IsNozzleUnlocked(curNoz, tl))
            {
                nozzleTypeName = TechLevelDatabase.IsNozzleUnlocked(NozzleType.Bell, tl) ? "Bell" : "Conical";
                curNoz = ParseNozzle(nozzleTypeName);
            }

            EngineCycleType curCyc = ParseCycle(cycleTypeName);
            if (!TechLevelDatabase.IsCycleUnlocked(curCyc, tl))
            {
                cycleTypeName = "GasGenerator";
                curCyc = EngineCycleType.GasGenerator;
            }

            PropellantMixtureType curMix = EnginePropellantDatabase.ParseMixture(propellantMixtureName);
            if (!RP1TechManager.IsPropellantUnlocked(curMix, tl))
            {
                propellantMixtureName = "Kerolox";
                curMix = PropellantMixtureType.Kerolox;
                if (_lastMixtureType != curMix)
                {
                    _lastMixtureType = curMix;
                    PropellantDefinition def = EnginePropellantDatabase.Get(curMix);
                    mixtureRatioOF = (float)def.NominalOFRatio;
                    characteristicLengthLStar = (float)def.RecommendedLStarMeters;
                }
            }

            PropellantDefinition activeProp = EnginePropellantDatabase.Get(curMix);
            throatDiameter = Mathf.Clamp(throatDiameter, 0.03f, era.MaxThroatDiameterM);
            expansionRatio = Mathf.Clamp(expansionRatio, 4.0f, era.MaxExpansionRatio);
            bellLengthFraction = Mathf.Clamp(bellLengthFraction, 0.60f, 1.05f);
            characteristicLengthLStar = Mathf.Clamp(characteristicLengthLStar, 0.50f, 2.50f);
            gimbalRange = Mathf.Clamp(gimbalRange, 0.0f, era.MaxGimbalDeg);
            chamberPressureMPa = (float)EngineThermodynamicsSolver.ClampChamberPressureForCycle(chamberPressureMPa, curCyc, tl);
            mixtureRatioOF = activeProp.IsMonopropellant
                ? 1.0f
                : Mathf.Clamp(mixtureRatioOF, (float)activeProp.MinOFRatio, (float)activeProp.MaxOFRatio);

            // RP-1 Kural Motorunu değerlendir (Ateşleme tavanı, Gaz kolu tabanı, Verim eğrileri ve Sert Yanma Süresi tavanı)
            _latestRules = RP1TechManager.EvaluateRules(tl, curNoz, curCyc, curMix, chamberPressureMPa);
            bool isRoMode = RP1TechManager.IsRssRoMode;
            bool pawDirty = false;

            if (!isRoMode)
            {
                // STOCK KSP MODU: Ateşleme, Minimum Gaz Kolu ve Yanma Süresi PAW kontrollerini tamamen gizle!
                pawDirty |= SetFieldVisibility(nameof(guiLifecycleSummary), false, false);
                pawDirty |= SetFieldVisibility(nameof(requestedIgnitions), false, false);
                pawDirty |= SetFieldVisibility(nameof(requestedMinThrottlePct), false, false);
                pawDirty |= SetFieldVisibility(nameof(requestedBurnTimeSec), false, false);

                BaseField costField = Fields != null ? Fields[nameof(guiCostDisplay)] : null;
                if (costField != null)
                    costField.guiName = "Engine Cost";
            }
            else
            {
                // RSS / RO / RP-1 MODU: Yaşam döngüsü PAW kontrollerini göster ve aktif teknolojiye göre kilitle!
                pawDirty |= SetFieldVisibility(nameof(guiLifecycleSummary), true, true);

                BaseField costField = Fields != null ? Fields[nameof(guiCostDisplay)] : null;
                if (costField != null)
                    costField.guiName = "Cost & Penalties";

                if (requestedIgnitions < 0f)
                    requestedIgnitions = _latestRules.DefaultRecommendedIgnitions;

                if (requestedMinThrottlePct < 0f)
                {
                    float recThrottle = _latestRules.IsThrottleLockedAt100
                        ? 100f
                        : (curCyc == EngineCycleType.GasGenerator ? 65f :
                           curCyc == EngineCycleType.StagedCombustion ? 50f : 40f);
                    requestedMinThrottlePct = Mathf.Clamp(recThrottle, _latestRules.MinAllowedThrottlePct, 100f);
                }

                if (requestedBurnTimeSec < 0f)
                    requestedBurnTimeSec = _latestRules.DefaultRecommendedBurnTimeSec;

                // PAW UI_FloatRange kontrollerini çalışma anında dinamik olarak kısıtla (Clamp & Lock)
                pawDirty |= PAWRangeController.ApplyDynamicRange(
                    this,
                    nameof(requestedIgnitions),
                    ref requestedIgnitions,
                    _latestRules.MinAllowedIgnitions,
                    _latestRules.MaxAllowedIgnitions,
                    1f,
                    snapToStep: true,
                    onFieldChanged: OnPawLifecycleFieldChanged);

                pawDirty |= PAWRangeController.ApplyDynamicRange(
                    this,
                    nameof(requestedMinThrottlePct),
                    ref requestedMinThrottlePct,
                    _latestRules.MinAllowedThrottlePct,
                    100f,
                    1f,
                    snapToStep: true,
                    onFieldChanged: OnPawLifecycleFieldChanged);

                pawDirty |= PAWRangeController.ApplyDynamicRange(
                    this,
                    nameof(requestedBurnTimeSec),
                    ref requestedBurnTimeSec,
                    _latestRules.MinAllowedBurnTimeSec,
                    _latestRules.MaxAllowedBurnTimeSec,
                    5f,
                    snapToStep: false,
                    onFieldChanged: OnPawLifecycleFieldChanged);
            }

            if (pawDirty && refreshPawIfChanged && part != null &&
                (HighLogic.LoadedSceneIsEditor || HighLogic.LoadedSceneIsFlight))
            {
                PAWRangeController.RefreshPAW(part);
            }
        }

        private bool SetFieldVisibility(string fieldName, bool activeEditor, bool activeFlight)
        {
            if (Fields == null)
                return false;

            BaseField f = Fields[fieldName];
            if (f == null)
                return false;

            bool changed = (f.guiActiveEditor != activeEditor) || (f.guiActive != activeFlight);
            f.guiActiveEditor = activeEditor;
            f.guiActive = activeFlight;
            return changed;
        }

        public void RunOptimizationMode(EngineOptimizationMode mode)
        {
            int tl = ActiveTechLevel;
            EnforceActiveTechLevelLimits(tl, refreshPawIfChanged: false);

            float optEps = expansionRatio;
            float optBell = bellLengthFraction;
            float optLStar = characteristicLengthLStar;
            float optPc = chamberPressureMPa;
            float optOF = mixtureRatioOF;
            float optBurn = requestedBurnTimeSec;
            string summary;

            EngineOptimizationSolver.OptimizeForMode(
                mode,
                tl,
                ParseNozzle(nozzleTypeName),
                ParseCycle(cycleTypeName),
                EnginePropellantDatabase.ParseMixture(propellantMixtureName),
                throatDiameter,
                ref optEps,
                ref optBell,
                ref optLStar,
                ref optPc,
                ref optOF,
                gimbalRange,
                Mathf.RoundToInt(requestedIgnitions),
                requestedMinThrottlePct,
                ref optBurn,
                out summary);

            LastOptimizerStatus = summary;
            ApplyFromDesignerUI(
                eps: optEps,
                bellFrac: optBell,
                lStar: optLStar,
                pcMPa: optPc,
                ofRatio: optOF,
                burnTimeSec: optBurn);
        }

        public void RunTargetThrustSizer(float targetThrustKN, bool matchSeaLevel)
        {
            int tl = ActiveTechLevel;
            EnforceActiveTechLevelLimits(tl, refreshPawIfChanged: false);

            string summary;
            float solvedDt = EngineOptimizationSolver.SolveThroatDiameterForTargetThrust(
                targetThrustKN,
                matchSeaLevel,
                tl,
                ParseNozzle(nozzleTypeName),
                ParseCycle(cycleTypeName),
                EnginePropellantDatabase.ParseMixture(propellantMixtureName),
                expansionRatio,
                bellLengthFraction,
                characteristicLengthLStar,
                chamberPressureMPa,
                mixtureRatioOF,
                gimbalRange,
                Mathf.RoundToInt(requestedIgnitions),
                requestedMinThrottlePct,
                requestedBurnTimeSec,
                out summary);

            LastOptimizerStatus = summary;
            ApplyFromDesignerUI(dt: solvedDt);
        }

        public void OptimizeForSeaLevelEvent()
        {
            RunOptimizationMode(EngineOptimizationMode.SeaLevelLiftoff);
        }

        public void OptimizeForVacuumEvent()
        {
            RunOptimizationMode(EngineOptimizationMode.VacuumMaxIsp);
        }

        private void SyncToSymmetryCounterparts()
        {
            if (!HighLogic.LoadedSceneIsEditor || part == null || part.symmetryCounterparts == null)
                return;

            for (int i = 0; i < part.symmetryCounterparts.Count; i++)
            {
                Part symPart = part.symmetryCounterparts[i];
                if (symPart == null)
                    continue;

                ModuleProceduralEngine symMod = symPart.FindModuleImplementing<ModuleProceduralEngine>();
                if (symMod == null || symMod == this)
                    continue;

                symMod.techLevel = techLevel;
                symMod.throatDiameter = throatDiameter;
                symMod.expansionRatio = expansionRatio;
                symMod.nozzleTypeName = nozzleTypeName;
                symMod.bellLengthFraction = bellLengthFraction;
                symMod.characteristicLengthLStar = characteristicLengthLStar;
                symMod.gimbalRange = gimbalRange;
                symMod.cycleTypeName = cycleTypeName;
                symMod.propellantMixtureName = propellantMixtureName;
                symMod.chamberPressureMPa = chamberPressureMPa;
                symMod.mixtureRatioOF = mixtureRatioOF;
                symMod.requestedIgnitions = requestedIgnitions;
                symMod.requestedMinThrottlePct = requestedMinThrottlePct;
                symMod.requestedBurnTimeSec = requestedBurnTimeSec;
                symMod._lastMixtureType = _lastMixtureType;
                symMod.LastOptimizerStatus = LastOptimizerStatus;
                symMod.CapturePawShadows();

                if (!symMod._isDirty)
                    symMod._fireEventsOnDirty = false;

                symMod._isDirty = true;
                if (symMod._designerWindow != null)
                {
                    symMod._designerWindow.ClearLifecycleTextBuffers();
                    symMod._designerWindow.MarkBlueprintDirty();
                }
            }
        }

        public void GetCurrentCyclePressureBounds(out float minMPa, out float maxMPa)
        {
            TechLevelDatabase.GetEffectivePressureBounds(ParseCycle(cycleTypeName), ActiveTechLevel, out minMPa, out maxMPa);
        }

        public void UpdateLiveBlueprintTexture(ref Texture2D targetTex)
        {
            Color outerCol = _latestPlumeVisuals.PlumeOuterColor.a > 0.01f
                ? _latestPlumeVisuals.PlumeOuterColor
                : new Color(1.0f, 0.58f, 0.16f, 0.72f);
            Color coreCol = _latestPlumeVisuals.PlumeCoreColor.a > 0.01f
                ? _latestPlumeVisuals.PlumeCoreColor
                : new Color(1.0f, 0.95f, 0.82f, 0.92f);

            EngineDesignerIcons.RenderLiveEngineBlueprint(
                ref targetTex,
                _latestResult,
                ParseNozzle(nozzleTypeName),
                ParseCycle(cycleTypeName),
                EnginePropellantDatabase.ParseMixture(propellantMixtureName),
                expansionRatio,
                bellLengthFraction,
                outerCol,
                coreCol);
        }

        public void RecalculateAndApplyAll(bool adjustEditorAttachNodes, bool fireEditorEvents)
        {
            int tl = ActiveTechLevel;
            EnforceActiveTechLevelLimits(tl, refreshPawIfChanged: fireEditorEvents);

            NozzleType nozzleType = ParseNozzle(nozzleTypeName);
            EngineCycleType cycleType = ParseCycle(cycleTypeName);
            PropellantMixtureType mixType = EnginePropellantDatabase.ParseMixture(propellantMixtureName);

            // 1. Termodinamik, Teknoloji Verim Eğrileri (eta_c*, eta_F), TWR, Üstel Ateşleme ve Yanma Süresi Çözümü
            _latestResult = EngineThermodynamicsSolver.Solve(
                throatDiameter,
                expansionRatio,
                nozzleType,
                bellLengthFraction,
                characteristicLengthLStar,
                chamberPressureMPa,
                mixType,
                mixtureRatioOF,
                cycleType,
                gimbalRange,
                tl,
                Mathf.RoundToInt(requestedIgnitions),
                requestedMinThrottlePct,
                requestedBurnTimeSec);

            // 2. Prosedürel Mesh, Gimbal Pivot, GG Egzoz Ağzı, Collider ve AttachNode Güncellemesi
            if (_geometryBuilder != null)
            {
                _geometryBuilder.RebuildGeometry(
                    _latestResult,
                    nozzleType,
                    cycleType,
                    mixType,
                    mixtureRatioOF,
                    chamberPressureMPa,
                    characteristicLengthLStar,
                    expansionRatio,
                    bellLengthFraction,
                    gimbalRange,
                    adjustEditorAttachNodes);
            }

            // 3. RealFuels (ModuleEnginesRF / ModuleEngineConfigs) & Gimbal & TestLite Senkronizasyonu
            string thrustName = (_geometryBuilder != null && _geometryBuilder.ThrustTransform != null)
                ? _geometryBuilder.ThrustTransform.name
                : "thrustTransform";

            _mecHandlesMass = RP1IntegrationHelper.SyncRealFuelsAndEngineModule(
                part, _latestResult, mixType, mixtureRatioOF, thrustName);

            if (_geometryBuilder != null && _geometryBuilder.GimbalPivotTransform != null)
            {
                RP1IntegrationHelper.SyncGimbalModule(part, _geometryBuilder.GimbalPivotTransform, gimbalRange);
            }

            RP1IntegrationHelper.SyncTestLiteModule(part, _latestResult, "ProceduralRO-Active");

            // 4. Waterfall Dinamik Yakıt Rengi & Nozül Ölçeği & Yan Türbin Egzoz Alevi Senkronizasyonu
            string ggExhaustName = (_geometryBuilder != null && _geometryBuilder.GasGeneratorExhaustTransform != null)
                ? _geometryBuilder.GasGeneratorExhaustTransform.name
                : "ggExhaustTransform";
            bool hasOpenGG = (_geometryBuilder != null && _geometryBuilder.HasOpenGasGeneratorDump);
            float ggDumpDiam = (_geometryBuilder != null) ? _geometryBuilder.GasGeneratorDumpDiameterM : 0f;

            _latestPlumeVisuals = WaterfallIntegrationHelper.SyncWaterfallModule(
                part,
                _latestResult,
                mixType,
                mixtureRatioOF,
                cycleType,
                nozzleType,
                expansionRatio,
                thrustName,
                hasOpenGG,
                ggExhaustName,
                ggDumpDiam);

            // 5. RP-1 ModuleTooling Senkronizasyonu
            bool hasRP1Tooling, isTooled;
            float toolingCost = RP1IntegrationHelper.SyncRP1Tooling(
                part, _latestResult, cycleType, out hasRP1Tooling, out isTooled);
            LastToolingCost = toolingCost;
            LastIsTooled = isTooled;

            // 6. Aerodinamik Sürükleme Küpü (DragCube)
            if (part.DragCubes != null)
            {
                part.DragCubes.Procedural = true;
                if (HighLogic.LoadedSceneIsFlight)
                    part.DragCubes.ForceUpdate(true, true, false);
            }

            // 7. PAW ve Detailed Menu Telemetri Metinlerini Güncelle
            UpdateTelemetryStrings(_latestResult, tl, nozzleType, cycleType, mixType, toolingCost, hasRP1Tooling, isTooled);

            if (_designerWindow != null)
            {
                _designerWindow.MarkBlueprintDirty();
            }

            // 8. VAB/SPH Delta-V Hesaplayıcı, Kütle Merkezi (CoM) ve RP-1 KCT / Maliyet Tetikleyicileri
            if (fireEditorEvents && HighLogic.LoadedSceneIsEditor)
            {
                TriggerEditorAndDeltaVRefresh();
            }
        }

        private void UpdateTelemetryStrings(
            EnginePerformanceResult r,
            int tl,
            NozzleType nozzleType,
            EngineCycleType cycleType,
            PropellantMixtureType mixType,
            float toolingCost,
            bool hasRP1Tooling,
            bool isTooled)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            TechEraDefinition era = TechLevelDatabase.Get(tl);
            PropellantDefinition prop = EnginePropellantDatabase.Get(mixType);

            guiEraSummary = string.Format(inv, "TL{0}: {1} ({2})", era.Level, era.EraTitle, era.YearsRange);

            string nozLabel = nozzleType == NozzleType.Aerospike
                ? "Aerospike"
                : nozzleType == NozzleType.Conical
                    ? "Conical 15°"
                    : "Rao Bell";

            string cycLabel = cycleType == EngineCycleType.PressureFed
                ? "Press-Fed"
                : cycleType == EngineCycleType.StagedCombustion
                    ? "Staged Comb"
                    : cycleType == EngineCycleType.Expander
                        ? "Expander"
                        : "Gas Gen";

            string fuelLabel = EnginePropellantDatabase.GetShortTitle(mixType, RP1TechManager.IsRssRoMode);
            guiArchitectureSummary = string.Format(inv, "{0} • {1} • {2}", nozLabel, cycLabel, fuelLabel);

            string ignText = r.IsGroundOnlyIgnition
                ? "Pad-Only (0x)"
                : string.Format(inv, "{0}/{1}x Ign", r.MaxIgnitions, r.MaxAllowedIgnitions);
            string thrText = r.MinThrottleFraction >= 0.995f
                ? "Fixed 100%"
                : string.Format(inv, "{0:F0}%–100%", r.MinThrottleFraction * 100f);

            guiLifecycleSummary = string.Format(inv, "{0} ({1:F0}/{2:F0}s) • {3} • {4}",
                _latestRules.CoolingShortLabel ?? "Regen",
                r.RatedBurnTimeSec,
                r.MaxAllowedBurnTimeSec,
                thrText,
                ignText);

            guiDimensions = string.Format(inv, "Ø {0:F2} m (De: {1:F2} m) × {2:F2} m",
                r.MaxOuterDiameterM, r.ExitDiameterM, r.TotalEngineHeightM);

            guiThrustDisplay = string.Format(inv, "{0:F1} kN (SL) / {1:F1} kN (Vac)",
                r.ThrustSLKN, r.ThrustVacKN);

            guiIspDisplay = string.Format(inv, "{0:F1} s (SL) / {1:F1} s (Vac) [ηc* {2:P1}]",
                r.IspSLSec, r.IspVacSec, r.EffectiveEtaCStar);

            float peKPa = r.ExitPressurePa * 0.001f;
            guiNozzleFlowStatus = r.IsFlowSeparatedAtSL
                ? string.Format(inv, "Pe: {0:F1} kPa [SL FLOW SEPARATION!]", peKPa)
                : string.Format(inv, "Pe: {0:F1} kPa (Attached @ SL)", peKPa);

            float twrVac = r.ThrustVacKN / Mathf.Max(0.001f, r.DryMassTons * 9.80665f);
            bool isRoMode = RP1TechManager.IsRssRoMode;

            if (!isRoMode)
            {
                guiDryMassDisplay = string.Format(inv, "{0:F0} kg (Vac TWR: {1:F1})", r.DryMassTons * 1000f, twrVac);
                guiCostDisplay = string.Format(inv, "√{0:N0} Funds", r.HardwareCostFunds);
                guiReliabilityDisplay = "Unlimited Ignitions • 0–100% Throttle";
                guiToolingStatus = string.Format(inv, "Cost: √{0:N0} Funds", r.HardwareCostFunds);
                return;
            }

            guiDryMassDisplay = r.IgnitionExtraMassKg > 0.05f
                ? string.Format(inv, "{0:F0} kg (+{1:F1}kg Ign • TWR {2:F1})", r.DryMassTons * 1000f, r.IgnitionExtraMassKg, twrVac)
                : string.Format(inv, "{0:F0} kg (Vac TWR: {1:F1})", r.DryMassTons * 1000f, twrVac);

            guiCostDisplay = string.Format(inv, "√{0:N0} (Ign {1:F2}× • Burn {2:F2}×)",
                r.HardwareCostFunds, r.IgnitionCostMultiplier, r.BurnTimeCostMultiplier);

            string relIgnTag = r.IsGroundOnlyIgnition ? "Pad 0x" : (r.MaxIgnitions + "x Ign");
            guiReliabilityDisplay = string.Format(inv, "{0:F0}s (+{1:F0}s OB) • {2} ({3:P1}→{4:P1})",
                r.RatedBurnTimeSec, r.OverburnMarginSec, relIgnTag, r.IgnitionReliabilityStart, r.IgnitionReliabilityEnd);

            if (hasRP1Tooling)
            {
                guiToolingStatus = isTooled
                    ? string.Format(inv, "Part: √{0:N0} • TOOLED", r.HardwareCostFunds)
                    : string.Format(inv, "Part: √{0:N0} • Tool: ~√{1:N0}", r.HardwareCostFunds, toolingCost);
            }
            else
            {
                guiToolingStatus = string.Format(inv, "Part: √{0:N0} • Tool: ~√{1:N0}",
                    r.HardwareCostFunds, toolingCost);
            }
        }

        private void TriggerEditorAndDeltaVRefresh()
        {
            PAWRangeController.RefreshPAW(part);

            if (EditorLogic.fetch != null && EditorLogic.fetch.ship != null)
            {
                GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
            }

            if (vessel != null && vessel.VesselDeltaV != null)
            {
                vessel.VesselDeltaV.SetCalcsDirty(true, true);
            }
        }

        #endregion

        #region 6. RP-1 ModuleTooling (GetDimensions) & KSP IPart*Modifier Arayüzleri

        public void GetDimensions(out float diameter, out float length)
        {
            diameter = _latestResult.MaxOuterDiameterM > 0f ? _latestResult.MaxOuterDiameterM : 0.5f;
            length = _latestResult.TotalEngineHeightM > 0f ? _latestResult.TotalEngineHeightM : 1.0f;
        }

        public float GetModuleMass(float defaultMass, ModifierStagingSituation sit)
        {
            if (_mecHandlesMass)
                return 0f;

            if (_latestResult.DryMassTons <= 0f)
                return 0f;

            return _latestResult.DryMassTons - defaultMass;
        }

        public ModifierChangeWhen GetModuleMassChangeWhen()
        {
            return ModifierChangeWhen.FIXED;
        }

        public float GetModuleCost(float defaultCost, ModifierStagingSituation sit)
        {
            if (_latestResult.HardwareCostFunds <= 0f)
                return 0f;

            return _latestResult.HardwareCostFunds - defaultCost;
        }

        public ModifierChangeWhen GetModuleCostChangeWhen()
        {
            return ModifierChangeWhen.FIXED;
        }

        public Vector3 GetModuleSize(Vector3 defaultSize, ModifierStagingSituation sit)
        {
            if (_latestResult.TotalEngineHeightM <= 0f)
                return Vector3.zero;

            var currentSize = new Vector3(
                _latestResult.MaxOuterDiameterM,
                _latestResult.TotalEngineHeightM,
                _latestResult.MaxOuterDiameterM);

            return currentSize - defaultSize;
        }

        public ModifierChangeWhen GetModuleSizeChangeWhen()
        {
            return ModifierChangeWhen.FIXED;
        }

        public override string GetInfo()
        {
            var sb = new StringBuilder();
            sb.AppendLine("<b>RO / RP-1 Procedural Rocket Engine</b>");
            sb.AppendLine("• Right-click → <b>Detailed Menu</b> for Visual CAD Designer");
            sb.AppendLine("• RP-1 Tech Tree Progression: TL0 (1945) to TL8 (2019+)");
            sb.AppendLine("• 17 RealFuels Propellants (Classic, Hypergolic, Cryo, Fluorine, Pentaborane, Monoprop, Al-Slurry)");
            sb.AppendLine("• Exponential Ignition Cost/Mass, Progressive Throttle Floor & Hard Cooling Burn Limits");
            sb.AppendLine("• Dynamic Waterfall Plumes, RealFuels, TestLite Overburn & RP-1 Tooling integration.");
            return sb.ToString();
        }

        #endregion

        #region Yardımcı Enum Çözümleyiciler

        private static NozzleType ParseNozzle(string val)
        {
            NozzleType parsed;
            if (!string.IsNullOrEmpty(val) && Enum.TryParse(val, true, out parsed))
                return parsed;
            return NozzleType.Bell;
        }

        private static EngineCycleType ParseCycle(string val)
        {
            EngineCycleType parsed;
            if (!string.IsNullOrEmpty(val) && Enum.TryParse(val, true, out parsed))
                return parsed;
            return EngineCycleType.GasGenerator;
        }

        #endregion
    }
}
