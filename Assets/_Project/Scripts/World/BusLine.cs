using System.Collections;
using DG.Tweening;
using HopOn.Audio;
using HopOn.Logic;
using HopOn.UI;
using UnityEngine;

namespace HopOn.World
{
    /// <summary>The row of buses. A full bus drives off and the others move up.</summary>
    public sealed class BusLine : MonoBehaviour
    {
        private const float LeaveSeconds = 0.42f;
        private const float LeaveWindUp = 0.7f;
        private const float FollowSeconds = 0.45f;
        private const float FollowDelaySeconds = 0.06f;
        private const float FollowSwing = 1f;
        private const float DriveInDistance = 7f;
        private const float DriveInSeconds = 0.7f;
        private const float DriveInDelaySeconds = 0.15f;
        private const float DriveInOvershoot = 1.2f;

        [SerializeField] private BusView busPrefab;
        [Tooltip("One mesh per colour, in the order of PassengerColor.")]
        [SerializeField] private Mesh[] busBodies = new Mesh[6];
        [Tooltip("Played when a full bus drives off.")]
        [SerializeField] private ParticleSystem fullBusEffect;

        private LevelSession _session;
        private BusView[] _buses;
        private Transform _line;
        private bool _isRolling;

        /// <summary>Number of buses that have driven off.</summary>
        public int Gone { get; private set; }

        /// <summary>True while a bus is moving or a full one has not driven off yet.</summary>
        public bool IsBusy => _isRolling || (_session != null && Gone < _session.Buses.CurrentIndex);

        private void OnDestroy() => Clear();

        public void Show(LevelSession session, bool driveIn)
        {
            Clear();
            _session = session;
            BusQueue queue = session.Buses;
            Gone = queue.CurrentIndex;
            _line = new GameObject("Buses").transform;
            _line.SetParent(transform, false);
            _buses = new BusView[queue.Count];
            for (int i = Gone; i < queue.Count; i++)
            {
                BusView bus = Instantiate(busPrefab, _line);
                bus.name = $"Bus {i}";
                bus.transform.localPosition = BoardLayout.BusSlot(i - Gone);
                bus.transform.localScale = Vector3.one * BoardLayout.BoardScale;
                bus.Setup(busBodies[(int)queue.ColorAt(i)]);
                bus.IsAtStop = i == Gone && !driveIn;
                _buses[i] = bus;
            }
            StartCoroutine(Run(driveIn));
        }

        public void Clear()
        {
            StopAllCoroutines();
            DOTween.Kill(this);
            if (_line != null)
            {
                _line.gameObject.SetActive(false);
                Destroy(_line.gameObject);
                _line = null;
            }
            _session = null;
            _isRolling = false;
        }

        public BusView At(int index) => _buses[index];

        private IEnumerator Run(bool driveIn)
        {
            if (driveIn && Gone < _buses.Length)
            {
                yield return DriveIn(_buses[Gone]);
            }
            for (int i = Gone; i < _buses.Length; i++)
            {
                BusView bus = _buses[i];
                while (!bus.IsFull)
                {
                    yield return null;
                }

                _isRolling = true;
                bus.IsAtStop = false;
                Gone = i + 1;
                bus.Cheer();
                Haptics.Medium();
                Sounds.Play(Sound.BusFull);
                fullBusEffect.PlayAt(bus.transform.position);
                Tween leave = bus.transform.DOMove(BoardLayout.BusExit, LeaveSeconds).SetEase(Ease.InBack, LeaveWindUp).SetId(this);
                Tween arrive = null;
                // Same kind of easing for all buses, so the next one cannot run into the one that leaves.
                for (int next = _buses.Length - 1; next > i; next--)
                {
                    arrive = _buses[next].transform.DOMove(BoardLayout.BusSlot(next - Gone), FollowSeconds)
                        .SetEase(Ease.InOutBack, FollowSwing)
                        .SetDelay(FollowDelaySeconds)
                        .SetId(this);
                }
                yield return (arrive ?? leave).WaitForCompletion();
                bus.gameObject.SetActive(false);
                if (arrive != null)
                {
                    Sounds.Play(Sound.BusArrives);
                    _buses[Gone].IsAtStop = true;
                    // After a loss boarding only continues with a second chance.
                    while (_session.State == SessionState.Lost)
                    {
                        yield return null;
                    }
                    _session.BusArrived();
                }
                _isRolling = false;
            }
        }

        private IEnumerator DriveIn(BusView front)
        {
            _isRolling = true;
            _line.position = Vector3.left * (DriveInDistance * BoardLayout.BoardScale);
            yield return _line.DOMove(Vector3.zero, DriveInSeconds)
                .SetEase(Ease.OutBack, DriveInOvershoot)
                .SetDelay(DriveInDelaySeconds)
                .SetId(this)
                .WaitForCompletion();
            front.IsAtStop = true;
            Sounds.Play(Sound.BusArrives);
            _isRolling = false;
        }
    }
}
