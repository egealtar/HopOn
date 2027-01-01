using UnityEngine;

namespace HopOn.World
{
    /// <summary>Light and colours of one time of day, applied while the object is active.</summary>
    [RequireComponent(typeof(Light))]
    public sealed class Mood : MonoBehaviour
    {
        private static readonly int ColorsId = Shader.PropertyToID("_HopOnMood");
        private static readonly int ShareId = Shader.PropertyToID("_HopOnMoodShare");
        private static readonly int LampsId = Shader.PropertyToID("_HopOnLamps");

        [Tooltip("Colour lookup texture for the painted environment. Empty: unchanged colours.")]
        [SerializeField] private Texture2D colors;
        [Tooltip("Brightness of the materials with the Lamp shader, 0 by day.")]
        [SerializeField] private float lamps;

        [Header("The light that comes from everywhere")]
        [SerializeField] private Color sky;
        [SerializeField] private Color horizon;
        [SerializeField] private Color ground;

        private void OnEnable()
        {
            Shader.SetGlobalTexture(ColorsId, colors != null ? colors : Texture2D.whiteTexture);
            Shader.SetGlobalFloat(ShareId, colors != null ? 1f : 0f);
            Shader.SetGlobalFloat(LampsId, lamps);
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = horizon;
            RenderSettings.ambientGroundColor = ground;
        }
    }
}
