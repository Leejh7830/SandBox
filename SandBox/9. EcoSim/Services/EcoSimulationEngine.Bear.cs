using System;
using GateHelper.EcoSim.Models;

namespace GateHelper.EcoSim.Services
{
    public sealed partial class EcoSimulationEngine
    {
        private static void WakeBearWithCharge(Organism bear)
        {
            if (!bear.IsHibernating) return;
            bear.IsHibernating = false;
            bear.SkillActiveTicks = 45;
            bear.AttackCooldown = 260;
        }

        private void StepBear(Organism bear, float mutationRate)
        {
            // 알파 곰 보스 10년 수명 제한 (출현 후 8,800틱 경과 시 자연사)
            if (bear.IsAlphaBoss && bear.AgeTicks >= AdultAgeTicks + 8800)
            {
                bear.IsAlive = false;
                AddChronicle("보스", $"알파 곰 보스(#{bear.Id})가 10년의 수명을 다하고 자연사했습니다.", bear.X, bear.Y);
                return;
            }

            bool isAdultBear = bear.AgeTicks >= AdultAgeTicks;
            if (!bear.IsAlphaBoss && EnableSeasons && CurrentSeason == EcoSeason.Winter && bear.SkillActiveTicks == 0)
            {
                bear.IsHibernating = true;
                bool hasThickFur = IsYear2EvoUnlocked && isAdultBear;
                bear.Energy -= bear.Dna.ComputeMetabolicCost(EcoSpecies.Bear) * (hasThickFur ? 0.09f : 0.14f);
                if (hasThickFur && bear.Energy > 0f)
                {
                    bear.Energy = Math.Min(bear.MaxEnergy, bear.Energy + 0.10f);
                    bear.ActiveSkillName = "두꺼운 털(동면회복)";
                    bear.ActiveSkillDisplayTicks = 15;
                }
                if (bear.Energy <= 0f) bear.IsAlive = false;
                return;
            }
            bear.IsHibernating = false;

            // 9년차 진화: 최상위 재생 (출혈 빠른 해독)
            if (isAdultBear && IsYear9EvoUnlocked && bear.BleedTicks > 1)
            {
                bear.BleedTicks--;
            }

            float effectiveVision = bear.SkillActiveTicks > 0 ? bear.Dna.Vision * 1.5f : bear.Dna.Vision;
            float visionSq = effectiveVision * effectiveVision;
            _organismGrid.QueryRadius(bear.X, bear.Y, effectiveVision, _queryBuffer);

            Organism targetPred = null;
            float predDistSq = visionSq;
            Organism targetHuman = null;
            float humanDistSq = visionSq;
            Organism targetPrey = null;
            float preyDistSq = visionSq;

            for (int i = 0; i < _queryBuffer.Count; i++)
            {
                var other = _organisms[_queryBuffer[i]];
                if (!other.IsAlive || other.Id == bear.Id) continue;
                float dx = other.X - bear.X;
                float dy = other.Y - bear.Y;
                float d2 = dx * dx + dy * dy;

                if (other.Species == EcoSpecies.Predator && d2 < predDistSq)
                {
                    // 여우 수풀 은신: 수풀 안 여우는 곰 감지 거리 50% 감소 (폭주 곰 제외)
                    if (bear.RampageTicks == 0 && EnableShelters && IsInsideShelter(other.X, other.Y) && d2 > visionSq * 0.25f) continue;
                    predDistSq = d2;
                    targetPred = other;
                }
                else if (other.Species == EcoSpecies.Human && d2 < humanDistSq)
                {
                    humanDistSq = d2;
                    targetHuman = other;
                }
                else if (other.Species == EcoSpecies.Prey && d2 < preyDistSq)
                {
                    preyDistSq = d2;
                    targetPrey = other;
                }
            }

            // 곰 우선순위: 가까운 인간(영역 대립) -> 주변 인간 건물(오두막·모닥불) -> 배고플 때(<78%) 육식·초식 -> 풀
            bool isHungry = bear.RampageTicks > 0 || bear.Energy < bear.MaxEnergy * 0.78f;
            float structSearchR = bear.IsAlphaBoss ? bear.Dna.Vision * 1.35f : bear.Dna.Vision * 1.05f;
            int nearbyHouseIdx = FindNearestHouse(bear.X, bear.Y, structSearchR);
            int nearbyCampIdx = FindNearestCampfire(bear.X, bear.Y, structSearchR);
            bool hasNearbyHumanStructure = (nearbyHouseIdx >= 0 || nearbyCampIdx >= 0);

            Organism huntTarget = null;
            float huntDistSq = float.MaxValue;
            float humanAggroRange = bear.SkillActiveTicks > 0 ? effectiveVision : bear.Dna.Vision * 0.75f;
            if (targetHuman != null && humanDistSq < humanAggroRange * humanAggroRange)
            {
                bear.EatingTicks = 0;
                huntTarget = targetHuman;
                huntDistSq = humanDistSq;
            }
            else if (!hasNearbyHumanStructure && bear.EatingTicks == 0 && isHungry)
            {
                // 전역 개체수 보정 없이 순수 거리 기반으로 가장 가까운 먹잇감(여우/토끼) 사냥
                if (targetPred != null && (targetPrey == null || predDistSq <= preyDistSq))
                {
                    huntTarget = targetPred;
                    huntDistSq = predDistSq;
                }
                else if (targetPrey != null)
                {
                    huntTarget = targetPrey;
                    huntDistSq = preyDistSq;
                }
            }

            if (bear.EatingTicks > 0 && huntTarget == null)
            {
                bear.Vx *= 0.25f;
                bear.Vy *= 0.25f;
            }
            else if (huntTarget != null)
            {
                // 알파 곰 보스 전용 스킬: 범위 할퀴기 (반경 56f 내 적 광역 타격 + 넉백)
                if (bear.IsAlphaBoss && bear.AttackCooldown == 0 && huntDistSq <= 56f * 56f)
                {
                    TriggerAlphaBossSwipe(bear);
                }
                // 12년차 진화: 대지 강타
                else if (IsSpeciesEvoUnlocked(EcoSpecies.Bear, Year12EvoUnlockTicks) && isAdultBear && bear.AttackCooldown == 0 &&
                         bear.Energy <= bear.MaxEnergy * 0.55f && huntDistSq <= 75f * 75f)
                {
                    TriggerBearGroundSlam(bear);
                }
                // 7년차 진화: 곰 포효 (넓은 영역 95f 스턴)
                else if (IsSpeciesEvoUnlocked(EcoSpecies.Bear, Year7EvoUnlockTicks) && isAdultBear && bear.AttackCooldown == 0 && huntDistSq <= 95f * 95f)
                {
                    TriggerBearRoar(bear);
                }
                // 곰 전용 스킬: 죽기 직전(체력 30% 미만) 발악 광폭 돌진 (긴 쿨타임 260틱)
                if (bear.SkillActiveTicks == 0 && bear.AttackCooldown == 0 &&
                    bear.Energy < bear.MaxEnergy * 0.30f)
                {
                    bear.SkillActiveTicks = 20;
                    bear.AttackCooldown = 260;
                }

                bool isRampaging = bear.RampageTicks > 0;
                float rampageSpeed = isRampaging ? 1.45f : 1.0f;
                float rampageDmg = isRampaging ? 1.35f : 1.0f;
                float moveMult = (bear.SkillActiveTicks > 0 ? 1.85f : (bear.IsAlphaBoss ? 1.18f : 1.04f)) * rampageSpeed;
                SteerToward(bear, huntTarget.X, huntTarget.Y, moveMult);
                float catchR = bear.Dna.Size + huntTarget.Dna.Size * 0.8f;
                if (huntDistSq <= catchR * catchR)
                {
                    var bearMod = GetSpeciesMod(EcoSpecies.Bear);
                    if (huntTarget.Species == EcoSpecies.Human)
                    {
                        if (bear.EatingTicks == 0)
                        {
                            float dmg = (bear.SkillActiveTicks > 0 ? 115f : 72f) * bear.LevelDamageMult * bearMod.DamageMult * rampageDmg;
                            huntTarget.Energy -= dmg;
                            bear.EatingTicks = 14;
                            if (huntTarget.Energy <= 0f)
                            {
                                huntTarget.IsAlive = false;
                                bear.Kills++;
                                bear.EatingTicks = 26;
                                bear.Energy = Math.Min(bear.MaxEnergy, bear.Energy + 135f * bearMod.FoodGainMult);
                                GrantOrganismExp(bear, 40f);
                                TryTransmitPlague(huntTarget, bear);
                            }
                        }
                    }
                    else if (bear.EatingTicks == 0)
                    {
                        // HP 기반 통일 전투: 곰의 공격력·레벨이 여우·토끼 사냥에도 적용
                        float baseDmg = huntTarget.Species == EcoSpecies.Predator ? 85f : 115f;
                        float dmg = baseDmg * bear.LevelDamageMult * bearMod.DamageMult * rampageDmg;
                        huntTarget.Energy -= dmg;
                        if (huntTarget.Energy <= 0f)
                        {
                            huntTarget.IsAlive = false;
                            bear.Kills++;
                            bear.EatingTicks = 26;
                            float gain = (huntTarget.Species == EcoSpecies.Predator ? 95f : 52f) * bearMod.FoodGainMult;
                            bear.Energy = Math.Min(bear.MaxEnergy, bear.Energy + gain);
                            GrantOrganismExp(bear, 24f);
                            TryTransmitPlague(huntTarget, bear);
                            if (huntTarget.Species == EcoSpecies.Predator)
                            {
                                ApplyPredatorDeathBleed(huntTarget, bear);
                            }
                        }
                        else
                        {
                            bear.EatingTicks = 12;
                        }
                    }
                }
            }
            else
            {
                // 9년차 진화: 최상위 재생 (비전투 시 체력 자연 회복)
                if (isAdultBear && IsYear9EvoUnlocked && bear.Energy > 0f && bear.Energy < bear.MaxEnergy * 0.90f)
                {
                    bear.Energy = Math.Min(bear.MaxEnergy, bear.Energy + 0.18f);
                    if (bear.ActiveSkillDisplayTicks == 0)
                    {
                        bear.ActiveSkillName = "강인한 재생";
                        bear.ActiveSkillDisplayTicks = 15;
                    }
                }

                // 곰·알파곰이 주변 인간 건물(오두막·모닥불)을 발견하면 적극적으로 접근해 공격
                int targetCampIdx = nearbyCampIdx;
                int targetHouseIdx = nearbyHouseIdx;
                if (targetHouseIdx >= 0 && targetCampIdx >= 0)
                {
                    // 더 가까운 건물 우선 공격
                    var hTmp = _houses[targetHouseIdx];
                    var cTmp = _campfires[targetCampIdx];
                    float hd2 = (hTmp.X - bear.X) * (hTmp.X - bear.X) + (hTmp.Y - bear.Y) * (hTmp.Y - bear.Y);
                    float cd2 = (cTmp.X - bear.X) * (cTmp.X - bear.X) + (cTmp.Y - bear.Y) * (cTmp.Y - bear.Y);
                    if (hd2 <= cd2) targetCampIdx = -1;
                    else targetHouseIdx = -1;
                }

                if (targetCampIdx >= 0)
                {
                    var cf = _campfires[targetCampIdx];
                    SteerToward(bear, cf.X, cf.Y, bear.IsAlphaBoss ? 1.12f : 1.02f);
                    float dx = cf.X - bear.X;
                    float dy = cf.Y - bear.Y;
                    if (dx * dx + dy * dy <= (bear.Dna.Size + 20f) * (bear.Dna.Size + 20f) && bear.EatingTicks == 0)
                    {
                        bool hasSiege = IsYear4EvoUnlocked && isAdultBear;
                        cf.Hp -= bear.IsAlphaBoss ? (hasSiege ? 64f : 42f) : (hasSiege ? 48f : 26f);
                        bear.EatingTicks = 16;
                        bear.ActiveSkillName = hasSiege ? "공성(2x)" : "모닥불 습격!";
                        bear.ActiveSkillDisplayTicks = 40;
                        if (hasSiege) bear.SkillActiveTicks = Math.Max(bear.SkillActiveTicks, 6);
                        if (cf.Hp <= 0f)
                        {
                            RemoveCampfireSwapPop(targetCampIdx);
                        }
                        else
                        {
                            _campfires[targetCampIdx] = cf;
                        }
                    }
                }
                else if (targetHouseIdx >= 0)
                {
                    var h = _houses[targetHouseIdx];
                    SteerToward(bear, h.X, h.Y, bear.IsAlphaBoss ? 1.12f : 1.02f);
                    float dx = h.X - bear.X;
                    float dy = h.Y - bear.Y;
                    if (dx * dx + dy * dy <= (bear.Dna.Size + 26f) * (bear.Dna.Size + 26f) && bear.EatingTicks == 0)
                    {
                        bool hasSiege = IsYear4EvoUnlocked && isAdultBear;
                        float siegeDmg = bear.IsAlphaBoss ? (hasSiege ? 68f : 40f) : (hasSiege ? 38f : 20f);
                        h.Hp -= siegeDmg;
                        bear.EatingTicks = 18;
                        bear.ActiveSkillName = hasSiege ? "공성(2x)" : "오두막 습격!";
                        bear.ActiveSkillDisplayTicks = 40;
                        if (hasSiege) bear.SkillActiveTicks = Math.Max(bear.SkillActiveTicks, 6);
                        if (h.Hp <= 0f)
                        {
                            ClearHouseOwners(h.Id);
                            int last = _houses.Count - 1;
                            _houses[targetHouseIdx] = _houses[last];
                            _houses.RemoveAt(last);
                        }
                        else
                        {
                            _houses[targetHouseIdx] = h;
                        }
                    }
                }
                else
                {
                    if (isHungry)
                    {
                        // 사냥감이 없으면 배고플 때 잡식성으로 풀(열매) 섭취
                        _foodGrid.QueryRadius(bear.X, bear.Y, bear.Dna.Vision * 0.8f, _queryBuffer);
                        int nearestFoodIdx = -1;
                        float nearestFoodDistSq = visionSq;
                        for (int i = 0; i < _queryBuffer.Count; i++)
                        {
                            int fIdx = _queryBuffer[i];
                            if (fIdx >= _foods.Count) continue;
                            var f = _foods[fIdx];
                            float dx = f.X - bear.X;
                            float dy = f.Y - bear.Y;
                            float d2 = dx * dx + dy * dy;
                            if (d2 < nearestFoodDistSq)
                            {
                                nearestFoodDistSq = d2;
                                nearestFoodIdx = fIdx;
                            }
                        }

                        if (nearestFoodIdx >= 0)
                        {
                            var f = _foods[nearestFoodIdx];
                            SteerToward(bear, f.X, f.Y, 0.9f);
                            float eatR = bear.Dna.Size + 5f;
                            if (nearestFoodDistSq <= eatR * eatR)
                            {
                                bear.Energy = Math.Min(bear.MaxEnergy, bear.Energy + f.EnergyValue * 1.35f);
                                bear.EatingTicks = 10;
                                RemoveFoodSwapPop(nearestFoodIdx);
                            }
                        }
                        else
                        {
                            Wander(bear);
                        }
                    }
                    else
                    {
                        Wander(bear);
                    }
                }
            }

            ApplySameSpeciesSeparation(bear, 30f);
            MoveAndBounce(bear);
            float bearRestMult = (bear.EatingTicks > 0 || (huntTarget == null && !isHungry)) ? 0.62f : 1.0f;
            float bossMetabolicMult = bear.IsAlphaBoss ? 0.55f : 1.0f;
            var bMod = GetSpeciesMod(EcoSpecies.Bear);
            bear.Energy -= bear.Dna.ComputeMetabolicCost(EcoSpecies.Bear) * GetSeasonMetabolicMultiplier() * bearRestMult * bossMetabolicMult * (CurrentSeason == EcoSeason.Winter ? bMod.WinterCostMult : 1f);

            if (bear.Energy <= 0f)
            {
                if (bear.RampageTicks > 0)
                {
                    bear.Energy = 1f;
                }
                else
                {
                    bear.IsAlive = false;
                    return;
                }
            }

            if (!bear.IsAlphaBoss &&
                bear.Energy >= _config.BearReproduceThreshold * bMod.ReproThresholdMult &&
                BearCount < 8 &&
                (_organisms.Count + _pendingOffspring.Count) < _config.MaxOrganismCount)
            {
                Reproduce(bear, mutationRate);
            }
        }

        private void TriggerBearGroundSlam(Organism bear)
        {
            const float slamR = 68f;
            float slamRSq = slamR * slamR;
            float dmgMult = GetSpeciesMod(EcoSpecies.Bear).DamageMult;
            BearRoarX = bear.X;
            BearRoarY = bear.Y;
            BearRoarRadius = slamR;
            BearRoarTicks = 14;
            bear.AttackCooldown = 190;
            bear.ActiveSkillName = "대지 강타!";
            bear.ActiveSkillDisplayTicks = 50;

            _organismGrid.QueryRadius(bear.X, bear.Y, slamR, _queryBuffer);
            for (int i = 0; i < _queryBuffer.Count; i++)
            {
                var other = _organisms[_queryBuffer[i]];
                if (!other.IsAlive || other.Id == bear.Id || other.Species == EcoSpecies.Bear) continue;
                float dx = other.X - bear.X;
                float dy = other.Y - bear.Y;
                if (dx * dx + dy * dy > slamRSq) continue;

                other.Energy -= 55f * dmgMult;
                if (other.StunTicks < 14) other.StunTicks = 14;
                if (other.Energy <= 0f)
                {
                    other.IsAlive = false;
                    bear.Kills++;
                    bear.Energy = Math.Min(bear.MaxEnergy, bear.Energy + 60f);
                    if (other.Species == EcoSpecies.Predator)
                    {
                        ApplyPredatorDeathBleed(other, bear);
                    }
                }
            }
        }

        private void TriggerBearRoar(Organism bear)
        {
            const float roarR = 95f;
            float roarRSq = roarR * roarR;
            BearRoarX = bear.X;
            BearRoarY = bear.Y;
            BearRoarRadius = roarR;
            BearRoarTicks = 16;
            bear.AttackCooldown = 220;
            bear.ActiveSkillName = "포효(광역 스턴)!";
            bear.ActiveSkillDisplayTicks = 50;

            _organismGrid.QueryRadius(bear.X, bear.Y, roarR, _queryBuffer);
            for (int i = 0; i < _queryBuffer.Count; i++)
            {
                var other = _organisms[_queryBuffer[i]];
                if (!other.IsAlive || other.Id == bear.Id || other.Species == EcoSpecies.Bear) continue;
                float dx = other.X - bear.X;
                float dy = other.Y - bear.Y;
                if (dx * dx + dy * dy > roarRSq) continue;

                if (other.StunTicks < 30) other.StunTicks = 30;
                other.IsBurrowing = false;
                other.IsAmbushing = false;
            }
        }

        private void TriggerAlphaBossSwipe(Organism boss)
        {
            const float swipeR = 56f;
            float swipeRSq = swipeR * swipeR;
            BossSwipeX = boss.X;
            BossSwipeY = boss.Y;
            BossSwipeRadius = swipeR;
            BossSwipeTicks = 14;
            boss.AttackCooldown = 85;
            boss.ActiveSkillName = "보스 광역 할퀴기!";
            boss.ActiveSkillDisplayTicks = 45;

            _organismGrid.QueryRadius(boss.X, boss.Y, swipeR, _queryBuffer);
            for (int i = 0; i < _queryBuffer.Count; i++)
            {
                var other = _organisms[_queryBuffer[i]];
                if (!other.IsAlive || other.Id == boss.Id || other.Species == EcoSpecies.Bear) continue;
                float dx = other.X - boss.X;
                float dy = other.Y - boss.Y;
                float d2 = dx * dx + dy * dy;
                if (d2 > swipeRSq) continue;

                float dmg = other.Species == EcoSpecies.Human ? 105f : 120f;
                other.Energy -= dmg;
                float dist = (float)Math.Sqrt(d2);
                if (dist > 0.01f)
                {
                    float push = other.Species == EcoSpecies.Human ? 8f : 18f;
                    other.X = Clamp(other.X + (dx / dist) * push, 10f, _config.WorldWidth - 10f);
                    other.Y = Clamp(other.Y + (dy / dist) * push, 10f, _config.WorldHeight - 10f);
                }
                if (other.Energy <= 0f)
                {
                    other.IsAlive = false;
                    boss.Kills++;
                    boss.Energy = Math.Min(boss.MaxEnergy, boss.Energy + 65f);
                    if (other.Species == EcoSpecies.Predator)
                    {
                        ApplyPredatorDeathBleed(other, boss);
                    }
                }
            }
        }
    }
}
