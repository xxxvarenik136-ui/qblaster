using TMPro;
using UnityEngine;

namespace QBLASTER.Effects
{
    /// <summary>
    /// Resources-resident references used by the runtime EffectService (slice sheets, damage-number font
    /// and its overlay material). Built by Module6Configurator; no Resources folders are needed elsewhere.
    /// </summary>
    [CreateAssetMenu(fileName = "EffectCatalog", menuName = "QBLASTER/Effects/Effect Catalog")]
    public sealed class EffectCatalog : ScriptableObject
    {
        public const string ResourcePath = "EffectCatalog";

        public Texture2D muzzleFlashSheet;
        public Texture2D impactSparksSheet;
        public Texture2D robotBlowSheet;
        public TMP_FontAsset damageNumberFont;
        public Material damageNumberMaterial;

        public static EffectCatalog Load()
        {
            return Resources.Load<EffectCatalog>(ResourcePath);
        }
    }
}
