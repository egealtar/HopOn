using TMPro;
using UnityEngine;

namespace HopOn.World
{
    /// <summary>Burrow on the board. The next passenger looks out of it, a sign shows how many are left.</summary>
    public sealed class BurrowView : MonoBehaviour
    {
        [SerializeField] private Transform mound;
        [Tooltip("Arrow of the sign, points to the exit.")]
        [SerializeField] private Transform arrow;
        [Tooltip("Parent of the passenger who looks out.")]
        [SerializeField] private Transform hole;
        [SerializeField] private GameObject sign;
        [SerializeField] private TMP_Text number;

        public Transform Hole => hole;

        public void OpenTowards(Vector3 door)
        {
            mound.localRotation = arrow.localRotation = Quaternion.LookRotation(-door);
            if (door.x < 0f)
            {
                // The sign stands on the side of the exit, so that the arrow does not cover the hole.
                Vector3 at = sign.transform.localPosition;
                sign.transform.localPosition = new Vector3(-at.x, at.y, at.z);
            }
        }

        public void ShowCount(int friends)
        {
            number.text = friends.ToString();
            sign.SetActive(friends > 0);
        }
    }
}
