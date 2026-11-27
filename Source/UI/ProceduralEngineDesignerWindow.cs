using System;
using System.Collections.Generic;
using System.Globalization;
using ROProceduralEngine.Data;
using ROProceduralEngine.Integration;
using ROProceduralEngine.Managers;
using ROProceduralEngine.Modules;
using UnityEngine;

namespace ROProceduralEngine.UI
{
    /// <summary>
    /// "Detailed Menu" motor tasarım penceresi. Sade, nötr gri tonlu ve tek vurgu renkli yerleşim:
    /// solda şekil / çevrim / yakıt seçimi ve parametreler, sağda önizleme, performans özeti ve optimizasyon.
    /// </summary>
    public sealed class ProceduralEngineDesignerWindow
    {
        private const string InputLockId = "ROProceduralEngine_DetailedMenuLock";

        private const float WinWidth = 860f;
        private const float HeightStock = 626f;
        private const float HeightRO = 716f;
        private const float Pad = 14f;
        private const float LeftW = 548f;
        private const float RightX = Pad + LeftW + 14f;
        private const float RightW = WinWidth - RightX - Pad;
        private const float Gap = 8f;

        private static readonly string[] CategoryTabLabels =
        {
            "Hydrocarbon", "Storable", "Cryogenic", "Exotic", "Mono / Slurry"
        };

        private static Dictionary<PropellantCategory, PropellantMixtureType[]> _categoryMixtures;
        private static ProceduralEngineDesignerWindow _activeInstance;

        private readonly ModuleProceduralEngine _engine;
        private readonly int _windowId;
        private Rect _windowRect;
        private bool _isOpen;
        private bool _isLockHeld;

        private Texture2D _liveBlueprintTex;
        private bool _blueprintDirty = true;

        private PropellantCategory _selectedPropCategory = PropellantCategory.ClassicHydrocarbon;
        private PropellantMixtureType _lastObservedMixture = PropellantMixtureType.Kerolox;

        private readonly Dictionary<string, string> _textEditBuffers = new Dictionary<string, string>();
        private string _targetThrustText = "500";
        private bool _targetThrustInitialized;

        // Stiller
        private static bool _stylesBuilt;
        private static Texture2D _clearTex;
        private static GUIStyle _winStyle;
        private static GUIStyle _panelStyle;
        private static GUIStyle _cardNormalStyle;
        private static GUIStyle _cardHoverStyle;
        private static GUIStyle _cardActiveStyle;
        private static GUIStyle _cardLockedStyle;
        private static GUIStyle _trackStyle;
        private static GUIStyle _fillStyle;
        private static GUIStyle _titleStyle;
        private static GUIStyle _sectionStyle;
        private static GUIStyle _mutedStyle;
        private static GUIStyle _mutedRightStyle;
        private static GUIStyle _labelStyle;
        private static GUIStyle _labelWarnStyle;
        private static GUIStyle _valueStyle;
        private static GUIStyle _valueWarnStyle;
        private static GUIStyle _unitStyle;
        private static GUIStyle _cardTitleStyle;
        private static GUIStyle _cardTitleActiveStyle;
        private static GUIStyle _cardTitleLockedStyle;
        private static GUIStyle _lockTagStyle;
        private static GUIStyle _fieldStyle;
        private static GUIStyle _buttonStyle;
        private static GUIStyle _segStyle;
        private static GUIStyle _segActiveStyle;
        private static GUIStyle _segLockedStyle;
        private static GUIStyle _tabStyle;
        private static GUIStyle _tabActiveStyle;
        private static GUIStyle _closeStyle;

        private static readonly Color DividerColor = new Color(1f, 1f, 1f, 0.07f);
        private static readonly Color RowLineColor = new Color(1f, 1f, 1f, 0.04f);

        public bool IsOpen => _isOpen;

        private static float WinHeight => RP1TechManager.IsRssRoMode ? HeightRO : HeightStock;

        public ProceduralEngineDesignerWindow(ModuleProceduralEngine engine)
        {
            _engine = engine;
            _windowId = ("ROProcEngineWin_" + engine.GetInstanceID()).GetHashCode();

            float h = WinHeight;
            float startX = Mathf.Max(14f, Screen.width * 0.035f);
            float startY = Mathf.Clamp((Screen.height - h) * 0.5f, 12f, Mathf.Max(14f, Screen.height - h - 12f));
            _windowRect = new Rect(startX, startY, WinWidth, h);
        }

        private static void EnsureCategoryBuckets()
        {
            if (_categoryMixtures != null)
                return;

            _categoryMixtures = new Dictionary<PropellantCategory, PropellantMixtureType[]>();
            foreach (PropellantCategory cat in Enum.GetValues(typeof(PropellantCategory)))
            {
                var list = new List<PropellantMixtureType>();
                IReadOnlyList<PropellantMixtureType> all = EnginePropellantDatabase.AllOrderedMixtures;
                for (int i = 0; i < all.Count; i++)
                {
                    if (EnginePropellantDatabase.Get(all[i]).Category == cat)
                        list.Add(all[i]);
                }
                _categoryMixtures[cat] = list.ToArray();
            }
        }

        #region Açma / Kapama

        public void Toggle()
        {
            if (_isOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (!HighLogic.LoadedSceneIsEditor)
                return;

            if (_activeInstance != null && _activeInstance != this)
                _activeInstance.Close();

            EngineDesignerIcons.EnsureInitialized();
            EnsureStyles();
            EnsureCategoryBuckets();

            _activeInstance = this;
            _isOpen = true;
            _blueprintDirty = true;
            _textEditBuffers.Clear();

            if (_engine != null)
            {
                PropellantMixtureType curMix = EnginePropellantDatabase.ParseMixture(_engine.propellantMixtureName);
                _lastObservedMixture = curMix;
                _selectedPropCategory = EnginePropellantDatabase.Get(curMix).Category;

                if (!_targetThrustInitialized)
                {
                    float initKn = Mathf.Max(10f, Mathf.Round(_engine.CurrentPerformance.ThrustVacKN));
                    _targetThrustText = initKn.ToString("F0", CultureInfo.InvariantCulture);
                    _targetThrustInitialized = true;
                }

                _engine.RefreshPawMenuButtonTitle();
            }
        }

        public void Close()
        {
            _isOpen = false;
            ReleaseEditorLock();
            if (_activeInstance == this)
                _activeInstance = null;

            if (_engine != null)
                _engine.RefreshPawMenuButtonTitle();
        }

        public void MarkBlueprintDirty()
        {
            _blueprintDirty = true;
        }

        public void ClearLifecycleTextBuffers()
        {
            _textEditBuffers.Remove("ign");
            _textEditBuffers.Remove("thr");
            _textEditBuffers.Remove("burn");
        }

        public void Dispose()
        {
            Close();
            if (_liveBlueprintTex != null)
            {
                UnityEngine.Object.Destroy(_liveBlueprintTex);
                _liveBlueprintTex = null;
            }
        }

        #endregion

        public void DrawOnGUI(bool uiVisible)
        {
            if (!_isOpen || !uiVisible || !HighLogic.LoadedSceneIsEditor || _engine == null || _engine.part == null)
            {
                ReleaseEditorLock();
                return;
            }

            EngineDesignerIcons.EnsureInitialized();
            EnsureStyles();
            EnsureCategoryBuckets();

            PropellantMixtureType activeMix = EnginePropellantDatabase.ParseMixture(_engine.propellantMixtureName);
            if (activeMix != _lastObservedMixture)
            {
                _lastObservedMixture = activeMix;
                _selectedPropCategory = EnginePropellantDatabase.Get(activeMix).Category;
            }

            if (_blueprintDirty || _liveBlueprintTex == null)
            {
                _engine.UpdateLiveBlueprintTexture(ref _liveBlueprintTex);
                _blueprintDirty = false;
            }

            _windowRect.width = WinWidth;
            _windowRect.height = WinHeight;
            _windowRect.x = Mathf.Clamp(_windowRect.x, 4f, Mathf.Max(4f, Screen.width - _windowRect.width - 4f));
            _windowRect.y = Mathf.Clamp(_windowRect.y, 4f, Mathf.Max(4f, Screen.height - _windowRect.height - 4f));

            Color prevGuiColor = GUI.color;
            GUI.color = Color.white;
            _windowRect = GUI.Window(_windowId, _windowRect, DrawWindowContents, string.Empty, _winStyle);
            GUI.color = prevGuiColor;

            Vector2 mouseGui = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (_windowRect.Contains(mouseGui) || (_isLockHeld && Input.GetMouseButton(0)))
                AcquireEditorLock();
            else
                ReleaseEditorLock();
        }

        private void DrawWindowContents(int id)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            bool isRoMode = RP1TechManager.IsRssRoMode;
            int activeTL = _engine.ActiveTechLevel;
            int maxTL = _engine.MaxUnlockedTechLevel;
            TechEraDefinition era = TechLevelDatabase.Get(activeTL);
            TechRuleEnvelope rules = _engine.CurrentTechRules;
            EnginePerformanceResult perf = _engine.CurrentPerformance;

            // ---------------------------------------------------------------
            // Başlık
            // ---------------------------------------------------------------
            GUI.Label(new Rect(Pad, 9f, 300f, 20f), "Engine Designer", _titleStyle);

            int symCount = _engine.part.symmetryCounterparts != null ? _engine.part.symmetryCounterparts.Count : 0;
            string tag = isRoMode ? "RSS / RO" : "Stock";
            if (symCount > 0)
                tag += string.Format(inv, "   ·   {0}× symmetry", symCount + 1);
            GUI.Label(new Rect(WinWidth - 340f, 10f, 300f, 18f), tag, _mutedRightStyle);

            if (GUI.Button(new Rect(WinWidth - 34f, 8f, 22f, 22f), "×", _closeStyle))
            {
                Close();
                return;
            }

            DrawLine(new Rect(Pad, 36f, WinWidth - Pad * 2f, 1f), DividerColor);

            // ---------------------------------------------------------------
            // Dönem (Tech level)
            // ---------------------------------------------------------------
            float y = 46f;
            GUI.Label(new Rect(Pad, y + 2f, 40f, 18f), "Era", _sectionStyle);

            float segX = Pad + 40f;
            const float segGap = 3f;
            int eraCount = TechLevelDatabase.MaxTechLevel - TechLevelDatabase.MinTechLevel + 1;
            float segW = (WinWidth - Pad - segX - segGap * (eraCount - 1)) / eraCount;

            for (int lvl = TechLevelDatabase.MinTechLevel; lvl <= TechLevelDatabase.MaxTechLevel; lvl++)
            {
                TechEraDefinition e = TechLevelDatabase.Get(lvl);
                bool unlocked = lvl <= maxTL;
                bool current = lvl == activeTL;
                GUIStyle st = current ? _segActiveStyle : (unlocked ? _segStyle : _segLockedStyle);

                Rect r = new Rect(segX + (lvl - TechLevelDatabase.MinTechLevel) * (segW + segGap), y, segW, 22f);
                string year = StartYear(e.YearsRange) + (lvl == TechLevelDatabase.MaxTechLevel ? "+" : "");
                if (GUI.Button(r, year, st) && unlocked && !current)
                {
                    _engine.ApplyFromDesignerUI(newTechLevel: lvl);
                    _textEditBuffers.Clear();
                }
            }

            y += 27f;
            GUI.Label(new Rect(segX, y, WinWidth - segX - Pad, 16f),
                string.Format(inv, "{0}  —  {1}", era.EraTitle, era.HistoricalExamples), _mutedStyle);

            y += 24f;
            float contentTop = y;

            DrawLeftColumn(y, isRoMode, activeTL, era, rules, perf);
            DrawRightColumn(contentTop, isRoMode, perf);

            GUI.DragWindow(new Rect(0f, 0f, WinWidth - 40f, 36f));
        }

        #region Sol sütun

        private void DrawLeftColumn(
            float y, bool isRoMode, int activeTL,
            TechEraDefinition era, TechRuleEnvelope rules, EnginePerformanceResult perf)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            float x = Pad;

            // --- Nozül ---
            GUI.Label(new Rect(x, y, LeftW, 16f), "Nozzle", _sectionStyle);
            y += 19f;

            NozzleType[] nozTypes = { NozzleType.Bell, NozzleType.Conical, NozzleType.Aerospike };
            string[] nozTitles = { "Bell", "Conical", "Aerospike" };
            Texture2D[] nozIcons =
            {
                EngineDesignerIcons.NozzleBellIcon,
                EngineDesignerIcons.NozzleConicalIcon,
                EngineDesignerIcons.NozzleAerospikeIcon
            };

            float nozW = (LeftW - Gap * 2f) / 3f;
            const float nozH = 74f;
            for (int i = 0; i < nozTypes.Length; i++)
            {
                string name = nozTypes[i].ToString();
                if (DrawCard(
                    new Rect(x + i * (nozW + Gap), y, nozW, nozH),
                    nozIcons[i], nozTitles[i],
                    string.Equals(_engine.nozzleTypeName, name, StringComparison.OrdinalIgnoreCase),
                    TechLevelDatabase.GetRequiredTechLevel(nozTypes[i]),
                    TechLevelDatabase.IsNozzleUnlocked(nozTypes[i], activeTL)))
                {
                    _engine.ApplyFromDesignerUI(nozzle: name);
                }
            }
            y += nozH + 12f;

            // --- Güç çevrimi ---
            GUI.Label(new Rect(x, y, LeftW, 16f), "Power cycle", _sectionStyle);
            y += 19f;

            EngineCycleType[] cycTypes =
            {
                EngineCycleType.PressureFed, EngineCycleType.GasGenerator,
                EngineCycleType.StagedCombustion, EngineCycleType.Expander
            };
            string[] cycTitles = { "Pressure-fed", "Gas generator", "Staged combustion", "Expander" };
            Texture2D[] cycIcons =
            {
                EngineDesignerIcons.CyclePressureFedIcon,
                EngineDesignerIcons.CycleGasGeneratorIcon,
                EngineDesignerIcons.CycleStagedCombIcon,
                EngineDesignerIcons.CycleExpanderIcon
            };

            float cycW = (LeftW - Gap * 3f) / 4f;
            const float cycH = 70f;
            for (int i = 0; i < cycTypes.Length; i++)
            {
                string name = cycTypes[i].ToString();
                if (DrawCard(
                    new Rect(x + i * (cycW + Gap), y, cycW, cycH),
                    cycIcons[i], cycTitles[i],
                    string.Equals(_engine.cycleTypeName, name, StringComparison.OrdinalIgnoreCase),
                    TechLevelDatabase.GetRequiredTechLevel(cycTypes[i]),
                    TechLevelDatabase.IsCycleUnlocked(cycTypes[i], activeTL)))
                {
                    _engine.ApplyFromDesignerUI(cycle: name);
                    _textEditBuffers.Clear();
                }
            }
            y += cycH + 12f;

            // --- Yakıt ---
            PropellantMixtureType currentMix = EnginePropellantDatabase.ParseMixture(_engine.propellantMixtureName);
            PropellantDefinition activeProp = EnginePropellantDatabase.Get(currentMix);

            GUI.Label(new Rect(x, y, 120f, 16f), "Propellant", _sectionStyle);
            GUI.Label(new Rect(x + 120f, y, LeftW - 120f, 16f),
                EnginePropellantDatabase.GetDisplayName(currentMix, isRoMode), _mutedRightStyle);
            y += 19f;

            const float propH = 66f;

            if (isRoMode)
            {
                // RSS / RO MODU: 5 Kimyasal Aile Sekmesi ve 17 RealFuels Yakıtı
                float tabX = x;
                for (int c = 0; c < CategoryTabLabels.Length; c++)
                {
                    var cat = (PropellantCategory)c;
                    bool active = _selectedPropCategory == cat;
                    GUIStyle ts = active ? _tabActiveStyle : _tabStyle;
                    float tw = ts.CalcSize(new GUIContent(CategoryTabLabels[c])).x + 18f;
                    Rect tr = new Rect(tabX, y, tw, 20f);

                    if (GUI.Button(tr, CategoryTabLabels[c], ts))
                        _selectedPropCategory = cat;

                    if (active)
                        GUI.DrawTexture(new Rect(tr.x + 8f, tr.yMax, tw - 16f, 2f), EngineDesignerIcons.SliderFillTex);

                    tabX += tw + 2f;
                }
                DrawLine(new Rect(x, y + 22f, LeftW, 1f), DividerColor);
                y += 30f;

                PropellantMixtureType[] mixes;
                if (!_categoryMixtures.TryGetValue(_selectedPropCategory, out mixes) || mixes == null || mixes.Length == 0)
                    mixes = new[] { PropellantMixtureType.Kerolox };

                float propW = (LeftW - Gap * 4f) / 5f;
                for (int i = 0; i < mixes.Length; i++)
                {
                    PropellantMixtureType mix = mixes[i];
                    PropellantDefinition def = EnginePropellantDatabase.Get(mix);

                    if (DrawCard(
                        new Rect(x + i * (propW + Gap), y, propW, propH),
                        EngineDesignerIcons.GetPropellantIcon(mix, true),
                        def.ShortCardTitle,
                        mix == currentMix,
                        def.DefaultUnlockTechLevel,
                        RP1TechManager.IsPropellantUnlocked(mix, activeTL)))
                    {
                        _lastObservedMixture = mix;
                        _engine.ApplyFromDesignerUI(propellant: mix.ToString());
                        _textEditBuffers.Clear();
                    }
                }
            }
            else
            {
                // STOCK KSP MODU: Sekmesiz, yalnızca Stock KSP yakıtları (LiquidFuel + Oxidizer, MonoPropellant, LiquidFuel)
                IReadOnlyList<PropellantMixtureType> stockMixes = EnginePropellantDatabase.StockMixtures;
                float stockPropW = (LeftW - Gap * (stockMixes.Count - 1)) / stockMixes.Count;
                for (int i = 0; i < stockMixes.Count; i++)
                {
                    PropellantMixtureType mix = stockMixes[i];
                    if (DrawCard(
                        new Rect(x + i * (stockPropW + Gap), y, stockPropW, propH),
                        EngineDesignerIcons.GetPropellantIcon(mix, false),
                        EnginePropellantDatabase.GetShortTitle(mix, false),
                        mix == currentMix,
                        0,
                        true))
                    {
                        _lastObservedMixture = mix;
                        _engine.ApplyFromDesignerUI(propellant: mix.ToString());
                        _textEditBuffers.Clear();
                    }
                }
            }
            y += propH + 14f;

            // --- Parametreler ---
            GUI.Label(new Rect(x, y, 140f, 16f), "Parameters", _sectionStyle);
            string note = isRoMode
                ? string.Format(inv, "{0}, up to {1:F0} s", rules.CoolingShortLabel ?? "Regenerative", rules.MaxAllowedBurnTimeSec)
                : EnginePropellantDatabase.GetDisplayName(currentMix, false);
            GUI.Label(new Rect(x + 140f, y, LeftW - 140f, 16f), note, _mutedRightStyle);
            y += 22f;

            const float rowH = 22f;
            const float step = 26f;

            float pcMin = rules.MinChamberPressureMPa > 0f ? rules.MinChamberPressureMPa : 0.3f;
            float pcMax = rules.MaxChamberPressureMPa > pcMin ? rules.MaxChamberPressureMPa : pcMin + 0.5f;

            float v = SliderRow("dt", new Rect(x, y, LeftW, rowH), "Throat diameter",
                _engine.throatDiameter, 0.03f, era.MaxThroatDiameterM, 0.005f, "m", "F3");
            if (Mathf.Abs(v - _engine.throatDiameter) > 1e-5f) _engine.ApplyFromDesignerUI(dt: v);
            y += step;

            v = SliderRow("eps", new Rect(x, y, LeftW, rowH), "Expansion ratio",
                _engine.expansionRatio, 4f, era.MaxExpansionRatio, 0.5f, ": 1", "F1");
            if (Mathf.Abs(v - _engine.expansionRatio) > 1e-4f) _engine.ApplyFromDesignerUI(eps: v);
            y += step;

            bool isConical = string.Equals(_engine.nozzleTypeName, "Conical", StringComparison.OrdinalIgnoreCase);
            GUI.enabled = !isConical;
            v = SliderRow("bell", new Rect(x, y, LeftW, rowH), isConical ? "Bell length (n/a)" : "Bell length",
                _engine.bellLengthFraction, 0.60f, 1.05f, 0.01f, "×", "F2");
            GUI.enabled = true;
            if (!isConical && Mathf.Abs(v - _engine.bellLengthFraction) > 1e-4f) _engine.ApplyFromDesignerUI(bellFrac: v);
            y += step;

            v = SliderRow("lstar", new Rect(x, y, LeftW, rowH), "Chamber length L*",
                _engine.characteristicLengthLStar, 0.50f, 2.50f, 0.01f, "m", "F2");
            if (Mathf.Abs(v - _engine.characteristicLengthLStar) > 1e-4f) _engine.ApplyFromDesignerUI(lStar: v);
            y += step;

            v = SliderRow("pc", new Rect(x, y, LeftW, rowH), "Chamber pressure",
                _engine.chamberPressureMPa, pcMin, pcMax, 0.05f, "MPa", "F2");
            if (Mathf.Abs(v - _engine.chamberPressureMPa) > 1e-4f)
            {
                _engine.ApplyFromDesignerUI(pcMPa: v);
                _textEditBuffers.Remove("burn");
            }
            y += step;

            bool mono = EnginePropellantDatabase.IsSingleComponentInCurrentMode(currentMix, isRoMode);
            GUI.enabled = !mono;
            v = SliderRow("of", new Rect(x, y, LeftW, rowH), mono ? "Mixture ratio (n/a)" : "Mixture ratio",
                _engine.mixtureRatioOF, (float)activeProp.MinOFRatio, (float)activeProp.MaxOFRatio, 0.01f, "O/F", "F2");
            GUI.enabled = true;
            if (!mono && Mathf.Abs(v - _engine.mixtureRatioOF) > 1e-4f) _engine.ApplyFromDesignerUI(ofRatio: v);
            y += step;

            bool gimLocked = era.MaxGimbalDeg <= 0.01f;
            GUI.enabled = !gimLocked;
            v = SliderRow("gim", new Rect(x, y, LeftW, rowH), "Gimbal range",
                _engine.gimbalRange, 0f, era.MaxGimbalDeg, 0.1f, "°", "F1");
            GUI.enabled = true;
            if (!gimLocked && Mathf.Abs(v - _engine.gimbalRange) > 1e-4f) _engine.ApplyFromDesignerUI(gimbal: v);

            if (!isRoMode)
                return;

            // --- Yalnızca RSS / RO: ateşleme, gaz kolu tabanı, yanma süresi ---
            y += step;
            bool ignLocked = rules.MaxAllowedIgnitions <= rules.MinAllowedIgnitions;
            GUI.enabled = !ignLocked;
            v = SliderRow("ign", new Rect(x, y, LeftW, rowH),
                ignLocked ? "Ignitions (pad only)" : "Ignitions",
                _engine.requestedIgnitions, rules.MinAllowedIgnitions, rules.MaxAllowedIgnitions, 1f,
                _engine.requestedIgnitions < 0.5f ? "pad" : "", "F0");
            GUI.enabled = true;
            int ign = Mathf.RoundToInt(v);
            if (!ignLocked && ign != Mathf.RoundToInt(_engine.requestedIgnitions)) _engine.ApplyFromDesignerUI(ignitions: ign);
            y += step;

            bool thrLocked = rules.IsThrottleLockedAt100;
            GUI.enabled = !thrLocked;
            v = SliderRow("thr", new Rect(x, y, LeftW, rowH),
                thrLocked ? "Min. throttle (fixed)" : "Min. throttle",
                _engine.requestedMinThrottlePct, rules.MinAllowedThrottlePct, 100f, 1f, "%", "F0");
            GUI.enabled = true;
            if (!thrLocked && Mathf.Abs(v - _engine.requestedMinThrottlePct) > 0.4f)
                _engine.ApplyFromDesignerUI(minThrottlePct: Mathf.Round(v));
            y += step;

            bool hot = perf.BurnTimeThermalLoadRatio >= 0.82f;
            v = SliderRow("burn", new Rect(x, y, LeftW, rowH), "Rated burn time",
                _engine.requestedBurnTimeSec, rules.MinAllowedBurnTimeSec, rules.MaxAllowedBurnTimeSec, 5f, "s", "F0",
                warn: hot);
            if (Mathf.Abs(v - _engine.requestedBurnTimeSec) > 0.4f)
                _engine.ApplyFromDesignerUI(burnTimeSec: Mathf.Round(v));
        }

        #endregion

        #region Sağ sütun

        private void DrawRightColumn(float y, bool isRoMode, EnginePerformanceResult r)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            float x = RightX;

            // --- Önizleme ---
            GUI.Label(new Rect(x, y, RightW, 16f), "Preview", _sectionStyle);
            y += 19f;

            Rect frame = new Rect(x, y, RightW, 196f);
            DrawStyle(frame, _panelStyle);
            if (_liveBlueprintTex != null)
                GUI.DrawTexture(new Rect(frame.x + 4f, frame.y + 4f, frame.width - 8f, frame.height - 8f),
                    _liveBlueprintTex, ScaleMode.ScaleToFit);
            y += frame.height + 6f;

            WaterfallPlumeVisualInfo wf = _engine.CurrentPlumeVisuals;
            Color swatch = wf.PlumeOuterColor.a > 0.01f ? wf.PlumeOuterColor : new Color(1f, 0.6f, 0.2f, 1f);
            swatch.a = 1f;
            Color prev = GUI.color;
            GUI.color = swatch;
            GUI.DrawTexture(new Rect(x + 1f, y + 4f, 9f, 9f), EngineDesignerIcons.WhiteSwatchTex);
            GUI.color = prev;
            GUI.Label(new Rect(x + 16f, y, RightW - 16f, 16f),
                string.IsNullOrEmpty(wf.ProfileLabel) ? "Plume" : wf.ProfileLabel, _mutedStyle);
            y += 26f;

            // --- Performans ---
            GUI.Label(new Rect(x, y, RightW, 16f), "Performance", _sectionStyle);
            y += 20f;

            float twr = r.ThrustVacKN / Mathf.Max(0.001f, r.DryMassTons * 9.80665f);

            StatRow(ref y, "Thrust", string.Format(inv, "{0:F1} / {1:F1} kN", r.ThrustSLKN, r.ThrustVacKN));
            StatRow(ref y, "Isp", string.Format(inv, "{0:F0} / {1:F0} s", r.IspSLSec, r.IspVacSec));
            if (r.IsFlowSeparatedAtSL)
                StatRow(ref y, "Sea level", "Flow separation", true);
            StatRow(ref y, "Dry mass", string.Format(inv, "{0:F0} kg", r.DryMassTons * 1000f));
            StatRow(ref y, "TWR (vac)", string.Format(inv, "{0:F1}", twr));
            StatRow(ref y, "Size", string.Format(inv, "Ø {0:F2} × {1:F2} m", r.MaxOuterDiameterM, r.TotalEngineHeightM));

            if (isRoMode)
            {
                StatRow(ref y, "Ignitions", r.IsGroundOnlyIgnition
                    ? "Pad only"
                    : string.Format(inv, "{0}  (max {1})", r.MaxIgnitions, r.MaxAllowedIgnitions));
                StatRow(ref y, "Throttle", r.MinThrottleFraction >= 0.995f
                    ? "Fixed 100%"
                    : string.Format(inv, "{0:F0} – 100%", r.MinThrottleFraction * 100f));
                StatRow(ref y, "Burn time", string.Format(inv, "{0:F0} s  (max {1:F0})", r.RatedBurnTimeSec, r.MaxAllowedBurnTimeSec),
                    r.BurnTimeThermalLoadRatio >= 0.82f);
                StatRow(ref y, "Reliability", string.Format(inv, "{0:P1} → {1:P1}", r.IgnitionReliabilityStart, r.IgnitionReliabilityEnd));
                StatRow(ref y, "Cost", string.Format(inv, "√{0:N0}", r.HardwareCostFunds));
                StatRow(ref y, "Tooling", _engine.LastIsTooled
                    ? "Tooled"
                    : string.Format(inv, "√{0:N0}", _engine.LastToolingCost));
            }
            else
            {
                StatRow(ref y, "Mass flow", string.Format(inv, "{0:F1} kg/s", r.MassFlowRateKgPerSec));
                StatRow(ref y, "Cost", string.Format(inv, "√{0:N0}", r.HardwareCostFunds));
            }

            y += 12f;

            // --- Optimizasyon ---
            GUI.Label(new Rect(x, y, RightW, 16f), "Optimize", _sectionStyle);
            y += 20f;

            float bw = (RightW - 2f * 6f) / 3f;
            if (GUI.Button(new Rect(x, y, bw, 22f), "Sea level", _buttonStyle))
                RunOpt(EngineOptimizationMode.SeaLevelLiftoff);
            if (GUI.Button(new Rect(x + bw + 6f, y, bw, 22f), "Ascent", _buttonStyle))
                RunOpt(EngineOptimizationMode.BoosterAscentAvg);
            if (GUI.Button(new Rect(x + (bw + 6f) * 2f, y, bw, 22f), "Vacuum", _buttonStyle))
                RunOpt(EngineOptimizationMode.VacuumMaxIsp);
            y += 28f;

            if (GUI.Button(new Rect(x, y, bw, 22f), "Max TWR", _buttonStyle))
                RunOpt(EngineOptimizationMode.HighTwrCompact);
            if (GUI.Button(new Rect(x + bw + 6f, y, bw, 22f), "Reliability", _buttonStyle))
                RunOpt(EngineOptimizationMode.HighReliabilityCrewed);
            y += 30f;

            GUI.Label(new Rect(x, y + 2f, 46f, 18f), "Thrust", _labelStyle);
            _targetThrustText = GUI.TextField(new Rect(x + 48f, y, 62f, 22f), _targetThrustText, 7, _fieldStyle);
            GUI.Label(new Rect(x + 114f, y + 2f, 22f, 18f), "kN", _unitStyle);

            float sbw = (RightW - 140f - 6f) / 2f;
            if (GUI.Button(new Rect(x + 140f, y, sbw, 22f), "Fit SL", _buttonStyle))
                RunSizer(true);
            if (GUI.Button(new Rect(x + 140f + sbw + 6f, y, sbw, 22f), "Fit vac", _buttonStyle))
                RunSizer(false);
            y += 28f;

            GUI.Label(new Rect(x, y, RightW, 16f), _engine.LastOptimizerStatus, _mutedStyle);
        }

        private void RunOpt(EngineOptimizationMode mode)
        {
            _engine.RunOptimizationMode(mode);
            _textEditBuffers.Clear();
        }

        private void RunSizer(bool seaLevel)
        {
            float kn;
            if (float.TryParse(_targetThrustText.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out kn))
            {
                _engine.RunTargetThrustSizer(kn, seaLevel);
                _textEditBuffers.Remove("dt");
            }
        }

        private static void StatRow(ref float y, string label, string value, bool warn = false)
        {
            float x = RightX;
            GUI.Label(new Rect(x, y, 90f, 18f), label, _labelStyle);
            GUI.Label(new Rect(x + 90f, y, RightW - 90f, 18f), value, warn ? _valueWarnStyle : _valueStyle);
            DrawLine(new Rect(x, y + 19f, RightW, 1f), RowLineColor);
            y += 21f;
        }

        #endregion

        #region Kart ve slider çizimi

        private static bool DrawCard(Rect rect, Texture2D icon, string title, bool selected, int requiredTL, bool unlocked)
        {
            Event ev = Event.current;
            bool hover = unlocked && rect.Contains(ev.mousePosition);

            GUIStyle bg = !unlocked ? _cardLockedStyle
                : selected ? _cardActiveStyle
                : hover ? _cardHoverStyle
                : _cardNormalStyle;
            DrawStyle(rect, bg);

            if (icon != null)
            {
                Color prev = GUI.color;
                if (!unlocked)
                    GUI.color = new Color(1f, 1f, 1f, 0.28f);
                else if (!selected && !hover)
                    GUI.color = new Color(1f, 1f, 1f, 0.85f);

                GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 5f, rect.width - 12f, rect.height - 25f),
                    icon, ScaleMode.ScaleToFit);
                GUI.color = prev;
            }

            GUIStyle ts = !unlocked ? _cardTitleLockedStyle : (selected ? _cardTitleActiveStyle : _cardTitleStyle);
            GUI.Label(new Rect(rect.x + 3f, rect.yMax - 19f, rect.width - 6f, 15f), title, ts);

            if (!unlocked)
                GUI.Label(new Rect(rect.x + 4f, rect.y + 3f, rect.width - 8f, 13f), "TL" + requiredTL, _lockTagStyle);

            if (unlocked && ev.type == EventType.MouseDown && ev.button == 0 && hover)
            {
                GUI.FocusControl(null);
                ev.Use();
                return true;
            }
            return false;
        }

        private float SliderRow(
            string key, Rect row, string label, float current,
            float minVal, float maxVal, float step, string unit, string format, bool warn = false)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            float safeMax = Mathf.Max(minVal, maxVal);
            float result = Mathf.Clamp(current, minVal, safeMax);

            GUI.Label(new Rect(row.x, row.y + 2f, 150f, 18f), label, warn ? _labelWarnStyle : _labelStyle);

            const float fieldW = 60f;
            const float unitW = 32f;
            float trackX = row.x + 156f;
            float trackW = row.width - 156f - fieldW - unitW - 14f;

            Rect hit = new Rect(trackX - 6f, row.y, trackW + 12f, row.height);
            Rect track = new Rect(trackX, row.y + row.height * 0.5f - 2f, trackW, 4f);

            int controlId = GUIUtility.GetControlID(FocusType.Passive, hit);
            Event ev = Event.current;
            bool interactive = GUI.enabled && safeMax > minVal + 1e-5f;

            if (interactive)
            {
                if (ev.type == EventType.MouseDown && ev.button == 0 && hit.Contains(ev.mousePosition))
                {
                    GUIUtility.hotControl = controlId;
                    GUI.FocusControl(null);
                    result = Quantize(Mathf.Lerp(minVal, safeMax, Mathf.Clamp01((ev.mousePosition.x - trackX) / trackW)), minVal, safeMax, step);
                    _textEditBuffers.Remove(key);
                    ev.Use();
                }
                else if (ev.type == EventType.MouseDrag && GUIUtility.hotControl == controlId)
                {
                    result = Quantize(Mathf.Lerp(minVal, safeMax, Mathf.Clamp01((ev.mousePosition.x - trackX) / trackW)), minVal, safeMax, step);
                    _textEditBuffers.Remove(key);
                    ev.Use();
                }
                else if (ev.type == EventType.MouseUp && GUIUtility.hotControl == controlId)
                {
                    GUIUtility.hotControl = 0;
                    ev.Use();
                }
            }

            float norm = safeMax > minVal + 1e-5f ? Mathf.Clamp01((result - minVal) / (safeMax - minVal)) : 1f;

            if (ev.type == EventType.Repaint)
            {
                Color prev = GUI.color;
                if (!GUI.enabled)
                    GUI.color = new Color(1f, 1f, 1f, 0.35f);

                _trackStyle.Draw(track, false, false, false, false);

                if (norm > 0.001f)
                {
                    Color fillPrev = GUI.color;
                    if (warn)
                        GUI.color = new Color(fillPrev.r, fillPrev.g * 0.62f, fillPrev.b * 0.55f, fillPrev.a);
                    _fillStyle.Draw(new Rect(track.x, track.y, Mathf.Max(4f, trackW * norm), track.height), false, false, false, false);
                    GUI.color = fillPrev;
                }

                if (GUI.enabled)
                    GUI.DrawTexture(new Rect(trackX + trackW * norm - 6f, row.y + row.height * 0.5f - 6f, 12f, 12f),
                        EngineDesignerIcons.SliderKnobTex);

                GUI.color = prev;
            }

            string ctrlName = "ProcNum_" + key;
            bool focused = GUI.GetNameOfFocusedControl() == ctrlName;
            if (!focused || !_textEditBuffers.ContainsKey(key))
                _textEditBuffers[key] = result.ToString(format, inv);

            Rect fieldRect = new Rect(row.xMax - unitW - fieldW, row.y, fieldW, row.height);
            GUI.SetNextControlName(ctrlName);
            string edited = GUI.TextField(fieldRect, _textEditBuffers[key], 8, _fieldStyle);

            if (edited != _textEditBuffers[key])
            {
                _textEditBuffers[key] = edited;
                float parsed;
                if (float.TryParse(edited.Replace(',', '.'), NumberStyles.Float, inv, out parsed))
                    result = Mathf.Clamp(parsed, minVal, safeMax);
            }

            if (focused && ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter))
            {
                GUI.FocusControl(null);
                ev.Use();
            }

            GUI.Label(new Rect(row.xMax - unitW + 6f, row.y + 2f, unitW - 6f, 18f), unit, _unitStyle);
            return result;
        }

        private static float Quantize(float v, float min, float max, float step)
        {
            if (step <= 0f)
                return v;
            return Mathf.Clamp(min + Mathf.Round((v - min) / step) * step, min, max);
        }

        private static void DrawStyle(Rect r, GUIStyle s)
        {
            if (Event.current.type == EventType.Repaint)
                s.Draw(r, false, false, false, false);
        }

        private static void DrawLine(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        private static string StartYear(string range)
        {
            if (string.IsNullOrEmpty(range))
                return "?";
            int cut = range.IndexOfAny(new[] { '–', '-' });
            return cut > 0 ? range.Substring(0, cut).Trim() : range.Trim();
        }

        #endregion

        #region Editör kilidi ve stiller

        private void AcquireEditorLock()
        {
            if (_isLockHeld) return;
            InputLockManager.SetControlLock(ControlTypes.EDITOR_SOFT_LOCK | ControlTypes.CAMERACONTROLS, InputLockId);
            _isLockHeld = true;
        }

        private void ReleaseEditorLock()
        {
            if (!_isLockHeld) return;
            InputLockManager.RemoveControlLock(InputLockId);
            _isLockHeld = false;
        }

        private static GUIStyle BoxStyle(Texture2D tex, int border)
        {
            return new GUIStyle
            {
                normal = { background = tex },
                border = new RectOffset(border, border, border, border)
            };
        }

        private static GUIStyle TextStyle(int size, Color color, TextAnchor anchor, bool bold = false)
        {
            return new GUIStyle
            {
                fontSize = size,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                alignment = anchor,
                clipping = TextClipping.Clip,
                normal = { textColor = color }
            };
        }

        private static void EnsureStyles()
        {
            if (_stylesBuilt && _winStyle != null && _winStyle.normal.background != null)
                return;

            if (_clearTex == null)
            {
                _clearTex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontUnloadUnusedAsset };
                _clearTex.SetPixel(0, 0, Color.clear);
                _clearTex.Apply();
            }

            Color text = new Color(0.90f, 0.90f, 0.91f, 1f);
            Color textSoft = new Color(0.80f, 0.81f, 0.83f, 1f);
            Color muted = new Color(0.55f, 0.56f, 0.60f, 1f);
            Color section = new Color(0.64f, 0.65f, 0.68f, 1f);
            Color dim = new Color(0.40f, 0.41f, 0.44f, 1f);
            Color warn = new Color(0.93f, 0.62f, 0.34f, 1f);

            _winStyle = BoxStyle(EngineDesignerIcons.WindowBgTex, 7);
            _winStyle.padding = new RectOffset(0, 0, 0, 0);
            _panelStyle = BoxStyle(EngineDesignerIcons.PanelBgTex, 6);
            _cardNormalStyle = BoxStyle(EngineDesignerIcons.CardNormalTex, 6);
            _cardHoverStyle = BoxStyle(EngineDesignerIcons.CardHoverTex, 6);
            _cardActiveStyle = BoxStyle(EngineDesignerIcons.CardActiveTex, 6);
            _cardLockedStyle = BoxStyle(EngineDesignerIcons.CardLockedTex, 6);
            _trackStyle = BoxStyle(EngineDesignerIcons.SliderTrackTex, 2);
            _fillStyle = BoxStyle(EngineDesignerIcons.SliderFillTex, 2);

            _titleStyle = TextStyle(14, text, TextAnchor.MiddleLeft, true);
            _sectionStyle = TextStyle(11, section, TextAnchor.MiddleLeft, true);
            _mutedStyle = TextStyle(11, muted, TextAnchor.MiddleLeft);
            _mutedRightStyle = TextStyle(11, muted, TextAnchor.MiddleRight);
            _labelStyle = TextStyle(11, textSoft, TextAnchor.MiddleLeft);
            _labelWarnStyle = TextStyle(11, warn, TextAnchor.MiddleLeft);
            _valueStyle = TextStyle(11, text, TextAnchor.MiddleRight, true);
            _valueWarnStyle = TextStyle(11, warn, TextAnchor.MiddleRight, true);
            _unitStyle = TextStyle(11, muted, TextAnchor.MiddleLeft);
            _cardTitleStyle = TextStyle(11, textSoft, TextAnchor.MiddleCenter);
            _cardTitleActiveStyle = TextStyle(11, text, TextAnchor.MiddleCenter, true);
            _cardTitleLockedStyle = TextStyle(11, dim, TextAnchor.MiddleCenter);
            _lockTagStyle = TextStyle(9, muted, TextAnchor.MiddleRight, true);

            _fieldStyle = new GUIStyle
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleRight,
                padding = new RectOffset(6, 7, 0, 0),
                border = new RectOffset(4, 4, 4, 4),
                clipping = TextClipping.Clip,
                normal = { background = EngineDesignerIcons.InputFieldBgTex, textColor = text },
                focused = { background = EngineDesignerIcons.CardActiveTex, textColor = Color.white }
            };

            _buttonStyle = new GUIStyle
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(5, 5, 5, 5),
                clipping = TextClipping.Clip,
                normal = { background = EngineDesignerIcons.BtnNormalTex, textColor = textSoft },
                hover = { background = EngineDesignerIcons.BtnHoverTex, textColor = text },
                active = { background = EngineDesignerIcons.CardActiveTex, textColor = Color.white }
            };

            _segStyle = new GUIStyle(_buttonStyle) { fontSize = 11 };
            _segActiveStyle = new GUIStyle(_buttonStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { background = EngineDesignerIcons.CardActiveTex, textColor = Color.white },
                hover = { background = EngineDesignerIcons.CardActiveTex, textColor = Color.white }
            };
            _segLockedStyle = new GUIStyle(_buttonStyle)
            {
                normal = { background = EngineDesignerIcons.CardLockedTex, textColor = dim },
                hover = { background = EngineDesignerIcons.CardLockedTex, textColor = dim },
                active = { background = EngineDesignerIcons.CardLockedTex, textColor = dim }
            };

            _tabStyle = new GUIStyle
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = _clearTex, textColor = muted },
                hover = { background = _clearTex, textColor = text },
                active = { background = _clearTex, textColor = Color.white }
            };
            _tabActiveStyle = new GUIStyle(_tabStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { background = _clearTex, textColor = text },
                hover = { background = _clearTex, textColor = text }
            };

            _closeStyle = new GUIStyle
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = _clearTex, textColor = muted },
                hover = { background = EngineDesignerIcons.BtnHoverTex, textColor = text },
                active = { background = EngineDesignerIcons.BtnNormalTex, textColor = Color.white },
                border = new RectOffset(5, 5, 5, 5)
            };

            _stylesBuilt = true;
        }

        #endregion
    }
}
