using System.Collections.Generic;
using UnityEngine;

namespace DinnerRush
{
    /// <summary>
    /// Spawns rat packs from the wall holes and updates the packs' shared knowledge.
    /// Packs appear on a timer (faster on later nights), sooner when food smell reaches a hole,
    /// and at once when a waiter spills a plate (that pack runs straight for the spill).
    /// While there is no spill on the floor only a single scout rat comes out.
    /// </summary>
    public class RatManager : MonoBehaviour
    {
        public static RatManager Instance { get; private set; }

        public GameConfig config;

        readonly List<RatPack> packs = new List<RatPack>();
        float timer;

        void Awake() { Instance = this; }

        public void ResetForNight()
        {
            foreach (var r in RatAI.Rats.ToArray()) r.Despawn();
            packs.Clear();
            timer = config.firstRatDelay;
        }

        void Update()
        {
            if (!GameManager.IsPlaying) return;
            float dt = Time.deltaTime;

            foreach (var p in packs) p.Tick(dt);
            packs.RemoveAll(p => p.IsEmpty);

            NightSettings night = config.GetNight(GameManager.Instance.Night);
            timer -= dt;

            // Food that has been lying around long enough for its smell to reach a hole lures rats out early.
            RatHole lured = FindHoleReachedBySmell();
            if (lured != null && timer > night.ratPackInterval * 0.35f) timer = night.ratPackInterval * 0.35f;

            if (timer <= 0f)
            {
                timer = night.ratPackInterval * Random.Range(0.85f, 1.15f);
                // A clean floor only attracts a single scout. A food spill (or food whose smell has
                // reached a hole) brings out the whole pack.
                bool strongSmell = lured != null || Spill.All.Count > 0;
                int size = strongSmell ? night.ratPackSize : 1;
                if (RatAI.Rats.Count + size <= config.maxRats && RatHole.All.Count > 0)
                    SpawnPack(lured != null ? lured : RatHole.All[Random.Range(0, RatHole.All.Count)], size);
            }
        }

        /// <summary>A plate just hit the floor: a pack smells it from the nearest hole and runs straight for it.</summary>
        public void OnSpill(Spill spill)
        {
            if (!GameManager.IsPlaying || RatHole.All.Count == 0) return;
            NightSettings night = config.GetNight(GameManager.Instance.Night);
            if (RatAI.Rats.Count + night.ratPackSize > config.maxRats) return;
            SpawnPack(RatHole.Nearest(spill.Position), night.ratPackSize).SharedFood = spill.Smell;
            timer = night.ratPackInterval * Random.Range(0.85f, 1.15f);   // this pack counts as the next scheduled one
        }

        RatHole FindHoleReachedBySmell()
        {
            foreach (var s in SmellSource.All)
                foreach (var h in RatHole.All)
                    if ((h.MouthPosition - s.Position).sqrMagnitude <= s.Radius * s.Radius) return h;
            return null;
        }

        RatPack SpawnPack(RatHole hole, int size)
        {
            var pack = new RatPack();
            pack.WanderTarget = PathGrid.Instance.RandomWalkablePoint(hole.MouthPosition, 5f);
            packs.Add(pack);
            if (UIManager.Instance != null)
                UIManager.Instance.ShowTextPopup(size > 1 ? "Rats!" : "Rat!", new Color(0.85f, 0.75f, 0.6f), hole.MouthPosition + Vector3.up * 0.8f);

            for (int i = 0; i < size; i++)
            {
                Vector2 jitter = Random.insideUnitCircle * 0.4f;
                Vector3 pos = PathGrid.Instance.NearestWalkablePoint(hole.MouthPosition + new Vector3(jitter.x, 0f, jitter.y));
                GameObject go = Instantiate(config.ratPrefab, pos, hole.mouth != null ? hole.mouth.rotation : Quaternion.identity);
                go.GetComponent<RatAI>().Init(pack, config.ratFleeRadius);
            }
            return pack;
        }
    }
}
