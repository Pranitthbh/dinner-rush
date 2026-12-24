using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Third-person camera seen from above: sits at a fixed offset behind and above the player,
    /// looks down at them and follows smoothly. The focus point is clamped so the camera never
    /// drifts outside the restaurant.
    /// </summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        [Tooltip("Camera position relative to the point it looks at.")]
        public Vector3 offset = new Vector3(0f, 17f, -10.5f);
        public float smoothTime = 0.18f;

        [Header("Focus point limits (world x / z)")]
        public Vector2 minFocus = new Vector2(-5f, -3f);
        public Vector2 maxFocus = new Vector2(5f, 2f);

        Vector3 focus;
        Vector3 velocity;

        void Start()
        {
            if (target != null) focus = ClampFocus(target.position);
            Apply();
        }

        void LateUpdate()
        {
            if (target == null) return;
            // unscaledDeltaTime: the camera settles even while the game is paused on an end screen.
            focus = Vector3.SmoothDamp(focus, ClampFocus(target.position), ref velocity, smoothTime,
                Mathf.Infinity, Time.unscaledDeltaTime);
            Apply();
        }

        Vector3 ClampFocus(Vector3 p)
        {
            return new Vector3(Mathf.Clamp(p.x, minFocus.x, maxFocus.x), 0f, Mathf.Clamp(p.z, minFocus.y, maxFocus.y));
        }

        void Apply()
        {
            transform.position = focus + offset;
            transform.rotation = Quaternion.LookRotation(-offset.normalized + Vector3.up * 0.08f);
        }
    }
}
