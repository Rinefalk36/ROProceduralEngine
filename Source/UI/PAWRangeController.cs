using UnityEngine;

namespace ROProceduralEngine.UI
{
    /// <summary>
    /// KSP Sağ Tık Menüsü (PAW - Part Action Window) üzerindeki <see cref="UI_FloatRange"/>
    /// kontrollerinin alt/üst sınırlarını (<c>minValue</c>, <c>maxValue</c>, <c>stepIncrement</c>)
    /// aktif RP-1 teknoloji düğümlerine, çevrime ve soğutma mimarisine göre çalışma anında kilitler.
    /// Tek bir değere kilitlenen kontrollerde (örn. TL0 %100 sabit gaz kolu veya 0 rampa ateşlemesi)
    /// KSP'nin <c>0/0 = NaN</c> slider hatasını önlemek için slider'ı güvenli şekilde gizleyip kilitler.
    /// </summary>
    public static class PAWRangeController
    {
        /// <summary>
        /// Belirtilen <see cref="KSPField"/> alanını <c>[minVal, maxVal]</c> aralığına kıstırır (clamp),
        /// <see cref="UI_FloatRange"/> sınırlarını çalışma anında günceller ve PAW yenilemesi gerekip gerekmediğini döndürür.
        /// </summary>
        public static bool ApplyDynamicRange(
            PartModule module,
            string fieldName,
            ref float fieldValue,
            float minVal,
            float maxVal,
            float stepIncrement,
            bool snapToStep = false,
            Callback<BaseField, object> onFieldChanged = null)
        {
            float safeStep = Mathf.Max(0.001f, stepIncrement);
            float safeMax = Mathf.Max(minVal, maxVal);

            float clamped = Mathf.Clamp(fieldValue, minVal, safeMax);
            if (snapToStep && safeMax > minVal + 1e-4f)
            {
                float steps = Mathf.Round((clamped - minVal) / safeStep);
                clamped = Mathf.Clamp(minVal + steps * safeStep, minVal, safeMax);
            }
            fieldValue = clamped;

            if (module == null || module.Fields == null)
                return false;

            BaseField field = module.Fields[fieldName];
            if (field == null)
                return false;

            bool pawStructureChanged = false;
            bool isLockedToSingleValue = (safeMax - minVal) <= 1e-4f;

            if (isLockedToSingleValue)
            {
                if (field.guiActiveEditor)
                {
                    field.guiActiveEditor = false;
                    pawStructureChanged = true;
                }

                // KSP UIPartActionFloatRange yeniden çizilene kadar olası 0/0 = NaN bölmesini engelle
                UpdateRangeControl(field.uiControlEditor as UI_FloatRange, minVal, minVal + safeStep, safeStep, onFieldChanged);
                UpdateRangeControl(field.uiControlFlight as UI_FloatRange, minVal, minVal + safeStep, safeStep, onFieldChanged);
            }
            else
            {
                if (!field.guiActiveEditor)
                {
                    field.guiActiveEditor = true;
                    pawStructureChanged = true;
                }

                if (UpdateRangeControl(field.uiControlEditor as UI_FloatRange, minVal, safeMax, safeStep, onFieldChanged))
                    pawStructureChanged = true;

                if (UpdateRangeControl(field.uiControlFlight as UI_FloatRange, minVal, safeMax, safeStep, onFieldChanged))
                    pawStructureChanged = true;
            }

            return pawStructureChanged;
        }

        private static bool UpdateRangeControl(
            UI_FloatRange range,
            float minVal,
            float maxVal,
            float step,
            Callback<BaseField, object> onFieldChanged)
        {
            if (range == null)
                return false;

            bool boundsChanged =
                Mathf.Abs(range.minValue - minVal) > 1e-4f ||
                Mathf.Abs(range.maxValue - maxVal) > 1e-4f ||
                Mathf.Abs(range.stepIncrement - step) > 1e-4f;

            range.minValue = minVal;
            range.maxValue = maxVal;
            range.stepIncrement = step;

            if (onFieldChanged != null)
            {
                range.onFieldChanged -= onFieldChanged;
                range.onFieldChanged += onFieldChanged;
            }

            return boundsChanged;
        }

        /// <summary>
        /// PAW slider sınırları veya görünürlüğü değiştiğinde açık sağ tık penceresini anında yeniler.
        /// </summary>
        public static void RefreshPAW(Part part)
        {
            if (part == null)
                return;

            if (!HighLogic.LoadedSceneIsEditor && !HighLogic.LoadedSceneIsFlight)
                return;

            if (part.PartActionWindow != null)
            {
                part.PartActionWindow.displayDirty = true;
            }

            MonoUtilities.RefreshContextWindows(part);
        }
    }
}
