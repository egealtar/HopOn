using System.Collections;
using HopOn.Audio;
using HopOn.World;
using UnityEngine;

namespace HopOn.UI
{
    /// <summary>Intro after the app starts: the doors open, an empty bus drives in and the passengers get on.</summary>
    public sealed class Opening : MonoBehaviour
    {
        private static readonly int OpeningState = Animator.StringToHash("Opening");

        [Tooltip("Saved closed in the scene, so the first frame looks like the launch screen.")]
        [SerializeField] private Curtain doors;
        [Tooltip("Animator of the start screen. The Opening clip moves the buttons in.")]
        [SerializeField] private Animator screen;
        [SerializeField] private StartBus bus;
        [SerializeField] private StartTown town;
        [SerializeField] private float closedSeconds = 0.45f;

        private IEnumerator Start()
        {
            // The first frames after loading are long and would swallow the start of the animation.
            yield return null;
            yield return null;
            yield return new WaitForSeconds(closedSeconds);

            Sounds.StartMusic();
            StartCoroutine(doors.Open());
            screen.Play(OpeningState);
            yield return bus.FriendsHopOn();
            town.StartMoving();
        }
    }
}
