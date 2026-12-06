using UnityEngine;

namespace Scopa
{
    /// <summary>Marks a prefab as an entity that can be discovered for map authoring.</summary>
    [DisallowMultipleComponent]
    public sealed class MeknasaEntity : MonoBehaviour
    {
        [Tooltip("Stable class name used in map files, for example pickup_key.")]
        public string className;

        [Tooltip("Point entities place a prefab; solid entities use authored brush geometry.")]
        public ScopaFgdConfig.FgdClassType classType = ScopaFgdConfig.FgdClassType.PointClass;

        [Tooltip("Map properties to expose for this entity class in the exported FGD. Instance values are authored in the map.")]
        public ScopaFgdConfig.FgdProperty[] properties = System.Array.Empty<ScopaFgdConfig.FgdProperty>();
    }
}
