using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Thin wrapper around the Animator on the character model.
    /// Plays "walk" while the character moves and a rest pose (idle / sit / ...) otherwise.
    /// AI scripts never touch the Animator directly; they set RestState or call PlayOnce().
    /// </summary>
    public class CharacterAnimator : MonoBehaviour
    {
        [Tooltip("Animator state used while standing still.")]
        public string restState = "idle";
        [Tooltip("Animator state used while moving.")]
        public string moveState = "walk";

        /// <summary>Set by scripts that move the character themselves (the player).</summary>
        [System.NonSerialized] public bool forceMoving;

        Animator animator;
        PathAgent agent;
        string current;
        string overrideState;
        float overrideUntil;

        void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            agent = GetComponent<PathAgent>();
        }

        void OnEnable() { current = null; }

        /// <summary>Play a short action animation (e.g. "interact-right") for a number of seconds.</summary>
        public void PlayOnce(string state, float seconds)
        {
            overrideState = state;
            overrideUntil = Time.time + seconds;
        }

        void Update()
        {
            bool moving = forceMoving || (agent != null && agent.IsMoving);
            string wanted = moving ? moveState : (Time.time < overrideUntil ? overrideState : restState);
            if (animator == null) return;
            // A hidden model (the inspector before he arrives) cannot play anything: try again once it is shown.
            if (!animator.isActiveAndEnabled) { current = null; return; }
            if (wanted == current) return;

            current = wanted;
            int hash = Animator.StringToHash(wanted);
            if (animator.HasState(0, hash)) animator.CrossFadeInFixedTime(hash, 0.12f);
        }
    }
}
