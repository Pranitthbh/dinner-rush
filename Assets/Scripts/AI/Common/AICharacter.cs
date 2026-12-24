using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Base class for every AI character. It only provides the shared debug features:
    /// a list of all AI characters and a "current state" label drawn above the head.
    /// </summary>
    public abstract class AICharacter : MonoBehaviour
    {
        public static readonly List<AICharacter> All = new List<AICharacter>();

        [Tooltip("Height of the debug label above the character's feet.")]
        public float labelHeight = 1.7f;

        /// <summary>Human-readable description of what the AI is doing right now.</summary>
        public abstract string DebugState { get; }
        public virtual Color DebugColor => Color.white;

        protected virtual void OnEnable() { All.Add(this); }
        protected virtual void OnDisable() { All.Remove(this); }

        protected virtual void OnDrawGizmos()
        {
            if (!Application.isPlaying) return;
            DebugDraw.Label(transform.position + Vector3.up * labelHeight, DebugState, DebugColor);
        }
    }
}
