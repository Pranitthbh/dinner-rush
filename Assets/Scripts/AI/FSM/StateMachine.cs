namespace DinnerRush
{
    /// <summary>
    /// One state of a Finite State Machine. Subclasses override Enter / Tick / Exit.
    /// Used by the customers and the health inspector.
    /// </summary>
    public abstract class State
    {
        /// <summary>Shown in the debug label above the character.</summary>
        public abstract string Name { get; }
        public virtual void Enter() { }
        public virtual void Tick(float deltaTime) { }
        public virtual void Exit() { }
    }

    /// <summary>
    /// Minimal Finite State Machine: exactly one state is active; ChangeState() runs Exit on the old
    /// state and Enter on the new one; Tick() updates the active state every frame.
    /// </summary>
    public class StateMachine
    {
        public State Current { get; private set; }
        public State Previous { get; private set; }
        /// <summary>Seconds since the current state was entered.</summary>
        public float TimeInState { get; private set; }

        public void ChangeState(State next)
        {
            if (Current != null) Current.Exit();
            Previous = Current;
            Current = next;
            TimeInState = 0f;
            if (Current != null) Current.Enter();
        }

        public void Tick(float deltaTime)
        {
            TimeInState += deltaTime;
            if (Current != null) Current.Tick(deltaTime);
        }

        public string CurrentName => Current != null ? Current.Name : "-";
    }
}
