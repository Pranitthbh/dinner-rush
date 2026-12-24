using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>A dining table with one seat. Knows who sits there and what is on it.</summary>
    public class Table : MonoBehaviour
    {
        public static readonly List<Table> All = new List<Table>();

        public int number;
        [Tooltip("Where the customer sits (position + facing).")]
        public Transform seatPoint;
        [Tooltip("Where plates are placed on the table top.")]
        public Transform plateAnchor;
        [Tooltip("Where a waiter stands to serve / clear this table.")]
        public Transform servicePoint;

        /// <summary>Customer currently using (or walking to) this table.</summary>
        [System.NonSerialized] public CustomerAI Occupant;
        [System.NonSerialized] public DirtyPlate DirtyPlate;
        GameObject mealObject;

        /// <summary>A table can be used when nobody sits there and the last plate has been cleared.</summary>
        public bool IsFree => Occupant == null && DirtyPlate == null;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>Waiter puts the served plate on the table.</summary>
        public void PlaceMeal(GameObject plate)
        {
            mealObject = plate;
            plate.transform.SetParent(plateAnchor, false);
            plate.transform.localPosition = Vector3.zero;
            plate.transform.localRotation = Quaternion.identity;
        }

        /// <summary>Customer finished eating: the meal is replaced by an empty dirty plate.</summary>
        public void LeaveDirtyPlate(GameObject dirtyPlatePrefab)
        {
            if (mealObject != null) Destroy(mealObject);
            mealObject = null;
            if (dirtyPlatePrefab == null) return;
            var go = Instantiate(dirtyPlatePrefab, plateAnchor.position, plateAnchor.rotation);
            DirtyPlate = go.GetComponent<DirtyPlate>();
            DirtyPlate.Table = this;
        }

        /// <summary>Reset between nights.</summary>
        public void ClearTable()
        {
            if (mealObject != null) Destroy(mealObject);
            mealObject = null;
            if (DirtyPlate != null) DirtyPlate.Remove();
            DirtyPlate = null;
            Occupant = null;
        }

        public static Table FindFree()
        {
            // Pick a random free table so the dining room fills up naturally.
            var free = new List<Table>();
            foreach (var t in All) if (t.IsFree) free.Add(t);
            return free.Count == 0 ? null : free[Random.Range(0, free.Count)];
        }
    }
}
