namespace AionDpsMeter.Services.Services.Location
{
    /// <summary>
    /// Where you are: the map from the last map change (2136) and the dungeon your party was formed for
    /// (0297, repeated every few seconds and right after the meter starts). Inside a dungeon both are
    /// its id, the same numbers as mobs.json's dungeonId; out in the world the map is 1010 while the
    /// party still names its dungeon. Either can be unknown (0): the map until the next map change
    /// after the meter starts, the dungeon without a party.
    /// </summary>
    public sealed class LocationTracker
    {
        private readonly object gate = new();
        private int mapId;
        private int partyDungeonId;

        public int MapId
        {
            get { lock (gate) return mapId; }
        }

        public int PartyDungeonId
        {
            get { lock (gate) return partyDungeonId; }
        }

        internal void OnMapChanged(int id)
        {
            lock (gate) mapId = id;
        }

        internal void OnPartyDungeon(int id)
        {
            lock (gate) partyDungeonId = id;
        }

        /// <summary>
        /// True when what's known about where you are says you aren't in this dungeon. With nothing
        /// known nothing is ruled out, and either the map or the party's dungeon matching is enough.
        /// </summary>
        public bool RulesOut(int dungeonId)
        {
            lock (gate)
            {
                if (mapId == 0 && partyDungeonId == 0) return false;
                return dungeonId != mapId && dungeonId != partyDungeonId;
            }
        }
    }
}
