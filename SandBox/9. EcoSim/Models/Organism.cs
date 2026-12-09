namespace GateHelper.EcoSim.Models
{
    /// <summary>
    /// 생태계 내 개별 생명체(초식 또는 육식 개체)의 런타임 상태.
    /// </summary>
    public sealed class Organism
    {
        public int Id { get; set; }
        public EcoSpecies Species { get; set; }
        public int Generation { get; set; }
        public Genome Dna { get; set; }

        public float X { get; set; }
        public float Y { get; set; }
        public float Vx { get; set; }
        public float Vy { get; set; }

        public float Energy { get; set; }
        public float MaxEnergy { get; set; }

        public int AgeTicks { get; set; }
        public int Level { get; set; } = 1;
        public float Exp { get; set; }
        public float LevelSpeedMult => 1f + (Level - 1) * 0.015f;
        public float LevelDamageMult => 1f + (Level - 1) * 0.03f;
        public int OffspringCount { get; set; }
        public int Kills { get; set; }
        public int MeatCount { get; set; }
        public int WoodCount { get; set; }
        public int StoneCount { get; set; }
        public int CampfireGroupId { get; set; }
        public int HouseId { get; set; }
        public int AttackCooldown { get; set; }
        public int GatherCooldown { get; set; }
        public int EatingTicks { get; set; }
        public int BirthingTicks { get; set; }
        public int SkillActiveTicks { get; set; }
        public int EscapeTicks { get; set; }
        public float AnchorX { get; set; }
        public float AnchorY { get; set; }
        public bool IsHibernating { get; set; }
        public bool IsAmbushing { get; set; }
        public int AmbushTicks { get; set; }
        public int AmbushCooldown { get; set; }
        public bool IsBurrowing { get; set; }
        public int BleedTicks { get; set; }
        public int StunTicks { get; set; }
        public int RampageTicks { get; set; }
        public int PlagueTicks { get; set; }
        public int FishingTicks { get; set; }
        public string ActiveSkillName { get; set; }
        public int ActiveSkillDisplayTicks { get; set; }
        public bool IsPlayer { get; set; }
        public bool IsAlphaBoss { get; set; }
        public bool IsMigrant { get; set; }
        public float MigrantDirX { get; set; }
        public float MigrantDirY { get; set; }
        public bool IsAlive { get; set; } = true;
    }
}
