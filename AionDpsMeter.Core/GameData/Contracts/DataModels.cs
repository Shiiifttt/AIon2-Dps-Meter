namespace AionDpsMeter.Core.GameData.Contracts
{
    public sealed class ClassData
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Icon { get; set; }
    }

    public sealed class ClassesFile
    {
        public List<ClassData> Classes { get; set; } = [];
    }

    public sealed class MobData
    {
        public string Name { get; set; } = string.Empty;
        public bool IsBoss { get; set; }
        public bool isDummy { get; set; }
        /// <summary>Instance the mob belongs to (same numbering as the map id in 2136); bosses only, not all of them.</summary>
        public int? DungeonId { get; set; }
    }

    public sealed class PetData
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>Fera, Natura, Cogni, Varian or Special.</summary>
        public string Genus { get; set; } = string.Empty;
        /// <summary>Souls drop from mobs (the rest come from shops, events and the like).</summary>
        public bool Farmable { get; set; }
    }

    /// <summary>pet_sources.json: which monsters (by mob code) drop each pet's souls.</summary>
    public sealed class PetSourcesFile
    {
        public string Source { get; set; } = string.Empty;
        /// <summary>Pet id (as text, JSON keys) -> mob codes.</summary>
        public Dictionary<string, int[]> Pets { get; set; } = [];
    }

    public sealed class PetsFile
    {
        public List<PetData> Pets { get; set; } = [];
    }

}
