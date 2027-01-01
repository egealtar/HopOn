using System.Collections.Generic;
using UnityEngine;

namespace HopOn.Data
{
    [CreateAssetMenu(fileName = "LevelCatalog", menuName = "Hop On/Level Catalog")]
    public sealed class LevelCatalog : ScriptableObject
    {
        [SerializeField] private List<TextAsset> levels = new List<TextAsset>();

        public IReadOnlyList<TextAsset> Levels => levels;
    }
}
