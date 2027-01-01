using System;
using System.Collections.Generic;
using UnityEngine;

namespace HopOn.World
{
    public sealed class StartTown : MonoBehaviour
    {
        [Serializable]
        private struct Lane
        {
            [Tooltip("Distance from the middle of the road.")]
            public float offset;
            public float minGap;
            public float maxGap;
            [Tooltip("Offset of the first piece, to put trees between houses for example.")]
            public float startOffset;
            [Tooltip("Additional offset for the left side, so that the sides are not mirrored.")]
            public float otherSideShift;
            [Tooltip("Off: a single row in the middle, used for the road itself.")]
            public bool bothSides;
            [Tooltip("Rotates the models so that +Z faces the road.")]
            public bool faceRoad;
            [Tooltip("Random rotation around Y, in degrees.")]
            public float randomTurn;
            public float minScale;
            public float maxScale;
            [Tooltip("Picked at random.")]
            public GameObject[] prefabs;
        }

        private sealed class Piece
        {
            public Transform Transform;
            public Quaternion BaseRotation;
            public Vector3 BaseScale;
            public int Lane;
            public float Side;
            public float Distance;
        }

        [Tooltip("Camera of the board, disabled while the town is visible. Empty: Camera.main.")]
        [SerializeField] private Camera gameCamera;
        [SerializeField] private Lane[] lanes;
        [Tooltip("Units per second. The bus drives towards the camera, so the street moves away from it.")]
        [SerializeField] private float speed = 6f;
        [Tooltip("Time until full speed.")]
        [SerializeField] private float startSeconds = 0.8f;
        [Tooltip("Seed for the random choice of models.")]
        [SerializeField] private int seed = 7;
        [Tooltip("Pieces appear here, behind the camera, and disappear at Farthest. The distance between the two has to be " +
                 "a multiple of the gap of every lane.")]
        [SerializeField] private float nearest = -5f;
        [SerializeField] private float farthest = 95f;
        [Tooltip("Activated when the street starts to move.")]
        [SerializeField] private GameObject wind;

        [Header("Haze: Unity fog, only while the town shows")]
        [SerializeField] private Color fogColor = new Color(0.698f, 0.914f, 0.984f);
        [SerializeField] private float fogStart = 16f;
        [SerializeField] private float fogEnd = 84f;

        private readonly List<Piece> _pieces = new List<Piece>();
        private System.Random _random;
        private bool _moving;
        private float _currentSpeed;

        public void StartMoving()
        {
            _moving = true;
            wind.SetActive(true);
        }

        private void Awake()
        {
            _random = new System.Random(seed);
            if (gameCamera == null)
            {
                gameCamera = Camera.main;
            }
            for (int lane = 0; lane < lanes.Length; lane++)
            {
                Spawn(lane, 1f);
                if (lanes[lane].bothSides)
                {
                    Spawn(lane, -1f);
                }
            }
        }

        // Fog is enabled in the scene, otherwise a build would strip its shader variants.
        private void OnEnable()
        {
            if (gameCamera != null)
            {
                gameCamera.enabled = false;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
        }

        private void OnDisable()
        {
            RenderSettings.fog = false;
            if (gameCamera != null)
            {
                gameCamera.enabled = true;
            }
        }

        private void Update()
        {
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, _moving ? speed : 0f,
                speed / Mathf.Max(startSeconds, 0.01f) * Time.deltaTime);
            float step = _currentSpeed * Time.deltaTime;
            if (step <= 0f)
            {
                return;
            }
            float length = farthest - nearest;
            foreach (Piece piece in _pieces)
            {
                piece.Distance += step;
                if (piece.Distance > farthest)
                {
                    piece.Distance -= length;
                    Vary(piece);
                }
                Place(piece);
            }
        }

        private void Spawn(int lane, float side)
        {
            Lane settings = lanes[lane];
            if (settings.prefabs == null || settings.prefabs.Length == 0)
            {
                Debug.LogWarning($"Start town lane {lane} has no models; it stays empty.", this);
                return;
            }
            bool regular = Mathf.Approximately(settings.minGap, settings.maxGap);
            float distance = nearest + settings.startOffset + (side < 0f ? settings.otherSideShift : 0f)
                + (regular ? 0f : Range(0f, settings.maxGap));
            while (distance < farthest)
            {
                GameObject prefab = settings.prefabs[_random.Next(settings.prefabs.Length)];
                var piece = new Piece
                {
                    Transform = Instantiate(prefab, transform).transform,
                    BaseRotation = prefab.transform.localRotation,
                    BaseScale = prefab.transform.localScale,
                    Lane = lane,
                    Side = side,
                    Distance = distance,
                };
                Vary(piece);
                _pieces.Add(piece);
                Place(piece);
                distance += Range(settings.minGap, settings.maxGap);
            }
        }

        private void Vary(Piece piece)
        {
            Lane settings = lanes[piece.Lane];
            float turn = settings.faceRoad ? -piece.Side * 90f : 0f;
            turn += Range(-settings.randomTurn, settings.randomTurn);
            piece.Transform.localRotation = Quaternion.Euler(0f, turn, 0f) * piece.BaseRotation;
            float size = settings.maxScale > 0f ? Range(settings.minScale, settings.maxScale) : 1f;
            piece.Transform.localScale = piece.BaseScale * size;
        }

        private float Range(float min, float max)
        {
            return min + (float)_random.NextDouble() * (max - min);
        }

        private void Place(Piece piece)
        {
            Lane settings = lanes[piece.Lane];
            float x = settings.bothSides ? piece.Side * settings.offset : settings.offset;
            piece.Transform.localPosition = new Vector3(x, 0f, piece.Distance);
        }
    }
}
