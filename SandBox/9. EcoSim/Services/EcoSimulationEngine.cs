using System;
using System.Collections.Generic;
using GateHelper.EcoSim.Models;

namespace GateHelper.EcoSim.Services
{
    /// <summary>
    /// WinForms UI와 완전히 분리된 순수 C# 생태계 진화 시뮬레이션 엔진.
    /// </summary>
    public sealed partial class EcoSimulationEngine
    {
        private readonly Random _rng = new Random();
        private readonly EcoConfig _config;
        private readonly List<Organism> _organisms = new List<Organism>(512);
        private readonly List<Organism> _pendingOffspring = new List<Organism>(64);
        private readonly List<FoodPellet> _foods = new List<FoodPellet>(512);
        private readonly List<EcoShelterZone> _shelters = new List<EcoShelterZone>(8);
        private readonly List<CompostSpot> _composts = new List<CompostSpot>(128);
        private readonly List<HunterShot> _hunterShots = new List<HunterShot>(32);
        private readonly List<TerrainObstacle> _terrains = new List<TerrainObstacle>(8);
        private readonly List<CampfireSite> _campfires = new List<CampfireSite>(4);
        private readonly List<HouseSite> _houses = new List<HouseSite>(4);
        private readonly List<EcoStatsSnapshot> _history = new List<EcoStatsSnapshot>(256);

        private readonly SpatialGrid _organismGrid;
        private readonly SpatialGrid _foodGrid;
        private readonly List<int> _queryBuffer = new List<int>(64);

        private int _nextOrganismId = 1;
        private float _foodSpawnAccumulator;
        private int _preyExtinctTicks;
        private int _predatorExtinctTicks;
        private int _bearExtinctTicks;
        private int _humanExtinctTicks;

        public EcoConfig Config => _config;
        public IReadOnlyList<Organism> Organisms => _organisms;
        public IReadOnlyList<FoodPellet> Foods => _foods;
        public IReadOnlyList<EcoShelterZone> Shelters => _shelters;
        public IReadOnlyList<CompostSpot> Composts => _composts;
        public IReadOnlyList<HunterShot> HunterShots => _hunterShots;
        public IReadOnlyList<TerrainObstacle> Terrains => _terrains;
        public IReadOnlyList<CampfireSite> Campfires => _campfires;
        public IReadOnlyList<HouseSite> Houses => _houses;
        public EcoHallOfFame HallOfFame { get; } = new EcoHallOfFame();
        public IReadOnlyList<EcoAchievement> Achievements => _achievements;
        public IReadOnlyList<EcoChronicleEntry> Chronicles => _chronicles;
        public string AchievementToastText { get; private set; } = "";
        public int AchievementToastTicks { get; private set; }
        public IReadOnlyList<EcoStatsSnapshot> History => _history;

        private readonly List<EcoAchievement> _achievements = new List<EcoAchievement>(8);
        private readonly List<EcoChronicleEntry> _chronicles = new List<EcoChronicleEntry>(64);
        private int _recordedEraMilestone;
        private bool _firstHouseLogged;
        private bool _firstFenceLogged;

        public int TickCount { get; private set; }
        public int CurrentYear => (TickCount / 880) + 1;
        public int CurrentMonth => ((TickCount % 880) * 12 / 880) + 1;
        public int CurrentDay => (((TickCount % 880) * 360 / 880) % 30) + 1;

        public static string FormatDuration(int ticks)
        {
            if (ticks <= 0) return "0일";
            int totalMonths = (ticks * 12) / 880;
            int years = totalMonths / 12;
            int months = totalMonths % 12;
            if (years > 0) return months > 0 ? $"{years}년 {months}개월" : $"{years}년";
            if (months > 0) return $"{months}개월";
            int days = Math.Max(1, (ticks * 360) / 880);
            return $"{days}일";
        }
        public int MaxGeneration { get; private set; } = 1;
        public int PreyCount { get; private set; }
        public int PredatorCount { get; private set; }
        public int BearCount { get; private set; }
        public int HumanCount { get; private set; }
        public bool IsAbundance { get; private set; }
        public bool IsDrought { get; private set; }
        public bool IsHighMutation { get; private set; }

        public bool EnableShelters { get; set; } = true;
        public bool EnableCompost { get; set; } = true;
        public bool EnableSeasons { get; set; } = true;
        public bool EnableWildMigration { get; set; } = true;
        public bool EnableDisasters { get; set; } = true;
        public EcoSeason CurrentSeason { get; private set; } = EcoSeason.Spring;

        // 플레이어 직접 조종(내 개체 키우기) 상태
        public bool IsPlayerMode { get; private set; }
        public int PlayerId { get; private set; } = -1;
        public int PlayerStage { get; private set; } = 1;
        public float PlayerExp { get; private set; }
        public float PlayerNextExp { get; private set; } = 100f;
        public int PlayerDeathCount { get; private set; }
        public int PlayerBestStage { get; private set; } = 1;
        public string PlayerNotice { get; private set; } = "";
        public bool PendingPerkChoice { get; private set; }
        public float PlayerSpeedMult { get; private set; } = 1.0f;
        public float PlayerVitalityMult { get; private set; } = 1.0f;
        public float PlayerGainMult { get; private set; } = 1.0f;
        public float PlayerCooldownMult { get; private set; } = 1.0f;
        public float PlayerDamageMult { get; private set; } = 1.0f;
        public string PlayerPerkSummary { get; private set; } = "특성: 없음";
        public int AlphaBossId { get; private set; } = -1;
        public float BossSwipeX { get; private set; }
        public float BossSwipeY { get; private set; }
        public float BossSwipeRadius { get; private set; }
        public int BossSwipeTicks { get; private set; }
        public float BearRoarX { get; private set; }
        public float BearRoarY { get; private set; }
        public float BearRoarRadius { get; private set; }
        public int BearRoarTicks { get; private set; }

        public const int MaxOrganismLevel = 10;
        public static float GetNextLevelExp(int level) => 45f + Math.Max(0, level - 1) * 35f;

        private void GrantOrganismExp(Organism org, float amount)
        {
            if (org == null || !org.IsAlive || org.IsPlayer || org.Level >= MaxOrganismLevel || amount <= 0f) return;
            org.Exp += amount;
            while (org.Level < MaxOrganismLevel)
            {
                float need = GetNextLevelExp(org.Level);
                if (org.Exp < need) break;
                org.Exp -= need;
                org.Level++;
                org.MaxEnergy *= 1.04f;
                org.Energy = Math.Min(org.MaxEnergy, org.Energy + org.MaxEnergy * 0.08f);
                org.ActiveSkillName = "레벨 업!";
                org.ActiveSkillDisplayTicks = 40;
                if (org.Level == 8 || org.Level == MaxOrganismLevel)
                {
                    string sp = org.Species == EcoSpecies.Prey ? "토끼"
                        : (org.Species == EcoSpecies.Predator ? "여우"
                        : (org.Species == EcoSpecies.Bear ? "곰" : "인간"));
                    AddChronicle("전설", $"전설 개체 탄생! {sp} #{org.Id}, Lv.{org.Level} 달성", org.X, org.Y);
                }
            }
            if (org.Level >= MaxOrganismLevel) org.Exp = 0f;
        }

        private void AddChronicle(string category, string message, float worldX = -1f, float worldY = -1f)
        {
            if (_chronicles.Count >= 60) _chronicles.RemoveAt(0);
            _chronicles.Add(new EcoChronicleEntry
            {
                Year = CurrentYear,
                Month = CurrentMonth,
                Category = category,
                Message = message,
                WorldX = worldX,
                WorldY = worldY,
                HasLocation = worldX >= 0f && worldY >= 0f
            });
        }

        private void CheckEraChronicleMilestones()
        {
            if (_recordedEraMilestone < 1 && IsYear1EvoUnlocked)
            {
                _recordedEraMilestone = 1;
                AddChronicle("시대", "1년차 원시기 개막 (인간 채집 · 초식 경계울음 해금)");
            }
            else if (_recordedEraMilestone < 3 && IsCampfireAgeUnlocked)
            {
                _recordedEraMilestone = 3;
                AddChronicle("시대", "3년차 불의 시대 (인간 모닥불 · 초식 회피대시 해금)");
            }
            else if (_recordedEraMilestone < 5 && IsHouseAgeUnlocked)
            {
                _recordedEraMilestone = 5;
                AddChronicle("시대", "5년차 정착기 개막 (인간 오두막 집 · 초식 굴파기 해금)");
            }
            else if (_recordedEraMilestone < 10 && IsHumanFarmUnlocked)
            {
                _recordedEraMilestone = 10;
                AddChronicle("시대", "10년차 농경 번영기 개막 (인간 텃밭 · 동물 10년차 진화 해금)");
            }
            else if (_recordedEraMilestone < 14 && IsHumanRepairCureUnlocked)
            {
                _recordedEraMilestone = 14;
                AddChronicle("시대", "14년차 해독 의술 & 곰 고대야성 해금");
            }
            else if (_recordedEraMilestone < 16 && IsHumanIronWeaponUnlocked)
            {
                _recordedEraMilestone = 16;
                AddChronicle("시대", "16년차 철기 시대 개막 (인간 철무기 · 토끼 질풍본능 · 여우 정점포식자 해금)");
            }
            else if (_recordedEraMilestone < 18 && IsHumanStoneFortUnlocked)
            {
                _recordedEraMilestone = 18;
                AddChronicle("시대", "18년차 성채 시대 개막 (인간 석조 성채 · 곰 타이탄 혈통 해금)");
            }
            else if (_recordedEraMilestone < 20 && IsHumanEliteLegionUnlocked)
            {
                _recordedEraMilestone = 20;
                AddChronicle("시대", "20년차 강철 시대 완성 (인간 정예 군단 · 최종 문명 정점 달성)");
            }
        }

        public const int MaxInventoryStack = 20;
        public const int CampfireWoodCost = 5;
        private const int MaxCampfires = 6;
        private const int CampfireDurationTicks = 480;
        public const int AdultAgeTicks = 146; // 약 2개월 이상 성체 기준
        // 월드 연차 공통 기준 (동물 진화 기준)
        public bool IsYear1EvoUnlocked => TickCount >= 880;
        public bool IsYear2EvoUnlocked => TickCount >= 1760;
        public bool IsYear3EvoUnlocked => TickCount >= 2640;
        public const int Year4EvoUnlockTicks = 3520;
        public bool IsYear4EvoUnlocked => TickCount >= Year4EvoUnlockTicks;
        public const int Year5EvoUnlockTicks = 4400;
        public bool IsYear5EvoUnlocked => TickCount >= Year5EvoUnlockTicks;
        public const int Year6EvoUnlockTicks = 5280;
        public bool IsYear6EvoUnlocked => TickCount >= Year6EvoUnlockTicks;
        public const int Year7EvoUnlockTicks = 6160;
        public bool IsYear7EvoUnlocked => TickCount >= Year7EvoUnlockTicks;
        public const int Year8EvoUnlockTicks = 7040;
        public bool IsYear8EvoUnlocked => TickCount >= Year8EvoUnlockTicks;
        public const int Year9EvoUnlockTicks = 7920;
        public bool IsYear9EvoUnlocked => TickCount >= Year9EvoUnlockTicks;
        public const int Year10EvoUnlockTicks = 8800;
        public bool IsYear10EvoUnlocked => TickCount >= Year10EvoUnlockTicks;
        public const int Year12EvoUnlockTicks = 10560;
        public bool IsYear12EvoUnlocked => TickCount >= Year12EvoUnlockTicks;
        public const int Year13EvoUnlockTicks = 11440;
        public bool IsYear13EvoUnlocked => TickCount >= Year13EvoUnlockTicks;
        public const int Year14EvoUnlockTicks = 12320;
        public bool IsYear14EvoUnlocked => TickCount >= Year14EvoUnlockTicks;
        public const int Year16EvoUnlockTicks = 14080;
        public bool IsYear16EvoUnlocked => TickCount >= Year16EvoUnlockTicks;
        public const int Year17EvoUnlockTicks = 14960;
        public bool IsYear17EvoUnlocked => TickCount >= Year17EvoUnlockTicks;
        public const int Year18EvoUnlockTicks = 15840;
        public bool IsYear18EvoUnlocked => TickCount >= Year18EvoUnlockTicks;
        public const int Year20EvoUnlockTicks = 17600;
        public bool IsYear20EvoUnlocked => TickCount >= Year20EvoUnlockTicks;

        // 인간 문명 전용 해금 타임라인 (1~20년)
        public bool IsHumanGatherUnlocked => TickCount >= 880;
        public bool IsHumanHuntUnlocked => TickCount >= 1760;
        public const int CampfireUnlockTicks = 2640;
        public bool IsCampfireAgeUnlocked => TickCount >= CampfireUnlockTicks;
        public const int StoneUnlockTicks = 3520;
        public bool IsStoneAgeUnlocked => TickCount >= StoneUnlockTicks;
        public const int HouseUnlockTicks = 4400;
        public bool IsHouseAgeUnlocked => TickCount >= HouseUnlockTicks;
        public bool IsHumanFishingUnlocked => TickCount >= 5280;
        public bool IsHumanFenceUnlocked => TickCount >= 7040;
        public bool IsHumanFarmUnlocked => TickCount >= 8800;
        public bool IsHumanCoopDefenseUnlocked => TickCount >= 10560;
        public bool IsHumanRepairCureUnlocked => TickCount >= 12320;
        public bool IsHumanIronWeaponUnlocked => TickCount >= 14080;
        public bool IsHumanStoneFortUnlocked => TickCount >= Year18EvoUnlockTicks;
        public bool IsHumanEliteLegionUnlocked => TickCount >= Year20EvoUnlockTicks;

        public string CurrentEraLabel => IsHumanEliteLegionUnlocked ? "강철 시대" : (IsHumanStoneFortUnlocked ? "성채 시대" : (IsHumanIronWeaponUnlocked ? "철기 시대" : (IsHumanFarmUnlocked ? "번영기" : (IsHouseAgeUnlocked ? "정착기" : "원시기"))));
        public const int HouseWoodCost = 6;
        public const int HouseStoneCost = 4;
        public const int FenceWoodCost = 8;
        private const int MaxHouses = 6;
        private const int HouseDurationTicks = 2640; // 3년(880틱 * 3)
        private int _nextCampfireGroupId = 1;
        private int _nextHouseId = 1;

        private float _playerInputX;
        private float _playerInputY;
        private bool _playerSkillPressed;
        private bool _playerBuildCampfirePressed;
        private bool _playerBuildHousePressed;
        private int _alphaBossCooldown;
        private bool _freezeWinterSeason;

        public EcoSimulationEngine(EcoConfig config = null)
        {
            _config = config ?? new EcoConfig();
            _organismGrid = new SpatialGrid(_config.WorldWidth, _config.WorldHeight, 96f);
            _foodGrid = new SpatialGrid(_config.WorldWidth, _config.WorldHeight, 96f);
            InitAchievements();
            Reset();
        }
        public void Reset()
        {
            _organisms.Clear();
            _pendingOffspring.Clear();
            _foods.Clear();
            _shelters.Clear();
            _composts.Clear();
            _hunterShots.Clear();
            _terrains.Clear();
            _campfires.Clear();
            _houses.Clear();
            _history.Clear();
            _chronicles.Clear();
            _recordedEraMilestone = 0;
            _firstHouseLogged = false;
            _firstFenceLogged = false;
            HallOfFame.Reset();

            _nextOrganismId = 1;
            _foodSpawnAccumulator = 0f;
            _preyExtinctTicks = 0;
            _predatorExtinctTicks = 0;
            _bearExtinctTicks = 0;
            _humanExtinctTicks = 0;
            TickCount = 0;
            MaxGeneration = 1;
            IsAbundance = false;
            IsDrought = false;
            IsHighMutation = false;
            CurrentSeason = EcoSeason.Spring;
            _freezeWinterSeason = false;
            _nextCampfireGroupId = 1;
            _nextHouseId = 1;
            AlphaBossId = -1;
            _alphaBossCooldown = 0;
            BossSwipeTicks = 0;
            BearRoarTicks = 0;
            bool keepPlayer = IsPlayerMode;
            PlayerId = -1;
            PlayerStage = 1;
            PlayerExp = 0f;
            PlayerNextExp = 200f;
            PlayerNotice = "";
            ResetPlayerPerks();
            ResetRoguelikeStateOnly();
            ResetRiskEvents();

            InitShelters();
            InitTerrain();

            for (int i = 0; i < _config.InitialFoodCount; i++)
            {
                SpawnRandomFood();
            }
            for (int i = 0; i < _config.InitialPreyCount; i++)
            {
                SpawnOrganism(
                    EcoSpecies.Prey,
                    RandomRange(30f, _config.WorldWidth - 30f),
                    RandomRange(30f, _config.WorldHeight - 30f),
                    Genome.CreateDefaultPrey(_rng),
                    generation: 1);
            }
            for (int i = 0; i < _config.InitialPredatorCount; i++)
            {
                SpawnOrganism(
                    EcoSpecies.Predator,
                    RandomRange(30f, _config.WorldWidth - 30f),
                    RandomRange(30f, _config.WorldHeight - 30f),
                    Genome.CreateDefaultPredator(_rng),
                    generation: 1);
            }
            for (int i = 0; i < _config.InitialBearCount; i++)
            {
                SpawnOrganism(
                    EcoSpecies.Bear,
                    RandomRange(40f, _config.WorldWidth - 40f),
                    RandomRange(40f, _config.WorldHeight - 40f),
                    Genome.CreateDefaultBear(_rng),
                    generation: 1);
            }
            for (int i = 0; i < _config.InitialHumanCount; i++)
            {
                SpawnOrganism(
                    EcoSpecies.Human,
                    RandomRange(40f, _config.WorldWidth - 40f),
                    RandomRange(40f, _config.WorldHeight - 40f),
                    Genome.CreateDefaultHuman(_rng),
                    generation: 1);
            }

            RecountAndRecordSnapshot(forceRecord: true);
            if (keepPlayer)
            {
                SpawnPlayerStage1();
            }
        }

        public void ApplyPreset(EcoPreset preset)
        {
            Reset();
            if (preset == EcoPreset.Default) return;

            _organisms.Clear();
            _foods.Clear();
            _campfires.Clear();
            _houses.Clear();
            _history.Clear();
            _chronicles.Clear();
            _recordedEraMilestone = 0;
            _firstHouseLogged = false;
            _firstFenceLogged = false;
            _nextOrganismId = 1;

            int foodCnt = 150, preyCnt = 48, predCnt = 11, bearCnt = 2, humanCnt = 2;
            switch (preset)
            {
                case EcoPreset.BearVsHumanWar:
                    foodCnt = 130; preyCnt = 36; predCnt = 6; bearCnt = 10; humanCnt = 10;
                    break;
                case EcoPreset.IceAge:
                    foodCnt = 75; preyCnt = 32; predCnt = 10; bearCnt = 4; humanCnt = 4;
                    IsDrought = true;
                    _freezeWinterSeason = true;
                    CurrentSeason = EcoSeason.Winter;
                    break;
                case EcoPreset.HyperEvolution:
                    foodCnt = 260; preyCnt = 72; predCnt = 18; bearCnt = 3; humanCnt = 3;
                    IsAbundance = true;
                    IsHighMutation = true;
                    break;
            }

            for (int i = 0; i < foodCnt; i++) SpawnRandomFood();
            for (int i = 0; i < preyCnt; i++) SpawnOrganism(EcoSpecies.Prey, RandomRange(30f, _config.WorldWidth - 30f), RandomRange(30f, _config.WorldHeight - 30f), Genome.CreateDefaultPrey(_rng), 1);
            for (int i = 0; i < predCnt; i++) SpawnOrganism(EcoSpecies.Predator, RandomRange(30f, _config.WorldWidth - 30f), RandomRange(30f, _config.WorldHeight - 30f), Genome.CreateDefaultPredator(_rng), 1);
            for (int i = 0; i < bearCnt; i++) SpawnOrganism(EcoSpecies.Bear, RandomRange(40f, _config.WorldWidth - 40f), RandomRange(40f, _config.WorldHeight - 40f), Genome.CreateDefaultBear(_rng), 1);
            for (int i = 0; i < humanCnt; i++) SpawnOrganism(EcoSpecies.Human, RandomRange(40f, _config.WorldWidth - 40f), RandomRange(40f, _config.WorldHeight - 40f), Genome.CreateDefaultHuman(_rng), 1);

            RecountAndRecordSnapshot(forceRecord: true);
            if (IsPlayerMode) SpawnPlayerStage1();
        }

        public void ToggleEvent(EcoEnvironmentEvent envEvent)
        {
            switch (envEvent)
            {
                case EcoEnvironmentEvent.Abundance:
                    IsAbundance = !IsAbundance;
                    if (IsAbundance) IsDrought = false;
                    break;
                case EcoEnvironmentEvent.Drought:
                    IsDrought = !IsDrought;
                    if (IsDrought) IsAbundance = false;
                    break;
                case EcoEnvironmentEvent.HighMutation:
                    IsHighMutation = !IsHighMutation;
                    break;
                default:
                    IsAbundance = false;
                    IsDrought = false;
                    IsHighMutation = false;
                    break;
            }
        }

        public void DropFoodCluster(float x, float y, int count = 10, float spread = 56f)
        {
            // 맵 먹이가 최대치(MaxFoodCount)에 가까워도 클릭 지점에 요청 수량이 모두 생성되도록 오래된 먹이를 먼저 확보
            int excess = (_foods.Count + count) - _config.MaxFoodCount;
            if (excess > 0 && _foods.Count > 0)
            {
                int removeCnt = Math.Min(excess, _foods.Count);
                _foods.RemoveRange(0, removeCnt);
            }

            for (int i = 0; i < count; i++)
            {
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    double angle = _rng.NextDouble() * Math.PI * 2.0;
                    float dist = (float)Math.Sqrt(_rng.NextDouble()) * spread;
                    float fx = Clamp(x + (float)Math.Cos(angle) * dist, 12f, _config.WorldWidth - 12f);
                    float fy = Clamp(y + (float)Math.Sin(angle) * dist, 12f, _config.WorldHeight - 12f);
                    if (!IsInsideTerrain(fx, fy, 6f))
                    {
                        _foods.Add(new FoodPellet(fx, fy, _config.FoodEnergyValue));
                        break;
                    }
                }
            }
        }

        public Organism SpawnOrganism(EcoSpecies species, float x, float y, Genome dna, int generation = 1, float? initialEnergy = null)
        {
            if (_organisms.Count >= _config.MaxOrganismCount)
                return null;

            float titanMult = (species == EcoSpecies.Bear && IsSpeciesEvoUnlocked(EcoSpecies.Bear, Year17EvoUnlockTicks)) ? 1.25f : 1.0f;
            float maxEnergy = ComputeMaxEnergy(species, dna) * GetSpeciesMod(species).MaxHpMult * titanMult;
            float startEnergy = initialEnergy ?? (maxEnergy * 0.60f);

            double angle = _rng.NextDouble() * Math.PI * 2.0;
            var org = new Organism
            {
                Id = _nextOrganismId++,
                Species = species,
                Generation = generation,
                Dna = dna,
                X = Clamp(x, 10f, _config.WorldWidth - 10f),
                Y = Clamp(y, 10f, _config.WorldHeight - 10f),
                Vx = (float)Math.Cos(angle) * dna.Speed,
                Vy = (float)Math.Sin(angle) * dna.Speed,
                Energy = startEnergy,
                MaxEnergy = maxEnergy,
                IsAlive = true
            };

            if (generation > MaxGeneration)
                MaxGeneration = generation;

            _organisms.Add(org);
            return org;
        }

        public Organism FindOrganismAt(float x, float y, float extraRadius = 10f)
        {
            Organism best = null;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < _organisms.Count; i++)
            {
                var o = _organisms[i];
                if (!o.IsAlive) continue;
                float hitR = o.Dna.Size + extraRadius;
                float dx = o.X - x;
                float dy = o.Y - y;
                float d2 = dx * dx + dy * dy;
                if (d2 <= hitR * hitR && d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    best = o;
                }
            }
            return best;
        }

        public Organism FindOrganismById(int id)
        {
            for (int i = 0; i < _organisms.Count; i++)
            {
                if (_organisms[i].Id == id && _organisms[i].IsAlive)
                    return _organisms[i];
            }
            return null;
        }

        public void Step()
        {
            TickCount++;
            if (TickCount == CampfireUnlockTicks)
            {
                AchievementToastText = "★ 1년차 해금: [모닥불 · 토끼 경계울음]";
                AchievementToastTicks = 115;
            }
            else if (TickCount == StoneUnlockTicks)
            {
                AchievementToastText = "★ 2년차 해금: [석기 · 여우 무리사냥 · 곰 두꺼운털]";
                AchievementToastTicks = 115;
            }
            else if (TickCount == HouseUnlockTicks)
            {
                AchievementToastText = "★ 3년차 [정착기]: [집 건설 · 토끼 회피대시] 해금!";
                AchievementToastTicks = 130;
                if (IsPlayerMode)
                {
                    PlayerNotice = "🏠 3년 경과! [정착기] 도래 — 이제 [B] 키로 집을 지을 수 있습니다!";
                }
            }
            else if (TickCount == Year4EvoUnlockTicks)
            {
                AchievementToastText = "★ 4년차 야생 진화: [여우 수풀매복 · 곰 공성포효]";
                AchievementToastTicks = 130;
            }
            UpdateSeason();
            UpdateComposts();
            UpdateHunterShots();
            UpdateCampfires();
            UpdateHouses();
            UpdateHouseFarms();
            CheckEraChronicleMilestones();
            if (BossSwipeTicks > 0) BossSwipeTicks--;
            if (BearRoarTicks > 0) BearRoarTicks--;
            if (AchievementToastTicks > 0) AchievementToastTicks--;
            SpawnPeriodicFood();
            RebuildSpatialGrids();

            _pendingOffspring.Clear();

            float mutationRate = IsHighMutation
                ? Math.Min(0.85f, _config.MutationRate * 3f)
                : _config.MutationRate;

            for (int i = 0; i < _organisms.Count; i++)
            {
                var org = _organisms[i];
                if (!org.IsAlive) continue;

                org.AgeTicks++;
                if (!org.IsPlayer && (org.AgeTicks % 73) == 0)
                {
                    GrantOrganismExp(org, 10f);
                }
                if (org.AttackCooldown > 0) org.AttackCooldown--;
                if (org.GatherCooldown > 0) org.GatherCooldown--;
                if (org.EatingTicks > 0) org.EatingTicks--;
                if (org.AmbushCooldown > 0) org.AmbushCooldown--;
                if (org.SkillActiveTicks > 0) org.SkillActiveTicks--;
                if (org.ActiveSkillDisplayTicks > 0)
                {
                    org.ActiveSkillDisplayTicks--;
                    if (org.ActiveSkillDisplayTicks == 0) org.ActiveSkillName = null;
                }
                if (org.EscapeTicks > 0) org.EscapeTicks--;

                if (org.BleedTicks > 0)
                {
                    org.BleedTicks--;
                    org.Energy -= 1.0f;
                    if (org.Energy <= 0f)
                    {
                        if (org.RampageTicks > 0) org.Energy = 1f;
                        else { org.IsAlive = false; continue; }
                    }
                }

                if (org.PlagueTicks > 0)
                {
                    org.PlagueTicks--;
                    float plagueDmg = HasRelic(EcoRelicId.PurifyChalice) ? 0.15f : 0.30f;
                    org.Energy -= plagueDmg;
                    if (org.Energy <= 0f)
                    {
                        if (org.RampageTicks > 0) org.Energy = 1f;
                        else { org.IsAlive = false; continue; }
                    }
                }

                if (org.RampageTicks > 0)
                {
                    org.RampageTicks--;
                    if (org.RampageTicks == 0 && org.Energy <= 2f)
                    {
                        org.IsAlive = false;
                        continue;
                    }
                }

                if (org.StunTicks > 0)
                {
                    org.StunTicks--;
                    org.Vx *= 0.25f;
                    org.Vy *= 0.25f;
                    continue;
                }

                if (org.BirthingTicks > 0)
                {
                    org.BirthingTicks--;
                    org.Vx *= 0.20f;
                    org.Vy *= 0.20f;
                    continue;
                }

                if (org.IsPlayer)
                {
                    StepPlayer(org);
                    continue;
                }

                // 대륙 횡단 외래 무리(곰/인간): 기존 종족 AI(겨울잠·낚시·건축·에너지 소모)와 완전 분리된 전용 이동/공격 AI
                if (org.IsMigrant)
                {
                    StepMigrantOrganism(org);
                    continue;
                }

                switch (org.Species)
                {
                    case EcoSpecies.Prey:
                        StepPrey(org, mutationRate);
                        break;
                    case EcoSpecies.Predator:
                        StepPredator(org, mutationRate);
                        break;
                    case EcoSpecies.Bear:
                        StepBear(org, mutationRate);
                        break;
                    case EcoSpecies.Human:
                        StepHuman(org, mutationRate);
                        break;
                }

                // 유물 [균형의 저울]: 가장 개체수 비율이 적은 종족 이속 +10% · 대사 소모 -15% 상시 보호
                if (IsRoguelikeMode && org.IsAlive && HasRelic(EcoRelicId.BalanceScale) && org.Species == WeakestSpeciesCache)
                {
                    org.X = ClampWorldX(org.X + org.Vx * 0.10f);
                    org.Y = ClampWorldY(org.Y + org.Vy * 0.10f);
                    org.Energy = Math.Min(org.MaxEnergy, org.Energy + org.Dna.ComputeMetabolicCost(org.Species) * 0.15f);
                }
            }

            // 죽은 개체 제거 (사체-비료 생성 및 플레이어 1단계 환생 처리 포함)
            bool playerDied = false;
            int deadStage = PlayerStage;
            int deadAgeTicks = 0;

            for (int i = _organisms.Count - 1; i >= 0; i--)
            {
                if (!_organisms[i].IsAlive)
                {
                    var dead = _organisms[i];
                    if (dead.IsPlayer)
                    {
                        playerDied = true;
                        deadAgeTicks = dead.AgeTicks;
                    }
                    if (EnableCompost && _composts.Count < 120)
                    {
                        _composts.Add(new CompostSpot(dead.X, dead.Y, 45, dead.Species == EcoSpecies.Predator ? 3 : 2));
                    }
                    int last = _organisms.Count - 1;
                    _organisms[i] = _organisms[last];
                    _organisms.RemoveAt(last);
                }
            }

            if (playerDied && IsPlayerMode)
            {
                PlayerDeathCount++;
                PlayerNotice = $"사망! ({deadStage}단계 · {deadAgeTicks / 880}년) → 1단계 환생";
                ResetPlayerPerks();
                SpawnPlayerStage1();
            }

            // 5단계(인간 활) 도달 후 알파 곰 보스 주기적 출현
            if (IsPlayerMode && PlayerStage >= 5)
            {
                var boss = AlphaBossId >= 0 ? FindOrganismById(AlphaBossId) : null;
                if (boss == null)
                {
                    AlphaBossId = -1;
                    _alphaBossCooldown++;
                    if (_alphaBossCooldown >= 180)
                    {
                        _alphaBossCooldown = 0;
                        SpawnAlphaBearBoss();
                    }
                }
            }

            // 신규 자손 합류
            for (int i = 0; i < _pendingOffspring.Count && _organisms.Count < _config.MaxOrganismCount; i++)
            {
                _organisms.Add(_pendingOffspring[i]);
            }

            bool shouldSample = (TickCount % _config.StatsSampleIntervalTicks) == 0;
            RecountAndRecordSnapshot(shouldSample);
            HandleWildMigration();
            StepRoguelike();
            StepRiskEvents();
        }

        private void RebuildSpatialGrids()
        {
            _organismGrid.Clear();
            for (int i = 0; i < _organisms.Count; i++)
            {
                if (_organisms[i].IsAlive)
                {
                    _organismGrid.Insert(i, _organisms[i].X, _organisms[i].Y);
                }
            }

            _foodGrid.Clear();
            for (int i = 0; i < _foods.Count; i++)
            {
                _foodGrid.Insert(i, _foods[i].X, _foods[i].Y);
            }
        }

        private void RecountAndRecordSnapshot(bool forceRecord)
        {
            int prey = 0, pred = 0, bear = 0, human = 0;
            float preySpeedSum = 0f, predSpeedSum = 0f;
            float preyVisionSum = 0f, predVisionSum = 0f;

            int bestLegendId = -1;
            int bestLegendScore = -1;

            for (int i = 0; i < _organisms.Count; i++)
            {
                var o = _organisms[i];
                if (!o.IsAlive || o.IsMigrant) continue;

                // 명예의 전당 실시간 집계
                if (o.AgeTicks > HallOfFame.OldestAgeTicks)
                {
                    HallOfFame.OldestAgeTicks = o.AgeTicks;
                    HallOfFame.OldestId = o.Id;
                    HallOfFame.OldestSpecies = o.Species;
                }
                if (o.Kills > HallOfFame.MostKills)
                {
                    HallOfFame.MostKills = o.Kills;
                    HallOfFame.TopKillerId = o.Id;
                    HallOfFame.TopKillerSpecies = o.Species;
                }
                if (o.OffspringCount > HallOfFame.MostOffspring)
                {
                    HallOfFame.MostOffspring = o.OffspringCount;
                    HallOfFame.TopParentId = o.Id;
                    HallOfFame.TopParentSpecies = o.Species;
                }
                if (o.Dna.Speed > HallOfFame.FastestSpeed)
                {
                    HallOfFame.FastestSpeed = o.Dna.Speed;
                    HallOfFame.FastestId = o.Id;
                    HallOfFame.FastestSpecies = o.Species;
                }

                int legendScore = o.Kills * 220 + o.OffspringCount * 120 + o.AgeTicks / 8;
                if (legendScore > bestLegendScore)
                {
                    bestLegendScore = legendScore;
                    bestLegendId = o.Id;
                }

                switch (o.Species)
                {
                    case EcoSpecies.Prey:
                        prey++;
                        preySpeedSum += o.Dna.Speed;
                        preyVisionSum += o.Dna.Vision;
                        break;
                    case EcoSpecies.Predator:
                        pred++;
                        predSpeedSum += o.Dna.Speed;
                        predVisionSum += o.Dna.Vision;
                        break;
                    case EcoSpecies.Bear:
                        bear++;
                        break;
                    case EcoSpecies.Human:
                        human++;
                        break;
                }
            }

            PreyCount = prey;
            PredatorCount = pred;
            BearCount = bear;
            HumanCount = human;
            HallOfFame.LivingLegendId = bestLegendId;

            if (HallOfFame.MostKills >= 10) UnlockAchievement("kills10");
            if (MaxGeneration >= 50) UnlockAchievement("gen50");
            if (HallOfFame.OldestAgeTicks >= 1760) UnlockAchievement("age2y");
            if (_campfires.Count > 0) UnlockAchievement("fire");

            if (!forceRecord) return;

            if (_history.Count >= _config.MaxStatsHistory)
            {
                _history.RemoveAt(0);
            }

            _history.Add(new EcoStatsSnapshot
            {
                Tick = TickCount,
                PreyCount = prey,
                PredatorCount = pred,
                BearCount = bear,
                HumanCount = human,
                FoodCount = _foods.Count,
                AvgPreySpeed = prey > 0 ? preySpeedSum / prey : 0f,
                AvgPredatorSpeed = pred > 0 ? predSpeedSum / pred : 0f,
                AvgPreyVision = prey > 0 ? preyVisionSum / prey : 0f,
                AvgPredatorVision = pred > 0 ? predVisionSum / pred : 0f,
                MaxGeneration = MaxGeneration
            });
        }

        private float RandomRange(float min, float max) => min + (float)_rng.NextDouble() * (max - min);
        private float ClampWorldX(float x) => Clamp(x, 20f, _config.WorldWidth - 20f);
        private float ClampWorldY(float y) => Clamp(y, 20f, _config.WorldHeight - 20f);

        private Organism SpawnDefaultOrganism(EcoSpecies sp, float x, float y)
        {
            Genome dna;
            switch (sp)
            {
                case EcoSpecies.Prey: dna = Genome.CreateDefaultPrey(_rng); break;
                case EcoSpecies.Predator: dna = Genome.CreateDefaultPredator(_rng); break;
                case EcoSpecies.Bear: dna = Genome.CreateDefaultBear(_rng); break;
                default: dna = Genome.CreateDefaultHuman(_rng); break;
            }
            return SpawnOrganism(sp, x, y, dna, 1);
        }

        private static float Clamp(float val, float min, float max)
        {
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }
    }
}
