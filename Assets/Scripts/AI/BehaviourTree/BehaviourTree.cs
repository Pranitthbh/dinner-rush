using System;
using System.Collections.Generic;

namespace DinnerRush
{
    /// <summary>Result of ticking a behaviour tree node.</summary>
    public enum BTStatus { Success, Failure, Running }

    /// <summary>Base class of all behaviour tree nodes.</summary>
    public abstract class BTNode
    {
        public readonly string Name;
        protected BTNode(string name) { Name = name; }

        /// <summary>Runs the node for one frame.</summary>
        public abstract BTStatus Tick();

        /// <summary>Called when a running node is interrupted by a higher-priority branch.</summary>
        public virtual void Abort() { }

        /// <summary>Name of the leaf that is currently running (for the debug label).</summary>
        public virtual string ActiveName => Name;
    }

    /// <summary>
    /// PRIORITY SELECTOR ("fallback"): tries its children from left (most important) to right and
    /// stops at the first one that does not fail. It is re-evaluated from the left every tick, so a
    /// more important branch (e.g. "deliver food") interrupts a less important one (e.g. "clear plates").
    /// </summary>
    public class BTSelector : BTNode
    {
        readonly List<BTNode> children;
        int running = -1;

        public BTSelector(string name, params BTNode[] nodes) : base(name) { children = new List<BTNode>(nodes); }

        public override BTStatus Tick()
        {
            for (int i = 0; i < children.Count; i++)
            {
                BTStatus s = children[i].Tick();
                if (s == BTStatus.Failure) continue;

                // A different branch took over: tell the old one so it can release what it had claimed.
                if (running != -1 && running != i) children[running].Abort();
                running = s == BTStatus.Running ? i : -1;
                return s;
            }
            running = -1;
            return BTStatus.Failure;
        }

        public override void Abort()
        {
            if (running != -1) children[running].Abort();
            running = -1;
        }

        public override string ActiveName => running != -1 ? children[running].ActiveName : Name;
    }

    /// <summary>
    /// SEQUENCE with memory: runs its children one after another and remembers which step it is on.
    /// Fails as soon as one step fails. onStop is called when the sequence fails part-way or is
    /// aborted, so the owner can release claims (orders, spills, plates).
    /// </summary>
    public class BTSequence : BTNode
    {
        readonly List<BTNode> children;
        readonly Action onStop;
        int current;

        public BTSequence(string name, Action onStop, params BTNode[] nodes) : base(name)
        {
            this.onStop = onStop;
            children = new List<BTNode>(nodes);
        }

        public override BTStatus Tick()
        {
            while (current < children.Count)
            {
                BTStatus s = children[current].Tick();
                if (s == BTStatus.Running) return BTStatus.Running;
                if (s == BTStatus.Failure)
                {
                    bool started = current > 0;
                    current = 0;
                    if (started && onStop != null) onStop();
                    return BTStatus.Failure;
                }
                current++;
            }
            current = 0;
            return BTStatus.Success;
        }

        public override void Abort()
        {
            bool started = current > 0;
            current = 0;
            if (started && onStop != null) onStop();
        }

        public override string ActiveName => current < children.Count ? children[current].ActiveName : Name;
    }

    /// <summary>Leaf that checks something: Success when the test is true, Failure otherwise.</summary>
    public class BTCondition : BTNode
    {
        readonly Func<bool> test;
        public BTCondition(string name, Func<bool> test) : base(name) { this.test = test; }
        public override BTStatus Tick() => test() ? BTStatus.Success : BTStatus.Failure;
    }

    /// <summary>Leaf that does something. The function returns Running until the action is finished.</summary>
    public class BTAction : BTNode
    {
        readonly Func<BTStatus> action;
        public BTAction(string name, Func<BTStatus> action) : base(name) { this.action = action; }
        public override BTStatus Tick() => action();
    }
}
