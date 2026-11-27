using System;
using System.Collections.Generic;
using ROProceduralEngine.Data;
using UnityEngine;

namespace ROProceduralEngine.Geometry
{
    /// <summary>
    /// Güç çevrimi (Pressure-Fed, Gas Generator, Staged Combustion, Expander),
    /// yakıt çifti (Kerolox, Hydrolox, Methalox, Hypergolic), karışım oranı (O/F),
    /// yanma odası basıncı (Pc), L*, genişleme oranı (ε), boğaz çapı (Dt), gimbal açısı
    /// ve nozül konturuna (Rao Bell, Conical, Aerospike) duyarlı çok-materyalli 3D motor üretici.
    /// </summary>
    public sealed class EngineGeometryBuilder
    {
        private const int MainRadialSegments = 40;
        private const int ColliderRadialSegments = 16;

        private readonly Part _part;
        private Transform _modelRoot;
        private Transform _procRoot;
        private Transform _gimbalPivotTransform;
        private Transform _thrustTransform;
        private Transform _ggExhaustTransform;
        private Transform _externalPowerheadMesh;

        // Sabit üst montaj çerçevesi mesh'i (Machinery materyali)
        private Mesh _upperFixedFrameMesh;

        // GimbalPivot altında birlikte dönen 4 materyal katmanı mesh'leri
        private Mesh _primaryBellMesh;       // Ana yanma odası ve rejeneratif çan
        private Mesh _secondaryDarkMesh;     // Radyatif niobyum/ablatif etek & GG egzoz borusu
        private Mesh _machineryMesh;         // Türbopompa, ön-yanma odaları, takviye kuşakları, TVC pistonları
        private Mesh _plumbingAccentMesh;    // Yakıta özgü kriyojenik/hipergolik borular, gooseneck & valfler

        private Mesh _colliderMesh;
        private MeshCollider _bodyCollider;

        // Sıfır GC tahsisli yeniden kullanılabilir geometri tamponları
        private readonly ProceduralMeshBuffer _bufUpperFixed = new ProceduralMeshBuffer();
        private readonly ProceduralMeshBuffer _bufPrimary = new ProceduralMeshBuffer();
        private readonly ProceduralMeshBuffer _bufSecondary = new ProceduralMeshBuffer();
        private readonly ProceduralMeshBuffer _bufMachinery = new ProceduralMeshBuffer();
        private readonly ProceduralMeshBuffer _bufPlumbing = new ProceduralMeshBuffer();
        private readonly ProceduralMeshBuffer _bufCollider = new ProceduralMeshBuffer();

        private EngineMaterialPalette _palette;

        public Transform GimbalPivotTransform => _gimbalPivotTransform;
        public Transform ThrustTransform => _thrustTransform;
        public Transform GasGeneratorExhaustTransform => _ggExhaustTransform;
        public bool HasOpenGasGeneratorDump { get; private set; }
        public float GasGeneratorDumpDiameterM { get; private set; }

        public EngineGeometryBuilder(Part part, string externalPowerheadTransformName = "")
        {
            _part = part;
            InitializeHierarchy(externalPowerheadTransformName);
        }

        private void InitializeHierarchy(string externalPowerheadName)
        {
            _modelRoot = _part.FindModelTransform("model");
            if (_modelRoot == null)
                _modelRoot = _part.transform;

            if (!string.IsNullOrEmpty(externalPowerheadName))
                _externalPowerheadMesh = _part.FindModelTransform(externalPowerheadName);

            if (_palette == null)
                _palette = new EngineMaterialPalette();

            // ÖNCE ProcEngineRoot'u bul/oluştur ki prefab klonlandığında kendi MeshRenderer'larımızı kukla sanıp gizlemeyelim!
            _procRoot = GetOrCreateTransform(_modelRoot, "ProcEngineRoot");

            // Kukla RootModel.mu mesh/collider bileşenlerini gizle (_procRoot altındakilere dokunmaz)
            HideDummyRootRenderers();

            Transform upperFixedTr = GetOrCreateTransform(_procRoot, "ProcUpperMount");
            _gimbalPivotTransform = GetOrCreateTransform(_procRoot, "GimbalPivot");

            Transform primaryTr = GetOrCreateTransform(_gimbalPivotTransform, "ProcChamberBell");
            Transform darkSkirtTr = GetOrCreateTransform(_gimbalPivotTransform, "ProcRadiativeAndExhaust");
            Transform machineryTr = GetOrCreateTransform(_gimbalPivotTransform, "ProcTurbomachinery");
            Transform plumbingTr = GetOrCreateTransform(_gimbalPivotTransform, "ProcPropellantPlumbing");
            _thrustTransform = GetOrCreateTransform(_gimbalPivotTransform, "thrustTransform");
            _ggExhaustTransform = GetOrCreateTransform(_gimbalPivotTransform, "ggExhaustTransform");

            // KSP Standardı: thrustTransform +Z ekseni egzoz yönünü (-Y) göstermelidir
            _thrustTransform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _ggExhaustTransform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            _upperFixedFrameMesh = EnsureMeshComponents(upperFixedTr, "UpperFixedMesh", _palette.StructuralMachineryMat);
            _primaryBellMesh = EnsureMeshComponents(primaryTr, "PrimaryBellMesh", _palette.PrimaryChamberBellMat);
            _secondaryDarkMesh = EnsureMeshComponents(darkSkirtTr, "SecondaryDarkMesh", _palette.SecondaryDarkSkirtMat);
            _machineryMesh = EnsureMeshComponents(machineryTr, "MachineryMesh", _palette.StructuralMachineryMat);
            _plumbingAccentMesh = EnsureMeshComponents(plumbingTr, "PlumbingAccentMesh", _palette.PropellantPlumbingMat);

            _bodyCollider = _procRoot.GetComponent<MeshCollider>();
            if (_bodyCollider == null)
                _bodyCollider = _procRoot.gameObject.AddComponent<MeshCollider>();

            if (_colliderMesh == null)
                _colliderMesh = new Mesh { name = "ProcEngineConvexCollider" };

            _bodyCollider.sharedMesh = _colliderMesh;
            _bodyCollider.convex = true;

            if (HighLogic.LoadedSceneIsEditor || HighLogic.LoadedSceneIsFlight)
            {
                _part.RefreshHighlighter();
            }
        }

        private void HideDummyRootRenderers()
        {
            if (_modelRoot == null)
                return;

            MeshRenderer[] renderers = _modelRoot.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                if (r == null) continue;
                if (_procRoot != null && r.transform.IsChildOf(_procRoot)) continue;
                if (_externalPowerheadMesh != null && r.transform.IsChildOf(_externalPowerheadMesh)) continue;

                r.enabled = false;
            }

            Collider[] colliders = _modelRoot.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider c = colliders[i];
                if (c == null) continue;
                if (_procRoot != null && c.transform.IsChildOf(_procRoot)) continue;

                c.enabled = false;
            }
        }

        /// <summary>
        /// Tüm termodinamik, çevrim, yakıt ve geometrik parametrelere göre motorun 3D modelini baştan kurar.
        /// </summary>
        public void RebuildGeometry(
            EnginePerformanceResult perf,
            NozzleType nozzleType,
            EngineCycleType cycleType,
            PropellantMixtureType mixtureType,
            float mixtureRatioOF,
            float chamberPressureMPa,
            float characteristicLengthLStar,
            float expansionRatio,
            float bellLengthFraction,
            float gimbalRangeDeg,
            bool adjustEditorAttachNodes)
        {
            if (_procRoot == null || _palette == null)
                InitializeHierarchy(string.Empty);

            // 1. Yakıt çifti ve çevrime özgü metal/kriyojenik renk ve doku temasını uygula
            _palette.ApplyTheme(mixtureType, cycleType, chamberPressureMPa);
            HasOpenGasGeneratorDump = false;
            GasGeneratorDumpDiameterM = 0f;

            _bufUpperFixed.Clear();
            _bufPrimary.Clear();
            _bufSecondary.Clear();
            _bufMachinery.Clear();
            _bufPlumbing.Clear();
            _bufCollider.Clear();

            float rt = 0.5f * perf.ThroatDiameterM;
            float re = 0.5f * perf.ExitDiameterM;
            float rc = 0.5f * perf.ChamberDiameterM;

            // Hacimsel yakıt ve oksitleyici akış oranlarını hesapla (Boru ve pompa çaplarını doğrudan belirler!)
            PropellantDefinition propDef = PropellantDatabase.Get(mixtureType);
            float fuelVolRatio, oxVolRatio;
            PropellantDatabase.ComputeNormalizedVolumeRatios(propDef, mixtureRatioOF, out fuelVolRatio, out oxVolRatio);

            float headTotalH = perf.PowerheadHeightM + perf.GimbalSectionHeightM;
            // Üst sabit montaj yüksekliği (%28): Gimbal rulmanı tam bu düzlemin altında yer alır
            float upperMountH = Mathf.Clamp(headTotalH * 0.26f, 0.045f, 0.35f);
            float pivotY = -upperMountH;
            float phSpanBelowPivot = Mathf.Max(0.08f, headTotalH - upperMountH);

            _gimbalPivotTransform.localPosition = new Vector3(0f, pivotY, 0f);
            _gimbalPivotTransform.localRotation = Quaternion.identity;

            // 2. ÜST SABİT TANK MONTAJ FLANŞI & GİMBAL YATAĞI (_procRoot koordinatlarında: Y = 0 .. -upperMountH)
            float mountRadius = BuildUpperTankMountFrame(rc, re, upperMountH, cycleType, nozzleType, gimbalRangeDeg);

            // 3. YANMA ODASI + BOĞAZ + NOZÜL KONTURU + KUŞAKLAR (GimbalPivot koordinatlarında: y = -phSpanBelowPivot .. yExit)
            float yChamberTop = -phSpanBelowPivot;
            float yThroat = yChamberTop - perf.ChamberLengthM;
            float yExit = yThroat - perf.NozzleLengthM;

            BuildChamberAndNozzleAssembly(
                rt, re, rc,
                yChamberTop, yThroat, yExit,
                perf.ChamberLengthM, perf.NozzleLengthM,
                chamberPressureMPa, expansionRatio, bellLengthFraction,
                nozzleType, cycleType, mixtureType);

            // 4. GÜÇ ÇEVRİMİ & YAKIT TÜRÜNE ÖZGÜ GÜÇ BAŞLIĞI, TÜRBOPOMPA, PREBURNER VE BORULAMA
            if (_externalPowerheadMesh != null)
            {
                float scaleFactor = perf.ChamberDiameterM;
                _externalPowerheadMesh.localPosition = Vector3.zero;
                _externalPowerheadMesh.localScale = new Vector3(scaleFactor, headTotalH / Mathf.Max(0.1f, scaleFactor), scaleFactor);
            }
            else
            {
                BuildCycleSpecificPowerhead(
                    rt, re, rc, mountRadius, upperMountH,
                    phSpanBelowPivot, yChamberTop, yThroat, yExit,
                    perf.ChamberLengthM, perf.NozzleLengthM,
                    chamberPressureMPa, expansionRatio,
                    fuelVolRatio, oxVolRatio,
                    nozzleType, cycleType, mixtureType);
            }

            // 5. GİMBAL HİDROLİK TVC AKTÜATÖRLERİ VEYA SABİT KİLİT DİKMELERİ
            BuildGimbalActuators(rc, mountRadius, upperMountH, yChamberTop, gimbalRangeDeg, chamberPressureMPa);

            // 6. TAMPONLARI UNITY MESH NESNELERİNE AKTAR
            _bufUpperFixed.ApplyToMesh(_upperFixedFrameMesh);
            _bufPrimary.ApplyToMesh(_primaryBellMesh);
            _bufSecondary.ApplyToMesh(_secondaryDarkMesh);
            _bufMachinery.ApplyToMesh(_machineryMesh);
            _bufPlumbing.ApplyToMesh(_plumbingAccentMesh);

            // 7. İTKİ VEKTÖR NOKTASI (Nozül Çıkış Düzlemi)
            _thrustTransform.localPosition = new Vector3(0f, yExit, 0f);
            _thrustTransform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // 8. CONVEX FİZİK COLLIDER & ATTACH NODE GÜNCELLEMESİ
            UpdateConvexCollider(perf, rc, re, mountRadius);
            UpdateAttachNodes(perf.TotalEngineHeightM, perf.MaxOuterDiameterM, adjustEditorAttachNodes);
        }

        #region A. Üst Sabit Tank Montaj Flanşı & Gimbal Kardan Yatağı

        private float BuildUpperTankMountFrame(
            float rc, float re, float upperMountH,
            EngineCycleType cycle, NozzleType nozzle, float gimbalDeg)
        {
            float baseFlangeR = nozzle == NozzleType.Aerospike
                ? Mathf.Max(rc * 1.15f, re * 0.82f)
                : rc * (cycle == EngineCycleType.StagedCombustion ? 1.24f :
                        cycle == EngineCycleType.GasGenerator ? 1.12f : 1.02f);

            baseFlangeR = Mathf.Max(baseFlangeR, 0.07f);
            float flangeH = Mathf.Clamp(upperMountH * 0.32f, 0.015f, 0.07f);

            if (cycle == EngineCycleType.PressureFed || cycle == EngineCycleType.Expander)
            {
                // Hafif açık halka montaj flanşı + merkez kardan mafsal yuvası (Kafes çubukları içinden görünür)
                _bufUpperFixed.AddTorusRing(new Vector3(0f, -0.5f * flangeH, 0f), baseFlangeR, flangeH * 0.65f, 32, 10);

                float cardanR = Mathf.Max(0.03f, rc * 0.34f);
                var pedestal = new List<Vector2>
                {
                    new Vector2(0.001f, 0f),
                    new Vector2(cardanR * 1.25f, 0f),
                    new Vector2(cardanR, -upperMountH),
                    new Vector2(0.001f, -upperMountH)
                };
                _bufUpperFixed.AddLathe(pedestal, 20, Vector3.zero, Quaternion.identity);

                // Merkez kardan halkasını üst halkaya bağlayan 4 yatay örümcek kolu
                float armR = Mathf.Max(0.008f, flangeH * 0.38f);
                for (int i = 0; i < 4; i++)
                {
                    float ang = (i * 90f + 45f) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    _bufUpperFixed.AddCylinderBetween(
                        dir * (cardanR * 0.9f) + new Vector3(0f, -upperMountH * 0.7f, 0f),
                        dir * baseFlangeR + new Vector3(0f, -0.5f * flangeH, 0f),
                        armR, armR * 0.85f, 10);
                }
            }
            else
            {
                // Yüksek itkili dövme konik itki adaptörü (Gas Generator & Staged Combustion)
                float neckR = Mathf.Max(0.04f, rc * (0.48f + 0.012f * gimbalDeg));
                var mountProfile = new List<Vector2>
                {
                    new Vector2(0.001f, 0f),
                    new Vector2(baseFlangeR, 0f),
                    new Vector2(baseFlangeR, -flangeH),
                    new Vector2(baseFlangeR * 0.86f, -flangeH * 1.25f),
                    new Vector2(neckR, -upperMountH),
                    new Vector2(0.001f, -upperMountH)
                };
                _bufUpperFixed.AddLathe(mountProfile, 32, Vector3.zero, Quaternion.identity);
            }

            return baseFlangeR;
        }

        #endregion

        #region B. Yanma Odası, Boğaz Yakası, Nozül Konturu ve Takviye Kuşakları

        private void BuildChamberAndNozzleAssembly(
            float rt, float re, float rc,
            float yChamberTop, float yThroat, float yExit,
            float chamberLen, float nozzleLen,
            float pcMPa, float eps, float bellFrac,
            NozzleType nozzleType, EngineCycleType cycle, PropellantMixtureType mixture)
        {
            float pcNorm = Mathf.Clamp01((pcMPa - 1f) / 24f);
            float wallThickness = Mathf.Clamp(0.028f * rt * (1f + 0.7f * pcNorm) + 0.004f, 0.004f, 0.055f);

            if (nozzleType == NozzleType.Aerospike)
            {
                BuildAerospikeAssembly(rt, re, rc, yChamberTop, yThroat, yExit, chamberLen, nozzleLen, pcNorm);
                return;
            }

            // 1. Tam Yanma Odası + Boğaz + Nozül Profil Noktalarını Üret
            List<Vector2> fullProfile = GenerateChamberAndNozzleContour(
                rt, re, rc, yChamberTop, yThroat, chamberLen, nozzleLen, eps, bellFrac, nozzleType);

            // 2. Rejeneratif Çan vs Koyu Radyatif/Ablatif Uzantı Eteği Ayrım Noktasını Belirle
            // Pressure-Fed, Hypergolic veya yüksek genişleme oranlı (ε > 22) vakum motorlarında alt etek koyu Niobyum/Karbon olur!
            float radiativeSplitFrac = GetRadiativeSkirtStartFraction(nozzleType, cycle, mixture, eps);

            if (radiativeSplitFrac < 0.98f)
            {
                float ySplit = Mathf.Lerp(yThroat, yExit, radiativeSplitFrac);
                List<Vector2> upperRegen = new List<Vector2>();
                List<Vector2> lowerRadiative = new List<Vector2>();

                SplitProfileAtY(fullProfile, ySplit, upperRegen, lowerRadiative);

                // Üst rejeneratif soğutmalı gövde (Çevresel soğutma borusu dokusu uTile=3)
                _bufPrimary.AddThickLathe(upperRegen, wallThickness, MainRadialSegments, uTile: 3f, vTile: 2f);
                // Alt koyu radyatif Niobyum / Karbon-Karbon vakum uzantı eteği
                _bufSecondary.AddThickLathe(lowerRadiative, wallThickness * 0.72f, MainRadialSegments, uTile: 2f, vTile: 1.5f);

                // Geçiş düzlemine cıvatalı soğutma manifoldu flanş halkası ekle
                float rSplit = SampleProfileRadiusAtY(fullProfile, ySplit);
                float flangeTubeR = Mathf.Clamp(0.045f * rt + 0.006f, 0.007f, 0.055f);
                _bufMachinery.AddTorusRing(new Vector3(0f, ySplit, 0f), rSplit + flangeTubeR * 0.55f, flangeTubeR, 36, 10);
            }
            else
            {
                _bufPrimary.AddThickLathe(fullProfile, wallThickness, MainRadialSegments, uTile: 3f, vTile: 2.5f);
            }

            // 3. Yüksek Basınç (Pc) Boğaz Takviye Ceket Bileziği (Pc yükseldikçe kalınlaşır)
            float throatJacketR = rt + wallThickness * (0.4f + 1.1f * pcNorm);
            float throatBandTube = Mathf.Clamp(0.032f * rt * (0.7f + pcNorm), 0.005f, 0.048f);
            _bufMachinery.AddTorusRing(new Vector3(0f, yThroat + 0.06f * chamberLen, 0f),
                SampleProfileRadiusAtY(fullProfile, yThroat + 0.06f * chamberLen) + throatBandTube * 0.4f,
                throatBandTube, 32, 10);
            _bufMachinery.AddTorusRing(new Vector3(0f, yChamberTop - 0.14f * chamberLen, 0f),
                rc + throatBandTube * 0.45f, throatBandTube * 1.15f, 32, 10);

            // 4. Çevresel Nozül Takviye Kuşakları (Bell) veya Boyuna Kaynak Kaburgaları (Conical)
            if (nozzleType == NozzleType.Conical)
            {
                // 15° Konik nozüle özgü 8 adet boyuna yapısal takviye kaburgası + kalın çıkış bileziği
                float ribR = Mathf.Clamp(0.024f * rt + 0.003f, 0.004f, 0.030f);
                for (int i = 0; i < 8; i++)
                {
                    float ang = (i * 45f) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 pTop = dir * (throatJacketR + ribR * 0.3f) + new Vector3(0f, yThroat - 0.04f * nozzleLen, 0f);
                    Vector3 pBot = dir * (re + ribR * 0.4f) + new Vector3(0f, yExit + 0.02f * nozzleLen, 0f);
                    _bufMachinery.AddCylinderBetween(pTop, pBot, ribR * 0.85f, ribR, 8);
                }
                _bufMachinery.AddTorusRing(new Vector3(0f, yExit + ribR, 0f), re + ribR * 0.5f, ribR * 1.25f, 36, 10);
            }
            else
            {
                // Rao Çan nozül: Genişleme oranı (ε), çan uzunluğu ve Pc arttıkça kuşak sayısı (2..9) ve kalınlığı artar!
                int ringCount = Mathf.Clamp(Mathf.RoundToInt(1.5f + Mathf.Sqrt(eps) * 0.55f * bellFrac + pcNorm * 1.8f), 2, 9);
                float ringTubeBase = Mathf.Clamp(0.020f * rt * (0.8f + 0.7f * pcNorm) + 0.003f, 0.004f, 0.036f);

                for (int i = 1; i <= ringCount; i++)
                {
                    float frac = (float)i / (ringCount + 0.35f);
                    float yRing = Mathf.Lerp(yThroat, yExit, frac);
                    float rAtY = SampleProfileRadiusAtY(fullProfile, yRing);
                    float tubeR = ringTubeBase * Mathf.Lerp(0.85f, 1.20f, frac);
                    _bufMachinery.AddTorusRing(new Vector3(0f, yRing, 0f), rAtY + tubeR * 0.45f, tubeR, 36, 8);
                }

                // Çan ağzı dudak takviye halkası
                _bufMachinery.AddTorusRing(new Vector3(0f, yExit + ringTubeBase, 0f), re + ringTubeBase * 0.4f, ringTubeBase * 1.25f, 36, 10);
            }

            // 5. Yakıt Kimyasına Özgü Enjektör Detayları (Hipergolik Valfler, Monoprop Katalizör Yatağı, Triprop Slurry Halkası)
            PropellantDefinition propInfo = EnginePropellantDatabase.Get(mixture);
            if (propInfo.IsHypergolic && !propInfo.IsMonopropellant)
            {
                float valveR = Mathf.Clamp(0.14f * rc, 0.015f, 0.09f);
                float yValve = yChamberTop - 0.12f * chamberLen;
                for (int i = 0; i < 4; i++)
                {
                    float ang = (i * 90f + 45f) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    _bufPlumbing.AddCylinderBetween(
                        dir * (rc * 0.88f) + new Vector3(0f, yValve, 0f),
                        dir * (rc + valveR * 1.6f) + new Vector3(0f, yValve, 0f),
                        valveR, valveR * 0.9f, 12);
                }
            }
            else if (propInfo.IsMonopropellant)
            {
                // Gümüş / İridyum Katalitik Ayrışma Yatağı Kuşağı
                float catTubeR = Mathf.Clamp(0.085f * rc, 0.010f, 0.055f);
                float yCat = yChamberTop - 0.20f * chamberLen;
                _bufPlumbing.AddTorusRing(new Vector3(0f, yCat, 0f), rc + catTubeR * 0.45f, catTubeR, 32, 10);
            }
            else if (propInfo.IsTripropellant)
            {
                // Alüminyum Slurry 3. Bileşen Yardımcı Enjeksiyon Manifoldu
                float slurTubeR = Mathf.Clamp(0.095f * rc, 0.012f, 0.065f);
                float ySlur = yChamberTop - 0.15f * chamberLen;
                _bufPlumbing.AddTorusRing(new Vector3(0f, ySlur, 0f), rc + slurTubeR * 0.55f, slurTubeR, 32, 10);
            }
        }

        private void BuildAerospikeAssembly(
            float rt, float re, float rc,
            float yChamberTop, float yThroat, float yExit,
            float chamberLen, float plugLen, float pcNorm)
        {
            // 1. Dış Halka (Annular) Dağıtıcı Cowl Gövdesi
            float cowlTopR = Mathf.Max(rc * 0.90f, re * 0.76f);
            float cowlMidR = Mathf.Max(rc, re * 0.98f);
            var cowlProfile = new List<Vector2>
            {
                new Vector2(0.01f, yChamberTop),
                new Vector2(cowlTopR, yChamberTop),
                new Vector2(cowlMidR, Mathf.Lerp(yChamberTop, yThroat, 0.45f)),
                new Vector2(re * 1.02f, Mathf.Lerp(yChamberTop, yThroat, 0.85f)),
                new Vector2(re, yThroat)
            };
            _bufMachinery.AddLathe(cowlProfile, MainRadialSegments, Vector3.zero, Quaternion.identity);

            // 2. Çevresel İkiz Yakıt/Oksitleyici Toroidal Halka Manifoldu
            float torusTubeR = Mathf.Clamp(0.07f * re, 0.012f, 0.075f);
            _bufPlumbing.AddTorusRing(new Vector3(0f, Mathf.Lerp(yChamberTop, yThroat, 0.38f), 0f),
                cowlMidR + torusTubeR * 0.55f, torusTubeR, 36, 10);
            _bufPlumbing.AddTorusRing(new Vector3(0f, Mathf.Lerp(yChamberTop, yThroat, 0.65f), 0f),
                re * 1.01f + torusTubeR * 0.45f, torusTubeR * 0.85f, 36, 10);

            // 3. J-2T-250K Tarzı Çevresel Ayrı (Discrete) Mini İtki Odası Modülleri (Çapa göre 12..24 adet!)
            int moduleCount = Mathf.Clamp(Mathf.RoundToInt(re * 22f), 12, 24);
            float modRadius = Mathf.Clamp((Mathf.PI * re / moduleCount) * 0.58f, 0.012f, 0.085f);
            for (int i = 0; i < moduleCount; i++)
            {
                float ang = (i * 360f / moduleCount) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 modTop = dir * (cowlMidR * 0.94f) + new Vector3(0f, Mathf.Lerp(yChamberTop, yThroat, 0.30f), 0f);
                Vector3 modBot = dir * (re * 0.97f) + new Vector3(0f, yThroat - 0.04f * plugLen, 0f);
                _bufPrimary.AddCylinderBetween(modTop, modBot, modRadius * 0.85f, modRadius * 1.05f, 10);
            }

            // 4. Merkez İzentropik Kesik Tıkaç (Truncated Aerospike Plug) + Koyu Taban Gaz (Base-Bleed) Plakası
            float rPlugRoot = Mathf.Sqrt(Mathf.Max(0.0004f, re * re - rt * rt));
            float rPlugBase = 0.24f * rPlugRoot;

            var plugProfile = new List<Vector2>(20);
            plugProfile.Add(new Vector2(rPlugRoot, yThroat + 0.03f * plugLen));
            int steps = 18;
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                float curve = Mathf.Pow(1f - t, 1.48f);
                float r = Mathf.Lerp(rPlugBase, rPlugRoot, curve);
                float y = Mathf.Lerp(yThroat, yExit, t);
                plugProfile.Add(new Vector2(r, y));
            }
            _bufPrimary.AddLathe(plugProfile, MainRadialSegments, Vector3.zero, Quaternion.identity, uTile: 3f, vTile: 1.5f);

            // Kesik taban base-bleed plakası (Koyu ısıl alaşım)
            var baseCapProfile = new List<Vector2>
            {
                new Vector2(rPlugBase * 0.98f, yExit),
                new Vector2(rPlugBase * 0.85f, yExit - 0.025f * plugLen),
                new Vector2(0.001f, yExit - 0.025f * plugLen)
            };
            _bufSecondary.AddLathe(baseCapProfile, 28, Vector3.zero, Quaternion.identity);
        }

        private static float GetRadiativeSkirtStartFraction(
            NozzleType nozzle, EngineCycleType cycle, PropellantMixtureType mixture, float eps)
        {
            if (nozzle != NozzleType.Bell)
                return 1.0f;

            if (cycle == EngineCycleType.PressureFed)
                return 0.22f; // AJ10 tarzı erken başlayan büyük radyatif/ablatif çan

            PropellantDefinition prop = EnginePropellantDatabase.Get(mixture);
            if ((prop.IsHypergolic || mixture == PropellantMixtureType.AluminizedSlurry) && eps > 12f)
                return 0.34f; // Kolombiyum / Karbon-Karbon radyatif uzantı

            if (cycle == EngineCycleType.GasGenerator && eps > 32f)
                return 0.42f; // Merlin 1D Vac / F-1 türbin aspiratör halkası sonrası koyu Niobyum etek

            if (cycle == EngineCycleType.StagedCombustion && eps > 45f)
                return 0.58f;

            if (cycle == EngineCycleType.Expander && eps > 65f)
                return 0.64f; // RL10B-2 karbon-karbon uzantı konisi

            return 1.0f; // Tam boy parlak rejeneratif çan
        }

        #endregion

        #region C. Güç Çevrimi & Yakıt Türüne Özgü 3D Güç Başlığı (Powerhead & Plumbing)

        private void BuildCycleSpecificPowerhead(
            float rt, float re, float rc, float mountRadius, float upperMountH,
            float phSpan, float yChamberTop, float yThroat, float yExit,
            float chamberLen, float nozzleLen,
            float pcMPa, float eps,
            float fuelVolRatio, float oxVolRatio,
            NozzleType nozzleType, EngineCycleType cycle, PropellantMixtureType mixture)
        {
            // Yakıt ve oksitleyici hacimsel akış oranlarına göre gerçekçi boru yarıçapları!
            // Örn: Hydrolox'ta LH2 düşük yoğunluklu olduğu için fuelVolRatio ~0.73 çıkar -> LH2 borusu ve pompası belirgin şekilde kalındır!
            float pcScale = Mathf.Pow(Mathf.Max(0.5f, pcMPa) / 8.0f, 0.14f);
            float basePipeR = Mathf.Clamp(0.17f * rt * pcScale + 0.010f, 0.012f, 0.34f * rc);
            float rFuelPipe = basePipeR * Mathf.Sqrt(Mathf.Clamp(2.0f * fuelVolRatio, 0.35f, 1.85f));
            float rOxPipe = basePipeR * Mathf.Sqrt(Mathf.Clamp(2.0f * oxVolRatio, 0.35f, 1.85f));

            // Ortak Merkez Enjektör Kubbesi (yChamberTop üzerinde kubbe geçişi)
            float domeH = Mathf.Min(phSpan * 0.36f, rc * 0.55f);
            var domeProfile = new List<Vector2>
            {
                new Vector2(0.001f, yChamberTop + domeH),
                new Vector2(rc * 0.52f, yChamberTop + domeH * 0.85f),
                new Vector2(rc * 0.82f, yChamberTop + domeH * 0.35f),
                new Vector2(rc * 0.74f, yChamberTop)
            };
            _bufMachinery.AddLathe(domeProfile, 28, Vector3.zero, Quaternion.identity);

            switch (cycle)
            {
                case EngineCycleType.PressureFed:
                    BuildPressureFedPowerhead(rc, mountRadius, upperMountH, phSpan, yChamberTop, domeH, rFuelPipe, rOxPipe, mixture);
                    break;

                case EngineCycleType.GasGenerator:
                    BuildGasGeneratorPowerhead(
                        rt, re, rc, phSpan, yChamberTop, yThroat, yExit,
                        chamberLen, nozzleLen, pcMPa, eps, rFuelPipe, rOxPipe, nozzleType, mixture);
                    break;

                case EngineCycleType.StagedCombustion:
                    BuildStagedCombustionPowerhead(
                        rt, rc, phSpan, yChamberTop, yThroat,
                        chamberLen, pcMPa, rFuelPipe, rOxPipe, mixture);
                    break;

                case EngineCycleType.Expander:
                    BuildExpanderPowerhead(
                        rt, rc, mountRadius, upperMountH, phSpan, yChamberTop, yThroat,
                        chamberLen, domeH, rFuelPipe, rOxPipe, mixture);
                    break;
            }
        }

        /// <summary>
        /// 1. PRESSURE-FED (AJ10 / Apollo SPS / Draco):
        /// Türbopompa YOK; açık üçgen uzay-kafes (truss) dikmeleri, küresel basınç regülatörü ve doğrudan valf besleme hatları.
        /// </summary>
        private void BuildPressureFedPowerhead(
            float rc, float mountRadius, float upperMountH, float phSpan, float yChamberTop, float domeH,
            float rFuelPipe, float rOxPipe, PropellantMixtureType mixture)
        {
            // 8 adet üçgenlenmiş açık uzay-kafes (spaceframe truss) dikmesi (Üst montaj simidine tam oturur)
            float strutR = Mathf.Clamp(0.055f * rc, 0.006f, 0.032f);
            float yRingLocal = upperMountH * 0.84f;
            int pairs = 4;
            for (int i = 0; i < pairs; i++)
            {
                float a0 = (i * 90f) * Mathf.Deg2Rad;
                float aLeft = (i * 90f - 36f) * Mathf.Deg2Rad;
                float aRight = (i * 90f + 36f) * Mathf.Deg2Rad;

                Vector3 pBot = new Vector3(Mathf.Cos(a0) * rc * 0.88f, yChamberTop + 0.05f * domeH, Mathf.Sin(a0) * rc * 0.88f);
                Vector3 pTopL = new Vector3(Mathf.Cos(aLeft) * mountRadius * 0.96f, yRingLocal, Mathf.Sin(aLeft) * mountRadius * 0.96f);
                Vector3 pTopR = new Vector3(Mathf.Cos(aRight) * mountRadius * 0.96f, yRingLocal, Mathf.Sin(aRight) * mountRadius * 0.96f);

                _bufMachinery.AddCylinderBetween(pTopL, pBot, strutR, strutR, 8);
                _bufMachinery.AddCylinderBetween(pTopR, pBot, strutR, strutR, 8);
            }

            // Merkez Küresel Helyum / Basınç Regülatör Akümülatörü
            float sphereR = Mathf.Clamp(phSpan * 0.24f, 0.025f, rc * 0.42f);
            float ySphere = -0.38f * phSpan;
            AddSphere(_bufPlumbing, new Vector3(0f, ySphere, 0f), sphereR, 14);

            if (EnginePropellantDatabase.Get(mixture).IsMonopropellant)
            {
                // Monopropellant (HTP / Hydrazine): Tek merkez katalizör yatağı besleme hattı
                float rMono = Mathf.Max(rFuelPipe, rOxPipe) * 1.15f;
                _bufPlumbing.AddBezierTube(
                    new Vector3(0f, upperMountH * 0.85f, -rc * 0.35f),
                    new Vector3(0f, -0.22f * phSpan, -rc * 0.65f),
                    new Vector3(0f, yChamberTop + domeH * 1.05f, -rc * 0.35f),
                    new Vector3(0f, yChamberTop + domeH * 0.80f, 0f),
                    rMono, rMono * 1.08f, 10, 12);
                return;
            }

            // Doğrudan İkiz Yakıt (-X) ve Oksitleyici (+X) Besleme Boruları
            _bufPlumbing.AddBezierTube(
                new Vector3(-rc * 0.42f, upperMountH * 0.85f, 0f),
                new Vector3(-rc * 0.72f, -0.25f * phSpan, 0f),
                new Vector3(-rc * 0.78f, yChamberTop + domeH * 0.9f, 0f),
                new Vector3(-rc * 0.48f, yChamberTop + domeH * 0.4f, 0f),
                rFuelPipe * 0.95f, rFuelPipe, 10, 12);

            _bufPlumbing.AddBezierTube(
                new Vector3(rc * 0.42f, upperMountH * 0.85f, 0f),
                new Vector3(rc * 0.72f, -0.25f * phSpan, 0f),
                new Vector3(rc * 0.78f, yChamberTop + domeH * 0.9f, 0f),
                new Vector3(rc * 0.48f, yChamberTop + domeH * 0.4f, 0f),
                rOxPipe * 0.95f, rOxPipe, 10, 12);
        }

        /// <summary>
        /// 2. GAS GENERATOR (Merlin 1D / Merlin Vac / F-1 / Vulcain):
        /// Yan eksende türbopompa şaftı, gaz jeneratörü yanma kutusu, soğutma dönüş borusu ve
        /// ε <= 32 iken açık yan egzoz bacası (dump pipe), ε > 32 iken çanı saran türbin aspiratör halkası!
        /// </summary>
        private void BuildGasGeneratorPowerhead(
            float rt, float re, float rc,
            float phSpan, float yChamberTop, float yThroat, float yExit,
            float chamberLen, float nozzleLen,
            float pcMPa, float eps, float rFuelPipe, float rOxPipe,
            NozzleType nozzleType, PropellantMixtureType mixture)
        {
            float pcFactor = Mathf.Pow(Mathf.Max(2f, pcMPa) / 8.0f, 0.18f);

            // Merkez Gimbal Boyun Sütunu + Ana Enjektör Besleme Gövdesi
            _bufMachinery.AddCylinderBetween(
                Vector3.zero,
                new Vector3(0f, yChamberTop + 0.15f * phSpan, 0f),
                rc * 0.36f, rc * 0.50f, 20);

            // Yan Eksende (+X, +Z yönünde) Dikey/Hafif Eğimli Türbopompa & Gaz Jeneratörü Grubu
            float pumpOffsetR = rc * 0.88f + Mathf.Max(rFuelPipe, rOxPipe) * 1.4f;
            Vector3 pumpAxisDir = new Vector3(0.82f, 0f, 0.57f).normalized;
            Vector3 pumpTop = pumpAxisDir * (pumpOffsetR * 0.90f) + new Vector3(0f, -0.10f * phSpan, 0f);
            Vector3 pumpBot = pumpAxisDir * (pumpOffsetR * 1.04f) + new Vector3(0f, yChamberTop - 0.18f * chamberLen, 0f);

            // Hydrolox çok kademeli uzun LH2 pompası gerektirir -> pompa çapı ve salyangozu yakıt hacmiyle büyür
            float fuelVoluteR = Mathf.Clamp(rFuelPipe * 2.25f * pcFactor, 0.025f, rc * 0.56f);
            float oxVoluteR = Mathf.Clamp(rOxPipe * 2.15f * pcFactor, 0.025f, rc * 0.52f);
            float turbineR = Mathf.Max(fuelVoluteR, oxVoluteR) * 0.92f;

            Vector3 pumpMid1 = Vector3.Lerp(pumpTop, pumpBot, 0.38f);
            Vector3 pumpMid2 = Vector3.Lerp(pumpTop, pumpBot, 0.72f);

            // Üst Yakıt Pompası Salyangozu + Orta Oksitleyici Pompası + Alt Gaz Jeneratörü Türbini
            _bufMachinery.AddCylinderBetween(pumpTop, pumpMid1, fuelVoluteR * 0.78f, fuelVoluteR, 18);
            _bufMachinery.AddCylinderBetween(pumpMid1, pumpMid2, oxVoluteR, oxVoluteR * 0.95f, 18);
            _bufSecondary.AddCylinderBetween(pumpMid2, pumpBot, turbineR * 1.05f, turbineR * 0.85f, 18);

            // Gaz Jeneratörü Küresel/Silindirik Yanma Kutusu (GG Combustor)
            Vector3 ggHead = pumpTop + new Vector3(0f, 0.08f * phSpan, 0f);
            _bufSecondary.AddCylinderBetween(ggHead, pumpTop, turbineR * 0.55f, turbineR * 0.72f, 14);

            // Tanktan Pompalara İnen Kriyojenik/Yakıt Emiş Hatları
            _bufPlumbing.AddBezierTube(
                new Vector3(pumpTop.x * 0.55f, 0f, pumpTop.z * 0.55f),
                new Vector3(pumpTop.x * 0.85f, -0.15f * phSpan, pumpTop.z * 0.85f),
                pumpMid1 + pumpAxisDir * (oxVoluteR * 0.6f),
                pumpMid1,
                rOxPipe, rOxPipe * 0.9f, 10, 12);

            // Pompadan Ana Enjektör Kubbesine Yüksek Basınç Besleme Kemeri
            _bufPlumbing.AddBezierTube(
                pumpMid1,
                pumpMid1 + new Vector3(-pumpAxisDir.x * 0.35f * rc, 0.22f * phSpan, -pumpAxisDir.z * 0.35f * rc),
                new Vector3(0f, yChamberTop + 0.45f * phSpan, 0f),
                new Vector3(0f, yChamberTop + 0.12f * phSpan, 0f),
                rOxPipe * 0.92f, rOxPipe * 1.05f, 12, 12);

            // Karşı Yandan (-X) Yanma Odası Rejeneratif Soğutma Ceketine İnen Yakıt Hattı
            Vector3 coolInlet = new Vector3(-rc * 1.03f, Mathf.Lerp(yChamberTop, yThroat, 0.72f), 0f);
            _bufPlumbing.AddBezierTube(
                pumpTop,
                new Vector3(-rc * 0.75f, -0.35f * phSpan, pumpTop.z * 0.4f),
                new Vector3(-rc * 1.22f, yChamberTop - 0.15f * chamberLen, 0f),
                coolInlet,
                rFuelPipe * 0.88f, rFuelPipe * 0.80f, 14, 12);

            // İMZA ÖZELLİK: GAZ JENERATÖRÜ TÜRBİN EGZOZ SİSTEMİ
            float exhaustR = Mathf.Clamp(turbineR * 0.62f, 0.018f, rt * 0.58f);

            if (nozzleType != NozzleType.Aerospike && eps > 32f)
            {
                // VAKUM MODU (Merlin 1D Vac / F-1 Tarzı):
                // Türbin egzoz borusu çanın %42 hizasındaki sarmal Aspiratör Halkasına (Wrap-Around Collar) bağlanır!
                float yAspirator = Mathf.Lerp(yThroat, yExit, 0.42f);
                float rBellAtAsp = Mathf.Lerp(rt, re, Mathf.Pow(0.42f, 0.72f));
                float collarMajorR = rBellAtAsp + exhaustR * 0.85f;

                _bufSecondary.AddTorusRing(new Vector3(0f, yAspirator, 0f), collarMajorR, exhaustR * 0.95f, 36, 12);

                Vector3 collarEntry = pumpAxisDir * collarMajorR + new Vector3(0f, yAspirator, 0f);
                _bufSecondary.AddBezierTube(
                    pumpBot,
                    pumpBot + new Vector3(pumpAxisDir.x * 0.15f * rc, -0.30f * chamberLen, pumpAxisDir.z * 0.15f * rc),
                    collarEntry + new Vector3(pumpAxisDir.x * 0.12f * rc, 0.25f * nozzleLen, pumpAxisDir.z * 0.12f * rc),
                    collarEntry,
                    exhaustR, exhaustR * 0.92f, 14, 14);
            }
            else
            {
                // BOOSTER / DENİZ SEVİYESİ MODU (Merlin 1D / Vulcain / RS-68 Tarzı):
                // Açık Türbin Egzoz Bacası (Open Dump Stack) çanın yanından aşağıya iner!
                float dumpEndFrac = nozzleType == NozzleType.Aerospike ? 0.15f : 0.62f;
                float yDumpExit = Mathf.Lerp(yThroat, yExit, dumpEndFrac);
                float lateralOut = Mathf.Max(rc * 1.16f, Mathf.Lerp(rt, re, dumpEndFrac) + exhaustR * 1.55f);

                Vector3 dumpMid = pumpAxisDir * (Mathf.Max(rc * 1.15f, pumpOffsetR * 1.02f))
                                  + new Vector3(0f, yThroat, 0f);
                Vector3 dumpEnd = pumpAxisDir * lateralOut + new Vector3(0f, yDumpExit, 0f);
                Vector3 dumpCtrl2 = Vector3.Lerp(dumpMid, dumpEnd, 0.55f);

                _bufSecondary.AddBezierTube(
                    pumpBot,
                    Vector3.Lerp(pumpBot, dumpMid, 0.5f) + pumpAxisDir * (0.06f * rc),
                    dumpCtrl2,
                    dumpEnd,
                    exhaustR, exhaustR * 1.18f, 16, 14, capStart: true, capEnd: false);

                // Waterfall ikincil türbin egzoz alevi transformunu açık egzoz ağzına yerleştir
                HasOpenGasGeneratorDump = true;
                GasGeneratorDumpDiameterM = exhaustR * 1.18f * 2.0f;
                if (_ggExhaustTransform != null)
                {
                    Vector3 exitTangent = (dumpEnd - dumpCtrl2).normalized;
                    if (exitTangent.sqrMagnitude < 0.01f)
                        exitTangent = Vector3.down;
                    _ggExhaustTransform.localPosition = dumpEnd;
                    _ggExhaustTransform.localRotation = Quaternion.LookRotation(exitTangent, pumpAxisDir);
                }

                // Egzoz borusunu yanma odasına bağlayan yapısal kelepçe dikmesi
                _bufMachinery.AddCylinderBetween(
                    pumpAxisDir * (rt * 1.05f) + new Vector3(0f, yThroat, 0f),
                    dumpMid,
                    exhaustR * 0.28f, exhaustR * 0.28f, 8);
            }
        }

        /// <summary>
        /// 3. STAGED COMBUSTION (RD-180 / RD-191 / RS-25 SSME / Raptor):
        /// Kriyojeniklerde (Hydrolox/Methalox) ÇİFT simetrik Ön-Yanma Odası (Fuel & Ox Preburners - RS-25/Raptor tarzı),
        /// Kerolox/Hypergolic'te TEK dev Oksitleyici-Zengin Ön-Yanma Kulesi (RD-191/NK-33 tarzı) ve kalın deveboynu (Gooseneck) sıcak gaz boruları!
        /// </summary>
        private void BuildStagedCombustionPowerhead(
            float rt, float rc,
            float phSpan, float yChamberTop, float yThroat,
            float chamberLen, float pcMPa,
            float rFuelPipe, float rOxPipe,
            PropellantMixtureType mixture)
        {
            float pcScale = Mathf.Pow(Mathf.Clamp(pcMPa, 7f, 30f) / 16.0f, 0.22f);

            // Ağır Yüksek-Basınç Ana Enjektör Manifoldu (Hot-Gas Collector Ring)
            float collectorR = rc * (0.86f + 0.10f * pcScale);
            _bufMachinery.AddCylinderBetween(
                new Vector3(0f, -0.05f * phSpan, 0f),
                new Vector3(0f, yChamberTop + 0.26f * phSpan, 0f),
                rc * 0.44f, rc * 0.58f, 20);
            _bufMachinery.AddTorusRing(
                new Vector3(0f, yChamberTop + 0.14f * phSpan, 0f),
                collectorR, Mathf.Clamp(0.18f * rc * pcScale, 0.018f, 0.12f), 32, 12);

            bool dualPreburners = (mixture == PropellantMixtureType.Hydrolox ||
                                   mixture == PropellantMixtureType.Methalox ||
                                   mixture == PropellantMixtureType.FLOX70CH4 ||
                                   mixture == PropellantMixtureType.FluorineHydrolox ||
                                   mixture == PropellantMixtureType.AluminizedSlurry);

            if (dualPreburners)
            {
                // RS-25 SSME / Raptor Tarzı ÇİFT SİMETRİK ÖN-YANMA ODASI + ÇİFT GOOSENECK SICAK GAZ MANİFOLDU
                BuildPreburnerAndGooseneck(
                    sideSign: -1f, // -X: Yakıt-Zengin Ön-Yanma Odası (Hydrolox'ta daha büyük!)
                    rc: rc, phSpan: phSpan, yChamberTop: yChamberTop, chamberLen: chamberLen,
                    pipeR: rFuelPipe, pcScale: pcScale);

                BuildPreburnerAndGooseneck(
                    sideSign: +1f, // +X: Oksitleyici-Zengin Ön-Yanma Odası
                    rc: rc, phSpan: phSpan, yChamberTop: yChamberTop, chamberLen: chamberLen,
                    pipeR: rOxPipe, pcScale: pcScale);
            }
            else
            {
                // RD-191 / RD-180 / RD-253 Tarzı TEK DEV OKSİTLEYİCİ-ZENGİN PREBURNER KULESİ (+X) & KARŞI ANA POMPA (-X)
                float bigPbRadius = Mathf.Clamp((rOxPipe + rFuelPipe) * 1.45f * pcScale, 0.04f, rc * 0.64f);
                float xOff = rc * 0.96f + bigPbRadius * 0.55f;

                Vector3 pbDomeTop = new Vector3(xOff, -0.12f * phSpan, 0f);
                Vector3 pbTurbineMid = new Vector3(xOff * 1.03f, yChamberTop - 0.05f * chamberLen, 0f);
                Vector3 mainPumpBot = new Vector3(xOff * 0.98f, yChamberTop - 0.36f * chamberLen, 0f);

                AddSphere(_bufMachinery, pbDomeTop, bigPbRadius * 0.92f, 16);
                _bufMachinery.AddCylinderBetween(pbDomeTop, pbTurbineMid, bigPbRadius * 0.92f, bigPbRadius * 1.05f, 20);
                _bufSecondary.AddCylinderBetween(pbTurbineMid, mainPumpBot, bigPbRadius * 0.96f, bigPbRadius * 0.78f, 18);

                // Kalın Deveboynu (Gooseneck) Sıcak Gaz Transfer Borusu (Preburner -> Ana Enjektör)
                float hotGasDuctR = Mathf.Clamp(bigPbRadius * 0.54f, 0.022f, rc * 0.34f);
                _bufPlumbing.AddBezierTube(
                    Vector3.Lerp(pbDomeTop, pbTurbineMid, 0.55f),
                    new Vector3(xOff * 0.85f, -0.02f * phSpan, 0.35f * rc),
                    new Vector3(0.30f * rc, yChamberTop + 0.52f * phSpan, 0.18f * rc),
                    new Vector3(0.15f * rc, yChamberTop + 0.16f * phSpan, 0f),
                    hotGasDuctR, hotGasDuctR * 1.08f, 16, 14);

                // Karşı yanda (-X) Yüksek Basınç Rejeneratif Soğutma Besleme Kollektörü
                _bufPlumbing.AddBezierTube(
                    mainPumpBot,
                    new Vector3(0.3f * rc, yChamberTop - 0.42f * chamberLen, -rc * 1.18f),
                    new Vector3(-rc * 1.15f, yChamberTop - 0.55f * chamberLen, -0.3f * rc),
                    new Vector3(-rc * 0.98f, Mathf.Lerp(yChamberTop, yThroat, 0.82f), 0f),
                    rFuelPipe * 0.95f, rFuelPipe * 0.85f, 16, 12);
            }
        }

        private void BuildPreburnerAndGooseneck(
            float sideSign, float rc, float phSpan, float yChamberTop, float chamberLen,
            float pipeR, float pcScale)
        {
            float pbR = Mathf.Clamp(pipeR * 2.15f * pcScale, 0.028f, rc * 0.54f);
            float xPos = sideSign * (rc * 0.90f + pbR * 0.65f);

            Vector3 pbTop = new Vector3(xPos, -0.20f * phSpan, 0f);
            Vector3 pumpBot = new Vector3(xPos * 1.02f, yChamberTop - 0.28f * chamberLen, 0f);

            // Ön-yanma odası kubbesi + Yüksek basınç türbopompa gövdesi
            AddSphere(_bufMachinery, pbTop, pbR * 0.90f, 14);
            _bufMachinery.AddCylinderBetween(pbTop, pumpBot, pbR * 0.90f, pbR * 0.82f, 18);

            // Deveboynu (Gooseneck) Sıcak Gaz Borusu (Preburner çıkışından ana enjektör halkasına)
            float ductR = Mathf.Clamp(pbR * 0.55f, 0.018f, rc * 0.28f);
            _bufPlumbing.AddBezierTube(
                Vector3.Lerp(pbTop, pumpBot, 0.36f),
                new Vector3(xPos * 0.92f, 0.02f * phSpan, sideSign * 0.24f * rc),
                new Vector3(sideSign * 0.42f * rc, yChamberTop + 0.50f * phSpan, sideSign * 0.12f * rc),
                new Vector3(sideSign * 0.36f * rc, yChamberTop + 0.15f * phSpan, 0f),
                ductR, ductR * 1.06f, 14, 14);

            // Üst tank emiş hattı
            _bufPlumbing.AddBezierTube(
                new Vector3(sideSign * rc * 0.48f, 0f, -sideSign * 0.20f * rc),
                new Vector3(xPos * 0.82f, -0.22f * phSpan, -sideSign * 0.28f * rc),
                pumpBot + new Vector3(0f, 0.16f * chamberLen, -sideSign * pbR * 0.7f),
                Vector3.Lerp(pbTop, pumpBot, 0.75f),
                pipeR, pipeR * 0.90f, 10, 12);
        }

        /// <summary>
        /// 4. EXPANDER CYCLE (RL10 / Vinci):
        /// Açık üst itki kafesi, yatay eksenli kompakt yüksek devirli türbopompa ve
        /// yanma odası soğutma ceketinden çıkan sıcak hidrojen/metan türbin döngü borusu!
        /// </summary>
        private void BuildExpanderPowerhead(
            float rt, float rc, float mountRadius, float upperMountH,
            float phSpan, float yChamberTop, float yThroat,
            float chamberLen, float domeH,
            float rFuelPipe, float rOxPipe, PropellantMixtureType mixture)
        {
            // 6 adet açık Centaur tarzı borusal itki kafesi dikmesi (Üst montaj simidine tam oturur)
            float strutR = Mathf.Clamp(0.052f * rc, 0.006f, 0.028f);
            float yRingLocal = upperMountH * 0.84f;
            for (int i = 0; i < 6; i++)
            {
                float aTop = (i * 60f) * Mathf.Deg2Rad;
                float aBot = (i * 60f + 24f) * Mathf.Deg2Rad;
                Vector3 pTop = new Vector3(Mathf.Cos(aTop) * mountRadius * 0.96f, yRingLocal, Mathf.Sin(aTop) * mountRadius * 0.96f);
                Vector3 pBot = new Vector3(Mathf.Cos(aBot) * rc * 0.84f, yChamberTop + 0.15f * domeH, Mathf.Sin(aBot) * rc * 0.84f);
                _bufMachinery.AddCylinderBetween(pTop, pBot, strutR, strutR, 8);
            }

            // RL10 Tarzı YATAY Konumlu Kompakt Yüksek Devirli Türbopompa & Dişli Kutusu (+X tarafında Z ekseni boyunca)
            float pumpR = Mathf.Clamp(Mathf.Max(rFuelPipe, rOxPipe) * 1.85f, 0.024f, rc * 0.42f);
            float pumpHalfLen = rc * 0.62f;
            float xPump = rc * 0.92f + pumpR * 0.75f;
            float yPump = yChamberTop + 0.12f * phSpan;

            Vector3 horizLeft = new Vector3(xPump, yPump, -pumpHalfLen);
            Vector3 horizRight = new Vector3(xPump, yPump, pumpHalfLen);
            _bufMachinery.AddCylinderBetween(horizLeft, horizRight, pumpR * 0.88f, pumpR, 16);

            // Isı Eşanjörü Ceket Çıkışı Manifoldu (Boğazın hemen üstünde sıcak gaz toplama kuşağı)
            float yJacketTap = Mathf.Lerp(yChamberTop, yThroat, 0.64f);
            float jacketTapR = Mathf.Lerp(rc, rt, 0.35f);
            _bufPlumbing.AddTorusRing(new Vector3(0f, yJacketTap, 0f), jacketTapR + rFuelPipe * 0.45f, rFuelPipe * 0.75f, 32, 10);

            // Ceket Çıkışından -> Yatay Türbin Girişine Sıcak Gaz Yükseliş Borusu
            _bufPlumbing.AddBezierTube(
                new Vector3(jacketTapR + rFuelPipe * 0.4f, yJacketTap, -0.25f * pumpHalfLen),
                new Vector3(xPump * 1.08f, Mathf.Lerp(yJacketTap, yPump, 0.5f), -0.5f * pumpHalfLen),
                horizLeft + new Vector3(0f, -pumpR * 0.8f, 0f),
                horizLeft,
                rFuelPipe * 0.82f, rFuelPipe * 0.95f, 12, 12);

            // Türbin Çıkışından -> Enjektör Kubbesi Tam Tepesine Geniş Gaz Besleme Kemeri
            _bufPlumbing.AddBezierTube(
                horizRight,
                horizRight + new Vector3(-0.15f * rc, 0.48f * phSpan, 0f),
                new Vector3(0f, yChamberTop + domeH + 0.42f * phSpan, 0.15f * pumpHalfLen),
                new Vector3(0f, yChamberTop + domeH * 0.80f, 0f),
                rFuelPipe * 1.05f, rFuelPipe * 1.15f, 14, 14);
        }

        #endregion

        #region D. Gimbal TVC Hidrolik Aktüatörleri (gimbalRange Duyarlı)

        private void BuildGimbalActuators(
            float rc, float mountRadius, float upperMountH, float yChamberTop,
            float gimbalRangeDeg, float pcMPa)
        {
            if (gimbalRangeDeg > 0.05f)
            {
                // 2 Adet Dik Eksenli (Pitch & Yaw) Hidrolik TVC Aktüatör Pistonu (Gimbal açısı büyüdükçe kulak açıklığı ve çap büyür!)
                float gimScale = Mathf.Clamp(0.75f + 0.08f * gimbalRangeDeg, 0.75f, 1.85f);
                float sleeveR = Mathf.Clamp(0.068f * rc * gimScale, 0.008f, 0.055f);
                float rodR = sleeveR * 0.62f;

                float[] actuatorAngles = { 35f, 125f };
                for (int i = 0; i < actuatorAngles.Length; i++)
                {
                    float ang = actuatorAngles[i] * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));

                    // GimbalPivot yerel koordinatlarında üst bağlantı y ≈ +upperMountH * 0.75
                    Vector3 pUpperMount = dir * (mountRadius * 0.94f) + new Vector3(0f, upperMountH * 0.70f, 0f);
                    Vector3 pLowerLug = dir * (rc * (0.98f + 0.02f * gimbalRangeDeg)) + new Vector3(0f, yChamberTop - 0.06f * rc, 0f);
                    Vector3 pMid = Vector3.Lerp(pUpperMount, pLowerLug, 0.54f);

                    // Üst koyu hidrolik silindir gövdesi + Alt parlak piston mili + Oda bağlantı kulağı
                    _bufSecondary.AddCylinderBetween(pUpperMount, pMid, sleeveR, sleeveR, 10);
                    _bufPrimary.AddCylinderBetween(pMid, pLowerLug, rodR, rodR, 10);
                    _bufMachinery.AddCylinderBetween(
                        dir * (rc * 0.80f) + new Vector3(0f, pLowerLug.y, 0f),
                        pLowerLug,
                        sleeveR * 0.85f, sleeveR * 0.85f, 8);
                }
            }
            else
            {
                // Gimbal = 0° (Sabit Motor): 4 adet rijit diyagonal kilit dikmesi
                float lockR = Mathf.Clamp(0.055f * rc, 0.007f, 0.036f);
                for (int i = 0; i < 4; i++)
                {
                    float ang = (i * 90f + 45f) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 pTop = dir * (mountRadius * 0.88f) + new Vector3(0f, upperMountH * 0.65f, 0f);
                    Vector3 pBot = dir * (rc * 0.92f) + new Vector3(0f, yChamberTop, 0f);
                    _bufMachinery.AddCylinderBetween(pTop, pBot, lockR, lockR, 8);
                }
            }
        }

        #endregion

        #region E. Profil Matematiği, Yardımcılar, Collider & AttachNodes

        private static List<Vector2> GenerateChamberAndNozzleContour(
            float rt, float re, float rc,
            float yTop, float yThroatPlane,
            float chamberLen, float nozzleLen,
            float eps, float bellFrac,
            NozzleType nozzleType)
        {
            var pts = new List<Vector2>(52);

            float cylFraction = 0.58f;
            float cylLen = chamberLen * cylFraction;
            float yCylEnd = yTop - cylLen;

            pts.Add(new Vector2(rc * 0.74f, yTop));
            pts.Add(new Vector2(rc, yTop - 0.10f * cylLen));
            pts.Add(new Vector2(rc, yCylEnd));

            // Yakınsak (Converging) Boğaz Bölgesi
            int convSteps = 10;
            for (int i = 1; i <= convSteps; i++)
            {
                float t = (float)i / convSteps;
                float smooth = 0.5f * (1f - Mathf.Cos(t * Mathf.PI));
                pts.Add(new Vector2(Mathf.Lerp(rc, rt, smooth), Mathf.Lerp(yCylEnd, yThroatPlane, t)));
            }

            if (nozzleType == NozzleType.Conical)
            {
                int coneSteps = 14;
                for (int i = 1; i <= coneSteps; i++)
                {
                    float t = (float)i / coneSteps;
                    pts.Add(new Vector2(Mathf.Lerp(rt, re, t), yThroatPlane - t * nozzleLen));
                }
            }
            else
            {
                // Rao Parabolik Çan (Quadratic Bézier)
                float logEps = Mathf.Log10(Mathf.Max(2f, eps));
                float thetaN = Mathf.Clamp(22f + 7.5f * logEps + (0.80f - bellFrac) * 18f, 20f, 40f) * Mathf.Deg2Rad;
                float thetaE = Mathf.Clamp(14.5f - 4.2f * logEps + (0.80f - bellFrac) * 16f, 4.5f, 18f) * Mathf.Deg2Rad;

                float rArc = 0.382f * rt;
                int arcSteps = 6;
                float nR = rt;
                float nY = yThroatPlane;

                for (int i = 1; i <= arcSteps; i++)
                {
                    float phi = thetaN * ((float)i / arcSteps);
                    nR = rt + rArc * (1f - Mathf.Cos(phi));
                    nY = yThroatPlane - rArc * Mathf.Sin(phi);
                    pts.Add(new Vector2(nR, nY));
                }

                float xN = yThroatPlane - nY;
                float xE = nozzleLen;
                float m1 = Mathf.Tan(thetaN);
                float m2 = Mathf.Tan(thetaE);
                float denom = m1 - m2;

                float xQ, rQ;
                if (Mathf.Abs(denom) > 1e-4f)
                {
                    xQ = Mathf.Clamp((re - nR + m1 * xN - m2 * xE) / denom,
                        xN + 0.05f * (xE - xN), xE - 0.05f * (xE - xN));
                    rQ = nR + m1 * (xQ - xN);
                }
                else
                {
                    xQ = 0.5f * (xN + xE);
                    rQ = 0.5f * (nR + re);
                }

                int bellSteps = 24;
                for (int i = 1; i <= bellSteps; i++)
                {
                    float t = (float)i / bellSteps;
                    float omt = 1f - t;
                    float x = omt * omt * xN + 2f * omt * t * xQ + t * t * xE;
                    float r = omt * omt * nR + 2f * omt * t * rQ + t * t * re;
                    pts.Add(new Vector2(r, yThroatPlane - x));
                }
            }

            return pts;
        }

        private static void SplitProfileAtY(
            List<Vector2> src, float ySplit,
            List<Vector2> upperOut, List<Vector2> lowerOut)
        {
            for (int i = 0; i < src.Count; i++)
            {
                Vector2 p = src[i];
                if (p.y >= ySplit)
                {
                    upperOut.Add(p);
                    if (i + 1 < src.Count && src[i + 1].y < ySplit)
                    {
                        Vector2 pNext = src[i + 1];
                        float t = (ySplit - p.y) / (pNext.y - p.y);
                        Vector2 mid = Vector2.Lerp(p, pNext, t);
                        upperOut.Add(mid);
                        lowerOut.Add(mid);
                    }
                }
                else
                {
                    if (lowerOut.Count == 0 && i > 0)
                    {
                        Vector2 pPrev = src[i - 1];
                        float t = (ySplit - pPrev.y) / (p.y - pPrev.y);
                        lowerOut.Add(Vector2.Lerp(pPrev, p, t));
                    }
                    lowerOut.Add(p);
                }
            }

            if (upperOut.Count < 2) { upperOut.Clear(); upperOut.AddRange(src); }
            if (lowerOut.Count < 2) { lowerOut.Clear(); }
        }

        private static float SampleProfileRadiusAtY(List<Vector2> profile, float targetY)
        {
            if (profile.Count == 0) return 0.1f;
            if (targetY >= profile[0].y) return profile[0].x;

            for (int i = 0; i < profile.Count - 1; i++)
            {
                Vector2 a = profile[i];
                Vector2 b = profile[i + 1];
                if (targetY <= a.y && targetY >= b.y)
                {
                    float dy = a.y - b.y;
                    if (Mathf.Abs(dy) < 1e-6f) return a.x;
                    return Mathf.Lerp(a.x, b.x, (a.y - targetY) / dy);
                }
            }

            return profile[profile.Count - 1].x;
        }

        private static void AddSphere(ProceduralMeshBuffer buf, Vector3 center, float radius, int rings)
        {
            var prof = new List<Vector2>(rings + 1);
            for (int i = 0; i <= rings; i++)
            {
                float phi = Mathf.PI * ((float)i / rings);
                float r = Mathf.Max(0.0005f, radius * Mathf.Sin(phi));
                float y = radius * Mathf.Cos(phi);
                prof.Add(new Vector2(r, y));
            }
            buf.AddLathe(prof, rings * 2, center, Quaternion.identity);
        }

        private void UpdateConvexCollider(EnginePerformanceResult perf, float rc, float re, float mountR)
        {
            float topR = Mathf.Max(mountR, 0.08f);
            float midR = Mathf.Max(perf.MaxOuterDiameterM * 0.48f, rc);
            float midY = -(perf.PowerheadHeightM + perf.GimbalSectionHeightM + 0.5f * perf.ChamberLengthM);
            float botY = -perf.TotalEngineHeightM;
            float botR = Mathf.Max(re, 0.08f);

            var hullProfile = new List<Vector2>
            {
                new Vector2(0.005f, 0f),
                new Vector2(topR, 0f),
                new Vector2(midR, midY),
                new Vector2(botR, botY),
                new Vector2(0.005f, botY)
            };

            _bufCollider.AddLathe(hullProfile, ColliderRadialSegments, Vector3.zero, Quaternion.identity);
            _bufCollider.ApplyToMesh(_colliderMesh);
            _bodyCollider.sharedMesh = null;
            _bodyCollider.sharedMesh = _colliderMesh;
        }

        private void UpdateAttachNodes(float totalHeight, float maxOuterDiameter, bool shiftConnectedEditorParts)
        {
            int nodeSize = Mathf.Clamp(Mathf.RoundToInt(maxOuterDiameter / 1.25f), 0, 6);

            AttachNode topNode = _part.FindAttachNode("top");
            if (topNode != null)
            {
                topNode.position = Vector3.zero;
                topNode.size = nodeSize;
            }

            AttachNode bottomNode = _part.FindAttachNode("bottom");
            if (bottomNode != null)
            {
                Vector3 oldBottomPos = bottomNode.position;
                Vector3 newBottomPos = new Vector3(0f, -totalHeight, 0f);
                Vector3 localDelta = newBottomPos - oldBottomPos;

                bottomNode.position = newBottomPos;
                bottomNode.size = nodeSize;

                if (shiftConnectedEditorParts && HighLogic.LoadedSceneIsEditor && bottomNode.attachedPart != null)
                {
                    Part attached = bottomNode.attachedPart;
                    if (attached != _part.parent && localDelta.sqrMagnitude > 1e-7f)
                    {
                        Vector3 worldDelta = _part.transform.TransformVector(localDelta);
                        attached.transform.position += worldDelta;
                    }
                }
            }
        }

        private static Mesh EnsureMeshComponents(Transform target, string meshName, Material sharedMat)
        {
            target.gameObject.SetActive(true);

            MeshFilter mf = target.GetComponent<MeshFilter>();
            if (mf == null)
                mf = target.gameObject.AddComponent<MeshFilter>();

            MeshRenderer mr = target.GetComponent<MeshRenderer>();
            if (mr == null)
                mr = target.gameObject.AddComponent<MeshRenderer>();

            mr.enabled = true;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            mr.sharedMaterial = sharedMat;

            // Her parça klonu kendi bağımsız Mesh örneğine sahip olmalıdır (Prefab ve diğer motorlarla çakışmayı önler)
            var mesh = new Mesh { name = meshName };
            mf.sharedMesh = mesh;
            return mesh;
        }

        private static Transform GetOrCreateTransform(Transform parent, string childName)
        {
            Transform existing = parent.Find(childName);
            if (existing != null)
            {
                existing.gameObject.SetActive(true);
                existing.gameObject.layer = parent.gameObject.layer;
                return existing;
            }

            var go = new GameObject(childName);
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        public void DisposeMeshes()
        {
            DestroyMeshSafe(ref _upperFixedFrameMesh);
            DestroyMeshSafe(ref _primaryBellMesh);
            DestroyMeshSafe(ref _secondaryDarkMesh);
            DestroyMeshSafe(ref _machineryMesh);
            DestroyMeshSafe(ref _plumbingAccentMesh);
            DestroyMeshSafe(ref _colliderMesh);

            if (_palette != null)
            {
                _palette.Dispose();
                _palette = null;
            }
        }

        private static void DestroyMeshSafe(ref Mesh m)
        {
            if (m != null)
            {
                UnityEngine.Object.Destroy(m);
                m = null;
            }
        }

        #endregion
    }
}
