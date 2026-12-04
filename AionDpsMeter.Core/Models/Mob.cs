using AionDpsMeter.Core.Data;
using AionDpsMeter.Core.GameData.Services;

namespace AionDpsMeter.Core.Models
{
    public class Mob : Entity
    {
        private const int BossHpThreshold = 64_000_000; // lowest raid boss seen: Central Abyss Fusion Reactor, 64.2M

        public int MobCode { get; set; }
        public long HpTotal { get; set; }
        public long HpCurrent { get; set; }

        // Stagger (break) gauge as last reported by the server; StaggerMax is 0 until the first update.
        public int StaggerMax { get; set; }
        public int StaggerCurrent { get; set; }

        // When the boss frenzies (enrages), in local UTC. Set once at the pull, cleared when it leaves combat.
        public DateTime? FrenzyAtUtc { get; set; }
        // A mob missing from mobs.json (new raid, hard mode) with boss-sized HP counts as a boss, so
        // Boss Only and history don't silently drop it. Hard Ludra bosses: 2300284 (142.7M), 2300283 (190.3M).
        public new string Name => GetMobName();
        public bool IsBoss => CanBeBoss();

        public bool IsDummy => GameDataProvider.Instance.IsDummy(MobCode);

        private string GetMobName()
        {
            if (GameDataProvider.Instance.IsKnownMob(MobCode)) return GameDataProvider.Instance.GetMobName(MobCode);
            if (MobCode > 0 && HpTotal >= BossHpThreshold) return $"Unknown boss {MobCode}";
            return GameDataProvider.Instance.GetMobName(MobCode);
        }

        private bool CanBeBoss()
        {
            if (GameDataProvider.Instance.IsKnownMob(MobCode)) return GameDataProvider.Instance.IsBoss(MobCode);
            return MobCode > 0 && HpTotal >= BossHpThreshold;
        }
    }
}
