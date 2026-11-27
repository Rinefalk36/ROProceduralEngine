using System.Collections.Generic;

namespace ROProceduralEngine.Data
{
    /// <summary>
    /// Geriye dönük uyumluluk cephesi; tüm çağrıları genişletilmiş <see cref="EnginePropellantDatabase"/> sınıfına yönlendirir.
    /// </summary>
    public static class PropellantDatabase
    {
        public static PropellantDefinition Get(PropellantMixtureType type)
        {
            return EnginePropellantDatabase.Get(type);
        }

        public static PropellantMixtureType ParseMixture(string name)
        {
            return EnginePropellantDatabase.ParseMixture(name);
        }

        public static void ComputeNormalizedVolumeRatios(
            PropellantDefinition def,
            double massOFRatio,
            out float fuelVolRatio,
            out float oxVolRatio)
        {
            var list = new List<PropellantResourceRatio>(3);
            EnginePropellantDatabase.ComputeNormalizedPropellantRatios(def, massOFRatio, list);

            if (list.Count == 1)
            {
                fuelVolRatio = 1.0f;
                oxVolRatio = 0.0f;
                return;
            }

            fuelVolRatio = list.Count > 0 ? list[0].VolumeRatio : 0.5f;
            oxVolRatio = list.Count > 1 ? list[list.Count - 1].VolumeRatio : 0.5f;
        }
    }
}
