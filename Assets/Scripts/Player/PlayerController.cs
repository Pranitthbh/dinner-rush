using UnityEngine;
using UnityEngine.InputSystem;

namespace DinnerRush
{
    /// <summary>
    /// Moves the restaurant manager with WASD (or the arrow keys).
    /// Uses a CharacterController so the player slides along walls and furniture.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        public float moveSpeed = 5.2f;
        public float turnSpeed = 900f;

        CharacterController controller;
        CharacterAnimator anim;

        void Awake()
        {
            Instance = this;
            controller = GetComponent<CharacterController>();
            anim = GetComponent<CharacterAnimator>();
        }

        void Update()
        {
            if (!GameManager.IsPlaying)
            {
                if (anim != null) anim.forceMoving = false;
                return;
            }

            Vector3 input = ReadMoveInput();

            // The camera looks "north" (+Z), so W = +Z and D = +X.
            Vector3 move = input * moveSpeed;
            move.y = -5f;   // keep the controller pressed onto the floor
            controller.Move(move * Time.deltaTime);

            bool moving = input.sqrMagnitude > 0.01f;
            if (moving)
            {
                Quaternion look = Quaternion.LookRotation(input);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
            }
            if (anim != null) anim.forceMoving = moving;
        }

        /// <summary>Reads WASD / arrow keys through the new Input System.</summary>
        static Vector3 ReadMoveInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return Vector3.zero;

            float x = 0f, z = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) z -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) z += 1f;

            Vector3 v = new Vector3(x, 0f, z);
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        /// <summary>Back to the start position at the beginning of a night.</summary>
        public void ResetForNight()
        {
            Transform start = Restaurant.Instance != null ? Restaurant.Instance.playerStart : null;
            if (start == null) return;
            // A CharacterController must be disabled while teleporting.
            controller.enabled = false;
            transform.SetPositionAndRotation(start.position, start.rotation);
            controller.enabled = true;
        }
    }
}
