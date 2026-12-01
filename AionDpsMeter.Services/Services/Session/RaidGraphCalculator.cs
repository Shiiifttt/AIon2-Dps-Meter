using AionDpsMeter.Core.Models;
using AionDpsMeter.Services.Models;

namespace AionDpsMeter.Services.Services.Session
{
    /// <summary>One player's line on the raid graph.</summary>
    public sealed record RaidGraphSeries(
        long PlayerId,
        string PlayerName,
        string ServerName,
        int ClassId,
        bool IsUser,
        long TotalDamage,
        IReadOnlyList<DpsDataPoint> Points);

    /// <summary>
    /// Every player on one shared timeline (second 0 = the raid's first hit), plus the whole raid summed up.
    /// </summary>
    public sealed record RaidGraphData(
        IReadOnlyList<RaidGraphSeries> Series,
        IReadOnlyList<DpsDataPoint> RaidTotal,
        double TotalSec)
    {
        public static readonly RaidGraphData Empty = new([], [], 0);
    }

    public static class RaidGraphCalculator
    {
        /// <param name="players">Each player with their hits, newest first (as the combat log keeps them).</param>
        public static RaidGraphData Compute(IEnumerable<(PlayerStats Stats, IReadOnlyList<PlayerDamage> HitsNewestFirst)> players)
        {
            var withHits = players.Where(p => p.HitsNewestFirst.Count > 0).ToList();
            if (withHits.Count == 0)
                return RaidGraphData.Empty;

            DateTime firstHit = withHits.Min(p => p.HitsNewestFirst[^1].DateTime);
            DateTime lastHit  = withHits.Max(p => p.HitsNewestFirst[0].DateTime);
            double totalSec   = Math.Max((lastHit - firstHit).TotalSeconds, 0.1);
            int buckets       = (int)Math.Ceiling(totalSec);

            var raidBuckets = new long[buckets + 1];
            var series = new List<RaidGraphSeries>(withHits.Count);

            foreach (var (stats, hits) in withHits.OrderByDescending(p => p.Stats.TotalDamage))
            {
                long[] bucketDamage = GraphDataCalculator.BuildDamageBuckets(hits, firstHit, buckets);
                for (int i = 0; i <= buckets; i++)
                    raidBuckets[i] += bucketDamage[i];

                long[] smoothed = GraphDataCalculator.SmoothDamage(bucketDamage, buckets);
                var points = GraphDataCalculator.BuildDataPoints(bucketDamage, smoothed, buckets, totalSec);

                series.Add(new RaidGraphSeries(
                    stats.PlayerId, stats.PlayerName, stats.ServerName, stats.ClassId, stats.IsUser,
                    stats.TotalDamage, points));
            }

            var raidSmoothed = GraphDataCalculator.SmoothDamage(raidBuckets, buckets);
            var raidPoints   = GraphDataCalculator.BuildDataPoints(raidBuckets, raidSmoothed, buckets, totalSec);

            return new RaidGraphData(series, raidPoints, totalSec);
        }

        /// <summary>Same filter the meter and history use: identified players, or anyone above 1% of the damage.</summary>
        public static bool IsShown(PlayerStats p) => p.IsIdentified || p.DamagePercentage > 1;
    }
}
