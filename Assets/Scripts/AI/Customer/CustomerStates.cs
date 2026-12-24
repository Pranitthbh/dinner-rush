using UnityEngine;

namespace DinnerRush
{
    // The seven states of the customer FSM. Each state is a small class with Enter / Tick / Exit.
    //   Arrive -> Sit -> Order -> Wait -> Eat -> Pay -> Leave

    /// <summary>Base class: gives every customer state access to its customer.</summary>
    public abstract class CustomerState : State
    {
        protected readonly CustomerAI c;
        protected CustomerState(CustomerAI customer) { c = customer; }
    }

    /// <summary>Walk from the front door to the reserved table (A* path).</summary>
    public class CustomerArriveState : CustomerState
    {
        public CustomerArriveState(CustomerAI customer) : base(customer) { }
        public override string Name => "Arrive";

        public override void Enter()
        {
            c.Agent.SetDestination(c.ApproachPoint);
        }

        public override void Tick(float dt)
        {
            if (!c.Agent.IsMoving) c.ChangeState(c.SitState);
        }
    }

    /// <summary>Slide onto the chair and sit down.</summary>
    public class CustomerSitState : CustomerState
    {
        const float Duration = 0.45f;
        Vector3 from;
        Quaternion fromRot;

        public CustomerSitState(CustomerAI customer) : base(customer) { }
        public override string Name => "Sit";

        public override void Enter()
        {
            from = c.transform.position;
            fromRot = c.transform.rotation;
            if (c.Anim != null) c.Anim.restState = "sit";
        }

        public override void Tick(float dt)
        {
            float t = Mathf.Clamp01(c.TimeInState / Duration);
            Transform seat = c.Table.seatPoint;
            c.transform.SetPositionAndRotation(
                Vector3.Lerp(from, seat.position, t),
                Quaternion.Slerp(fromRot, seat.rotation, t));
            if (t >= 1f) c.ChangeState(c.OrderState);
        }
    }

    /// <summary>Seated with an order bubble, waiting for the player to come and take the order.</summary>
    public class CustomerOrderState : CustomerState
    {
        public CustomerOrderState(CustomerAI customer) : base(customer) { }
        public override string Name => "Order";

        public override void Enter() { c.DecideOrder(); }

        public override void Tick(float dt)
        {
            c.DrainPatience(dt, false);
        }
    }

    /// <summary>Order has been taken; waiting for the food. Patience keeps draining.</summary>
    public class CustomerWaitState : CustomerState
    {
        public CustomerWaitState(CustomerAI customer) : base(customer) { }
        public override string Name => "Wait";

        public override void Tick(float dt)
        {
            c.DrainPatience(dt, true);
        }
    }

    /// <summary>Food is on the table: eat for a few seconds.</summary>
    public class CustomerEatState : CustomerState
    {
        public CustomerEatState(CustomerAI customer) : base(customer) { }
        public override string Name => "Eat";

        public override void Enter()
        {
            if (c.Bubble != null) c.Bubble.Show(false);
        }

        public override void Tick(float dt)
        {
            // Little "eating" gesture every second.
            if (c.Anim != null && Mathf.Repeat(c.TimeInState, 1f) < dt) c.Anim.PlayOnce("interact-right", 0.5f);
            if (c.TimeInState >= c.config.eatSeconds) c.ChangeState(c.PayState);
        }
    }

    /// <summary>Pay for the meal (price + a tip that depends on patience) and leave the empty plate behind.</summary>
    public class CustomerPayState : CustomerState
    {
        public CustomerPayState(CustomerAI customer) : base(customer) { }
        public override string Name => "Pay";

        public override void Enter()
        {
            MealDefinition meal = c.config.GetMeal(c.Order.Meal);
            int tip = Mathf.RoundToInt(meal.price * c.config.maxTipFraction * c.PatienceWhenServed);
            int total = meal.price + tip;
            GameManager.Instance.AddMoney(total);
            GameManager.Instance.RegisterServed();
            if (UIManager.Instance != null)
                UIManager.Instance.ShowTextPopup("+$" + total, new Color(1f, 0.9f, 0.3f), c.transform.position + Vector3.up * 1.8f);

            // The empty plate stays on the table until a waiter clears it.
            c.Table.LeaveDirtyPlate(c.config.dirtyPlatePrefab);
        }

        public override void Tick(float dt)
        {
            if (c.TimeInState >= c.config.paySeconds) c.ChangeState(c.LeaveState);
        }
    }

    /// <summary>Stand up, walk back to the door and disappear. Rating events are applied on exit.</summary>
    public class CustomerLeaveState : CustomerState
    {
        const float StandUpDuration = 0.35f;
        Vector3 from;
        bool walking;

        public CustomerLeaveState(CustomerAI customer) : base(customer) { }
        public override string Name => c.LeftAngry ? "Leave (angry)" : "Leave";

        public override void Enter()
        {
            from = c.transform.position;
            walking = false;
            if (c.Anim != null) c.Anim.restState = "idle";
            if (c.Bubble != null)
            {
                // Angry customers keep a red mark above their head on the way out.
                c.Bubble.Show(c.LeftAngry);
                if (c.LeftAngry) { c.Bubble.SetIcon(null); c.Bubble.HideBar(); c.Bubble.SetLabel(">:(", new Color(0.95f, 0.3f, 0.25f)); }
            }
            // The seat is free for the next customer (the table itself stays blocked while a dirty plate is on it).
            if (c.Table.Occupant == c) c.Table.Occupant = null;
            c.Agent.speed *= c.LeftAngry ? 1.35f : 1f;
        }

        public override void Tick(float dt)
        {
            if (!walking)
            {
                // Step off the chair first, then start the A* walk to the door.
                float t = Mathf.Clamp01(c.TimeInState / StandUpDuration);
                c.transform.position = Vector3.Lerp(from, c.ApproachPoint, t);
                if (t >= 1f)
                {
                    walking = true;
                    c.Agent.SetDestination(c.ExitPosition);
                }
                return;
            }

            if (!c.Agent.IsMoving) c.ExitRestaurant();
        }
    }
}
