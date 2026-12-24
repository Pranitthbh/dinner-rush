using UnityEngine;

namespace DinnerRush
{
    /// <summary>Scene references to important places in the restaurant (set up by the scene builder).</summary>
    public class Restaurant : MonoBehaviour
    {
        public static Restaurant Instance { get; private set; }

        [Header("Customers")]
        [Tooltip("Outside the front door: customers appear and disappear here.")]
        public Transform customerSpawnPoint;

        [Header("Staff start positions")]
        public Transform playerStart;
        public Transform inspectorStart;

        [Header("Inspector")]
        [Tooltip("Points the inspector visits so that every area gets checked.")]
        public Transform[] patrolPoints;

        void Awake() { Instance = this; }

        void OnDrawGizmos()
        {
            if (patrolPoints == null) return;
            Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.8f);
            foreach (var p in patrolPoints)
                if (p != null) Gizmos.DrawWireCube(p.position + Vector3.up * 0.05f, new Vector3(0.3f, 0.02f, 0.3f));
        }
    }
}
