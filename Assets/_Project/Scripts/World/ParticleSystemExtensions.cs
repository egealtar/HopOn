using UnityEngine;

namespace HopOn.World
{
    internal static class ParticleSystemExtensions
    {
        /// <summary>Plays the effect at a position, scaled with the level.</summary>
        public static void PlayAt(this ParticleSystem effect, Vector3 at)
        {
            effect.transform.position = at;
            effect.transform.localScale = Vector3.one * BoardLayout.BoardScale;
            effect.Play();
        }
    }
}
