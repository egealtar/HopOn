using UnityEngine;

namespace HopOn.World
{
    [RequireComponent(typeof(Camera))]
    public sealed class BoardCamera : MonoBehaviour
    {
        private const int SearchSteps = 30;
        private const int CenterPasses = 3;
        private const float FarthestDistance = 500f;

        [Tooltip("Lowest element of the HUD, the level is framed below it. Needs a Screen Space - Overlay canvas. Optional.")]
        [SerializeField] private RectTransform hudBottom;
        [Tooltip("Bar at the bottom of the screen, the level is framed above it. Optional.")]
        [SerializeField] private RectTransform footer;

        [Header("Space kept free (part of the screen)")]
        [Tooltip("Space between the HUD and the level.")]
        [SerializeField, Range(0f, 0.2f)] private float belowHud = 0.02f;
        [SerializeField, Range(0f, 0.2f)] private float bottom = 0.03f;
        [SerializeField, Range(0f, 0.2f)] private float sides = 0.02f;
        [Tooltip("Share of the spare height that goes below the level on tall screens.")]
        [SerializeField, Range(0f, 1f)] private float spareBelow = 0.35f;

        private readonly Vector3[] _hudCorners = new Vector3[4];
        private Camera _camera;
        private Vector3[] _points;
        private Vector3 _middle;

        private float _framedTop;
        private float _framedBottom;
        private float _framedAspect;
        private float _framedFieldOfView;
        private Quaternion _framedRotation;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        public void Frame(Vector3[] points)
        {
            _points = points;
            var around = new Bounds(points[0], Vector3.zero);
            foreach (Vector3 point in points)
            {
                around.Encapsulate(point);
            }
            _middle = around.center;
            FrameNow(TopKeptFree(), BottomKeptFree());
        }

        private void OnValidate()
        {
            _framedAspect = 0f;
        }

        private void LateUpdate()
        {
            if (_points == null)
            {
                return;
            }
            float top = TopKeptFree();
            float low = BottomKeptFree();
            if (top != _framedTop
                || low != _framedBottom
                || _camera.aspect != _framedAspect
                || _camera.fieldOfView != _framedFieldOfView
                || transform.rotation != _framedRotation)
            {
                FrameNow(top, low);
            }
        }

        private float TopKeptFree()
        {
            if (hudBottom == null)
            {
                return belowHud;
            }
            hudBottom.GetWorldCorners(_hudCorners);
            return 1f - _hudCorners[0].y / _camera.pixelHeight + belowHud;
        }

        private float BottomKeptFree()
        {
            if (footer == null)
            {
                return bottom;
            }
            footer.GetWorldCorners(_hudCorners);
            return _hudCorners[1].y / _camera.pixelHeight + bottom;
        }

        private void FrameNow(float top, float bottomKeptFree)
        {
            _framedTop = top;
            _framedBottom = bottomKeptFree;
            _framedAspect = _camera.aspect;
            _framedFieldOfView = _camera.fieldOfView;
            _framedRotation = transform.rotation;

            float middle = 0.5f;
            for (int pass = 0; pass < CenterPasses; pass++)
            {
                MoveToNearestFit(middle);
                LevelOnScreen(out float low, out float high);
                float spare = 1f - top - bottomKeptFree - (high - low);
                middle += bottomKeptFree + spare * spareBelow - low;
            }
            MoveToNearestFit(middle);
        }

        private void LevelOnScreen(out float low, out float high)
        {
            low = 1f;
            high = 0f;
            foreach (Vector3 point in _points)
            {
                float y = _camera.WorldToViewportPoint(point).y;
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y);
            }
        }

        // Binary search for the smallest distance at which all points are visible.
        private void MoveToNearestFit(float middle)
        {
            float tanHalfFieldOfView = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 line = -transform.forward + transform.up * ((0.5f - middle) * 2f * tanHalfFieldOfView);
            float tooNear = 0f;
            float farEnough = FarthestDistance;
            for (int step = 0; step < SearchSteps; step++)
            {
                float distance = (tooNear + farEnough) * 0.5f;
                transform.position = _middle + line * distance;
                if (Fits())
                {
                    farEnough = distance;
                }
                else
                {
                    tooNear = distance;
                }
            }
            transform.position = _middle + line * farEnough;
        }

        private bool Fits()
        {
            foreach (Vector3 point in _points)
            {
                Vector3 onScreen = _camera.WorldToViewportPoint(point);
                if (onScreen.z <= 0f
                    || onScreen.x < sides || onScreen.x > 1f - sides
                    || onScreen.y < _framedBottom || onScreen.y > 1f - _framedTop)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
