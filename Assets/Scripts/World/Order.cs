namespace DinnerRush
{
    /// <summary>Where an order currently is in the pipeline customer -> player -> chef -> waiter -> customer.</summary>
    public enum OrderStage
    {
        AtTable,      // customer has decided, waiting for the player
        InHand,       // player carries the ticket
        Queued,       // handed to the kitchen, nothing done yet (also used for re-cooks)
        Ingredients,  // chef is holding the ingredients
        Cooking,      // on a burner
        Cooked,       // finished on the burner, waiting to be plated
        OnPass,       // plate is on the serving counter
        Carried,      // waiter is carrying it to the table
        Served,       // customer got the food
        Cancelled     // customer left before being served
    }

    /// <summary>One customer order. Plain data object shared by the player, chef and waiters.</summary>
    public class Order
    {
        static int nextId = 1;

        public readonly int Id;
        public readonly MealType Meal;
        public readonly Table Table;
        public readonly CustomerAI Customer;

        public OrderStage Stage = OrderStage.AtTable;
        /// <summary>True after a waiter spilled this order and the chef must cook it again.</summary>
        public bool IsRecook;
        /// <summary>Time.time when the kitchen received (or re-received) the order.</summary>
        public float QueuedTime;
        /// <summary>Waiter that has claimed this order for delivery (prevents two waiters taking the same plate).</summary>
        public WaiterAI ClaimedBy;
        public int BurnerIndex = -1;
        public int PassSlot = -1;

        public Order(MealType meal, Table table, CustomerAI customer)
        {
            Id = nextId++;
            Meal = meal;
            Table = table;
            Customer = customer;
        }

        /// <summary>0 = customer is relaxed, 1 = customer is about to walk out. Used by the chef and waiters to prioritise.</summary>
        public float Urgency => Customer != null ? 1f - Customer.Patience01 : 0f;

        public bool IsCancelled => Stage == OrderStage.Cancelled;

        public override string ToString() => Meal + "#" + Id;
    }
}
