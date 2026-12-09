using System;
using System.Collections.Generic;
using GateHelper.EcoSim.Models;

namespace GateHelper.EcoSim.Services
{
    public sealed partial class EcoSimulationEngine
    {
        public Organism SpawnAlphaBearBoss()
        {
            var dna = new Genome(3.05f, 185f, 13.5f);
            var boss = SpawnOrganism(EcoSpecies.Bear, RandomRange(80f, _config.WorldWidth - 80f), RandomRange(80f, _config.WorldHeight - 80f), dna, Math.Max(1, MaxGeneration), 1800f);
            if (boss == null && _organisms.Count > 0)
            {
                for (int i = 0; i < _organisms.Count; i++)
                {
                    if (!_organisms[i].IsPlayer) { _organisms.RemoveAt(i); break; }
                }
                boss = SpawnOrganism(EcoSpecies.Bear, RandomRange(80f, _config.WorldWidth - 80f), RandomRange(80f, _config.WorldHeight - 80f), dna, Math.Max(1, MaxGeneration), 1800f);
            }
            if (boss != null)
            {
                boss.IsAlphaBoss = true;
                boss.AgeTicks = AdultAgeTicks;
                boss.MaxEnergy = 1800f;
                boss.Energy = 1800f;
                AlphaBossId = boss.Id;
                AddChronicle("보스", $"알파 곰 보스(#{boss.Id})가 대륙에 출현했습니다!", boss.X, boss.Y);
                if (IsPlayerMode) PlayerNotice = "경고! [알파 곰 보스]가 출현했습니다!";
            }
            return boss;
        }

        private void InitTerrain()
        {
            float w = _config.WorldWidth;
            float h = _config.WorldHeight;

            // 1. 연못 3개 (중앙 + 좌우, 약간의 유기적 위치 변주로 자연스러운 호수 배치)
            _terrains.Add(new TerrainObstacle(w * RandomRange(0.47f, 0.53f), h * RandomRange(0.46f, 0.54f), 78f, isWater: true));
            _terrains.Add(new TerrainObstacle(w * RandomRange(0.14f, 0.21f), h * RandomRange(0.36f, 0.56f), 66f, isWater: true));
            _terrains.Add(new TerrainObstacle(w * RandomRange(0.79f, 0.86f), h * RandomRange(0.44f, 0.64f), 66f, isWater: true));

            // 2. 바위 군락 5곳 (큰 바위 + 주변 작은 바위 2~3개, 총 15개 내외 자연스러운 암석 지대)
            float[,] rockAnchors =
            {
                { 0.28f, 0.22f }, { 0.68f, 0.24f }, { 0.34f, 0.76f }, { 0.72f, 0.78f }, { 0.50f, 0.16f }
            };
            for (int c = 0; c < rockAnchors.GetLength(0); c++)
            {
                float cx = w * (rockAnchors[c, 0] + RandomRange(-0.04f, 0.04f));
                float cy = h * (rockAnchors[c, 1] + RandomRange(-0.04f, 0.04f));
                int clusterCount = 3;
                for (int k = 0; k < clusterCount; k++)
                {
                    float r = k == 0 ? RandomRange(34f, 44f) : RandomRange(20f, 30f);
                    float rx = k == 0 ? cx : Clamp(cx + RandomRange(-115f, 115f), 110f, w - 110f);
                    float ry = k == 0 ? cy : Clamp(cy + RandomRange(-95f, 95f), 110f, h - 110f);
                    if (IsTerrainClear(rx, ry, r + 26f))
                    {
                        _terrains.Add(new TerrainObstacle(rx, ry, r, isWater: false));
                    }
                }
            }
        }

        private bool IsTerrainClear(float x, float y, float minGap)
        {
            for (int i = 0; i < _terrains.Count; i++)
            {
                var t = _terrains[i];
                float minD = t.Radius + minGap;
                float dx = t.X - x;
                float dy = t.Y - y;
                if (dx * dx + dy * dy < minD * minD) return false;
            }
            return true;
        }

        private void UpdateCampfires()
        {
            int decay = (EnableSeasons && CurrentSeason == EcoSeason.Spring) ? 4 : 1;
            for (int i = _campfires.Count - 1; i >= 0; i--)
            {
                var cf = _campfires[i];
                cf.RemainingTicks -= decay;
                if (cf.RemainingTicks <= 0 || cf.Hp <= 0f)
                {
                    RemoveCampfireSwapPop(i);
                }
                else
                {
                    _campfires[i] = cf;
                }
            }
        }

        private void UpdateHouses()
        {
            for (int i = _houses.Count - 1; i >= 0; i--)
            {
                var h = _houses[i];
                if (h.Owner1Id > 0 && FindOrganismById(h.Owner1Id) == null) h.Owner1Id = 0;
                if (h.Owner2Id > 0 && FindOrganismById(h.Owner2Id) == null) h.Owner2Id = 0;

                // 별도 수명 대신 내구도(HP)로 유지: 주인이 있으면 서서히 회복, 빈집이면 서서히 풍화 감소
                if (h.IsComplete)
                {
                    bool hasOwner = h.Owner1Id > 0 || h.Owner2Id > 0;
                    if (hasOwner)
                    {
                        if (h.Hp < h.MaxHp)
                        {
                            h.Hp = Math.Min(h.MaxHp, h.Hp + 0.10f);
                        }
                    }
                    else
                    {
                        h.Hp -= 0.14f;
                    }
                }

                if (h.Hp <= 0f)
                {
                    ClearHouseOwners(h.Id);
                    int last = _houses.Count - 1;
                    _houses[i] = _houses[last];
                    _houses.RemoveAt(last);
                }
                else
                {
                    _houses[i] = h;
                }
            }
        }

        private void ClearHouseOwners(int houseId)
        {
            for (int i = 0; i < _organisms.Count; i++)
            {
                if (_organisms[i].HouseId == houseId) _organisms[i].HouseId = 0;
            }
        }

        public int FindHouseIndexById(int houseId)
        {
            if (houseId <= 0) return -1;
            for (int i = 0; i < _houses.Count; i++)
            {
                if (_houses[i].Id == houseId) return i;
            }
            return -1;
        }

        public int FindHouseAt(float x, float y, float extraRadius = 10f)
        {
            for (int i = 0; i < _houses.Count; i++)
            {
                var h = _houses[i];
                float dx = h.X - x;
                float dy = h.Y - y;
                float r = 24f + extraRadius;
                if (dx * dx + dy * dy <= r * r) return h.Id;
            }
            return -1;
        }

        private int FindNearestHouse(float x, float y, float maxRadius)
        {
            int bestIdx = -1;
            float bestDistSq = maxRadius * maxRadius;
            for (int i = 0; i < _houses.Count; i++)
            {
                var h = _houses[i];
                float dx = h.X - x;
                float dy = h.Y - y;
                float d2 = dx * dx + dy * dy;
                if (d2 <= bestDistSq)
                {
                    bestDistSq = d2;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private int FindNearestUnfinishedHouse(float x, float y, float maxRadius)
        {
            int bestIdx = -1;
            float bestDistSq = maxRadius * maxRadius;
            for (int i = 0; i < _houses.Count; i++)
            {
                var h = _houses[i];
                if (h.IsComplete) continue;
                float dx = h.X - x;
                float dy = h.Y - y;
                float d2 = dx * dx + dy * dy;
                if (d2 <= bestDistSq)
                {
                    bestDistSq = d2;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private int FindNearestRockIndex(float x, float y)
        {
            int bestIdx = -1;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < _terrains.Count; i++)
            {
                var t = _terrains[i];
                if (t.IsWater) continue;
                float dx = t.X - x;
                float dy = t.Y - y;
                float d2 = dx * dx + dy * dy;
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private int FindNearestWaterIndex(float x, float y)
        {
            int bestIdx = -1;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < _terrains.Count; i++)
            {
                var t = _terrains[i];
                if (!t.IsWater) continue;
                float dx = t.X - x;
                float dy = t.Y - y;
                float d2 = dx * dx + dy * dy;
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private int FindCampfireByGroupId(int groupId)
        {
            if (groupId <= 0) return -1;
            for (int i = 0; i < _campfires.Count; i++)
            {
                if (_campfires[i].GroupId == groupId) return i;
            }
            return -1;
        }

        private int FindNearestCampfire(float x, float y, float maxRadius)
        {
            int bestIdx = -1;
            float bestDistSq = maxRadius * maxRadius;
            for (int i = 0; i < _campfires.Count; i++)
            {
                var cf = _campfires[i];
                float dx = cf.X - x;
                float dy = cf.Y - y;
                float d2 = dx * dx + dy * dy;
                if (d2 <= bestDistSq)
                {
                    bestDistSq = d2;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private void RemoveCampfireSwapPop(int index)
        {
            int last = _campfires.Count - 1;
            _campfires[index] = _campfires[last];
            _campfires.RemoveAt(last);
        }

        private void InitShelters()
        {
            float w = _config.WorldWidth;
            float h = _config.WorldHeight;

            // 자연스러운 숲 군락 6곳 (각 군락당 2~3개 수풀이 겹치듯 어우러져 총 15개 내외의 유기적 숲 형성)
            float[,] groveAnchors =
            {
                { 0.16f, 0.20f }, { 0.44f, 0.26f }, { 0.82f, 0.22f },
                { 0.18f, 0.78f }, { 0.54f, 0.78f }, { 0.84f, 0.78f }
            };
            for (int c = 0; c < groveAnchors.GetLength(0); c++)
            {
                float gx = w * (groveAnchors[c, 0] + RandomRange(-0.04f, 0.04f));
                float gy = h * (groveAnchors[c, 1] + RandomRange(-0.04f, 0.04f));
                int count = (c % 2 == 0) ? 3 : 2;
                for (int k = 0; k < count; k++)
                {
                    float r = k == 0 ? RandomRange(84f, 106f) : RandomRange(58f, 80f);
                    float sx = k == 0 ? gx : Clamp(gx + RandomRange(-145f, 145f), 110f, w - 110f);
                    float sy = k == 0 ? gy : Clamp(gy + RandomRange(-115f, 115f), 110f, h - 110f);
                    if (!IsOverlappingWater(sx, sy, r + 24f))
                    {
                        _shelters.Add(new EcoShelterZone(sx, sy, r));
                    }
                }
            }
        }

        private bool IsOverlappingWater(float x, float y, float radius)
        {
            for (int i = 0; i < _terrains.Count; i++)
            {
                var t = _terrains[i];
                if (!t.IsWater) continue;
                float minD = t.Radius + radius;
                float dx = t.X - x;
                float dy = t.Y - y;
                if (dx * dx + dy * dy < minD * minD) return true;
            }
            return false;
        }

        private bool IsInsideShelter(float x, float y)
        {
            for (int i = 0; i < _shelters.Count; i++)
            {
                var s = _shelters[i];
                float dx = x - s.X;
                float dy = y - s.Y;
                if (dx * dx + dy * dy <= s.Radius * s.Radius)
                    return true;
            }
            return false;
        }

        private int FindNearestShelterIndex(float x, float y, float maxRadius)
        {
            int bestIdx = -1;
            float bestDistSq = maxRadius * maxRadius;
            for (int i = 0; i < _shelters.Count; i++)
            {
                var s = _shelters[i];
                float dx = s.X - x;
                float dy = s.Y - y;
                float d2 = dx * dx + dy * dy;
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private void UpdateSeason()
        {
            if (_freezeWinterSeason || (ActiveEpoch == EcoEpochType.IceAge && ActiveEpochTicks > 0))
            {
                CurrentSeason = EcoSeason.Winter;
                return;
            }
            if (!EnableSeasons)
            {
                CurrentSeason = EcoSeason.Spring;
                return;
            }

            int phase = (TickCount / 220) % 4;
            CurrentSeason = (EcoSeason)phase;
        }

        private float GetSeasonFoodMultiplier()
        {
            if (!EnableSeasons) return 1.0f;
            switch (CurrentSeason)
            {
                case EcoSeason.Spring: return 1.25f;
                case EcoSeason.Summer: return 1.55f;
                case EcoSeason.Autumn: return 0.85f;
                case EcoSeason.Winter: return 0.35f;
                default: return 1.0f;
            }
        }

        private float GetSeasonMetabolicMultiplier()
        {
            if (!EnableSeasons) return 1.0f;
            switch (CurrentSeason)
            {
                case EcoSeason.Spring: return 0.95f;
                case EcoSeason.Summer: return 1.00f;
                case EcoSeason.Autumn: return 1.00f;
                case EcoSeason.Winter: return 1.15f;
                default: return 1.0f;
            }
        }

        private void UpdateComposts()
        {
            if (!EnableCompost)
            {
                if (_composts.Count > 0) _composts.Clear();
                return;
            }

            for (int i = _composts.Count - 1; i >= 0; i--)
            {
                var c = _composts[i];
                c.RemainingTicks--;
                if (c.RemainingTicks <= 0)
                {
                    DropFoodCluster(c.X, c.Y, c.FoodYield, 20f);
                    int last = _composts.Count - 1;
                    _composts[i] = _composts[last];
                    _composts.RemoveAt(last);
                }
                else
                {
                    _composts[i] = c;
                }
            }
        }

        private void HandleWildMigration()
        {
            if (!EnableWildMigration || IsRoguelikeMode)
            {
                _preyExtinctTicks = 0;
                _predatorExtinctTicks = 0;
                _bearExtinctTicks = 0;
                _humanExtinctTicks = 0;
                return;
            }

            if (PreyCount == 0)
            {
                _preyExtinctTicks++;
                if (_preyExtinctTicks >= 25)
                {
                    _preyExtinctTicks = 0;
                    for (int i = 0; i < 4; i++)
                    {
                        SpawnAtEdge(EcoSpecies.Prey);
                    }
                }
            }
            else
            {
                _preyExtinctTicks = 0;
            }

            if (PredatorCount == 0 && PreyCount >= 8)
            {
                _predatorExtinctTicks++;
                if (_predatorExtinctTicks >= 30)
                {
                    _predatorExtinctTicks = 0;
                    for (int i = 0; i < 2; i++)
                    {
                        SpawnAtEdge(EcoSpecies.Predator);
                    }
                }
            }
            else
            {
                _predatorExtinctTicks = 0;
            }

            if (BearCount == 0 && PreyCount >= 12)
            {
                _bearExtinctTicks++;
                if (_bearExtinctTicks >= 90)
                {
                    _bearExtinctTicks = 0;
                    SpawnAtEdge(EcoSpecies.Bear);
                }
            }
            else
            {
                _bearExtinctTicks = 0;
            }

            if (HumanCount == 0 && (PreyCount + PredatorCount) >= 12)
            {
                _humanExtinctTicks++;
                if (_humanExtinctTicks >= 95)
                {
                    _humanExtinctTicks = 0;
                    SpawnAtEdge(EcoSpecies.Human);
                }
            }
            else
            {
                _humanExtinctTicks = 0;
            }
        }

        private void SpawnAtEdge(EcoSpecies species)
        {
            bool horizontal = _rng.Next(2) == 0;
            float x = horizontal ? RandomRange(20f, _config.WorldWidth - 20f) : (_rng.Next(2) == 0 ? 16f : _config.WorldWidth - 16f);
            float y = horizontal ? (_rng.Next(2) == 0 ? 16f : _config.WorldHeight - 16f) : RandomRange(20f, _config.WorldHeight - 20f);
            Genome dna;
            switch (species)
            {
                case EcoSpecies.Predator: dna = Genome.CreateDefaultPredator(_rng); break;
                case EcoSpecies.Bear: dna = Genome.CreateDefaultBear(_rng); break;
                case EcoSpecies.Human: dna = Genome.CreateDefaultHuman(_rng); break;
                default: dna = Genome.CreateDefaultPrey(_rng); break;
            }
            SpawnOrganism(species, x, y, dna, Math.Max(1, MaxGeneration));
        }

        private void UpdateHunterShots()
        {
            for (int i = _hunterShots.Count - 1; i >= 0; i--)
            {
                var s = _hunterShots[i];
                s.RemainingTicks--;
                if (s.RemainingTicks <= 0)
                {
                    int last = _hunterShots.Count - 1;
                    _hunterShots[i] = _hunterShots[last];
                    _hunterShots.RemoveAt(last);
                }
                else
                {
                    _hunterShots[i] = s;
                }
            }
        }

        private static float ComputeMaxEnergy(EcoSpecies species, Genome dna)
        {
            switch (species)
            {
                case EcoSpecies.Predator: return 225f + dna.Size * 4f;
                case EcoSpecies.Bear: return 380f + dna.Size * 6f;
                case EcoSpecies.Human: return 255f + dna.Size * 4f;
                default: return 145f + dna.Size * 3f;
            }
        }

        private void SpawnPeriodicFood()
        {
            float mult = GetSeasonFoodMultiplier();
            if (IsAbundance) mult *= 2.4f;
            else if (IsDrought) mult *= 0.25f;
            if (ActiveEpoch == EcoEpochType.GreatFamine && ActiveEpochTicks > 0) mult *= 0.48f;

            _foodSpawnAccumulator += _config.BaseFoodSpawnPerTick * mult;
            while (_foodSpawnAccumulator >= 1f)
            {
                _foodSpawnAccumulator -= 1f;
                if (_foods.Count < _config.MaxFoodCount)
                {
                    SpawnRandomFood();
                }
            }
        }

        private bool IsInsideTerrain(float x, float y, float padding)
        {
            for (int i = 0; i < _terrains.Count; i++)
            {
                var t = _terrains[i];
                float r = (t.IsWater ? t.Radius * 0.85f : t.Radius) + padding;
                float dx = x - t.X;
                float dy = y - t.Y;
                if (dx * dx + dy * dy <= r * r)
                    return true;
            }
            return false;
        }

        private void SpawnRandomFood()
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                float fx, fy;
                if (attempt == 0 && EnableShelters && _shelters.Count > 0 && _rng.NextDouble() < 0.32)
                {
                    var sh = _shelters[_rng.Next(_shelters.Count)];
                    double ang = _rng.NextDouble() * Math.PI * 2.0;
                    float dist = (float)_rng.NextDouble() * sh.Radius * 1.15f;
                    fx = Clamp(sh.X + (float)Math.Cos(ang) * dist, 14f, _config.WorldWidth - 14f);
                    fy = Clamp(sh.Y + (float)Math.Sin(ang) * dist, 14f, _config.WorldHeight - 14f);
                }
                else if (attempt == 0 && _terrains.Count > 0 && _terrains[0].IsWater && _rng.NextDouble() < 0.25)
                {
                    var pond = _terrains[0];
                    double ang = _rng.NextDouble() * Math.PI * 2.0;
                    float dist = pond.Radius + 10f + (float)_rng.NextDouble() * 34f;
                    fx = Clamp(pond.X + (float)Math.Cos(ang) * dist, 14f, _config.WorldWidth - 14f);
                    fy = Clamp(pond.Y + (float)Math.Sin(ang) * dist, 14f, _config.WorldHeight - 14f);
                }
                else
                {
                    fx = RandomRange(14f, _config.WorldWidth - 14f);
                    fy = RandomRange(14f, _config.WorldHeight - 14f);
                }

                if (!IsInsideTerrain(fx, fy, 7f))
                {
                    _foods.Add(new FoodPellet(fx, fy, _config.FoodEnergyValue));
                    return;
                }
            }
        }

        private void RemoveFoodSwapPop(int index)
        {
            int last = _foods.Count - 1;
            _foods[index] = _foods[last];
            _foods.RemoveAt(last);
        }

    }
}
