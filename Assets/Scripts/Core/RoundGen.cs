using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PhotoMania.Core
{
    [Serializable]
    public sealed class RoundData
    {
        public int Round;
        public string Photo;
        public int[] Lineup;          // FilterIds in the order the tiles show (left to right)
        public FilterStep[] Target;   // hidden chain: order + values used to make the target
        public float Time;
        public float Required;
        public string PhotoData;      // multiplayer: the photo itself, JPG as base64 (peers may not have the file)
    }

    public static class RoundGen
    {
        public const int MaxTiles = 6;
        static readonly int[] times = { 30, 30, 25, 25, 25, 20, 20, 20, 15, 15 };

        /// <summary>Round time: the base table value times the number of tiles in play.</summary>
        public static float TimeFor(int round, int tiles) => TimeFor(round) * Mathf.Max(1, tiles);

        public static float TimeFor(int round) => round <= times.Length ? times[Mathf.Max(0, round - 1)] : 15f;

        public static float RequiredFor(int round, float baseRequired) =>
            Mathf.Min(0.99f, baseRequired + Mathf.Max(0, round - 10) * 0.01f);

        /// <summary>Round 1 is the linear filter alone. Later rounds add one and/or swap up to two.</summary>
        public static List<FilterId> NextLineup(List<FilterId> prev, int round, System.Random r)
        {
            var cur = prev == null ? new List<FilterId>() : new List<FilterId>(prev);
            if (!cur.Contains(FilterId.BrightnessContrast)) cur.Insert(0, FilterId.BrightnessContrast);
            if (round <= 1) return cur;

            int others = cur.Count - 1;
            bool canAdd = cur.Count < MaxTiles;
            bool add = canAdd && (others < 1 || r.NextDouble() < 0.7);
            bool swap = others > 0 && (!add || r.NextDouble() < 0.45);

            if (swap)
            {
                int count = Mathf.Min(others, r.NextDouble() < 0.5 ? 1 : 2);
                var swappable = Enumerable.Range(0, cur.Count).Where(i => cur[i] != FilterId.BrightnessContrast).OrderBy(_ => r.Next()).Take(count).ToList();
                foreach (int idx in swappable)
                {
                    var without = cur.Where((f, i) => i != idx).ToList();
                    var pick = PickNew(without, cur, r);
                    if (pick.HasValue) cur[idx] = pick.Value;
                }
            }
            if (add)
            {
                var pick = PickNew(cur, cur, r);
                if (pick.HasValue) cur.Add(pick.Value);
            }
            return cur;
        }

        /// <summary>Random filter compatible with everything in 'keep' and not already in 'exclude'.</summary>
        static FilterId? PickNew(List<FilterId> keep, List<FilterId> exclude, System.Random r)
        {
            var options = Filters.All.Select(d => d.Id)
                .Where(id => id != FilterId.BrightnessContrast && !exclude.Contains(id) && !keep.Contains(id))
                .Where(id => keep.All(k => !Filters.Banned(k, id)))
                .ToList();
            if (options.Count == 0) return null;
            return options[r.Next(options.Count)];
        }

        public static FilterStep[] RandomTarget(List<FilterId> lineup, System.Random r)
        {
            var steps = lineup.Select(id => new FilterStep(id, Filters.Get(id).RandomTarget(r))).ToList();
            // random hidden order
            for (int i = steps.Count - 1; i > 0; i--) { int j = r.Next(i + 1); (steps[i], steps[j]) = (steps[j], steps[i]); }
            return steps.ToArray();
        }

        public static List<FilterStep> DefaultChain(IEnumerable<FilterId> lineup) =>
            lineup.Select(id => new FilterStep(id, Filters.Get(id).Defaults())).ToList();

        public static int PointsBase(IEnumerable<FilterId> lineup) => lineup.Sum(id => Filters.Get(id).StepCountSum());
    }
}
