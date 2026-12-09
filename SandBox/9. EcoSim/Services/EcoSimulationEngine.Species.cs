using System;
using System.Collections.Generic;
using GateHelper.EcoSim.Models;

namespace GateHelper.EcoSim.Services
{
    public sealed partial class EcoSimulationEngine
    {
        private void StepPrey(Organism prey, float mutationRate)
        {
            // 1. 시야 내 가장 가까운 포식자 탐색 (도주 우선)
            float visionSq = prey.Dna.Vision * prey.Dna.Vision;
            _organismGrid.QueryRadius(prey.X, prey.Y, prey.Dna.Vision, _queryBuffer);

            Organism nearestPredator = null;
            float nearestPredDistSq = visionSq;

            for (int i = 0; i < _queryBuffer.Count; i++)
            {
                var other = _organisms[_queryBuffer[i]];
                if (!other.IsAlive || other.Species == EcoSpecies.Prey || other.IsAmbushing) continue;
                float dx = other.X - prey.X;
                float dy = other.Y - prey.Y;
                float d2 = dx * dx + dy * dy;
                if (d2 < nearestPredDistSq)
                {
                    nearestPredDistSq = d2;
                    nearestPredator = other;
                }
            }

            bool isWinter = EnableSeasons && CurrentSeason == EcoSeason.Winter;
            bool isAdultPrey = prey.AgeTicks >= AdultAgeTicks;
            bool hasBurrowInstinct = (prey.Id % 20) < 7; // 성체 중 약 35% 개체만 굴파기 동면 본능
            if (isWinter && isAdultPrey && IsYear5EvoUnlocked && hasBurrowInstinct &&
                (nearestPredator == null || nearestPredDistSq > 28f * 28f) &&
                (prey.IsBurrowing || prey.Energy < prey.MaxEnergy * 0.35f))
            {
                // 5년차 진화: 굴파기 (겨울철 체력 35% 이하 위급 개체 일부만 굴 대피, 대사 소모 극소화)
                prey.IsBurrowing = true;
                prey.EatingTicks = 0;
                prey.Vx *= 0.2f;
                prey.Vy *= 0.2f;
                prey.ActiveSkillName = "굴파기(동면)";
                prey.ActiveSkillDisplayTicks = 10;
                prey.Energy -= prey.Dna.ComputeMetabolicCost(EcoSpecies.Prey) * 0.15f;
                if (prey.Energy <= 0f) prey.IsAlive = false;
                return;
            }
            prey.IsBurrowing = false;

            if (nearestPredator != null)
            {
                prey.EatingTicks = 0;

                // 1년차 진화: 경계 울음 (성체 랜덤 발동 -> 반경 60f 동족 동시 도주)
                if (isAdultPrey && IsYear1EvoUnlocked && prey.AttackCooldown == 0 && _rng.NextDouble() < 0.20)
                {
                    prey.AttackCooldown = 110;
                    prey.ActiveSkillName = "경계 울음!";
                    prey.ActiveSkillDisplayTicks = 50;
                    _organismGrid.QueryRadius(prey.X, prey.Y, 60f, _queryBuffer);
                    for (int i = 0; i < _queryBuffer.Count; i++)
                    {
                        var ally = _organisms[_queryBuffer[i]];
                        if (!ally.IsAlive || ally.Species != EcoSpecies.Prey || ally.Id == prey.Id) continue;
                        ally.EatingTicks = 0;
                        if (ally.EscapeTicks < 24) ally.EscapeTicks = 24;
                        if (ally.ActiveSkillDisplayTicks == 0)
                        {
                            ally.ActiveSkillName = "경보 수신(도주)";
                            ally.ActiveSkillDisplayTicks = 30;
                        }
                        SteerAway(ally, nearestPredator.X, nearestPredator.Y, 1.12f);
                    }
                }

                // 10년차 진화: 위장 도약 (체력 45% 이하 위급 시 수풀 방향으로 1.85x 순간 도약)
                bool camoLeapTriggered = false;
                if (isAdultPrey && IsSpeciesEvoUnlocked(EcoSpecies.Prey, Year10EvoUnlockTicks) && prey.SkillActiveTicks == 0 && prey.AttackCooldown == 0 &&
                    prey.Energy <= prey.MaxEnergy * 0.45f && nearestPredDistSq <= 54f * 54f)
                {
                    int bushIdx = EnableShelters ? FindNearestShelterIndex(prey.X, prey.Y, 180f) : -1;
                    prey.SkillActiveTicks = 15;
                    prey.AttackCooldown = 120;
                    prey.ActiveSkillName = "위장 도약!";
                    prey.ActiveSkillDisplayTicks = 45;
                    if (bushIdx >= 0)
                    {
                        var sh = _shelters[bushIdx];
                        SteerToward(prey, sh.X, sh.Y, 1.85f);
                        camoLeapTriggered = true;
                    }
                }

                // 3년차 진화: 회피 대시 (성체 랜덤 발동 -> 위기 시 순간 가속)
                if (!camoLeapTriggered && isAdultPrey && IsSpeciesEvoUnlocked(EcoSpecies.Prey, 2640) && prey.SkillActiveTicks == 0 && prey.AttackCooldown == 0 &&
                    nearestPredDistSq <= 42f * 42f && _rng.NextDouble() < 0.45)
                {
                    prey.SkillActiveTicks = 12;
                    prey.AttackCooldown = 110;
                    prey.ActiveSkillName = "회피 대시!";
                    prey.ActiveSkillDisplayTicks = 45;
                }

                if (!camoLeapTriggered)
                {
                    float fleeMult = prey.SkillActiveTicks > 0 ? 1.65f : 1.12f;
                    SteerAway(prey, nearestPredator.X, nearestPredator.Y, fleeMult);
                }
                // 위협을 피해 도망칠 때 잠시 탐색 모드로 전환해 같은 자리로 되돌아오는 핑퐁 방지
                if (prey.EscapeTicks < 18) prey.EscapeTicks = 18;
            }
            else if (prey.EatingTicks > 0)
            {
                // 섭취 중 잠시 멈춤 (위협이 오면 즉시 중단됨)
                prey.Vx *= 0.25f;
                prey.Vy *= 0.25f;
            }
            else if (prey.EscapeTicks > 0)
            {
                Wander(prey);
            }
            else
            {
                // 45틱마다 제자리 맴돌기(핑퐁) 감지 -> 강제 탐색 이탈
                if ((prey.AgeTicks % 45) == 0)
                {
                    float dxA = prey.X - prey.AnchorX;
                    float dyA = prey.Y - prey.AnchorY;
                    if (dxA * dxA + dyA * dyA < 26f * 26f)
                    {
                        prey.EscapeTicks = 35;
                    }
                    prey.AnchorX = prey.X;
                    prey.AnchorY = prey.Y;
                }

                // 2. 시야 내 가장 가까운 '안전한' 먹이 탐색 (모닥불/위협 근처 먹이 제외)
                _foodGrid.QueryRadius(prey.X, prey.Y, prey.Dna.Vision, _queryBuffer);
                int nearestFoodIdx = -1;
                float nearestFoodDistSq = visionSq;

                for (int i = 0; i < _queryBuffer.Count; i++)
                {
                    int fIdx = _queryBuffer[i];
                    if (fIdx >= _foods.Count) continue;
                    var f = _foods[fIdx];
                    if (f.EnergyValue <= 0f) continue;
                    if (FindNearestCampfire(f.X, f.Y, 64f) >= 0) continue;

                    float dx = f.X - prey.X;
                    float dy = f.Y - prey.Y;
                    float d2 = dx * dx + dy * dy;
                    if (d2 < nearestFoodDistSq)
                    {
                        nearestFoodDistSq = d2;
                        nearestFoodIdx = fIdx;
                    }
                }

                if (nearestFoodIdx >= 0)
                {
                    var targetFood = _foods[nearestFoodIdx];
                    SteerToward(prey, targetFood.X, targetFood.Y, 1.0f);

                    float eatRadius = prey.Dna.Size + 5f;
                    if (nearestFoodDistSq <= eatRadius * eatRadius)
                    {
                        var preyMod = GetSpeciesMod(EcoSpecies.Prey);
                        bool hasSurvival = isAdultPrey && IsSpeciesEvoUnlocked(EcoSpecies.Prey, Year12EvoUnlockTicks);
                        float foodGain = (hasSurvival ? targetFood.EnergyValue * 1.25f : targetFood.EnergyValue) * preyMod.FoodGainMult;
                        prey.Energy = Math.Min(prey.MaxEnergy, prey.Energy + foodGain);
                        prey.EatingTicks = 10;
                        if (hasSurvival && prey.ActiveSkillDisplayTicks == 0)
                        {
                            prey.ActiveSkillName = "생존 본능(+25%)";
                            prey.ActiveSkillDisplayTicks = 25;
                        }
                        GrantOrganismExp(prey, 8f);
                        RemoveFoodSwapPop(nearestFoodIdx);
                    }
                }
                else
                {
                    Wander(prey);
                }
            }

            MoveAndBounce(prey);
            var pMod = GetSpeciesMod(EcoSpecies.Prey);
            float seasonCostMult = GetSeasonMetabolicMultiplier() * (CurrentSeason == EcoSeason.Winter ? pMod.WinterCostMult : 1f);
            prey.Energy -= prey.Dna.ComputeMetabolicCost(EcoSpecies.Prey) * seasonCostMult;

            if (prey.Energy <= 0f)
            {
                prey.IsAlive = false;
                return;
            }

            // 8년차 진화: 다산 본능 (봄/여름 번식 임계치 15% 완화)
            bool swiftBreed = isAdultPrey && IsSpeciesEvoUnlocked(EcoSpecies.Prey, Year8EvoUnlockTicks) &&
                              (CurrentSeason == EcoSeason.Spring || CurrentSeason == EcoSeason.Summer);
            float preyReproThreshold = (swiftBreed ? _config.PreyReproduceThreshold * 0.85f : _config.PreyReproduceThreshold) * pMod.ReproThresholdMult;
            if (prey.Energy >= preyReproThreshold &&
                PreyCount < (int)(_config.MaxOrganismCount * 0.55f) &&
                (_organisms.Count + _pendingOffspring.Count) < _config.MaxOrganismCount)
            {
                if (swiftBreed)
                {
                    prey.ActiveSkillName = "다산 본능!";
                    prey.ActiveSkillDisplayTicks = 40;
                }
                Reproduce(prey, mutationRate);
            }
        }

        private void StepPredator(Organism pred, float mutationRate)
        {
            float visionSq = pred.Dna.Vision * pred.Dna.Vision;
            _organismGrid.QueryRadius(pred.X, pred.Y, pred.Dna.Vision, _queryBuffer);

            Organism nearestThreat = null;
            float nearestThreatDistSq = visionSq;
            Organism nearestPrey = null;
            float nearestPreyDistSq = visionSq;
            bool hasPackMate = false;
            bool hasAlphaPackLeader = false;
            bool isAdultPred = pred.AgeTicks >= AdultAgeTicks;
            bool isWinter = EnableSeasons && CurrentSeason == EcoSeason.Winter;

            for (int i = 0; i < _queryBuffer.Count; i++)
            {
                var other = _organisms[_queryBuffer[i]];
                if (!other.IsAlive || other.Id == pred.Id) continue;

                float dx = other.X - pred.X;
                float dy = other.Y - pred.Y;
                float d2 = dx * dx + dy * dy;

                if (other.Species == EcoSpecies.Predator)
                {
                    if (isAdultPred && IsYear2EvoUnlocked && d2 <= 115f * 115f) hasPackMate = true;
                    if (IsYear10EvoUnlocked && other.Kills >= 6 && d2 <= 120f * 120f) hasAlphaPackLeader = true;
                    continue;
                }

                if (other.Species == EcoSpecies.Bear || other.Species == EcoSpecies.Human)
                {
                    if (!other.IsHibernating && d2 < nearestThreatDistSq)
                    {
                        nearestThreatDistSq = d2;
                        nearestThreat = other;
                    }
                    continue;
                }

                if (other.Species != EcoSpecies.Prey) continue;

                float effectiveVisionSq = nearestPreyDistSq;
                if (EnableShelters && IsInsideShelter(other.X, other.Y))
                {
                    float stealthR = pred.Dna.Vision * 0.42f;
                    float stealthSq = stealthR * stealthR;
                    if (stealthSq < effectiveVisionSq) effectiveVisionSq = stealthSq;
                }

                if (d2 < effectiveVisionSq)
                {
                    nearestPreyDistSq = d2;
                    nearestPrey = other;
                }
            }

            bool isPackAlpha = isAdultPred && IsYear10EvoUnlocked && (pred.Kills >= 6 || hasAlphaPackLeader);
            bool winterStalker = isAdultPred && IsYear8EvoUnlocked && isWinter;
            bool isHungry = pred.Energy < pred.MaxEnergy * 0.85f;
            bool canAmbush = isAdultPred && IsYear4EvoUnlocked && pred.AmbushCooldown == 0 &&
                             pred.SkillActiveTicks == 0 && pred.Energy >= pred.MaxEnergy * 0.35f;
            bool inBush = EnableShelters && IsInsideShelter(pred.X, pred.Y);
            if (nearestThreat != null)
            {
                pred.EatingTicks = 0;
                if (pred.IsAmbushing)
                {
                    pred.IsAmbushing = false;
                    pred.AmbushTicks = 0;
                    pred.AmbushCooldown = 120;
                }
                SteerAway(pred, nearestThreat.X, nearestThreat.Y, 1.28f);
            }
            else if (pred.EatingTicks > 0)
            {
                pred.IsAmbushing = false;
                pred.AmbushTicks = 0;
                pred.Vx *= 0.25f;
                pred.Vy *= 0.25f;
            }
            else if (canAmbush && inBush && isHungry &&
                     pred.AmbushTicks < 65 &&
                     (nearestPrey == null || nearestPreyDistSq > 95f * 95f))
            {
                // 4년차 진화: 수풀 매복 (최대 65틱 제한 — 장시간 캠핑·아사 방지)
                pred.IsAmbushing = true;
                pred.AmbushTicks++;
                pred.ActiveSkillName = "수풀 매복(은신)";
                pred.ActiveSkillDisplayTicks = 10;
                pred.Vx *= 0.25f;
                pred.Vy *= 0.25f;
            }
            else if (pred.IsAmbushing && (pred.AmbushTicks >= 65 || pred.Energy < pred.MaxEnergy * 0.42f))
            {
                // 은신 시간 초과 또는 굶주림 임계 -> 은신 해제 후 이탈(쿨타임 150틱)
                pred.IsAmbushing = false;
                pred.AmbushTicks = 0;
                pred.AmbushCooldown = 150;
                pred.EscapeTicks = 35;
                Wander(pred);
            }
            else if (nearestPrey != null && isHungry &&
                     (!canAmbush || nearestPreyDistSq <= 125f * 125f || pred.Energy < pred.MaxEnergy * 0.55f || FindNearestShelterIndex(pred.X, pred.Y, 140f) < 0))
            {
                if (pred.IsAmbushing)
                {
                    // 매복 해제 -> 순간 돌진!
                    pred.IsAmbushing = false;
                    pred.AmbushTicks = 0;
                    pred.AmbushCooldown = 140;
                    pred.SkillActiveTicks = 14;
                    pred.ActiveSkillName = "매복 돌진!";
                    pred.ActiveSkillDisplayTicks = 45;
                }
                else if (pred.SkillActiveTicks == 0 && pred.AttackCooldown == 0 && nearestPreyDistSq <= 48f * 48f)
                {
                    // 근접 마무리 덮치기 (개활지 추격 성공률 보강)
                    pred.SkillActiveTicks = 10;
                    pred.AttackCooldown = 75;
                    pred.ActiveSkillName = "마무리 덮치기!";
                    pred.ActiveSkillDisplayTicks = 35;
                }
                else if (isPackAlpha && pred.SkillActiveTicks == 0)
                {
                    pred.ActiveSkillName = "우두머리 지휘!";
                    pred.ActiveSkillDisplayTicks = 24;
                }
                else if (hasPackMate && pred.SkillActiveTicks == 0)
                {
                    pred.ActiveSkillName = "무리 사냥(협공)";
                    pred.ActiveSkillDisplayTicks = 24;
                }
                float baseChase = isPackAlpha ? 1.38f : (hasPackMate ? 1.32f : 1.18f);
                if (winterStalker) baseChase *= 1.12f;
                float chaseMult = pred.SkillActiveTicks > 0 ? 1.58f : baseChase;
                SteerToward(pred, nearestPrey.X, nearestPrey.Y, chaseMult);
                float catchR = pred.Dna.Size + nearestPrey.Dna.Size * 0.7f + 2.0f + (hasPackMate ? 2.5f : 0f);
                if (nearestPreyDistSq <= catchR * catchR && pred.EatingTicks == 0)
                {
                    var predMod = GetSpeciesMod(EcoSpecies.Predator);
                    // HP 기반 통일 전투: 공격력·레벨·16년차 정점포식자 배율 반영
                    float apexMult = (isAdultPred && IsSpeciesEvoUnlocked(EcoSpecies.Predator, Year16EvoUnlockTicks)) ? 1.25f : 1.0f;
                    float dmg = 102f * pred.LevelDamageMult * predMod.DamageMult * apexMult;

                    nearestPrey.Energy -= dmg;
                    if (nearestPrey.Energy <= 0f)
                    {
                        nearestPrey.IsAlive = false;
                        pred.Kills++;
                        pred.EatingTicks = 16;
                        pred.Energy = Math.Min(pred.MaxEnergy, pred.Energy + (_config.PreyEnergyValue + nearestPrey.Dna.Size * 2f) * predMod.FoodGainMult);
                        GrantOrganismExp(pred, 22f);
                        TryTransmitPlague(nearestPrey, pred);
                    }
                    else
                    {
                        // 고체력/고레벨 토끼가 1방을 버틴 경우 짧은 물기 간격 부여
                        pred.EatingTicks = 8;
                    }
                }
            }
            else if (canAmbush && EnableShelters && !inBush && isHungry && pred.EscapeTicks == 0)
            {
                int bushIdx = FindNearestShelterIndex(pred.X, pred.Y, 160f);
                if (bushIdx >= 0)
                {
                    var sh = _shelters[bushIdx];
                    pred.IsAmbushing = false;
                    SteerToward(pred, sh.X, sh.Y, 0.95f);
                }
                else
                {
                    pred.IsAmbushing = false;
                    Wander(pred);
                }
            }
            else
            {
                pred.IsAmbushing = false;
                pred.AmbushTicks = 0;
                Wander(pred);
            }

            ApplySameSpeciesSeparation(pred, 22f);
            MoveAndBounce(pred);
            float restMult = pred.IsAmbushing ? 0.35f : ((pred.EatingTicks > 0 || (!isHungry && nearestThreat == null)) ? 0.60f : 0.92f);
            float winterMult = winterStalker ? 0.72f : 1.0f;
            if (winterStalker && pred.ActiveSkillDisplayTicks == 0)
            {
                pred.ActiveSkillName = "설원 적응";
                pred.ActiveSkillDisplayTicks = 15;
            }
            var prMod = GetSpeciesMod(EcoSpecies.Predator);
            float seasonCostMult = GetSeasonMetabolicMultiplier() * restMult * winterMult * (CurrentSeason == EcoSeason.Winter ? prMod.WinterCostMult : 1f);
            pred.Energy -= pred.Dna.ComputeMetabolicCost(EcoSpecies.Predator) * seasonCostMult;

            if (pred.Energy <= 0f)
            {
                pred.IsAlive = false;
                return;
            }

            if (pred.Energy >= _config.PredatorReproduceThreshold * prMod.ReproThresholdMult &&
                PredatorCount < (int)(_config.MaxOrganismCount * 0.25f) &&
                (_organisms.Count + _pendingOffspring.Count) < _config.MaxOrganismCount)
            {
                Reproduce(pred, mutationRate);
            }
        }

        private void ApplyPredatorDeathBleed(Organism deadPred, Organism meleeKiller)
        {
            if (deadPred == null || meleeKiller == null || !meleeKiller.IsAlive) return;
            if (deadPred.Species != EcoSpecies.Predator) return;
            if (!IsSpeciesEvoUnlocked(EcoSpecies.Predator, Year6EvoUnlockTicks) || deadPred.AgeTicks < AdultAgeTicks) return;

            bool isPackAlpha = IsSpeciesEvoUnlocked(EcoSpecies.Predator, Year10EvoUnlockTicks) && deadPred.Kills >= 6;
            int duration = isPackAlpha ? 75 : 60;
            bool hasNeuro = IsSpeciesEvoUnlocked(EcoSpecies.Predator, Year13EvoUnlockTicks);
            if (hasNeuro) duration = (int)(duration * 1.5f);
            float instantDmg = (isPackAlpha ? 24f : 18f) * GetSpeciesMod(EcoSpecies.Predator).DamageMult;
            if (meleeKiller.BleedTicks < duration) meleeKiller.BleedTicks = duration;
            meleeKiller.Energy -= instantDmg;
            meleeKiller.ActiveSkillName = hasNeuro ? "신경독 출혈!" : "출혈 피격!";
            meleeKiller.ActiveSkillDisplayTicks = 45;
            if (meleeKiller.Energy <= 0f)
            {
                meleeKiller.IsAlive = false;
                deadPred.Kills++;
            }
        }

        private void Reproduce(Organism parent, float mutationRate)
        {
            parent.Energy *= 0.48f;
            parent.OffspringCount++;
            parent.BirthingTicks = parent.Species == EcoSpecies.Prey ? 22
                : (parent.Species == EcoSpecies.Predator ? 28
                : (parent.Species == EcoSpecies.Bear ? 36 : 34));
            parent.Vx *= 0.2f;
            parent.Vy *= 0.2f;
            if (parent.ActiveSkillDisplayTicks == 0)
            {
                parent.ActiveSkillName = "출산 중...";
                parent.ActiveSkillDisplayTicks = parent.BirthingTicks;
            }
            GrantOrganismExp(parent, parent.Species == EcoSpecies.Prey ? 14f : 18f);

            var childDna = parent.Dna.Mutate(_rng, mutationRate, _config.MutationScale);
            int childGen = parent.Generation + 1;
            if (childGen > MaxGeneration)
                MaxGeneration = childGen;

            double angle = _rng.NextDouble() * Math.PI * 2.0;
            float titanMult = (parent.Species == EcoSpecies.Bear && IsSpeciesEvoUnlocked(EcoSpecies.Bear, Year17EvoUnlockTicks)) ? 1.25f : 1.0f;
            float maxEnergy = ComputeMaxEnergy(parent.Species, childDna) * GetSpeciesMod(parent.Species).MaxHpMult * titanMult;
            float spawnDist = parent.Species == EcoSpecies.Prey ? 10f : parent.Dna.Size * 2.4f;

            var child = new Organism
            {
                Id = _nextOrganismId++,
                Species = parent.Species,
                Generation = childGen,
                Dna = childDna,
                X = Clamp(parent.X + (float)Math.Cos(angle) * spawnDist, 10f, _config.WorldWidth - 10f),
                Y = Clamp(parent.Y + (float)Math.Sin(angle) * spawnDist, 10f, _config.WorldHeight - 10f),
                Vx = (float)Math.Cos(angle) * childDna.Speed,
                Vy = (float)Math.Sin(angle) * childDna.Speed,
                Energy = Math.Min(maxEnergy, parent.Energy),
                MaxEnergy = maxEnergy,
                IsAlive = true
            };

            _pendingOffspring.Add(child);
            switch (parent.Species)
            {
                case EcoSpecies.Prey: PreyCount++; break;
                case EcoSpecies.Predator: PredatorCount++; break;
                case EcoSpecies.Bear: BearCount++; break;
                case EcoSpecies.Human: HumanCount++; break;
            }
        }

        private void ApplySameSpeciesSeparation(Organism org, float minSpacing)
        {
            _organismGrid.QueryRadius(org.X, org.Y, minSpacing, _queryBuffer);
            float minDistSq = minSpacing * minSpacing;
            float pushX = 0f;
            float pushY = 0f;
            int neighbors = 0;

            for (int i = 0; i < _queryBuffer.Count; i++)
            {
                int idx = _queryBuffer[i];
                if (idx < 0 || idx >= _organisms.Count) continue;
                var other = _organisms[idx];
                if (!other.IsAlive || other.Id == org.Id || other.Species != org.Species) continue;

                float dx = org.X - other.X;
                float dy = org.Y - other.Y;
                float d2 = dx * dx + dy * dy;
                if (d2 > 0.0001f && d2 < minDistSq)
                {
                    float dist = (float)Math.Sqrt(d2);
                    float weight = (minSpacing - dist) / minSpacing;
                    pushX += (dx / dist) * weight;
                    pushY += (dy / dist) * weight;
                    neighbors++;
                }
                else if (d2 <= 0.0001f)
                {
                    // 완전히 겹친 경우 임의 방향으로 분리
                    pushX += (org.Id % 2 == 0 ? 1f : -1f) * 0.5f;
                    pushY += (org.Id % 3 == 0 ? 1f : -1f) * 0.5f;
                    neighbors++;
                }
            }

            if (neighbors > 0)
            {
                org.Vx += pushX * 0.9f;
                org.Vy += pushY * 0.9f;
                float speed = (float)Math.Sqrt(org.Vx * org.Vx + org.Vy * org.Vy);
                float maxAllowed = org.Dna.Speed * (org.SkillActiveTicks > 0 ? 1.85f : 1.15f);
                if (speed > maxAllowed && speed > 0.001f)
                {
                    org.Vx = (org.Vx / speed) * maxAllowed;
                    org.Vy = (org.Vy / speed) * maxAllowed;
                }
            }
        }

        private float GetEffectiveSpeedMult(Organism org)
        {
            float m = org.LevelSpeedMult * GetSpeciesMod(org.Species).SpeedMult;
            // 16년차 토끼 진화: 질풍 본능 (이동속도 +15%)
            if (org.Species == EcoSpecies.Prey && org.AgeTicks >= AdultAgeTicks &&
                IsSpeciesEvoUnlocked(EcoSpecies.Prey, Year16EvoUnlockTicks))
            {
                m *= 1.15f;
            }
            return m;
        }

        private void SteerToward(Organism org, float tx, float ty, float speedMultiplier)
        {
            float dx = tx - org.X;
            float dy = ty - org.Y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.001f) return;

            float eff = GetEffectiveSpeedMult(org) * speedMultiplier;
            float desiredVx = (dx / len) * org.Dna.Speed * eff;
            float desiredVy = (dy / len) * org.Dna.Speed * eff;
            org.Vx = org.Vx * 0.72f + desiredVx * 0.28f;
            org.Vy = org.Vy * 0.72f + desiredVy * 0.28f;
        }

        private void SteerAway(Organism org, float tx, float ty, float speedMultiplier)
        {
            float dx = org.X - tx;
            float dy = org.Y - ty;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.001f) return;

            float eff = GetEffectiveSpeedMult(org) * speedMultiplier;
            float desiredVx = (dx / len) * org.Dna.Speed * eff;
            float desiredVy = (dy / len) * org.Dna.Speed * eff;
            org.Vx = org.Vx * 0.65f + desiredVx * 0.35f;
            org.Vy = org.Vy * 0.65f + desiredVy * 0.35f;
        }

        private void Wander(Organism org)
        {
            double angle = Math.Atan2(org.Vy, org.Vx) + (_rng.NextDouble() - 0.5) * 0.45;
            float eff = GetSpeciesMod(org.Species).SpeedMult;
            org.Vx = (float)Math.Cos(angle) * org.Dna.Speed * eff;
            org.Vy = (float)Math.Sin(angle) * org.Dna.Speed * eff;
        }

        private void MoveAndBounce(Organism org)
        {
            org.X += org.Vx;
            org.Y += org.Vy;

            float margin = org.Dna.Size;
            if (org.X < margin)
            {
                org.X = margin;
                org.Vx = Math.Abs(org.Vx);
            }
            else if (org.X > _config.WorldWidth - margin)
            {
                org.X = _config.WorldWidth - margin;
                org.Vx = -Math.Abs(org.Vx);
            }

            if (org.Y < margin)
            {
                org.Y = margin;
                org.Vy = Math.Abs(org.Vy);
            }
            else if (org.Y > _config.WorldHeight - margin)
            {
                org.Y = _config.WorldHeight - margin;
                org.Vy = -Math.Abs(org.Vy);
            }

            // 바위/연못 지형 충돌 및 우회
            for (int i = 0; i < _terrains.Count; i++)
            {
                var t = _terrains[i];
                float dx = org.X - t.X;
                float dy = org.Y - t.Y;
                float minD = t.Radius + org.Dna.Size;
                float d2 = dx * dx + dy * dy;
                if (d2 < minD * minD)
                {
                    float d = (float)Math.Sqrt(d2);
                    if (d < 0.001f) { dx = 1f; dy = 0f; d = 1f; }
                    float nx = dx / d;
                    float ny = dy / d;

                    // 바위는 고체 장애물, 연못 깊은 중심은 반발 + 접선 우회 슬라이드
                    float pushR = t.IsWater ? (t.Radius * 0.72f + org.Dna.Size) : minD;
                    if (d < pushR)
                    {
                        org.X = t.X + nx * pushR;
                        org.Y = t.Y + ny * pushR;
                        float dot = org.Vx * nx + org.Vy * ny;
                        if (dot < 0f)
                        {
                            org.Vx -= 1.2f * dot * nx;
                            org.Vy -= 1.2f * dot * ny;
                        }
                        // 바위/연못에 막혀 정체되지 않도록 접선 방향으로 부드럽게 우회
                        float tangentDir = (org.Id % 2 == 0) ? 1f : -1f;
                        org.Vx += -ny * tangentDir * (org.Dna.Speed * 0.45f);
                        org.Vy += nx * tangentDir * (org.Dna.Speed * 0.45f);
                    }
                }
            }
        }
    }
}
