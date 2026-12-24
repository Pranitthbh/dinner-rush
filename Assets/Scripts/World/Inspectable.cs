using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>Things the health inspector hands out penalties for.</summary>
    public enum ProblemType { DirtyPlate, Spill, Rat }

    /// <summary>Implemented by anything the inspector can spot (rats, spills, dirty plates).</summary>
    public interface IInspectable
    {
        ProblemType ProblemType { get; }
        Vector3 Position { get; }
        /// <summary>False once the problem has been cleaned up / has left.</summary>
        bool IsProblemActive { get; }
    }

    /// <summary>Global list of current hygiene problems. The inspector scans this list with its senses.</summary>
    public static class ProblemRegistry
    {
        public static readonly List<IInspectable> All = new List<IInspectable>();

        public static void Register(IInspectable p)
        {
            if (!All.Contains(p)) All.Add(p);
        }

        public static void Unregister(IInspectable p)
        {
            All.Remove(p);
        }
    }
}
