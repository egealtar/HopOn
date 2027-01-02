using System.Collections;
using UnityEngine;

namespace HopOn.UI
{
    /// <summary>
    /// Its children are drawn in the first frame only. The first draw with a material creates a GPU pipeline,
    /// which takes up to 30 ms and would otherwise happen while a popup opens.
    /// </summary>
    public sealed class FirstDraw : MonoBehaviour
    {
        private IEnumerator Start()
        {
            yield return null;
            Destroy(gameObject);
        }
    }
}
