using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using GateHelper.EcoSim.Models;

namespace GateHelper.EcoSim.Services
{
    public sealed partial class EcoSimulationEngine
    {
        public sealed class EcoWorldSaveSummary
        {
            public bool Exists { get; set; }
            public int Year { get; set; }
            public int Month { get; set; }
            public int OrganismCount { get; set; }
            public int HouseCount { get; set; }
            public long FileSizeBytes { get; set; }
            public DateTime SavedAtLocal { get; set; }
        }

        private sealed class EcoWorldSaveDto
        {
            public int Version { get; set; } = 1;
            public DateTime SavedAtUtc { get; set; }
            public int TickCount { get; set; }
            public int MaxGeneration { get; set; }
            public int NextOrganismId { get; set; }
            public int NextCampfireGroupId { get; set; }
            public int NextHouseId { get; set; }
            public int AlphaBossId { get; set; }
            public bool IsAbundance { get; set; }
            public bool IsDrought { get; set; }
            public bool IsHighMutation { get; set; }
            public bool EnableShelters { get; set; }
            public bool EnableCompost { get; set; }
            public bool EnableSeasons { get; set; }
            public bool EnableWildMigration { get; set; }
            public bool EnableDisasters { get; set; }
            public EcoSeason CurrentSeason { get; set; }
            public bool FreezeWinterSeason { get; set; }

            public bool IsPlayerMode { get; set; }
            public int PlayerId { get; set; }
            public int PlayerStage { get; set; }
            public float PlayerExp { get; set; }
            public float PlayerNextExp { get; set; }
            public int PlayerDeathCount { get; set; }
            public int PlayerBestStage { get; set; }
            public float PlayerSpeedMult { get; set; }
            public float PlayerVitalityMult { get; set; }
            public float PlayerGainMult { get; set; }
            public float PlayerCooldownMult { get; set; }
            public float PlayerDamageMult { get; set; }
            public string PlayerPerkSummary { get; set; }

            public List<Organism> Organisms { get; set; }
            public List<FoodPellet> Foods { get; set; }
            public List<CampfireSite> Campfires { get; set; }
            public List<HouseSite> Houses { get; set; }
            public List<CompostSpot> Composts { get; set; }
            public List<TerrainObstacle> Terrains { get; set; }
            public List<EcoShelterZone> Shelters { get; set; }
            public EcoHallOfFame HallOfFame { get; set; }
            public List<EcoChronicleEntry> Chronicles { get; set; }
            public int RecordedEraMilestone { get; set; }
            public bool FirstHouseLogged { get; set; }
            public bool FirstFenceLogged { get; set; }
        }

        public static string GetDefaultWorldSavePath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "_meta", "sandbox", "ecosim", "world_save.json");
        }

        public static EcoWorldSaveSummary PeekWorldSave(string filePath = null)
        {
            string path = string.IsNullOrEmpty(filePath) ? GetDefaultWorldSavePath() : filePath;
            var summary = new EcoWorldSaveSummary { Exists = false };
            try
            {
                if (!File.Exists(path)) return summary;
                var fi = new FileInfo(path);
                string json = File.ReadAllText(path);
                var dto = JsonConvert.DeserializeObject<EcoWorldSaveDto>(json);
                if (dto == null) return summary;

                summary.Exists = true;
                summary.Year = (dto.TickCount / 880) + 1;
                summary.Month = ((dto.TickCount % 880) * 12 / 880) + 1;
                summary.OrganismCount = dto.Organisms?.Count ?? 0;
                summary.HouseCount = dto.Houses?.Count ?? 0;
                summary.FileSizeBytes = fi.Length;
                summary.SavedAtLocal = dto.SavedAtUtc.ToLocalTime();
            }
            catch { }
            return summary;
        }

        public long SaveWorld(string filePath = null)
        {
            string path = string.IsNullOrEmpty(filePath) ? GetDefaultWorldSavePath() : filePath;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var aliveOrganisms = new List<Organism>(_organisms.Count);
            for (int i = 0; i < _organisms.Count; i++)
            {
                if (_organisms[i].IsAlive) aliveOrganisms.Add(_organisms[i]);
            }

            var dto = new EcoWorldSaveDto
            {
                Version = 1,
                SavedAtUtc = DateTime.UtcNow,
                TickCount = TickCount,
                MaxGeneration = MaxGeneration,
                NextOrganismId = _nextOrganismId,
                NextCampfireGroupId = _nextCampfireGroupId,
                NextHouseId = _nextHouseId,
                AlphaBossId = AlphaBossId,
                IsAbundance = IsAbundance,
                IsDrought = IsDrought,
                IsHighMutation = IsHighMutation,
                EnableShelters = EnableShelters,
                EnableCompost = EnableCompost,
                EnableSeasons = EnableSeasons,
                EnableWildMigration = EnableWildMigration,
                EnableDisasters = EnableDisasters,
                CurrentSeason = CurrentSeason,
                FreezeWinterSeason = _freezeWinterSeason,
                IsPlayerMode = IsPlayerMode,
                PlayerId = PlayerId,
                PlayerStage = PlayerStage,
                PlayerExp = PlayerExp,
                PlayerNextExp = PlayerNextExp,
                PlayerDeathCount = PlayerDeathCount,
                PlayerBestStage = PlayerBestStage,
                PlayerSpeedMult = PlayerSpeedMult,
                PlayerVitalityMult = PlayerVitalityMult,
                PlayerGainMult = PlayerGainMult,
                PlayerCooldownMult = PlayerCooldownMult,
                PlayerDamageMult = PlayerDamageMult,
                PlayerPerkSummary = PlayerPerkSummary,
                Organisms = aliveOrganisms,
                Foods = new List<FoodPellet>(_foods),
                Campfires = new List<CampfireSite>(_campfires),
                Houses = new List<HouseSite>(_houses),
                Composts = new List<CompostSpot>(_composts),
                Terrains = new List<TerrainObstacle>(_terrains),
                Shelters = new List<EcoShelterZone>(_shelters),
                HallOfFame = HallOfFame,
                Chronicles = new List<EcoChronicleEntry>(_chronicles),
                RecordedEraMilestone = _recordedEraMilestone,
                FirstHouseLogged = _firstHouseLogged,
                FirstFenceLogged = _firstFenceLogged
            };

            // Compact JSON(Formatting.None) + 임시 파일 원자적 교체로 용량 최소화 및 손상 방지
            string json = JsonConvert.SerializeObject(dto, Formatting.None);
            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, json);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tempPath, path);

            long bytes = new FileInfo(path).Length;
            AchievementToastText = $"💾 월드 저장 완료! ({CurrentYear}년 {CurrentMonth}월 · {bytes / 1024.0:F1} KB)";
            AchievementToastTicks = 95;
            return bytes;
        }

        public bool LoadWorld(string filePath = null)
        {
            string path = string.IsNullOrEmpty(filePath) ? GetDefaultWorldSavePath() : filePath;
            if (!File.Exists(path)) return false;

            string json = File.ReadAllText(path);
            var dto = JsonConvert.DeserializeObject<EcoWorldSaveDto>(json);
            if (dto == null || dto.Organisms == null) return false;

            _organisms.Clear();
            _pendingOffspring.Clear();
            _foods.Clear();
            _campfires.Clear();
            _houses.Clear();
            _composts.Clear();
            _hunterShots.Clear();
            _history.Clear();
            _chronicles.Clear();
            _recordedEraMilestone = dto.RecordedEraMilestone;
            _firstHouseLogged = dto.FirstHouseLogged;
            _firstFenceLogged = dto.FirstFenceLogged;

            TickCount = Math.Max(0, dto.TickCount);
            MaxGeneration = Math.Max(1, dto.MaxGeneration);
            _nextOrganismId = Math.Max(1, dto.NextOrganismId);
            _nextCampfireGroupId = Math.Max(1, dto.NextCampfireGroupId);
            _nextHouseId = Math.Max(1, dto.NextHouseId);
            AlphaBossId = dto.AlphaBossId;
            IsAbundance = dto.IsAbundance;
            IsDrought = dto.IsDrought;
            IsHighMutation = dto.IsHighMutation;
            EnableShelters = dto.EnableShelters;
            EnableCompost = dto.EnableCompost;
            EnableSeasons = dto.EnableSeasons;
            EnableWildMigration = dto.EnableWildMigration;
            EnableDisasters = dto.EnableDisasters;
            CurrentSeason = dto.CurrentSeason;
            _freezeWinterSeason = dto.FreezeWinterSeason;

            IsPlayerMode = dto.IsPlayerMode;
            PlayerId = dto.PlayerId;
            PlayerStage = Math.Max(1, dto.PlayerStage);
            PlayerExp = Math.Max(0f, dto.PlayerExp);
            PlayerNextExp = Math.Max(100f, dto.PlayerNextExp);
            PlayerDeathCount = Math.Max(0, dto.PlayerDeathCount);
            PlayerBestStage = Math.Max(1, dto.PlayerBestStage);
            PlayerSpeedMult = dto.PlayerSpeedMult > 0f ? dto.PlayerSpeedMult : 1.0f;
            PlayerVitalityMult = dto.PlayerVitalityMult > 0f ? dto.PlayerVitalityMult : 1.0f;
            PlayerGainMult = dto.PlayerGainMult > 0f ? dto.PlayerGainMult : 1.0f;
            PlayerCooldownMult = dto.PlayerCooldownMult > 0f ? dto.PlayerCooldownMult : 1.0f;
            PlayerDamageMult = dto.PlayerDamageMult > 0f ? dto.PlayerDamageMult : 1.0f;
            PlayerPerkSummary = string.IsNullOrEmpty(dto.PlayerPerkSummary) ? "특성: 없음" : dto.PlayerPerkSummary;
            PendingPerkChoice = false;
            BossSwipeTicks = 0;
            BearRoarTicks = 0;

            for (int i = 0; i < dto.Organisms.Count; i++)
            {
                var o = dto.Organisms[i];
                if (o != null && o.IsAlive)
                {
                    if (o.Level < 1) o.Level = 1;
                    _organisms.Add(o);
                }
            }
            if (dto.Foods != null) _foods.AddRange(dto.Foods);
            if (dto.Campfires != null) _campfires.AddRange(dto.Campfires);
            if (dto.Houses != null) _houses.AddRange(dto.Houses);
            if (dto.Composts != null) _composts.AddRange(dto.Composts);
            if (dto.Terrains != null && dto.Terrains.Count > 0)
            {
                _terrains.Clear();
                _terrains.AddRange(dto.Terrains);
            }
            if (dto.Shelters != null && dto.Shelters.Count > 0)
            {
                _shelters.Clear();
                _shelters.AddRange(dto.Shelters);
            }
            if (dto.Chronicles != null) _chronicles.AddRange(dto.Chronicles);

            if (dto.HallOfFame != null)
            {
                HallOfFame.OldestId = dto.HallOfFame.OldestId;
                HallOfFame.OldestSpecies = dto.HallOfFame.OldestSpecies;
                HallOfFame.OldestAgeTicks = dto.HallOfFame.OldestAgeTicks;
                HallOfFame.TopKillerId = dto.HallOfFame.TopKillerId;
                HallOfFame.TopKillerSpecies = dto.HallOfFame.TopKillerSpecies;
                HallOfFame.MostKills = dto.HallOfFame.MostKills;
                HallOfFame.TopParentId = dto.HallOfFame.TopParentId;
                HallOfFame.TopParentSpecies = dto.HallOfFame.TopParentSpecies;
                HallOfFame.MostOffspring = dto.HallOfFame.MostOffspring;
                HallOfFame.FastestId = dto.HallOfFame.FastestId;
                HallOfFame.FastestSpecies = dto.HallOfFame.FastestSpecies;
                HallOfFame.FastestSpeed = dto.HallOfFame.FastestSpeed;
                HallOfFame.LivingLegendId = dto.HallOfFame.LivingLegendId;
            }

            RebuildSpatialGrids();
            RecountAndRecordSnapshot(true);
            AchievementToastText = $"📂 월드 불러오기 완료! ({CurrentYear}년 {CurrentMonth}월 · {CurrentEraLabel})";
            AchievementToastTicks = 95;
            return true;
        }
    }
}
