using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Sends customers into the restaurant. Each night has its own arrival rate and customer cap
    /// (GameConfig.nights); the Director AI can speed arrivals up or slow them down.
    /// </summary>
    public class CustomerSpawner : MonoBehaviour
    {
        public static CustomerSpawner Instance { get; private set; }

        public GameConfig config;

        float timer;
        int spawnedTonight;

        /// <summary>Seconds until the next customer may arrive (for the Director's debug label).</summary>
        public float TimeToNext => timer;

        void Awake() { Instance = this; }

        public void ResetForNight()
        {
            timer = 2f;   // first customer arrives almost immediately
            spawnedTonight = 0;
        }

        void Update()
        {
            if (!GameManager.IsPlaying) return;

            timer -= Time.deltaTime;
            if (timer > 0f) return;

            NightSettings night = config.GetNight(GameManager.Instance.Night);
            Table table = Table.FindFree();
            if (table == null || CustomerAI.Customers.Count >= night.maxCustomers)
            {
                timer = 1f;   // restaurant is full: check again shortly
                return;
            }

            Spawn(table, night);

            // The Director AI stretches or shrinks the gap between customers.
            float multiplier = DirectorAI.Instance != null ? DirectorAI.Instance.SpawnIntervalMultiplier : 1f;
            timer = night.customerSpawnInterval * multiplier * Random.Range(0.8f, 1.2f);
        }

        void Spawn(Table table, NightSettings night)
        {
            Transform spawn = Restaurant.Instance.customerSpawnPoint;
            GameObject prefab = config.customerPrefabs[Random.Range(0, config.customerPrefabs.Length)];
            GameObject go = Instantiate(prefab, spawn.position, spawn.rotation);
            go.name = "Customer " + (++spawnedTonight);
            go.GetComponent<CustomerAI>().Init(table, night.patienceSeconds, spawn.position);
        }
    }
}
