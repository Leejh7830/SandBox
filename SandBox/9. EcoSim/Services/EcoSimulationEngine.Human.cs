using System;
using GateHelper.EcoSim.Models;

namespace GateHelper.EcoSim.Services
{
    public sealed partial class EcoSimulationEngine
    {
        private void StepHuman(Organism human, float mutationRate)
        {
            human.IsHibernating = false;
            float visionSq = human.Dna.Vision * human.Dna.Vision;
            _organismGrid.QueryRadius(human.X, human.Y, human.Dna.Vision, _queryBuffer);

            Organism targetBear = null;
            float bearDistSq = visionSq;
            Organism targetPred = null;
            float predDistSq = visionSq;
            Organism targetPrey = null;
            float preyDistSq = visionSq;

            for (int i = 0; i < _queryBuffer.Count; i++)
            {
                var other = _organisms[_queryBuffer[i]];
                if (!other.IsAlive || other.Id == human.Id) continue;
                float dx = other.X - human.X;
                float dy = other.Y - human.Y;
                float d2 = dx * dx + dy * dy;

                if (other.Species == EcoSpecies.Bear && d2 < bearDistSq)
                {
                    bearDistSq = d2;
                    targetBear = other;
                }
                else if (other.Species == EcoSpecies.Predator && d2 < predDistSq)
                {
                    // 여우 수풀 은신: 수풀 안 여우는 인간의 감지 거리가 50%로 감소
                    if (EnableShelters && IsInsideShelter(other.X, other.Y) && d2 > visionSq * 0.25f) continue;
                    predDistSq = d2;
                    targetPred = other;
                }
                else if (other.Species == EcoSpecies.Prey && d2 < preyDistSq)
                {
                    preyDistSq = d2;
                    targetPrey = other;
                }
            }

            bool isWinter = EnableSeasons && CurrentSeason == EcoSeason.Winter;
            int myCampIdx = human.CampfireGroupId > 0 ? FindCampfireByGroupId(human.CampfireGroupId) : -1;
            if (myCampIdx < 0)
            {
                human.CampfireGroupId = 0;
                int joinIdx = FindNearestCampfire(human.X, human.Y, isWinter ? 520f : 220f);
                if (joinIdx >= 0)
                {
                    human.CampfireGroupId = _campfires[joinIdx].GroupId;
                    myCampIdx = joinIdx;
                }
            }

            bool shelterByFire = isWinter && myCampIdx >= 0 && human.Energy >= human.MaxEnergy * 0.35f;

            // 12년차 문명: 협동 방어 (마을 집 반경 130f 내 전투 시 사거리 +18f 및 공속 단축)
            bool villageWatch = IsHumanCoopDefenseUnlocked && FindNearestHouse(human.X, human.Y, 130f) >= 0;
            bool isArcher = human.Kills >= 3;
            float weaponRange = (isArcher ? 94f : 48f) + (villageWatch ? 18f : 0f);

            // 2년차 수렵 해금 전에는 공격적 사냥 대신 호신용(곰 초근접)만 대응하고 식물 채집으로 생존
            Organism target;
            if (!IsHumanHuntUnlocked)
            {
                target = (targetBear != null && bearDistSq <= weaponRange * weaponRange) ? targetBear : null;
            }
            else if (isWinter && myCampIdx >= 0)
            {
                var groupCamp = _campfires[myCampIdx];
                float campZoneR = groupCamp.Radius * 1.45f;
                float campZoneSq = campZoneR * campZoneR;
                Organism bearInZone = (targetBear != null && ((targetBear.X - groupCamp.X) * (targetBear.X - groupCamp.X) + (targetBear.Y - groupCamp.Y) * (targetBear.Y - groupCamp.Y) <= campZoneSq || bearDistSq <= weaponRange * weaponRange)) ? targetBear : null;
                Organism predInZone = (targetPred != null && ((targetPred.X - groupCamp.X) * (targetPred.X - groupCamp.X) + (targetPred.Y - groupCamp.Y) * (targetPred.Y - groupCamp.Y) <= campZoneSq || predDistSq <= weaponRange * weaponRange)) ? targetPred : null;
                Organism preyInZone = (targetPrey != null && human.Energy < human.MaxEnergy * 0.55f && ((targetPrey.X - groupCamp.X) * (targetPrey.X - groupCamp.X) + (targetPrey.Y - groupCamp.Y) * (targetPrey.Y - groupCamp.Y) <= campZoneSq)) ? targetPrey : null;
                target = bearInZone ?? predInZone ?? preyInZone;
            }
            else if (isWinter)
            {
                const float selfDefendSq = 80f * 80f;
                if (targetBear != null && bearDistSq <= selfDefendSq) target = targetBear;
                else if (human.Energy < human.MaxEnergy * 0.65f) target = targetBear ?? targetPred ?? targetPrey;
                else target = null;
            }
            else
            {
                bool humanHungry = human.Energy < human.MaxEnergy * 0.72f;
                bool bearTooClose = targetBear != null && bearDistSq <= (weaponRange * 1.15f) * (weaponRange * 1.15f);
                // 낚시 중일 때는 곰 초근접 호신 외에는 낚시를 중단하지 않음
                if (bearTooClose) target = targetBear;
                else if (human.FishingTicks > 0) target = null;
                else if (humanHungry)
                {
                    // 전역 개체수 보정 없이 순수 사거리·거리 기반으로 사냥감 선택
                    float chaseCapSq = (weaponRange * 2.0f) * (weaponRange * 2.0f);
                    if (targetBear != null) target = targetBear;
                    else if (targetPred != null && predDistSq <= chaseCapSq && (targetPrey == null || predDistSq <= preyDistSq)) target = targetPred;
                    else if (targetPrey != null && preyDistSq <= chaseCapSq) target = targetPrey;
                    else if (targetPred != null && predDistSq <= chaseCapSq) target = targetPred;
                    else target = null;
                }
                else target = null;
            }
            float targetDistSq = target == targetBear ? bearDistSq : (target == targetPred ? predDistSq : preyDistSq);

            if (target != null)
            {
                human.FishingTicks = 0;
                float kiteMinRange = isArcher ? 48f : 28f;
                float winterMoveMult = isWinter ? 0.75f : 1.0f;

                if (target.Species == EcoSpecies.Bear && targetDistSq < kiteMinRange * kiteMinRange)
                {
                    // 곰이 너무 가까우면 뒤로 빠지며 카이팅
                    SteerAway(human, target.X, target.Y, 1.08f * winterMoveMult);
                }
                else if (targetDistSq > weaponRange * weaponRange && !shelterByFire)
                {
                    SteerToward(human, target.X, target.Y, 1.12f * winterMoveMult);
                }
                else
                {
                    // 사거리 내 조준 감속
                    human.Vx *= 0.85f;
                    human.Vy *= 0.85f;
                }

                if (targetDistSq <= weaponRange * weaponRange && human.AttackCooldown == 0)
                {
                    int baseCd = isArcher ? 30 : 24;
                    int cd = villageWatch ? Math.Max(16, baseCd - 6) : baseCd;
                    // 20년차 문명: 정예 군단 (공격 쿨타임 20% 단축)
                    if (IsHumanEliteLegionUnlocked) cd = Math.Max(12, (int)(cd * 0.80f));
                    human.AttackCooldown = cd;
                    if (villageWatch && target.Species == EcoSpecies.Bear)
                    {
                        human.ActiveSkillName = "마을 방위(협동)!";
                        human.ActiveSkillDisplayTicks = 40;
                    }
                    if (_hunterShots.Count < 32)
                    {
                        _hunterShots.Add(new HunterShot(human.X, human.Y, target.X, target.Y, isArcher ? 6 : 4));
                    }

                    var hMod = GetSpeciesMod(EcoSpecies.Human);
                    if (target.Species == EcoSpecies.Bear)
                    {
                        bool hasFur = IsSpeciesEvoUnlocked(EcoSpecies.Bear, 1760) && target.AgeTicks >= AdultAgeTicks;
                        float baseFurMult = target.IsAlphaBoss ? 0.55f : (hasFur ? 0.70f : 1.0f);
                        // 16년차 문명: 철기 무기 (공격력 +25% + 곰 방어력 12%p 관통)
                        float furMult = IsHumanIronWeaponUnlocked ? Math.Min(1.0f, baseFurMult + 0.12f) : baseFurMult;
                        // 14년차 곰 진화: 고대 야성 (체력 40% 이하 시 받는 피해 20% 감소)
                        bool hasAncientWild = IsSpeciesEvoUnlocked(EcoSpecies.Bear, Year14EvoUnlockTicks) && target.AgeTicks >= AdultAgeTicks && target.Energy <= target.MaxEnergy * 0.40f;
                        float ancientWildMult = hasAncientWild ? 0.80f : 1.0f;
                        float ironDmgMult = IsHumanIronWeaponUnlocked ? 1.25f : 1.0f;
                        if (IsHumanIronWeaponUnlocked && human.ActiveSkillDisplayTicks == 0)
                        {
                            human.ActiveSkillName = "철기 무기(+25%)";
                            human.ActiveSkillDisplayTicks = 30;
                        }
                        if (hasAncientWild)
                        {
                            target.ActiveSkillName = "고대 야성(-20%)";
                            target.ActiveSkillDisplayTicks = 45;
                        }
                        else if (target.IsAlphaBoss)
                        {
                            target.ActiveSkillName = "보스 강철 가죽(-45%)";
                            target.ActiveSkillDisplayTicks = 45;
                        }
                        else if (hasFur)
                        {
                            target.ActiveSkillName = "두꺼운 털(-30%)";
                            target.ActiveSkillDisplayTicks = 45;
                        }
                        float dealt = (isArcher ? 72f : 55f) * furMult * ancientWildMult * ironDmgMult * human.LevelDamageMult * hMod.DamageMult;
                        target.Energy -= dealt;
                        WakeBearWithCharge(target);
                        if (target.Energy <= 0f)
                        {
                            if (target.RampageTicks > 0)
                            {
                                target.Energy = 1f;
                            }
                            else
                            {
                                target.IsAlive = false;
                                human.Kills++;
                                if (human.MeatCount < MaxInventoryStack) human.MeatCount++;
                                human.Energy = Math.Min(human.MaxEnergy, human.Energy + 130f * hMod.FoodGainMult);
                                GrantOrganismExp(human, 45f);
                                TryTransmitPlague(target, human);
                                if (target.IsAlphaBoss)
                                {
                                    AddChronicle("보스", $"인간 #{human.Id}가 알파 곰 보스(#{target.Id})를 토벌했습니다!", target.X, target.Y);
                                }
                            }
                        }
                    }
                    else if (target.IsPlayer)
                    {
                        float ironDmgMult = IsHumanIronWeaponUnlocked ? 1.25f : 1.0f;
                        target.Energy -= (isArcher ? 65f : 45f) * ironDmgMult * human.LevelDamageMult * hMod.DamageMult;
                        if (target.Energy <= 0f)
                        {
                            target.IsAlive = false;
                            human.Kills++;
                            if (human.MeatCount < MaxInventoryStack) human.MeatCount++;
                            human.Energy = Math.Min(human.MaxEnergy, human.Energy + 75f * hMod.FoodGainMult);
                            GrantOrganismExp(human, 30f);
                        }
                    }
                    else
                    {
                        // HP 기반 통일 전투: 인간 창/화살 공격력·철무기가 여우·토끼 사냥에도 적용
                        float ironDmgMult = IsHumanIronWeaponUnlocked ? 1.25f : 1.0f;
                        float dealt = (isArcher ? 85f : 68f) * ironDmgMult * human.LevelDamageMult * hMod.DamageMult;
                        target.Energy -= dealt;
                        if (target.Energy <= 0f)
                        {
                            target.IsAlive = false;
                            human.Kills++;
                            if (human.MeatCount < MaxInventoryStack) human.MeatCount++;
                            float gain = (target.Species == EcoSpecies.Predator ? 72f : 44f) * hMod.FoodGainMult;
                            human.Energy = Math.Min(human.MaxEnergy, human.Energy + gain);
                            GrantOrganismExp(human, 22f);
                            TryTransmitPlague(target, human);
                            if (!isArcher && target.Species == EcoSpecies.Predator)
                            {
                                ApplyPredatorDeathBleed(target, human);
                            }
                        }
                    }
                }
            }
            else if (isWinter && human.HouseId > 0 && FindHouseIndexById(human.HouseId) >= 0)
            {
                var myHouse = _houses[FindHouseIndexById(human.HouseId)];
                float dx = myHouse.X - human.X;
                float dy = myHouse.Y - human.Y;
                if (dx * dx + dy * dy > 22f * 22f)
                {
                    SteerToward(human, myHouse.X, myHouse.Y, 0.95f);
                }
                else
                {
                    human.Vx *= 0.65f;
                    human.Vy *= 0.65f;
                }
            }
            else if (isWinter && myCampIdx >= 0)
            {
                var cf = _campfires[myCampIdx];
                float dx = cf.X - human.X;
                float dy = cf.Y - human.Y;
                float d2 = dx * dx + dy * dy;
                float roamR = cf.Radius * 1.45f;
                if (d2 > roamR * roamR)
                {
                    SteerToward(human, cf.X, cf.Y, 0.92f);
                }
                else if (shelterByFire && d2 > 36f * 36f)
                {
                    SteerToward(human, cf.X, cf.Y, 0.78f);
                }
                else
                {
                    // 본인 그룹 모닥불 범위 내 순찰/휴식
                    human.Vx *= 0.78f;
                    human.Vy *= 0.78f;
                }
            }
            else
            {
                // 비전투 중 공사 중인 집이 있으면 협동 건축하러 이동
                int buildIdx = !isWinter ? FindNearestUnfinishedHouse(human.X, human.Y, 280f) : -1;
                if (buildIdx >= 0)
                {
                    var bh = _houses[buildIdx];
                    SteerToward(human, bh.X, bh.Y, 0.96f);
                }
                else if (IsHumanFishingUnlocked && (human.FishingTicks > 0 || human.MeatCount < 6 || human.Energy < human.MaxEnergy * 0.68f))
                {
                    // 6년차 문명: 낚시 (연못 근처에서 35틱 머무르면 고기 +2 획득)
                    int waterIdx = FindNearestWaterIndex(human.X, human.Y);
                    if (waterIdx >= 0)
                    {
                        var wt = _terrains[waterIdx];
                        float dx = wt.X - human.X;
                        float dy = wt.Y - human.Y;
                        float fishR = wt.Radius + human.Dna.Size + 12f;
                        if (dx * dx + dy * dy > fishR * fishR)
                        {
                            human.FishingTicks = 0;
                            SteerToward(human, wt.X, wt.Y, 0.96f);
                        }
                        else
                        {
                            human.Vx *= 0.45f;
                            human.Vy *= 0.45f;
                            human.FishingTicks++;
                            human.ActiveSkillName = "낚시 중...";
                            human.ActiveSkillDisplayTicks = 12;
                            if (human.FishingTicks >= 35)
                            {
                                human.FishingTicks = 0;
                                int fishMeat = HasRelic(EcoRelicId.CivProgress) ? 3 : 2;
                                human.MeatCount = Math.Min(MaxInventoryStack, human.MeatCount + fishMeat);
                                human.Energy = Math.Min(human.MaxEnergy, human.Energy + 40f);
                                GrantOrganismExp(human, 18f);
                                human.ActiveSkillName = "낚시 성공(+2)!";
                                human.ActiveSkillDisplayTicks = 45;
                            }
                        }
                    }
                    else
                    {
                        Wander(human);
                    }
                }
                else if ((!IsHumanHuntUnlocked && human.Energy < human.MaxEnergy * 0.80f) ||
                         human.Energy < human.MaxEnergy * 0.62f)
                {
                    // 상시 열매·식물 채집 생존 (수렵 해금 이후에도 배고프면 주변 식물에서 열매 섭취)
                    _foodGrid.QueryRadius(human.X, human.Y, human.Dna.Vision, _queryBuffer);
                    int nearestFoodIdx = -1;
                    float nearestFoodDistSq = visionSq;
                    for (int i = 0; i < _queryBuffer.Count; i++)
                    {
                        int fIdx = _queryBuffer[i];
                        if (fIdx >= _foods.Count) continue;
                        var f = _foods[fIdx];
                        float dx = f.X - human.X;
                        float dy = f.Y - human.Y;
                        float d2 = dx * dx + dy * dy;
                        if (d2 < nearestFoodDistSq) { nearestFoodDistSq = d2; nearestFoodIdx = fIdx; }
                    }
                    if (nearestFoodIdx >= 0)
                    {
                        var f = _foods[nearestFoodIdx];
                        SteerToward(human, f.X, f.Y, 1.0f);
                        float eatR = human.Dna.Size + 6f;
                        if (nearestFoodDistSq <= eatR * eatR)
                        {
                            var hModFood = GetSpeciesMod(EcoSpecies.Human);
                            human.Energy = Math.Min(human.MaxEnergy, human.Energy + f.EnergyValue * 1.35f * hModFood.FoodGainMult);
                            human.EatingTicks = 8;
                            if (human.ActiveSkillDisplayTicks == 0)
                            {
                                human.ActiveSkillName = "열매 채집";
                                human.ActiveSkillDisplayTicks = 25;
                            }
                            RemoveFoodSwapPop(nearestFoodIdx);
                        }
                    }
                    else
                    {
                        Wander(human);
                    }
                }
                else if (IsStoneAgeUnlocked && !isWinter && human.MeatCount >= 1 && human.Energy >= human.MaxEnergy * 0.65f && human.StoneCount < 12)
                {
                    // 식량·체력 여유가 있으면 가끔 주변 바위로 돌 채집
                    int rockIdx = FindNearestRockIndex(human.X, human.Y);
                    if (rockIdx >= 0)
                    {
                        var rk = _terrains[rockIdx];
                        float dx = rk.X - human.X;
                        float dy = rk.Y - human.Y;
                        float wantR = rk.Radius + human.Dna.Size + 8f;
                        if (dx * dx + dy * dy > wantR * wantR)
                        {
                            SteerToward(human, rk.X, rk.Y, 0.88f);
                        }
                        else
                        {
                            human.Vx *= 0.7f;
                            human.Vy *= 0.7f;
                        }
                    }
                    else
                    {
                        Wander(human);
                    }
                }
                else
                {
                    Wander(human);
                    if (isWinter)
                    {
                        human.Vx *= 0.72f;
                        human.Vy *= 0.72f;
                    }
                }
            }

            ApplySameSpeciesSeparation(human, 26f);
            MoveAndBounce(human);
            if (target == null)
            {
                TryGatherWood(human);
                TryGatherStone(human);
                AssistNearbyUnfinishedHouse(human);
                TryUpgradeHouseFence(human);
            }

            bool nearCampfire = FindNearestCampfire(human.X, human.Y, 72f) >= 0;
            bool inHouse = IsInsideCompletedHouse(human);
            float shelterMult = inHouse ? 0.45f : (nearCampfire ? 0.70f : 1.0f);
            float humanSeasonCost = GetSeasonMetabolicMultiplier() * shelterMult;
            human.Energy -= human.Dna.ComputeMetabolicCost(EcoSpecies.Human) * humanSeasonCost;

            if (inHouse && human.Energy > 0f)
            {
                human.Energy = Math.Min(human.MaxEnergy, human.Energy + 0.55f);
                // 14년차 문명: 해독 (집 안 진입 시 출혈·전염병 즉시 해독)
                if (IsHumanRepairCureUnlocked && (human.BleedTicks > 0 || human.PlagueTicks > 0))
                {
                    human.BleedTicks = 0;
                    human.PlagueTicks = 0;
                    human.ActiveSkillName = "해독 완료!";
                    human.ActiveSkillDisplayTicks = 40;
                }
                // 10년차 문명: 텃밭 농경 (집 안에서 주기적 작물 수확으로 체력·식량 보충)
                if (IsHumanFarmUnlocked && (TickCount % 90) == 0 && human.MeatCount < MaxInventoryStack)
                {
                    human.MeatCount++;
                    human.Energy = Math.Min(human.MaxEnergy, human.Energy + 20f);
                    human.ActiveSkillName = "텃밭 수확!";
                    human.ActiveSkillDisplayTicks = 40;
                }
            }
            else if (nearCampfire && human.Energy > 0f)
            {
                human.Energy = Math.Min(human.MaxEnergy, human.Energy + 0.35f);
            }

            TryConsumeMeatForRecovery(human, nearCampfire || inHouse, false);

            // 정착기(3년차+) 해금 후 돌+나뭇가지 충분 & 집 없으면 집 착공 / 겨울엔 모닥불 건설
            if (IsHouseAgeUnlocked && human.HouseId == 0 && human.WoodCount >= HouseWoodCost && human.StoneCount >= HouseStoneCost)
            {
                TryStartHouse(human, false);
            }
            else if (IsCampfireAgeUnlocked && isWinter && human.WoodCount >= CampfireWoodCost)
            {
                TryBuildCampfireWithWood(human, false);
            }

            if (human.Energy <= 0f)
            {
                human.IsAlive = false;
                return;
            }

            float reproThreshold = inHouse ? _config.HumanReproduceThreshold * 0.85f : _config.HumanReproduceThreshold;
            if (human.Energy >= reproThreshold &&
                HumanCount < 8 &&
                (_organisms.Count + _pendingOffspring.Count) < _config.MaxOrganismCount)
            {
                Reproduce(human, mutationRate);
            }
        }

        private void UpdateHouseFarms()
        {
            if (!IsHumanFarmUnlocked || _houses.Count == 0 || (TickCount % 120) != 0) return;
            for (int i = 0; i < _houses.Count; i++)
            {
                var h = _houses[i];
                if (!h.IsComplete || _foods.Count >= _config.MaxFoodCount) continue;
                double ang = _rng.NextDouble() * Math.PI * 2.0;
                float dist = h.Radius * 0.85f + 12f;
                float fx = Clamp(h.X + (float)Math.Cos(ang) * dist, 18f, _config.WorldWidth - 18f);
                float fy = Clamp(h.Y + (float)Math.Sin(ang) * dist, 18f, _config.WorldHeight - 18f);
                _foods.Add(new FoodPellet(fx, fy, _config.FoodEnergyValue));
            }
        }

        private void TryUpgradeHouseFence(Organism human)
        {
            if (!IsHumanFenceUnlocked || human.WoodCount < FenceWoodCost || _houses.Count == 0) return;

            for (int i = 0; i < _houses.Count; i++)
            {
                var h = _houses[i];
                if (!h.IsComplete || h.HasFence) continue;
                float dx = h.X - human.X;
                float dy = h.Y - human.Y;
                float r = h.Radius + 24f;
                if (dx * dx + dy * dy <= r * r)
                {
                    human.WoodCount -= FenceWoodCost;
                    h.HasFence = true;
                    h.MaxHp *= 2f;
                    h.Hp = h.MaxHp;
                    _houses[i] = h;
                    human.ActiveSkillName = "나무울타리 증축!";
                    human.ActiveSkillDisplayTicks = 50;
                    if (!_firstFenceLogged)
                    {
                        _firstFenceLogged = true;
                        AddChronicle("건축", $"최초의 나무울타리 요새(오두막 #{h.Id})가 증축되었습니다!", h.X, h.Y);
                    }
                    return;
                }
            }
        }

        private bool TryBuildCampfireWithWood(Organism human, bool isPlayer)
        {
            if (!IsCampfireAgeUnlocked || human.WoodCount < CampfireWoodCost || _campfires.Count >= MaxCampfires) return false;
            if (FindNearestCampfire(human.X, human.Y, 150f) >= 0) return false;

            human.WoodCount -= CampfireWoodCost;
            int groupId = _nextCampfireGroupId++;
            var cf = new CampfireSite(groupId, human.X, human.Y, 72f, 120f, CampfireDurationTicks);
            _campfires.Add(cf);
            human.CampfireGroupId = groupId;

            // 주변 무소속 인간들도 이 모닥불 그룹에 편입
            const float joinRadiusSq = 160f * 160f;
            for (int i = 0; i < _organisms.Count; i++)
            {
                var other = _organisms[i];
                if (!other.IsAlive || other.Species != EcoSpecies.Human || other.IsPlayer) continue;
                if (other.CampfireGroupId > 0 && FindCampfireByGroupId(other.CampfireGroupId) >= 0) continue;
                float dx = other.X - cf.X;
                float dy = other.Y - cf.Y;
                if (dx * dx + dy * dy <= joinRadiusSq)
                {
                    other.CampfireGroupId = groupId;
                }
            }

            if (isPlayer)
            {
                PlayerNotice = $"🔥 나뭇가지 {CampfireWoodCost}개로 모닥불을 건설했습니다!";
            }
            return true;
        }

        private void TryConsumeMeatForRecovery(Organism human, bool nearCampfire, bool isPlayer)
        {
            if (human.MeatCount <= 0 || human.Energy <= 0f) return;

            bool needEmergencyHeal = human.Energy < human.MaxEnergy * 0.38f;
            bool restAtWinterFire = nearCampfire && CurrentSeason == EcoSeason.Winter && human.Energy < human.MaxEnergy * 0.68f;
            if (!needEmergencyHeal && !restAtWinterFire) return;

            human.MeatCount--;
            human.Energy = Math.Min(human.MaxEnergy, human.Energy + 85f);
            if (isPlayer)
            {
                PlayerNotice = "🍖 고기를 먹어 에너지를 회복했습니다! (+85)";
            }
        }

        private bool TryStartHouse(Organism human, bool isPlayer)
        {
            if (!IsHouseAgeUnlocked || human.WoodCount < HouseWoodCost || human.StoneCount < HouseStoneCost || _houses.Count >= MaxHouses) return false;
            if (FindNearestHouse(human.X, human.Y, 160f) >= 0) return false;

            human.WoodCount -= HouseWoodCost;
            human.StoneCount -= HouseStoneCost;
            int id = _nextHouseId++;
            // 18년차 문명: 석조 성채 (오두막 최대 내구도 2배)
            float baseHouseHp = IsHumanStoneFortUnlocked ? 700f : 350f;
            var house = new HouseSite(id, human.X, human.Y, 44f, baseHouseHp, HouseDurationTicks, human.Id);
            _houses.Add(house);
            human.HouseId = id;
            if (isPlayer)
            {
                PlayerNotice = "🏠 집 건축을 시작했습니다! 동료가 도우면 빠르게 완공됩니다.";
            }
            return true;
        }

        private void AssistNearbyUnfinishedHouse(Organism human)
        {
            for (int i = 0; i < _houses.Count; i++)
            {
                var h = _houses[i];
                float dx = h.X - human.X;
                float dy = h.Y - human.Y;
                if (dx * dx + dy * dy > 60f * 60f) continue;

                // 2번째 집주인 빈자리 배정
                if (h.Owner2Id == 0 && h.Owner1Id != human.Id && human.HouseId == 0)
                {
                    h.Owner2Id = human.Id;
                    human.HouseId = h.Id;
                }

                if (!h.IsComplete)
                {
                    h.BuildProgress = Math.Min(h.BuildTarget, h.BuildProgress + 2);
                    if (h.IsComplete)
                    {
                        if (!_firstHouseLogged)
                        {
                            _firstHouseLogged = true;
                            AddChronicle("건축", $"인류 최초의 오두막(집 #{h.Id})이 완공되었습니다!", h.X, h.Y);
                        }
                        if (human.IsPlayer)
                        {
                            PlayerNotice = "🏠 오두막 완공! 집 안에서는 겨울 보온 및 회복 보너스를 받습니다.";
                        }
                    }
                }
                _houses[i] = h;
                break;
            }
        }

        private bool IsInsideCompletedHouse(Organism human)
        {
            for (int i = 0; i < _houses.Count; i++)
            {
                var h = _houses[i];
                if (!h.IsComplete) continue;
                float dx = h.X - human.X;
                float dy = h.Y - human.Y;
                if (dx * dx + dy * dy <= h.Radius * h.Radius) return true;
            }
            return false;
        }

        private void TryGatherStone(Organism human)
        {
            if (!IsStoneAgeUnlocked || human.GatherCooldown > 0 || human.StoneCount >= MaxInventoryStack) return;
            for (int i = 0; i < _terrains.Count; i++)
            {
                var t = _terrains[i];
                if (t.IsWater) continue;
                float gatherR = t.Radius + human.Dna.Size + 10f;
                float dx = t.X - human.X;
                float dy = t.Y - human.Y;
                if (dx * dx + dy * dy <= gatherR * gatherR)
                {
                    int addStone = (HasRelic(EcoRelicId.CivProgress) && _rng.NextDouble() < 0.50) ? 2 : 1;
                    human.StoneCount = Math.Min(MaxInventoryStack, human.StoneCount + addStone);
                    human.GatherCooldown = 28;
                    break;
                }
            }
        }

        private void TryGatherWood(Organism human)
        {
            if (!IsHumanGatherUnlocked || human.GatherCooldown > 0 || human.WoodCount >= MaxInventoryStack) return;

            float gatherR = human.Dna.Size + 6f;
            _foodGrid.QueryRadius(human.X, human.Y, gatherR, _queryBuffer);
            float gatherRSq = gatherR * gatherR;
            for (int i = 0; i < _queryBuffer.Count; i++)
            {
                int fIdx = _queryBuffer[i];
                if (fIdx >= _foods.Count) continue;
                var f = _foods[fIdx];
                float dx = f.X - human.X;
                float dy = f.Y - human.Y;
                if (dx * dx + dy * dy <= gatherRSq)
                {
                    int addWood = (HasRelic(EcoRelicId.CivProgress) && _rng.NextDouble() < 0.50) ? 2 : 1;
                    human.WoodCount = Math.Min(MaxInventoryStack, human.WoodCount + addWood);
                    human.GatherCooldown = 18;
                    break;
                }
            }
        }
    }
}
