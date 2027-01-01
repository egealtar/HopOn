using System.Collections.Generic;
using DG.Tweening;
using HopOn.Audio;
using HopOn.Logic;
using UnityEngine;

namespace HopOn.World
{
    public sealed class BusView : MonoBehaviour
    {
        private const float SemitonesPerSeat = 2f;

        private const float SpringPull = 340f;
        private const float SpringDrag = 11f;
        private const float MostLean = 5f;

        [SerializeField] private Transform visual;
        [Tooltip("Body with the seats but without the wheels, because it leans.")]
        [SerializeField] private MeshFilter body;
        [SerializeField] private Transform[] seats;
        [SerializeField] private Transform[] axles;
        [SerializeField] private float wheelRadius = 0.2475f;
        [Tooltip("Strength of the lean when the bus accelerates or brakes.")]
        [SerializeField] private float softness = 12f;

        [Header("When someone drops into a seat")]
        [SerializeField] private ParticleSystem seatEffect;
        [SerializeField] private Vector3 bounce = new Vector3(0.03f, -0.09f, 0.03f);
        [SerializeField] private float bounceSeconds = 0.3f;

        private readonly List<PassengerView> _riders = new List<PassengerView>();
        private float _lastX;
        private float _speed;
        private float _lean;
        private float _leanSpeed;

        public bool IsAtStop { get; set; }

        public bool IsFull => _riders.Count >= Level.BusCapacity;

        private void Start()
        {
            _lastX = transform.position.x;
        }

        public void Setup(Mesh look)
        {
            body.sharedMesh = look;
        }

        public Transform Seat(int index) => seats[index];

        public void Add(PassengerView rider) => _riders.Add(rider);

        public void Bounce(int seat)
        {
            Sounds.Play(Sound.SitDown, seat * SemitonesPerSeat);
            seatEffect.transform.position = seats[seat].position;
            seatEffect.Play();
            visual.DOComplete();
            visual.DOPunchScale(bounce, bounceSeconds, 5).SetLink(gameObject);
        }

        public void Cheer()
        {
            foreach (PassengerView rider in _riders)
            {
                rider.Cheer();
            }
        }

        private void LateUpdate()
        {
            if (Time.deltaTime == 0f)
            {
                return;
            }
            float driven = (transform.position.x - _lastX) / transform.lossyScale.x;
            _lastX = transform.position.x;
            foreach (Transform axle in axles)
            {
                axle.Rotate(0f, 0f, -driven / wheelRadius * Mathf.Rad2Deg);
            }
            Lean(driven / Time.deltaTime);
        }

        // Damped spring, driven by the change of speed.
        private void Lean(float speed)
        {
            _leanSpeed += (speed - _speed) * softness;
            _leanSpeed -= (_lean * SpringPull + _leanSpeed * SpringDrag) * Time.deltaTime;
            _lean = Mathf.Clamp(_lean + _leanSpeed * Time.deltaTime, -MostLean, MostLean);
            _speed = speed;
            body.transform.localRotation = Quaternion.Euler(0f, 0f, _lean);
        }
    }
}
