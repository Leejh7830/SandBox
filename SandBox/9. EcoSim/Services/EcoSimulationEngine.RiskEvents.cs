using System;
using System.Collections.Generic;
using GateHelper.EcoSim.Models;

namespace GateHelper.EcoSim.Services
{
    public struct EcoWildfireFront
    {
        public bool Active;
        public bool HorizontalSweep; // true: X축 이동 (세로 화선), false: Y축 이동 (가로 화선)
        public float Pos;            // 현재 화선 중심 좌표 (X 또는 Y)
        public float Velocity;       // 틱당 이동 속도 (+ 또는 -)
        public float HalfThickness;  // 화선 두께 반경
        public float SpanStart;      // 수직 축 시작
        public float SpanEnd;        // 수직 축 끝
    }

    public struct EcoTornadoState
    {
        public bool Active;
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Radius;
        public int TicksLeft;
    }

    public struct EcoMeteorStrike
    {
        public bool Active;
        public float X;
        public float Y;
        public float Radius;
        public int CountdownTicks;
        public int MaxCountdown;
    }

    public sealed partial class EcoSimulationEngine
    {
        private struct DriedPondRecord
        {
            public TerrainObstacle Pond;
            public int RestoreTicks;
        }

        private struct BurnedShelterRecord
        {
            public EcoShelterZone Shelter;
            public int RestoreTicks;
        }

        private struct FloodedPondRecord
        {
            public float X;
            public float Y;
            public float OriginalRadius;
            public int RestoreTicks;
        }

        private readonly List<DriedPondRecord> _driedPonds = new List<DriedPondRecord>(4);
        private readonly List<BurnedShelterRecord> _burnedShelters = new List<BurnedShelterRecord>(8);
        private readonly List<FloodedPondRecord> _floodedPonds = new List<FloodedPondRecord>(4);
        private readonly List<EcoWildfireFront> _activeWildfires = new List<EcoWildfireFront>(8);
        private readonly List<EcoWildfireFront> _wildfireSplitBuffer = new List<EcoWildfireFront>(8);
        private int _nextRiskEventCountdown = 950;
        private int _extinctionAlertCooldown;

        public IReadOnlyList<EcoWildfireFront> ActiveWildfires => _activeWildfires;
        public EcoTornadoState ActiveTornado { get; private set; }
        public EcoMeteorStrike ActiveMeteor { get; private set; }
        public string RiskEventBanner { get; private set; }
        public int RiskEventBannerTicks { get; private set; }

        private void ResetRiskEvents()
        {
            _driedPonds.Clear();
            _burnedShelters.Clear();
            _floodedPonds.Clear();
            _activeWildfires.Clear();
            _wildfireSplitBuffer.Clear();
            ActiveTornado = default(EcoTornadoState);
            ActiveMeteor = default(EcoMeteorStrike);
            RiskEventBanner = null;
            RiskEventBannerTicks = 0;
            _nextRiskEventCountdown = 950;
            _extinctionAlertCooldown = 0;
        }

        private void SetRiskBanner(string msg, int ticks = 150)
        {
            RiskEventBanner = msg;
            RiskEventBannerTicks = ticks;
        }

        /// <summary>
        /// 포식자가 전염병에 걸린 개체를 섭취/처치했을 때 상위 개체로 일정 확률(55%) 전염.
        /// </summary>
        private void TryTransmitPlague(Organism victim, Organism killer)
        {
            if (victim == null || killer == null || !killer.IsAlive) return;
            if (victim.PlagueTicks <= 0 || killer.PlagueTicks > 0) return;

            if (_rng.NextDouble() < 0.55)
            {
                killer.PlagueTicks = 360;
                killer.ActiveSkillName = "전염병 감염!";
                killer.ActiveSkillDisplayTicks = 45;
            }
        }

        private void StepRiskEvents()
        {
            if (RiskEventBannerTicks > 0)
            {
                RiskEventBannerTicks--;
                if (RiskEventBannerTicks == 0) RiskEventBanner = null;
            }

            // 1. 마른 연못 복구 타이머
            for (int i = _driedPonds.Count - 1; i >= 0; i--)
            {
                var dp = _driedPonds[i];
                dp.RestoreTicks--;
                if (dp.RestoreTicks <= 0)
                {
                    _terrains.Add(dp.Pond);
                    AddShockwaveFx(dp.Pond.X, dp.Pond.Y, dp.Pond.Radius * 1.1f, 28, 3);
                    SetRiskBanner("[복구] 마른 연못에 다시 물이 차올랐습니다!", 110);
                    _driedPonds.RemoveAt(i);
                }
                else
                {
                    _driedPonds[i] = dp;
                }
            }

            // 2. 불탄 숲 복구 타이머
            for (int i = _burnedShelters.Count - 1; i >= 0; i--)
            {
                var bs = _burnedShelters[i];
                bs.RestoreTicks--;
                if (bs.RestoreTicks <= 0)
                {
                    _shelters.Add(bs.Shelter);
                    AddShockwaveFx(bs.Shelter.X, bs.Shelter.Y, bs.Shelter.Radius, 28, 1);
                    SetRiskBanner("[복구] 불탄 숲에서 새 나무가 다시 자라났습니다!", 110);
                    _burnedShelters.RemoveAt(i);
                }
                else
                {
                    _burnedShelters[i] = bs;
                }
            }

            // 2.5 범람 연못 복구 타이머 (물 빠진 자리에 새싹 30개 만개)
            for (int i = _floodedPonds.Count - 1; i >= 0; i--)
            {
                var fp = _floodedPonds[i];
                fp.RestoreTicks--;
                if (fp.RestoreTicks <= 0)
                {
                    for (int t = 0; t < _terrains.Count; t++)
                    {
                        var tr = _terrains[t];
                        if (tr.IsWater && Math.Abs(tr.X - fp.X) < 2f && Math.Abs(tr.Y - fp.Y) < 2f)
                        {
                            tr.Radius = fp.OriginalRadius;
                            _terrains[t] = tr;
                            break;
                        }
                    }
                    // 물 빠진 비옥한 연못 주변에 새싹 30개 만개
                    for (int f = 0; f < 30 && _foods.Count < _config.MaxFoodCount; f++)
                    {
                        double ang = _rng.NextDouble() * Math.PI * 2.0;
                        float dist = fp.OriginalRadius + 10f + (float)_rng.NextDouble() * (fp.OriginalRadius * 1.15f);
                        float fx = ClampWorldX(fp.X + (float)Math.Cos(ang) * dist);
                        float fy = ClampWorldY(fp.Y + (float)Math.Sin(ang) * dist);
                        _foods.Add(new FoodPellet(fx, fy, _config.FoodEnergyValue));
                    }
                    AddShockwaveFx(fp.X, fp.Y, fp.OriginalRadius * 1.8f, 32, 1);
                    SetRiskBanner("[복구] 범람한 연못이 빠지며 비옥한 새싹 30개가 피어났습니다!", 120);
                    _floodedPonds.RemoveAt(i);
                }
                else
                {
                    _floodedPonds[i] = fp;
                }
            }

            // 2.6 이동하는 회오리바람 업데이트
            if (ActiveTornado.Active)
            {
                var td = ActiveTornado;
                // 살짝 굽이치며 이동
                double wobble = Math.Sin(TickCount * 0.06) * 0.14;
                float nvx = (float)(td.Vx * Math.Cos(wobble) - td.Vy * Math.Sin(wobble));
                float nvy = (float)(td.Vx * Math.Sin(wobble) + td.Vy * Math.Cos(wobble));
                td.X += nvx;
                td.Y += nvy;
                td.TicksLeft--;

                float rSq = td.Radius * td.Radius;
                for (int i = 0; i < _organisms.Count; i++)
                {
                    var o = _organisms[i];
                    if (!o.IsAlive) continue;
                    float dx = td.X - o.X;
                    float dy = td.Y - o.Y;
                    float d2 = dx * dx + dy * dy;
                    if (d2 > rSq || d2 < 0.01f) continue;

                    float d = (float)Math.Sqrt(d2);
                    float nx = dx / d;
                    float ny = dy / d;
                    if (d < 34f)
                    {
                        // 중심부에 닿으면 사방으로 강하게 튕겨 날려버림 + 짧은 기절
                        o.Vx = -nx * 9.5f + RandomRange(-3f, 3f);
                        o.Vy = -ny * 9.5f + RandomRange(-3f, 3f);
                        o.StunTicks = Math.Max(o.StunTicks, 18);
                        o.Energy -= 10f;
                        if (o.Energy <= 0f)
                        {
                            if (o.RampageTicks > 0) o.Energy = 1f;
                            else o.IsAlive = false;
                        }
                    }
                    else
                    {
                        // 소용돌이 회전 + 안쪽으로 빨아들이기
                        o.Vx += nx * 1.15f - ny * 1.4f;
                        o.Vy += ny * 1.15f + nx * 1.4f;
                    }
                }

                // 회오리바람 반경 내 인간 건물(오두막·모닥불) 강풍 피해
                for (int h = _houses.Count - 1; h >= 0; h--)
                {
                    var house = _houses[h];
                    float dx = house.X - td.X;
                    float dy = house.Y - td.Y;
                    if (dx * dx + dy * dy <= rSq)
                    {
                        house.Hp -= 2.2f;
                        if (house.Hp <= 0f)
                        {
                            ClearHouseOwners(house.Id);
                            _houses.RemoveAt(h);
                        }
                        else _houses[h] = house;
                    }
                }
                for (int c = _campfires.Count - 1; c >= 0; c--)
                {
                    var cf = _campfires[c];
                    float dx = cf.X - td.X;
                    float dy = cf.Y - td.Y;
                    if (dx * dx + dy * dy <= rSq)
                    {
                        cf.Hp -= 4.5f;
                        if (cf.Hp <= 0f) RemoveCampfireSwapPop(c);
                        else _campfires[c] = cf;
                    }
                }

                if (td.TicksLeft <= 0 || td.X < -80f || td.X > _config.WorldWidth + 80f || td.Y < -80f || td.Y > _config.WorldHeight + 80f)
                {
                    td.Active = false;
                }
                ActiveTornado = td;
            }

            // 2.7 운석 충돌 카운트다운 → 폭발 + 산불 화선 발생 (영구 지형 변화 없음)
            if (ActiveMeteor.Active)
            {
                var mt = ActiveMeteor;
                mt.CountdownTicks--;
                if (mt.CountdownTicks <= 0)
                {
                    mt.Active = false;
                    ActiveMeteor = mt;

                    float rSq = mt.Radius * mt.Radius;
                    AddShockwaveFx(mt.X, mt.Y, mt.Radius * 1.15f, 40, 0);
                    for (int i = 0; i < _organisms.Count; i++)
                    {
                        var o = _organisms[i];
                        if (!o.IsAlive) continue;
                        float dx = o.X - mt.X;
                        float dy = o.Y - mt.Y;
                        if (dx * dx + dy * dy <= rSq)
                        {
                            float meteorDmg = HasRelic(EcoRelicId.FireTalisman) ? 47.5f : 95f;
                            o.Energy -= meteorDmg;
                            o.StunTicks = Math.Max(o.StunTicks, 24);
                            if (o.Energy <= 0f)
                            {
                                if (o.RampageTicks > 0) o.Energy = 1f;
                                else o.IsAlive = false;
                            }
                        }
                    }
                    for (int h = _houses.Count - 1; h >= 0; h--)
                    {
                        var house = _houses[h];
                        float dx = house.X - mt.X;
                        float dy = house.Y - mt.Y;
                        if (dx * dx + dy * dy <= rSq)
                        {
                            house.Hp -= HasRelic(EcoRelicId.FireTalisman) ? 120f : 240f;
                            if (house.Hp <= 0f)
                            {
                                ClearHouseOwners(house.Id);
                                _houses.RemoveAt(h);
                            }
                            else _houses[h] = house;
                        }
                    }
                    for (int c = _campfires.Count - 1; c >= 0; c--)
                    {
                        var cf = _campfires[c];
                        float dx = cf.X - mt.X;
                        float dy = cf.Y - mt.Y;
                        if (dx * dx + dy * dy <= rSq) RemoveCampfireSwapPop(c);
                    }
                    // 운석 충돌 반경 내 식물(먹이) 전소
                    DestroyFoodInCircle(mt.X, mt.Y, mt.Radius);

                    // 운석 충돌 지점에서 즉시 산불 화선 점화 (연못 위면 즉시 진화)
                    bool fireStarted = TriggerWildfireLineAt(mt.X, mt.Y);
                    string msg = fireStarted
                        ? "[리스크] 운석 대충돌! 충격파 폭발과 함께 대형 산불이 번지기 시작했습니다!"
                        : "[리스크] 운석 대충돌! 다행히 연못에 떨어져 산불은 즉시 꺼졌습니다!";
                    AddChronicle("재난", msg, mt.X, mt.Y);
                    SetRiskBanner(msg, 175);
                }
                else
                {
                    ActiveMeteor = mt;
                }
            }

            // 3. 이동하는 산불 화선 업데이트 (연못과 겹치는 구간만 잘라내 진화, 나머지 화선 유지 · 숲 일시 소실 · 식물 소멸)
            if (_activeWildfires.Count > 0)
            {
                bool anyPondCut = false;
                _wildfireSplitBuffer.Clear();

                for (int w = 0; w < _activeWildfires.Count; w++)
                {
                    var wf = _activeWildfires[w];
                    if (!wf.Active) continue;
                    wf.Pos += wf.Velocity;

                    bool exited = wf.HorizontalSweep
                        ? (wf.Velocity > 0f ? wf.Pos - wf.HalfThickness > _config.WorldWidth : wf.Pos + wf.HalfThickness < 0f)
                        : (wf.Velocity > 0f ? wf.Pos - wf.HalfThickness > _config.WorldHeight : wf.Pos + wf.HalfThickness < 0f);
                    if (exited) continue;

                    // 3-1. 연못과 겹치는 구간만 잘라내고 나머지 세그먼트는 유지
                    CarveWildfireByPonds(wf, _wildfireSplitBuffer, out bool cutByPond);
                    if (cutByPond) anyPondCut = true;
                }

                _activeWildfires.Clear();
                for (int w = 0; w < _wildfireSplitBuffer.Count; w++)
                {
                    var wf = _wildfireSplitBuffer[w];
                    _activeWildfires.Add(wf);

                    // 3-2. 숲(은신처) 접촉 시 일시 삭제 (약 9개월 후 복구)
                    for (int s = _shelters.Count - 1; s >= 0; s--)
                    {
                        var sh = _shelters[s];
                        if (IsCircleTouchingWildfire(wf, sh.X, sh.Y, sh.Radius * 0.75f))
                        {
                            _shelters.RemoveAt(s);
                            _burnedShelters.Add(new BurnedShelterRecord { Shelter = sh, RestoreTicks = 700 });
                            AddShockwaveFx(sh.X, sh.Y, sh.Radius, 28, 0);
                        }
                    }

                    // 3-3. 화선 위 식물(먹이) 전소 및 인간 건물(오두막·모닥불) 화재 피해
                    for (int f = _foods.Count - 1; f >= 0; f--)
                    {
                        var fd = _foods[f];
                        bool foodInFire = wf.HorizontalSweep
                            ? (Math.Abs(fd.X - wf.Pos) <= wf.HalfThickness && fd.Y >= wf.SpanStart && fd.Y <= wf.SpanEnd)
                            : (Math.Abs(fd.Y - wf.Pos) <= wf.HalfThickness && fd.X >= wf.SpanStart && fd.X <= wf.SpanEnd);
                        if (foodInFire) RemoveFoodSwapPop(f);
                    }
                    float fireHouseDmg = HasRelic(EcoRelicId.FireTalisman) ? 1.6f : 3.2f;
                    for (int h = _houses.Count - 1; h >= 0; h--)
                    {
                        var house = _houses[h];
                        if (IsCircleTouchingWildfire(wf, house.X, house.Y, house.Radius * 0.55f))
                        {
                            house.Hp -= fireHouseDmg;
                            if (house.Hp <= 0f)
                            {
                                ClearHouseOwners(house.Id);
                                _houses.RemoveAt(h);
                            }
                            else _houses[h] = house;
                        }
                    }
                    for (int c = _campfires.Count - 1; c >= 0; c--)
                    {
                        var cf = _campfires[c];
                        if (IsCircleTouchingWildfire(wf, cf.X, cf.Y, 18f))
                        {
                            cf.Hp -= 5.0f;
                            if (cf.Hp <= 0f) RemoveCampfireSwapPop(c);
                            else _campfires[c] = cf;
                        }
                    }

                    // 3-4. 화선 범위 내 개체 화상 피해 (증가된 데미지: -2.35/틱)
                    for (int i = 0; i < _organisms.Count; i++)
                    {
                        var o = _organisms[i];
                        if (!o.IsAlive) continue;

                        bool inFire = wf.HorizontalSweep
                            ? (Math.Abs(o.X - wf.Pos) <= wf.HalfThickness && o.Y >= wf.SpanStart && o.Y <= wf.SpanEnd)
                            : (Math.Abs(o.Y - wf.Pos) <= wf.HalfThickness && o.X >= wf.SpanStart && o.X <= wf.SpanEnd);

                        if (inFire)
                        {
                            float burnDmg = HasRelic(EcoRelicId.FireTalisman) ? 1.175f : 2.35f;
                            o.Energy -= burnDmg;
                            if (o.ActiveSkillDisplayTicks == 0)
                            {
                                o.ActiveSkillName = "화재 화상!";
                                o.ActiveSkillDisplayTicks = 20;
                            }
                            if (o.Energy <= 0f)
                            {
                                if (o.RampageTicks > 0) o.Energy = 1f;
                                else o.IsAlive = false;
                            }
                        }
                    }
                }

                if (_activeWildfires.Count == 0)
                {
                    SetRiskBanner(anyPondCut
                        ? "[진화] 산불 화선이 연못에 닿아 완전히 꺼졌습니다!"
                        : "[진화] 산불 화선이 맵 밖으로 지나가 완전히 꺼졌습니다.", 115);
                }
            }

            // 4. 관찰자 로그라이크: 멸종 임박 경보 체크
            if (IsRoguelikeMode && TickCount >= 40)
            {
                if (_extinctionAlertCooldown > 0) _extinctionAlertCooldown--;
                if (_extinctionAlertCooldown == 0)
                {
                    string warn = GetExtinctionDangerText();
                    if (!string.IsNullOrEmpty(warn))
                    {
                        SetRoguelikeNotice($"[멸종 위기] {warn} — 개입 소환으로 구출하세요!", 95);
                        _extinctionAlertCooldown = 140;
                    }
                }
            }

            // 5. 주기적 리스크 이벤트 트리거 (EnableDisasters ON 시 약 1.2~1.8년마다 발생)
            if (!EnableDisasters) return;
            _nextRiskEventCountdown--;
            if (_nextRiskEventCountdown <= 0)
            {
                _nextRiskEventCountdown = 960 + _rng.Next(520);
                TriggerRandomRiskEvent();
            }
        }

        private void TriggerRandomRiskEvent()
        {
            int pick = _rng.Next(9);
            switch (pick)
            {
                case 0:
                    if (!TryTriggerPondDrought()) TriggerPlagueOutbreak();
                    break;
                case 1:
                    if (!TryTriggerForestBurn()) TriggerWildfireLine();
                    break;
                case 2:
                    if (!TryTriggerBearRampage()) TriggerPlagueOutbreak();
                    break;
                case 3:
                    if (_activeWildfires.Count == 0) TriggerWildfireLine();
                    else TriggerPlagueOutbreak();
                    break;
                case 4:
                    TriggerPlagueOutbreak();
                    break;
                case 5:
                    if (!ActiveTornado.Active) TriggerTornado();
                    else TriggerMigratingHerd();
                    break;
                case 6:
                    if (!ActiveMeteor.Active) TriggerMeteorStrike();
                    else TriggerWildfireLine();
                    break;
                case 7:
                    if (!TryTriggerPondFlood()) TriggerMigratingHerd();
                    break;
                default:
                    TriggerMigratingHerd();
                    break;
            }
        }

        private void TriggerTornado()
        {
            bool fromLeft = _rng.Next(2) == 0;
            float startX = fromLeft ? 20f : _config.WorldWidth - 20f;
            float startY = RandomRange(_config.WorldHeight * 0.2f, _config.WorldHeight * 0.8f);
            float vx = fromLeft ? 4.2f : -4.2f;
            float vy = RandomRange(-1.4f, 1.4f);

            ActiveTornado = new EcoTornadoState
            {
                Active = true,
                X = startX,
                Y = startY,
                Vx = vx,
                Vy = vy,
                Radius = 115f,
                TicksLeft = 920
            };
            string msg = "[리스크] 거대 회오리바람 발생! 주변 개체를 빨아들여 날려버립니다!";
            AddChronicle("재난", msg, startX, startY);
            SetRiskBanner(msg, 160);
        }

        private void TriggerMeteorStrike()
        {
            float mx = RandomRange(_config.WorldWidth * 0.15f, _config.WorldWidth * 0.85f);
            float my = RandomRange(_config.WorldHeight * 0.15f, _config.WorldHeight * 0.85f);
            ActiveMeteor = new EcoMeteorStrike
            {
                Active = true,
                X = mx,
                Y = my,
                Radius = 135f,
                CountdownTicks = 60,
                MaxCountdown = 60
            };
            SetRiskBanner("[경보] 하늘에서 거대 운석이 낙하 중입니다! (2초 후 충돌)", 75);
        }

        private bool TryTriggerPondFlood()
        {
            int pondIdx = -1;
            int seen = 0;
            for (int i = 0; i < _terrains.Count; i++)
            {
                if (_terrains[i].IsWater)
                {
                    bool alreadyFlooded = false;
                    for (int f = 0; f < _floodedPonds.Count; f++)
                    {
                        if (Math.Abs(_floodedPonds[f].X - _terrains[i].X) < 2f && Math.Abs(_floodedPonds[f].Y - _terrains[i].Y) < 2f)
                        {
                            alreadyFlooded = true;
                            break;
                        }
                    }
                    if (alreadyFlooded) continue;
                    seen++;
                    if (_rng.Next(seen) == 0) pondIdx = i;
                }
            }
            if (pondIdx < 0) return false;

            var pond = _terrains[pondIdx];
            float origR = pond.Radius;
            pond.Radius = origR * 1.95f;
            _terrains[pondIdx] = pond;
            _floodedPonds.Add(new FloodedPondRecord { X = pond.X, Y = pond.Y, OriginalRadius = origR, RestoreTicks = 440 });
            AddShockwaveFx(pond.X, pond.Y, pond.Radius, 34, 3);
            string msg = "[리스크] 폭우로 연못 1곳이 2배로 범람했습니다! (물 빠진 뒤 새싹 대풍년)";
            AddChronicle("재난", msg, pond.X, pond.Y);
            SetRiskBanner(msg, 160);
            return true;
        }

        /// <summary>
        /// 대륙 횡단 외래 무리(곰/인간 전용) 독립 AI:
        /// 기존 곰·인간 로직(겨울잠·낚시·건축·채집·번식·에너지 소모)을 일절 실행하지 않고,
        /// 시작 방향으로 대열을 유지하며 지나가는 적 개체만 공격 후 반대편 맵 끝에서 퇴장합니다.
        /// </summary>
        private void StepMigrantOrganism(Organism org)
        {
            org.IsHibernating = false;
            org.FishingTicks = 0;

            bool isHuman = org.Species == EcoSpecies.Human;
            bool isArcher = isHuman && org.Kills >= 3;
            float attackRange = isHuman ? (isArcher ? 105f : 56f) : (org.Dna.Size + 20f);
            float detectRange = Math.Max(attackRange + 45f, 220f);

            _organismGrid.QueryRadius(org.X, org.Y, detectRange, _queryBuffer);

            Organism target = null;
            float bestTargetDistSq = attackRange * attackRange;
            float flockSumX = 0f, flockSumY = 0f;
            int flockCount = 0;

            for (int i = 0; i < _queryBuffer.Count; i++)
            {
                var other = _organisms[_queryBuffer[i]];
                if (!other.IsAlive || other.Id == org.Id) continue;

                float dx = other.X - org.X;
                float dy = other.Y - org.Y;
                float d2 = dx * dx + dy * dy;

                if (other.IsMigrant && other.Species == org.Species)
                {
                    if (d2 <= 220f * 220f)
                    {
                        flockSumX += other.X;
                        flockSumY += other.Y;
                        flockCount++;
                    }
                    continue;
                }

                // 같은 종족은 공격하지 않음
                if (other.Species == org.Species) continue;
                if (d2 < bestTargetDistSq)
                {
                    bestTargetDistSq = d2;
                    target = other;
                }
            }

            // 1. 시작 횡단 방향 유지 + 무리 결집(흩어지지 않게 중심 보정)
            float dirX = org.MigrantDirX;
            float dirY = org.MigrantDirY;
            if (flockCount > 0)
            {
                float cx = flockSumX / flockCount;
                float cy = flockSumY / flockCount;
                float toCx = cx - org.X;
                float toCy = cy - org.Y;
                float cDist = (float)Math.Sqrt(toCx * toCx + toCy * toCy);
                if (cDist > 38f)
                {
                    float pull = Math.Min(0.42f, (cDist - 38f) / 140f);
                    dirX += (toCx / cDist) * pull;
                    dirY += (toCy / cDist) * pull;
                }
            }

            float len = (float)Math.Sqrt(dirX * dirX + dirY * dirY);
            if (len > 0.001f) { dirX /= len; dirY /= len; }
            if ((org.MigrantDirX > 0f && dirX < 0.58f) || (org.MigrantDirX < 0f && dirX > -0.58f))
            {
                dirX = org.MigrantDirX > 0f ? 0.86f : -0.86f;
            }

            float marchSpeed = org.Dna.Speed * 0.96f;
            org.Vx = org.Vx * 0.45f + dirX * marchSpeed * 0.55f;
            org.Vy = org.Vy * 0.45f + dirY * marchSpeed * 0.55f;

            // 2. 이동 중 사거리 내 포착된 타 종족 개체 즉시 공격 (에너지 소비 없음)
            if (target != null && org.AttackCooldown == 0)
            {
                if (isHuman)
                {
                    org.AttackCooldown = isArcher ? 28 : 22;
                    if (_hunterShots.Count < 32)
                    {
                        _hunterShots.Add(new HunterShot(org.X, org.Y, target.X, target.Y, isArcher ? 6 : 4));
                    }
                    target.Energy -= (isArcher ? 78f : 62f) * org.LevelDamageMult;
                    if (target.Species == EcoSpecies.Bear) WakeBearWithCharge(target);
                }
                else
                {
                    org.AttackCooldown = 20;
                    target.Energy -= 85f * org.LevelDamageMult;
                }

                if (target.Energy <= 0f)
                {
                    if (target.RampageTicks > 0) target.Energy = 1f;
                    else
                    {
                        target.IsAlive = false;
                        org.Kills++;
                        TryTransmitPlague(target, org);
                    }
                }
            }

            ApplySameSpeciesSeparation(org, 24f);
            MoveAndBounce(org);

            // 반대편 맵 끝 도달 시 자연 퇴장
            if ((org.MigrantDirX > 0f && org.X >= _config.WorldWidth - 22f) ||
                (org.MigrantDirX < 0f && org.X <= 22f))
            {
                org.IsAlive = false;
            }
        }

        private void TriggerMigratingHerd()
        {
            // 대륙 횡단 외래 무리는 곰 또는 인간 무리만 출현
            TriggerMigratingHerdOfSpecies(_rng.Next(2) == 0 ? EcoSpecies.Bear : EcoSpecies.Human);
        }

        private void TriggerMigratingHerdOfSpecies(EcoSpecies sp)
        {
            bool fromLeft = _rng.Next(2) == 0;
            float startX = fromLeft ? 28f : _config.WorldWidth - 28f;
            float centerY = RandomRange(_config.WorldHeight * 0.18f, _config.WorldHeight * 0.82f);
            float dirX = fromLeft ? 1f : -1f;
            float dirY = RandomRange(-0.18f, 0.18f);

            int count = sp == EcoSpecies.Prey ? 14 : (sp == EcoSpecies.Predator ? 6 : (sp == EcoSpecies.Bear ? 3 : 4));
            for (int i = 0; i < count && _organisms.Count < _config.MaxOrganismCount; i++)
            {
                float sx = ClampWorldX(startX + RandomRange(-18f, 18f));
                float sy = ClampWorldY(centerY + RandomRange(-95f, 95f));
                var m = SpawnDefaultOrganism(sp, sx, sy);
                if (m != null)
                {
                    m.IsMigrant = true;
                    m.MigrantDirX = dirX;
                    m.MigrantDirY = dirY;
                    m.AgeTicks = AdultAgeTicks;
                    m.Energy = m.MaxEnergy * 0.9f;
                    if (sp == EcoSpecies.Human && i % 2 == 0) m.Kills = 3; // 절반은 궁수
                }
            }

            AddShockwaveFx(startX, centerY, 110f, 34, 4);
            string msg = $"[대이동] 외래 {GetSpeciesShortName(sp)} 무리({count}기)가 맵을 가로질러 횡단합니다!";
            AddChronicle("대이동", msg, startX, centerY);
            SetRiskBanner(msg, 165);
        }

        private static bool IsCircleTouchingWildfire(EcoWildfireFront wf, float cx, float cy, float r)
        {
            if (wf.HorizontalSweep)
            {
                return Math.Abs(cx - wf.Pos) <= (wf.HalfThickness + r) &&
                       cy >= (wf.SpanStart - r) && cy <= (wf.SpanEnd + r);
            }
            return Math.Abs(cy - wf.Pos) <= (wf.HalfThickness + r) &&
                   cx >= (wf.SpanStart - r) && cx <= (wf.SpanEnd + r);
        }

        private void DestroyFoodInCircle(float cx, float cy, float radius)
        {
            float rSq = radius * radius;
            for (int f = _foods.Count - 1; f >= 0; f--)
            {
                float dx = _foods[f].X - cx;
                float dy = _foods[f].Y - cy;
                if (dx * dx + dy * dy <= rSq) RemoveFoodSwapPop(f);
            }
        }

        private void CarveWildfireByPonds(EcoWildfireFront seed, List<EcoWildfireFront> dest, out bool anyCut)
        {
            anyCut = false;
            const float minSegLen = 42f;
            int startIdx = dest.Count;
            dest.Add(seed);

            for (int t = 0; t < _terrains.Count; t++)
            {
                var tr = _terrains[t];
                if (!tr.IsWater) continue;

                float perpDist = seed.HorizontalSweep ? Math.Abs(tr.X - seed.Pos) : Math.Abs(tr.Y - seed.Pos);
                if (perpDist > seed.HalfThickness + tr.Radius) continue;

                float pondCenter = seed.HorizontalSweep ? tr.Y : tr.X;
                float cutMin = pondCenter - tr.Radius - 8f;
                float cutMax = pondCenter + tr.Radius + 8f;

                int endIdx = dest.Count;
                for (int i = endIdx - 1; i >= startIdx; i--)
                {
                    var seg = dest[i];
                    if (seg.SpanEnd <= cutMin || seg.SpanStart >= cutMax) continue;

                    anyCut = true;
                    AddShockwaveFx(tr.X, tr.Y, tr.Radius * 1.05f, 24, 3);

                    float leftStart = seg.SpanStart;
                    float leftEnd = Math.Min(seg.SpanEnd, cutMin);
                    float rightStart = Math.Max(seg.SpanStart, cutMax);
                    float rightEnd = seg.SpanEnd;

                    bool keepLeft = (leftEnd - leftStart) >= minSegLen;
                    bool keepRight = (rightEnd - rightStart) >= minSegLen;

                    if (keepLeft && keepRight)
                    {
                        var leftSeg = seg;
                        leftSeg.SpanStart = leftStart;
                        leftSeg.SpanEnd = leftEnd;
                        dest[i] = leftSeg;

                        var rightSeg = seg;
                        rightSeg.SpanStart = rightStart;
                        rightSeg.SpanEnd = rightEnd;
                        dest.Add(rightSeg);
                    }
                    else if (keepLeft)
                    {
                        seg.SpanStart = leftStart;
                        seg.SpanEnd = leftEnd;
                        dest[i] = seg;
                    }
                    else if (keepRight)
                    {
                        seg.SpanStart = rightStart;
                        seg.SpanEnd = rightEnd;
                        dest[i] = seg;
                    }
                    else
                    {
                        dest.RemoveAt(i);
                    }
                }
            }
        }

        private bool TriggerWildfireLineAt(float impactX, float impactY)
        {
            bool horiz = _rng.Next(2) == 0;
            float spanW = horiz ? _config.WorldHeight : _config.WorldWidth;
            float bandLen = spanW * 0.45f;
            float center = horiz ? impactY : impactX;
            float spanStart = Clamp(center - bandLen * 0.5f, 20f, Math.Max(40f, spanW - bandLen - 20f));
            bool forward = horiz ? (impactX < _config.WorldWidth * 0.5f) : (impactY < _config.WorldHeight * 0.5f);

            var wf = new EcoWildfireFront
            {
                Active = true,
                HorizontalSweep = horiz,
                Pos = horiz ? impactX : impactY,
                Velocity = forward ? 3.4f : -3.4f,
                HalfThickness = 32f,
                SpanStart = spanStart,
                SpanEnd = spanStart + bandLen
            };

            // 연못과 겹치는 구간만 잘라내고 남은 화선만 점화
            int before = _activeWildfires.Count;
            CarveWildfireByPonds(wf, _activeWildfires, out _);
            return _activeWildfires.Count > before;
        }

        private bool TryTriggerPondDrought()
        {
            int pondIdx = -1;
            int seen = 0;
            for (int i = 0; i < _terrains.Count; i++)
            {
                if (_terrains[i].IsWater)
                {
                    seen++;
                    if (_rng.Next(seen) == 0) pondIdx = i;
                }
            }
            if (pondIdx < 0) return false;

            var pond = _terrains[pondIdx];
            _terrains.RemoveAt(pondIdx);
            _driedPonds.Add(new DriedPondRecord { Pond = pond, RestoreTicks = 620 });
            AddShockwaveFx(pond.X, pond.Y, pond.Radius * 1.15f, 32, 0);
            string msg = "[리스크] 극심한 가뭄으로 연못 1곳이 바짝 말라 사라졌습니다! (약 8개월 후 복구)";
            AddChronicle("재난", msg, pond.X, pond.Y);
            SetRiskBanner(msg, 160);
            return true;
        }

        private bool TryTriggerForestBurn()
        {
            if (_shelters.Count <= 2) return false;
            int burnCount = Math.Min(2, _shelters.Count - 2);
            float fx = 0f, fy = 0f;
            for (int b = 0; b < burnCount; b++)
            {
                int idx = _rng.Next(_shelters.Count);
                var sh = _shelters[idx];
                _shelters.RemoveAt(idx);
                _burnedShelters.Add(new BurnedShelterRecord { Shelter = sh, RestoreTicks = 700 });
                DestroyFoodInCircle(sh.X, sh.Y, sh.Radius);
                AddShockwaveFx(sh.X, sh.Y, sh.Radius * 1.1f, 34, 0);
                if (b == 0) { fx = sh.X; fy = sh.Y; }
            }
            string msg = $"[리스크] 낙뢰 산불로 숲 {burnCount}곳이 불타 사라졌습니다! (약 9개월 후 복구)";
            AddChronicle("재난", msg, fx, fy);
            SetRiskBanner(msg, 160);
            return true;
        }

        private bool TryTriggerBearRampage()
        {
            Organism chosen = null;
            int seen = 0;
            for (int i = 0; i < _organisms.Count; i++)
            {
                var o = _organisms[i];
                if (o.IsAlive && o.Species == EcoSpecies.Bear && o.RampageTicks == 0)
                {
                    seen++;
                    if (_rng.Next(seen) == 0) chosen = o;
                }
            }
            if (chosen == null) return false;

            chosen.RampageTicks = 320;
            chosen.ActiveSkillName = "불사 폭주!";
            chosen.ActiveSkillDisplayTicks = 80;
            AddShockwaveFx(chosen.X, chosen.Y, 90f, 34, 2);
            string msg = $"[리스크] 곰 #{chosen.Id} 폭주! 일정 시간 불사 상태로 주변을 무차별 사냥합니다!";
            AddChronicle("재난", msg, chosen.X, chosen.Y);
            SetRiskBanner(msg, 160);
            return true;
        }

        private void TriggerWildfireLine()
        {
            bool horiz = _rng.Next(2) == 0;
            bool forward = _rng.Next(2) == 0;
            float spanW = horiz ? _config.WorldHeight : _config.WorldWidth;
            float bandLen = spanW * (0.42f + (float)_rng.NextDouble() * 0.25f);
            float spanStart = RandomRange(40f, Math.Max(60f, spanW - bandLen - 40f));
            float spanEnd = spanStart + bandLen;

            var wf = new EcoWildfireFront
            {
                Active = true,
                HorizontalSweep = horiz,
                Pos = forward ? 10f : ((horiz ? _config.WorldWidth : _config.WorldHeight) - 10f),
                Velocity = forward ? 3.4f : -3.4f,
                HalfThickness = 32f,
                SpanStart = spanStart,
                SpanEnd = spanEnd
            };
            _activeWildfires.Clear();
            CarveWildfireByPonds(wf, _activeWildfires, out _);
            if (_activeWildfires.Count == 0) return;

            float mx = horiz ? wf.Pos : (spanStart + spanEnd) * 0.5f;
            float my = horiz ? (spanStart + spanEnd) * 0.5f : wf.Pos;
            string msg = "[리스크] 대형 산불 화선 발생! 맵 끝까지 이동하며 닿는 개체를 태웁니다!";
            AddChronicle("재난", msg, mx, my);
            SetRiskBanner(msg, 170);
        }

        private void TriggerPlagueOutbreak()
        {
            int infected = 0;
            float fx = _config.WorldWidth * 0.5f, fy = _config.WorldHeight * 0.5f;
            for (int attempt = 0; attempt < 40 && infected < 5 && _organisms.Count > 0; attempt++)
            {
                var o = _organisms[_rng.Next(_organisms.Count)];
                if (!o.IsAlive || o.PlagueTicks > 0) continue;
                if (o.Species == EcoSpecies.Prey || o.Species == EcoSpecies.Predator)
                {
                    o.PlagueTicks = 420;
                    o.ActiveSkillName = "전염병 감염!";
                    o.ActiveSkillDisplayTicks = 50;
                    if (infected == 0) { fx = o.X; fy = o.Y; }
                    AddShockwaveFx(o.X, o.Y, 40f, 22, 1);
                    infected++;
                }
            }
            if (infected > 0)
            {
                string msg = $"[리스크] 초록 전염병 창궐({infected}기 감염)! 섭취 시 상위 포식자도 전염됩니다!";
                AddChronicle("재난", msg, fx, fy);
                SetRiskBanner(msg, 170);
            }
        }
    }
}
