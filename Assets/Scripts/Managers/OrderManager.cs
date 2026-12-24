using System;
using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Keeps track of every order from the moment a customer decides until the food is served.
    /// The player, chef and waiters all read and update orders through this class.
    /// </summary>
    public class OrderManager : MonoBehaviour
    {
        public static OrderManager Instance { get; private set; }

        /// <summary>All orders that are still alive (not served, not cancelled).</summary>
        public readonly List<Order> Active = new List<Order>();
        /// <summary>Tickets the player is carrying to the kitchen.</summary>
        public readonly List<Order> PlayerTickets = new List<Order>();

        /// <summary>Raised when the player's tickets change (HUD listens).</summary>
        public event Action OnTicketsChanged;

        void Awake() { Instance = this; }

        /// <summary>A seated customer has chosen a meal.</summary>
        public Order CreateOrder(CustomerAI customer, Table table, MealType meal)
        {
            var order = new Order(meal, table, customer);
            Active.Add(order);
            return order;
        }

        /// <summary>Player takes the order at the table.</summary>
        public void TakeOrder(Order order)
        {
            if (order.Stage != OrderStage.AtTable) return;
            order.Stage = OrderStage.InHand;
            PlayerTickets.Add(order);
            if (OnTicketsChanged != null) OnTicketsChanged();
        }

        /// <summary>Player hands all carried tickets to the kitchen. Returns how many were handed in.</summary>
        public int SubmitTickets()
        {
            int n = PlayerTickets.Count;
            foreach (var o in PlayerTickets)
            {
                o.Stage = OrderStage.Queued;
                o.QueuedTime = Time.time;
            }
            PlayerTickets.Clear();
            if (n > 0 && OnTicketsChanged != null) OnTicketsChanged();
            return n;
        }

        /// <summary>A waiter spilled the food: the order goes back to the chef as a re-cook.</summary>
        public void Requeue(Order order)
        {
            if (order.IsCancelled) return;
            order.IsRecook = true;
            order.ClaimedBy = null;
            order.Stage = OrderStage.Queued;
            order.QueuedTime = Time.time;
        }

        public void MarkServed(Order order)
        {
            order.Stage = OrderStage.Served;
            Active.Remove(order);
        }

        /// <summary>The customer left before being served: free everything the order was using.</summary>
        public void Cancel(Order order)
        {
            if (order == null || order.Stage == OrderStage.Served || order.IsCancelled) return;
            order.Stage = OrderStage.Cancelled;
            Active.Remove(order);
            if (PlayerTickets.Remove(order) && OnTicketsChanged != null) OnTicketsChanged();
            if (Kitchen.Instance != null) Kitchen.Instance.Release(order);
        }

        /// <summary>Reset between nights.</summary>
        public void Clear()
        {
            foreach (var o in Active) o.Stage = OrderStage.Cancelled;
            Active.Clear();
            PlayerTickets.Clear();
            if (OnTicketsChanged != null) OnTicketsChanged();
        }

        /// <summary>Finished plates on the pass that no waiter has claimed yet.</summary>
        public Order FindMostUrgentReadyOrder()
        {
            Order best = null;
            foreach (var o in Active)
            {
                if (o.Stage != OrderStage.OnPass || o.ClaimedBy != null) continue;
                // Most urgent = customer with the lowest patience.
                if (best == null || o.Urgency > best.Urgency) best = o;
            }
            return best;
        }
    }
}
