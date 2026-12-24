using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Empty plate left on a table after a customer has eaten.
    /// Blocks the table until a waiter clears it, smells (weakly) to rats and is penalised by the inspector.
    /// </summary>
    [RequireComponent(typeof(SmellSource))]
    public class DirtyPlate : MonoBehaviour, IInspectable
    {
        public static readonly List<DirtyPlate> All = new List<DirtyPlate>();

        [System.NonSerialized] public Table Table;
        /// <summary>Waiter that is on its way to clear this plate.</summary>
        [System.NonSerialized] public WaiterAI ClaimedBy;

        bool removed;

        public ProblemType ProblemType => ProblemType.DirtyPlate;
        public Vector3 Position => transform.position;
        public bool IsProblemActive => !removed && this != null;
        public SmellSource Smell { get; private set; }

        void Awake() { Smell = GetComponent<SmellSource>(); }
        void OnEnable() { All.Add(this); ProblemRegistry.Register(this); }
        void OnDisable() { All.Remove(this); ProblemRegistry.Unregister(this); }

        public void Remove()
        {
            if (removed) return;
            removed = true;
            if (Table != null && Table.DirtyPlate == this) Table.DirtyPlate = null;
            Destroy(gameObject);
        }
    }
}
