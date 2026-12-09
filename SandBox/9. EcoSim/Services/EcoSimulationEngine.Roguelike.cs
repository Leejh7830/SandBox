using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using GateHelper.EcoSim.Models;

namespace GateHelper.EcoSim.Services
{
    public sealed partial class EcoSimulationEngine
    {
        public const int RoguelikeFirstCardTick = 880;       // 2년차 1월 첫 분기 시작
        public const int RoguelikeCardIntervalTicks = 1760;  // 이후 2년마다 분기 발생
        public const int RoguelikeFirstEpochTick = 7920;     // 10년차 1월 첫 대재앙 (CurrentYear = 1 + 7920/880 = 10)
        public const int RoguelikeEpochIntervalTicks = 8800; // 이후 10년마다(20, 30년차...) 대재앙 + 유물 획득
        public const int EpochDurationTicks = 880;           // 대재앙 지속 기간 (1년)
        public const int DestinyDiceCooldownTicks = 880;     // 운명의 주사위 쿨타임 (1년)
        public const int RoguelikeVictoryYear = 40;          // 40년 4종족 평화 유지 목표
        public const double ObserverSpawnCooldownSeconds = 10.0;

        public bool IsRoguelikeMode { get; private set; }
        private DateTime _lastObserverSpawnUtc = DateTime.MinValue;

        public double EffectiveObserverSpawnCooldownSeconds => HasRelic(EcoRelicId.Hourglass) ? 7.0 : ObserverSpawnCooldownSeconds;

        public int ObserverSpawnCooldownRemainingSeconds
        {
            get
            {
                if (!IsRoguelikeMode || _lastObserverSpawnUtc == DateTime.MinValue) return 0;
                double rem = EffectiveObserverSpawnCooldownSeconds - (DateTime.UtcNow - _lastObserverSpawnUtc).TotalSeconds;
                return rem > 0.05 ? (int)Math.Ceiling(rem) : 0;
            }
        }

        public bool ShouldDoubleObserverSpawn()
        {
            return IsRoguelikeMode && HasRelic(EcoRelicId.EarthBlessing) && _rng.NextDouble() < 0.35;
        }

        public bool TryConsumeObserverSpawn(float wx, float wy, string label)
        {
            if (!IsRoguelikeMode) return true;
            int rem = ObserverSpawnCooldownRemainingSeconds;
            if (rem > 0)
            {
                SetRoguelikeNotice($"[개입 대기] {rem}초 후 다시 소환할 수 있습니다.", 55);
                return false;
            }
            _lastObserverSpawnUtc = DateTime.UtcNow;
            AddShockwaveFx(wx, wy, 52f, 22, 1);
            SetRoguelikeNotice($"[관찰자 개입] {label} 소환! (쿨타임 {(int)EffectiveObserverSpawnCooldownSeconds}초)", 85);
            return true;
        }

        public int RoguelikeRound { get; private set; }
        public int RoguelikeNextCardTick { get; private set; }
        public int RoguelikeNextEpochTick { get; private set; }
        public EcoEpochType ActiveEpoch { get; private set; }
        public int ActiveEpochTicks { get; private set; }
        public bool PendingEpochChoice { get; private set; }
        public bool SeedOfLifeUsed { get; private set; }
        public int DestinyDiceCooldownTicksLeft { get; private set; }
        public EcoSpecies WeakestSpeciesCache { get; private set; } = EcoSpecies.Prey;
        public EcoObserverCardKind CurrentRoundKind { get; private set; }
        public bool PendingRoguelikeCard { get; private set; }
        public bool PendingRoguelikeResult { get; private set; }
        public bool RoguelikeVictory { get; private set; }
        public bool RoguelikeEndless { get; private set; }
        public EcoSpecies? ExtinctSpecies { get; private set; }
        public string RoguelikeNotice { get; private set; }
        public int RoguelikeNoticeTicks { get; private set; }

        private int _consecutiveSameKind;
        private EcoObserverCardKind _lastRoundKind = EcoObserverCardKind.Blessing;
        private int _epochSubTimer;
        private int _epochInvasionToggle;

        private readonly EcoSpeciesModifier[] _speciesMods = new[]
        {
            new EcoSpeciesModifier(),
            new EcoSpeciesModifier(),
            new EcoSpeciesModifier(),
            new EcoSpeciesModifier()
        };

        private readonly List<EcoObserverCard> _currentRoguelikeChoices = new List<EcoObserverCard>(3);
        private readonly List<EcoEpochCard> _currentEpochChoices = new List<EcoEpochCard>(3);
        private readonly List<EcoRelicId> _ownedRelics = new List<EcoRelicId>(8);
        private readonly List<string> _roguelikeCardLog = new List<string>(40);
        private readonly List<EcoShockwaveFx> _shockwaveFxs = new List<EcoShockwaveFx>(32);

        public IReadOnlyList<EcoObserverCard> CurrentRoguelikeChoices => _currentRoguelikeChoices;
        public IReadOnlyList<EcoEpochCard> CurrentEpochChoices => _currentEpochChoices;
        public IReadOnlyList<EcoRelicId> OwnedRelics => _ownedRelics;
        public IReadOnlyList<string> RoguelikeCardLog => _roguelikeCardLog;
        public IReadOnlyList<EcoShockwaveFx> ShockwaveFxs => _shockwaveFxs;

        public bool HasRelic(EcoRelicId relic)
        {
            for (int i = 0; i < _ownedRelics.Count; i++)
            {
                if (_ownedRelics[i] == relic) return true;
            }
            return false;
        }

        public bool CanUseDestinyDice => IsRoguelikeMode && HasRelic(EcoRelicId.DestinyDice) && DestinyDiceCooldownTicksLeft <= 0;

        public bool TryUseDestinyDice()
        {
            if (!CanUseDestinyDice) return false;
            DestinyDiceCooldownTicksLeft = DestinyDiceCooldownTicks;
            EcoSpecies sp = (EcoSpecies)_rng.Next(4);
            int cnt = sp == EcoSpecies.Prey ? 8 : (sp == EcoSpecies.Predator ? 3 : 2);
            float cx = _config.WorldWidth * RandomRange(0.25f, 0.75f);
            float cy = _config.WorldHeight * RandomRange(0.25f, 0.75f);
            int spawned = 0;
            for (int i = 0; i < cnt && _organisms.Count < _config.MaxOrganismCount; i++)
            {
                var o = SpawnDefaultOrganism(sp, ClampWorldX(cx + RandomRange(-110f, 110f)), ClampWorldY(cy + RandomRange(-90f, 90f)));
                if (o != null)
                {
                    o.AgeTicks = AdultAgeTicks;
                    o.Energy = o.MaxEnergy;
                    spawned++;
                }
            }
            AddShockwaveFx(cx, cy, 130f, 34, 4);
            string msg = $"[운명의 주사위] {GetSpeciesShortName(sp)} {spawned}기 무작위 투하! (쿨타임 1년)";
            AddChronicle("유물", msg, cx, cy);
            SetRoguelikeNotice(msg, 125);
            return true;
        }

        public EcoSpeciesModifier GetSpeciesMod(EcoSpecies sp) => _speciesMods[(int)sp];

        private bool IsSpeciesEvoUnlocked(EcoSpecies sp, int requiredTicks) => TickCount >= requiredTicks;

        public static string GetSpeciesKoreanName(EcoSpecies sp)
        {
            switch (sp)
            {
                case EcoSpecies.Prey: return "토끼(초식)";
                case EcoSpecies.Predator: return "여우(육식)";
                case EcoSpecies.Bear: return "곰(최상위)";
                case EcoSpecies.Human: return "인간(문명)";
                default: return sp.ToString();
            }
        }

        public static string GetSpeciesShortName(EcoSpecies sp)
        {
            switch (sp)
            {
                case EcoSpecies.Prey: return "토끼";
                case EcoSpecies.Predator: return "여우";
                case EcoSpecies.Bear: return "곰";
                case EcoSpecies.Human: return "인간";
                default: return sp.ToString();
            }
        }

        public int GetSpeciesCount(EcoSpecies sp)
        {
            switch (sp)
            {
                case EcoSpecies.Prey: return PreyCount;
                case EcoSpecies.Predator: return PredatorCount;
                case EcoSpecies.Bear: return BearCount;
                case EcoSpecies.Human: return HumanCount;
                default: return 0;
            }
        }

        public void StartObserverRoguelikeRun()
        {
            StopPlayerMode();
            Reset();

            IsRoguelikeMode = true;
            RoguelikeRound = 0;
            RoguelikeNextCardTick = RoguelikeFirstCardTick;
            RoguelikeNextEpochTick = RoguelikeFirstEpochTick;
            ActiveEpoch = EcoEpochType.None;
            ActiveEpochTicks = 0;
            PendingEpochChoice = false;
            SeedOfLifeUsed = false;
            DestinyDiceCooldownTicksLeft = 0;
            _epochSubTimer = 0;
            _epochInvasionToggle = 0;
            PendingRoguelikeCard = false;
            PendingRoguelikeResult = false;
            RoguelikeVictory = false;
            RoguelikeEndless = false;
            ExtinctSpecies = null;
            _consecutiveSameKind = 0;
            _lastObserverSpawnUtc = DateTime.MinValue;

            for (int i = 0; i < _speciesMods.Length; i++) _speciesMods[i].Reset();
            _currentRoguelikeChoices.Clear();
            _currentEpochChoices.Clear();
            _ownedRelics.Clear();
            _roguelikeCardLog.Clear();
            _shockwaveFxs.Clear();

            AddChronicle("평화", $"관찰자 로그라이크 시작! 목표: 4종족 멸종 없이 {RoguelikeVictoryYear}년 평화 유지");
            SetRoguelikeNotice($"[평화 유지] 4종족 모두 공존하며 {RoguelikeVictoryYear}년을 버텨내세요!", 150);
        }

        public void StopRoguelikeRun()
        {
            ResetRoguelikeStateOnly();
        }

        public void ContinueRoguelikeEndless()
        {
            RoguelikeEndless = true;
            PendingRoguelikeResult = false;
            AddChronicle("승리", $"{RoguelikeVictoryYear}년 평화 유지 달성! 무한 관찰 모드 돌입");
            SetRoguelikeNotice($"[승리] {RoguelikeVictoryYear}년 평화 달성! 무한 모드로 계속 관찰합니다.", 150);
        }

        private void ResetRoguelikeStateOnly()
        {
            IsRoguelikeMode = false;
            PendingRoguelikeCard = false;
            PendingEpochChoice = false;
            PendingRoguelikeResult = false;
            RoguelikeVictory = false;
            RoguelikeEndless = false;
            ExtinctSpecies = null;
            RoguelikeRound = 0;
            ActiveEpoch = EcoEpochType.None;
            ActiveEpochTicks = 0;
            SeedOfLifeUsed = false;
            DestinyDiceCooldownTicksLeft = 0;
            RoguelikeNotice = null;
            RoguelikeNoticeTicks = 0;
            _currentRoguelikeChoices.Clear();
            _currentEpochChoices.Clear();
            _ownedRelics.Clear();
            _roguelikeCardLog.Clear();
            _shockwaveFxs.Clear();
            for (int i = 0; i < _speciesMods.Length; i++) _speciesMods[i].Reset();
        }

        private void SetRoguelikeNotice(string msg, int ticks = 120)
        {
            RoguelikeNotice = msg;
            RoguelikeNoticeTicks = ticks;
        }

        private void AddShockwaveFx(float x, float y, float radius, int ticks, int kind)
        {
            if (_shockwaveFxs.Count >= 32) _shockwaveFxs.RemoveAt(0);
            _shockwaveFxs.Add(new EcoShockwaveFx(x, y, radius, ticks, kind));
        }

        private void StepRoguelike()
        {
            for (int i = _shockwaveFxs.Count - 1; i >= 0; i--)
            {
                var fx = _shockwaveFxs[i];
                fx.TicksLeft--;
                if (fx.TicksLeft <= 0) _shockwaveFxs.RemoveAt(i);
                else _shockwaveFxs[i] = fx;
            }

            if (RoguelikeNoticeTicks > 0)
            {
                RoguelikeNoticeTicks--;
                if (RoguelikeNoticeTicks == 0) RoguelikeNotice = null;
            }

            if (!IsRoguelikeMode) return;

            WeakestSpeciesCache = GetWeakestSpecies();
            if (DestinyDiceCooldownTicksLeft > 0) DestinyDiceCooldownTicksLeft--;

            // 진행 중인 10년차 대재앙(1년 지속) 주기 효과 처리
            if (ActiveEpoch != EcoEpochType.None && ActiveEpochTicks > 0)
            {
                ActiveEpochTicks--;
                _epochSubTimer++;
                switch (ActiveEpoch)
                {
                    case EcoEpochType.VolcanicAsh:
                        if (_epochSubTimer >= 220) { _epochSubTimer = 0; TriggerWildfireLine(); }
                        break;
                    case EcoEpochType.GreatPlague:
                        if (_epochSubTimer >= 230) { _epochSubTimer = 0; TriggerPlagueOutbreak(); }
                        break;
                    case EcoEpochType.GreatStorm:
                        if (_epochSubTimer >= 220) { _epochSubTimer = 0; TriggerTornado(); }
                        if (ActiveEpochTicks == 440) TryTriggerPondFlood();
                        break;
                    case EcoEpochType.GreatInvasion:
                        if (_epochSubTimer >= 220)
                        {
                            _epochSubTimer = 0;
                            _epochInvasionToggle++;
                            TriggerMigratingHerdOfSpecies((_epochInvasionToggle % 2 == 0) ? EcoSpecies.Bear : EcoSpecies.Human);
                        }
                        break;
                    case EcoEpochType.GreatFamine:
                        if (ActiveEpochTicks == 440) TryTriggerPondDrought();
                        break;
                }

                if (ActiveEpochTicks == 0)
                {
                    string endName = GetEpochKoreanName(ActiveEpoch);
                    ActiveEpoch = EcoEpochType.None;
                    SetRiskBanner($"[대재앙 종료] 1년간의 [{endName}]을(를) 견뎌냈습니다!", 145);
                }
            }

            // 4종족 중 1종이라도 멸종 시 생태계 균형 붕괴 (유물 [생명의 씨앗] 보유 시 1회 긴급 구원)
            if (TickCount >= 30 && !PendingRoguelikeResult)
            {
                EcoSpecies? deadSp = null;
                if (PreyCount == 0) deadSp = EcoSpecies.Prey;
                else if (PredatorCount == 0) deadSp = EcoSpecies.Predator;
                else if (BearCount == 0) deadSp = EcoSpecies.Bear;
                else if (HumanCount == 0) deadSp = EcoSpecies.Human;

                if (deadSp.HasValue)
                {
                    if (HasRelic(EcoRelicId.SeedOfLife) && !SeedOfLifeUsed)
                    {
                        SeedOfLifeUsed = true;
                        EcoSpecies sp = deadSp.Value;
                        int rescueCnt = sp == EcoSpecies.Prey ? 8 : (sp == EcoSpecies.Predator ? 3 : 2);
                        float cx = _config.WorldWidth * 0.5f;
                        float cy = _config.WorldHeight * 0.5f;
                        for (int i = 0; i < rescueCnt && _organisms.Count < _config.MaxOrganismCount; i++)
                        {
                            var r = SpawnDefaultOrganism(sp, ClampWorldX(cx + RandomRange(-200f, 200f)), ClampWorldY(cy + RandomRange(-150f, 150f)));
                            if (r != null) { r.AgeTicks = AdultAgeTicks; r.Energy = r.MaxEnergy; }
                        }
                        RecountAndRecordSnapshot(forceRecord: false);
                        AddShockwaveFx(cx, cy, 240f, 45, 1);
                        string msg = $"[생명의 씨앗 발동!] {GetSpeciesShortName(sp)} 멸종을 1회 방어하고 {rescueCnt}기를 긴급 구원했습니다!";
                        AddChronicle("유물", msg, cx, cy);
                        SetRoguelikeNotice(msg, 170);
                    }
                    else
                    {
                        ExtinctSpecies = deadSp.Value;
                        RoguelikeVictory = false;
                        PendingRoguelikeResult = true;
                        AddChronicle("붕괴", $"{GetSpeciesKoreanName(deadSp.Value)} 멸종으로 생태계 평화 붕괴 ({CurrentYear}년 {CurrentMonth}월)");
                        return;
                    }
                }
            }

            // 40년 4종족 공존 달성 (승리)
            if (!RoguelikeEndless && !RoguelikeVictory && CurrentYear >= RoguelikeVictoryYear)
            {
                RoguelikeVictory = true;
                PendingRoguelikeResult = true;
                AddChronicle("승리", $"4종족 공존 성공! {RoguelikeVictoryYear}년 평화 유지 달성!");
                return;
            }

            // 10년 주기 대재앙 선택 + 랜덤 유물 획득 (10, 20, 30년차...)
            if (TickCount >= RoguelikeNextEpochTick && !PendingEpochChoice && !PendingRoguelikeCard)
            {
                RoguelikeNextEpochTick += RoguelikeEpochIntervalTicks;
                if (RoguelikeNextCardTick <= TickCount + 20)
                {
                    RoguelikeNextCardTick += RoguelikeCardIntervalTicks;
                }
                OfferEpochChoices();
                return;
            }

            // 2년 주기 이로운 / 해로운 분기 카드 선택
            if (TickCount >= RoguelikeNextCardTick && !PendingRoguelikeCard && !PendingEpochChoice)
            {
                RoguelikeNextCardTick += RoguelikeCardIntervalTicks;
                OfferObserverCards();
            }
        }

        private void OfferObserverCards()
        {
            RoguelikeRound++;
            _currentRoguelikeChoices.Clear();

            // 이로운 라운드 vs 해로운 라운드 랜덤 결정 (3연속 동일 타입 방지)
            EcoObserverCardKind kind;
            if (_consecutiveSameKind >= 2)
            {
                kind = _lastRoundKind == EcoObserverCardKind.Blessing
                    ? EcoObserverCardKind.Calamity
                    : EcoObserverCardKind.Blessing;
            }
            else
            {
                kind = _rng.NextDouble() < 0.50 ? EcoObserverCardKind.Blessing : EcoObserverCardKind.Calamity;
            }

            if (kind == _lastRoundKind) _consecutiveSameKind++;
            else { _lastRoundKind = kind; _consecutiveSameKind = 1; }
            CurrentRoundKind = kind;

            var pool = kind == EcoObserverCardKind.Blessing ? BuildBlessingPool() : BuildCalamityPool();
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                var tmp = pool[i];
                pool[i] = pool[j];
                pool[j] = tmp;
            }

            int take = Math.Min(3, pool.Count);
            for (int i = 0; i < take; i++)
            {
                _currentRoguelikeChoices.Add(pool[i]);
            }
            PendingRoguelikeCard = _currentRoguelikeChoices.Count > 0;
        }

        private EcoSpecies GetWeakestSpecies()
        {
            // 종별 기준 개체수 대비 비율이 가장 낮은(멸종 위험이 가장 큰) 종족 계산
            float[] ratios =
            {
                PreyCount / 40f,
                PredatorCount / 16f,
                BearCount / 5f,
                HumanCount / 5f
            };
            int best = 0;
            for (int i = 1; i < 4; i++)
            {
                if (ratios[i] < ratios[best]) best = i;
            }
            return (EcoSpecies)best;
        }

        private EcoSpecies GetStrongestSpecies()
        {
            float[] ratios =
            {
                PreyCount / 40f,
                PredatorCount / 16f,
                BearCount / 5f,
                HumanCount / 5f
            };
            int best = 0;
            for (int i = 1; i < 4; i++)
            {
                if (ratios[i] > ratios[best]) best = i;
            }
            return (EcoSpecies)best;
        }

        private List<EcoObserverCard> BuildBlessingPool()
        {
            EcoSpecies weakest = GetWeakestSpecies();
            Color g1 = Color.FromArgb(34, 197, 94);
            Color g2 = Color.FromArgb(56, 189, 248);
            Color g3 = Color.FromArgb(250, 204, 21);

            return new List<EcoObserverCard>
            {
                new EcoObserverCard { Id = EcoObserverCardId.BlessAbundance, Kind = EcoObserverCardKind.Blessing, BadgeText = "이로운 축복", Title = "대지의 풍요", EffectText = "맵 전역에 새싹 55개 즉시 생성 + 토끼 먹이 회복 +15%", CautionText = "초식 먹이 기반을 안정화합니다.", AccentColor = g1 },
                new EcoObserverCard { Id = EcoObserverCardId.BlessPreyShield, Kind = EcoObserverCardKind.Blessing, BadgeText = "이로운 축복", Title = "초식 보호령", EffectText = "토끼 이동속도 +12% · 최대 체력 +15%", CautionText = "여우 과포식으로 인한 토끼 멸종을 방어합니다.", AccentColor = g2 },
                new EcoObserverCard { Id = EcoObserverCardId.BlessPredSurvival, Kind = EcoObserverCardKind.Blessing, BadgeText = "이로운 축복", Title = "여우 생존 본능", EffectText = "여우 최대 체력 +20% · 먹이 회복 +20%", CautionText = "여우의 아사 및 상위 포식자 도태를 완화합니다.", AccentColor = g1 },
                new EcoObserverCard { Id = EcoObserverCardId.BlessBearHibernation, Kind = EcoObserverCardKind.Blessing, BadgeText = "이로운 축복", Title = "곰 동면의 축복", EffectText = "곰 최대 체력 +18% · 겨울 대사 소모 -25%", CautionText = "곰의 겨울철·전투 생존력을 높입니다.", AccentColor = g3 },
                new EcoObserverCard { Id = EcoObserverCardId.BlessHumanRevival, Kind = EcoObserverCardKind.Blessing, BadgeText = "이로운 축복", Title = "인간 마을 부흥", EffectText = "인간 체력 +20% · 공격 +15% · 전원 나무2/돌2 보급", CautionText = "인간 정착과 오두막 건설을 돕습니다.", AccentColor = g3 },
                new EcoObserverCard { Id = EcoObserverCardId.BlessRescueWeakest, Kind = EcoObserverCardKind.Blessing, BadgeText = "긴급 균형", Title = $"약자 구원 ({GetSpeciesShortName(weakest)})", EffectText = $"현재 가장 위태로운 {GetSpeciesShortName(weakest)}에 지원 개체 합류 + 전원 회복", CautionText = "멸종 직전 종족을 즉시 구출합니다.", AccentColor = g2 },
                new EcoObserverCard { Id = EcoObserverCardId.BlessSpringPeace, Kind = EcoObserverCardKind.Blessing, BadgeText = "이로운 축복", Title = "평화의 봄바람", EffectText = "전 종족 체력 40% 즉시 회복 + 모든 출혈/스턴 해제", CautionText = "생태계 전체의 피로도를 일괄 회복합니다.", AccentColor = g1 },
                new EcoObserverCard { Id = EcoObserverCardId.BlessMildClimate, Kind = EcoObserverCardKind.Blessing, BadgeText = "이로운 축복", Title = "온화한 기후", EffectText = "전 종족 겨울 대사 소모 -20% 영구 완화", CautionText = "혹한기 연쇄 아사를 예방합니다.", AccentColor = g2 },
                new EcoObserverCard { Id = EcoObserverCardId.BlessBalancedBirth, Kind = EcoObserverCardKind.Blessing, BadgeText = "이로운 축복", Title = $"조화로운 번식 ({GetSpeciesShortName(weakest)})", EffectText = $"위기 종족({GetSpeciesShortName(weakest)}) 번식 에너지 조건 -18% 완화", CautionText = "자연 번식으로 개체수를 회복시킵니다.", AccentColor = g3 },
                new EcoObserverCard { Id = EcoObserverCardId.BlessEliteGuardian, Kind = EcoObserverCardKind.Blessing, BadgeText = "이로운 축복", Title = $"수호 정예 ({GetSpeciesShortName(weakest)})", EffectText = $"{GetSpeciesShortName(weakest)}에 Lv.7 강인한 정예 개체 1기 즉시 합류", CautionText = "소수 종족의 핵심 생존 개체를 확보합니다.", AccentColor = g3 }
            };
        }

        private List<EcoObserverCard> BuildCalamityPool()
        {
            EcoSpecies strongest = GetStrongestSpecies();
            Color r1 = Color.FromArgb(239, 68, 68);
            Color r2 = Color.FromArgb(249, 115, 22);
            Color r3 = Color.FromArgb(168, 85, 247);

            return new List<EcoObserverCard>
            {
                new EcoObserverCard { Id = EcoObserverCardId.CalamityPredFrenzy, Kind = EcoObserverCardKind.Calamity, BadgeText = "해로운 시련", Title = "포식자 광란", EffectText = "여우 이동속도 +25% · 공격력 +35% 폭주", CautionText = "주의: 토끼 개체수가 급감할 수 있습니다!", AccentColor = r1 },
                new EcoObserverCard { Id = EcoObserverCardId.CalamityBearRampage, Kind = EcoObserverCardKind.Calamity, BadgeText = "해로운 시련", Title = "거대 곰 폭주", EffectText = "곰 공격력 +35% · 체력 +25% + 야생 곰 2마리 출현", CautionText = "주의: 인간과 여우가 크게 위협받습니다!", AccentColor = r2 },
                new EcoObserverCard { Id = EcoObserverCardId.CalamityHumanCrusade, Kind = EcoObserverCardKind.Calamity, BadgeText = "해로운 시련", Title = "인간 토벌령", EffectText = "인간 공격력 +35% + 궁수 사냥꾼 2명 출현", CautionText = "주의: 곰과 여우의 생존이 위태로워집니다!", AccentColor = r2 },
                new EcoObserverCard { Id = EcoObserverCardId.CalamityPreySwarm, Kind = EcoObserverCardKind.Calamity, BadgeText = "해로운 시련", Title = "토끼 대폭발", EffectText = "토끼 번식 조건 -25% + 토끼 25마리 즉시 출현", CautionText = "주의: 식량 고갈 및 여우 폭증 연쇄를 부릅니다!", AccentColor = r3 },
                new EcoObserverCard { Id = EcoObserverCardId.CalamityDrought, Kind = EcoObserverCardKind.Calamity, BadgeText = "해로운 시련", Title = "대가뭄 도래", EffectText = "맵 위 먹이 50% 즉시 소멸 + 토끼 먹이 회복 -20%", CautionText = "주의: 초식 붕괴 시 먹이사슬 전체가 흔들립니다!", AccentColor = r2 },
                new EcoObserverCard { Id = EcoObserverCardId.CalamityFrostCurse, Kind = EcoObserverCardKind.Calamity, BadgeText = "해로운 시련", Title = "혹한의 저주", EffectText = "전 종족 겨울 대사 소모 +35% 증가", CautionText = "주의: 겨울철 아사 위험이 크게 커집니다!", AccentColor = r3 },
                new EcoObserverCard { Id = EcoObserverCardId.CalamityBloodlust, Kind = EcoObserverCardKind.Calamity, BadgeText = "해로운 시련", Title = "피의 갈증", EffectText = "전 종족 공격력 +30% · 최대 체력 -12%", CautionText = "주의: 전투 치사율이 전반적으로 높아집니다!", AccentColor = r1 },
                new EcoObserverCard { Id = EcoObserverCardId.CalamityAlphaLord, Kind = EcoObserverCardKind.Calamity, BadgeText = "해로운 시련", Title = "알파 군주 강림", EffectText = "맵 중앙에 알파 곰 보스 1기 즉시 강림!", CautionText = "주의: 보스의 광역 할퀴기가 주변을 초토화합니다!", AccentColor = r3 },
                new EcoObserverCard { Id = EcoObserverCardId.CalamityPlagueTop, Kind = EcoObserverCardKind.Calamity, BadgeText = "해로운 시련", Title = $"생태계 역병 ({GetSpeciesShortName(strongest)})", EffectText = $"가장 번성한 {GetSpeciesShortName(strongest)} 전원 현재 체력 45% 감소", CautionText = "강세 종족을 약화시키지만 연쇄 타격 주의!", AccentColor = r1 },
                new EcoObserverCard { Id = EcoObserverCardId.CalamityFamineWind, Kind = EcoObserverCardKind.Calamity, BadgeText = "해로운 시련", Title = "기근의 바람", EffectText = "전 종족 먹이 회복량 -18% 감소", CautionText = "주의: 사냥 효율 저하로 포식자 아사 위험 증가!", AccentColor = r2 }
            };
        }

        public void ApplyRoguelikeCard(int choiceIndex)
        {
            if (!PendingRoguelikeCard || choiceIndex < 0 || choiceIndex >= _currentRoguelikeChoices.Count) return;

            var card = _currentRoguelikeChoices[choiceIndex];
            PendingRoguelikeCard = false;

            float cx = _config.WorldWidth * 0.5f;
            float cy = _config.WorldHeight * 0.5f;

            switch (card.Id)
            {
                case EcoObserverCardId.BlessAbundance:
                    for (int i = 0; i < 55 && _foods.Count < _config.MaxFoodCount; i++) SpawnRandomFood();
                    Mod(EcoSpecies.Prey).FoodGainMult = Math.Min(2.4f, Mod(EcoSpecies.Prey).FoodGainMult + 0.15f);
                    AddShockwaveFx(cx, cy, 180f, 35, 1);
                    break;

                case EcoObserverCardId.BlessPreyShield:
                    Mod(EcoSpecies.Prey).SpeedMult = Math.Min(2.0f, Mod(EcoSpecies.Prey).SpeedMult + 0.12f);
                    BoostSpeciesMaxHp(EcoSpecies.Prey, 0.15f);
                    AddShockwaveFx(cx, cy, 150f, 30, 3);
                    break;

                case EcoObserverCardId.BlessPredSurvival:
                    BoostSpeciesMaxHp(EcoSpecies.Predator, 0.20f);
                    Mod(EcoSpecies.Predator).FoodGainMult = Math.Min(2.4f, Mod(EcoSpecies.Predator).FoodGainMult + 0.20f);
                    AddShockwaveFx(cx, cy, 150f, 30, 1);
                    break;

                case EcoObserverCardId.BlessBearHibernation:
                    BoostSpeciesMaxHp(EcoSpecies.Bear, 0.18f);
                    Mod(EcoSpecies.Bear).WinterCostMult = Math.Max(0.35f, Mod(EcoSpecies.Bear).WinterCostMult - 0.25f);
                    AddShockwaveFx(cx, cy, 150f, 30, 3);
                    break;

                case EcoObserverCardId.BlessHumanRevival:
                    BoostSpeciesMaxHp(EcoSpecies.Human, 0.20f);
                    Mod(EcoSpecies.Human).DamageMult = Math.Min(2.6f, Mod(EcoSpecies.Human).DamageMult + 0.15f);
                    for (int i = 0; i < _organisms.Count; i++)
                    {
                        var o = _organisms[i];
                        if (o.IsAlive && o.Species == EcoSpecies.Human)
                        {
                            o.WoodCount = Math.Min(MaxInventoryStack, o.WoodCount + 2);
                            o.StoneCount = Math.Min(MaxInventoryStack, o.StoneCount + 2);
                        }
                    }
                    AddShockwaveFx(cx, cy, 160f, 30, 4);
                    break;

                case EcoObserverCardId.BlessRescueWeakest:
                {
                    EcoSpecies w = GetWeakestSpecies();
                    int addCnt = w == EcoSpecies.Prey ? 8 : (w == EcoSpecies.Predator ? 3 : 2);
                    for (int i = 0; i < addCnt && _organisms.Count < _config.MaxOrganismCount; i++)
                    {
                        var spawned = SpawnDefaultOrganism(w, ClampWorldX(cx + RandomRange(-260f, 260f)), ClampWorldY(cy + RandomRange(-180f, 180f)));
                        if (spawned != null) { spawned.AgeTicks = AdultAgeTicks; spawned.Energy = spawned.MaxEnergy; }
                    }
                    for (int i = 0; i < _organisms.Count; i++)
                    {
                        var o = _organisms[i];
                        if (o.IsAlive && o.Species == w) o.Energy = Math.Min(o.MaxEnergy, o.Energy + o.MaxEnergy * 0.45f);
                    }
                    AddShockwaveFx(cx, cy, 190f, 38, 1);
                    break;
                }

                case EcoObserverCardId.BlessSpringPeace:
                    for (int i = 0; i < _organisms.Count; i++)
                    {
                        var o = _organisms[i];
                        if (!o.IsAlive) continue;
                        o.Energy = Math.Min(o.MaxEnergy, o.Energy + o.MaxEnergy * 0.40f);
                        o.BleedTicks = 0;
                        o.StunTicks = 0;
                        o.PlagueTicks = 0;
                    }
                    AddShockwaveFx(cx, cy, 220f, 40, 1);
                    break;

                case EcoObserverCardId.BlessMildClimate:
                    for (int i = 0; i < 4; i++) _speciesMods[i].WinterCostMult = Math.Max(0.35f, _speciesMods[i].WinterCostMult - 0.20f);
                    AddShockwaveFx(cx, cy, 180f, 35, 3);
                    break;

                case EcoObserverCardId.BlessBalancedBirth:
                {
                    EcoSpecies w = GetWeakestSpecies();
                    Mod(w).ReproThresholdMult = Math.Max(0.55f, Mod(w).ReproThresholdMult - 0.18f);
                    AddShockwaveFx(cx, cy, 160f, 30, 4);
                    break;
                }

                case EcoObserverCardId.BlessEliteGuardian:
                {
                    EcoSpecies w = GetWeakestSpecies();
                    var elite = SpawnDefaultOrganism(w, ClampWorldX(cx + RandomRange(-140f, 140f)), ClampWorldY(cy + RandomRange(-100f, 100f)));
                    if (elite != null)
                    {
                        elite.AgeTicks = AdultAgeTicks;
                        elite.Level = 7;
                        elite.MaxEnergy *= 1.45f;
                        elite.Energy = elite.MaxEnergy;
                        if (w == EcoSpecies.Human) elite.Kills = 3;
                        AddShockwaveFx(elite.X, elite.Y, 90f, 32, 4);
                    }
                    break;
                }

                // ===== 해로운 시련 카드 =====
                case EcoObserverCardId.CalamityPredFrenzy:
                    Mod(EcoSpecies.Predator).SpeedMult = Math.Min(2.2f, Mod(EcoSpecies.Predator).SpeedMult + 0.25f);
                    Mod(EcoSpecies.Predator).DamageMult = Math.Min(3.0f, Mod(EcoSpecies.Predator).DamageMult + 0.35f);
                    AddShockwaveFx(cx, cy, 180f, 38, 2);
                    break;

                case EcoObserverCardId.CalamityBearRampage:
                    Mod(EcoSpecies.Bear).DamageMult = Math.Min(3.0f, Mod(EcoSpecies.Bear).DamageMult + 0.35f);
                    BoostSpeciesMaxHp(EcoSpecies.Bear, 0.25f);
                    for (int i = 0; i < 2 && _organisms.Count < _config.MaxOrganismCount; i++)
                    {
                        var b = SpawnDefaultOrganism(EcoSpecies.Bear, ClampWorldX(cx + RandomRange(-260f, 260f)), ClampWorldY(cy + RandomRange(-180f, 180f)));
                        if (b != null) { b.AgeTicks = AdultAgeTicks; b.Energy = b.MaxEnergy; }
                    }
                    AddShockwaveFx(cx, cy, 190f, 40, 0);
                    break;

                case EcoObserverCardId.CalamityHumanCrusade:
                    Mod(EcoSpecies.Human).DamageMult = Math.Min(3.0f, Mod(EcoSpecies.Human).DamageMult + 0.35f);
                    for (int i = 0; i < 2 && _organisms.Count < _config.MaxOrganismCount; i++)
                    {
                        var h = SpawnDefaultOrganism(EcoSpecies.Human, ClampWorldX(cx + RandomRange(-240f, 240f)), ClampWorldY(cy + RandomRange(-160f, 160f)));
                        if (h != null) { h.AgeTicks = AdultAgeTicks; h.Kills = 3; h.Energy = h.MaxEnergy; }
                    }
                    AddShockwaveFx(cx, cy, 180f, 38, 0);
                    break;

                case EcoObserverCardId.CalamityPreySwarm:
                    Mod(EcoSpecies.Prey).ReproThresholdMult = Math.Max(0.50f, Mod(EcoSpecies.Prey).ReproThresholdMult - 0.25f);
                    for (int i = 0; i < 25 && _organisms.Count < _config.MaxOrganismCount; i++)
                    {
                        SpawnDefaultOrganism(EcoSpecies.Prey, ClampWorldX(cx + RandomRange(-450f, 450f)), ClampWorldY(cy + RandomRange(-320f, 320f)));
                    }
                    AddShockwaveFx(cx, cy, 200f, 36, 0);
                    break;

                case EcoObserverCardId.CalamityDrought:
                    for (int i = _foods.Count - 1; i >= 0; i -= 2) RemoveFoodSwapPop(i);
                    Mod(EcoSpecies.Prey).FoodGainMult = Math.Max(0.50f, Mod(EcoSpecies.Prey).FoodGainMult - 0.20f);
                    AddShockwaveFx(cx, cy, 220f, 40, 0);
                    break;

                case EcoObserverCardId.CalamityFrostCurse:
                    for (int i = 0; i < 4; i++) _speciesMods[i].WinterCostMult = Math.Min(2.4f, _speciesMods[i].WinterCostMult + 0.35f);
                    AddShockwaveFx(cx, cy, 220f, 40, 3);
                    break;

                case EcoObserverCardId.CalamityBloodlust:
                    for (int i = 0; i < 4; i++)
                    {
                        _speciesMods[i].DamageMult = Math.Min(3.0f, _speciesMods[i].DamageMult + 0.30f);
                        _speciesMods[i].MaxHpMult = Math.Max(0.55f, _speciesMods[i].MaxHpMult - 0.12f);
                    }
                    AddShockwaveFx(cx, cy, 200f, 38, 2);
                    break;

                case EcoObserverCardId.CalamityAlphaLord:
                    SpawnAlphaBearBoss();
                    AddShockwaveFx(cx, cy, 200f, 42, 4);
                    break;

                case EcoObserverCardId.CalamityPlagueTop:
                {
                    EcoSpecies s = GetStrongestSpecies();
                    for (int i = 0; i < _organisms.Count; i++)
                    {
                        var o = _organisms[i];
                        if (o.IsAlive && o.Species == s) o.Energy = Math.Max(8f, o.Energy * 0.55f);
                    }
                    AddShockwaveFx(cx, cy, 200f, 40, 2);
                    break;
                }

                case EcoObserverCardId.CalamityFamineWind:
                    for (int i = 0; i < 4; i++) _speciesMods[i].FoodGainMult = Math.Max(0.45f, _speciesMods[i].FoodGainMult - 0.18f);
                    AddShockwaveFx(cx, cy, 200f, 38, 0);
                    break;
            }

            string tag = card.Kind == EcoObserverCardKind.Blessing ? "축복" : "시련";
            _roguelikeCardLog.Add($"R{RoguelikeRound} [{tag}] {card.Title}");
            AddChronicle(tag, $"R{RoguelikeRound} [{card.Title}] 선택 — {card.EffectText}");
            SetRoguelikeNotice($"[{tag}] {card.Title} 적용!", 130);
            _currentRoguelikeChoices.Clear();
        }

        public string GetRoguelikeBuildSummary()
        {
            if (!IsRoguelikeMode) return "관찰자 로그라이크 모드가 꺼져 있습니다.";
            var sb = new StringBuilder();
            sb.AppendLine($"■ 목표: 4종족 멸종 없이 {RoguelikeVictoryYear}년 평화 유지 (현재 {CurrentYear}년 {CurrentMonth}월 · R{RoguelikeRound})");
            sb.AppendLine($"■ 현재 개체수: 토끼 {PreyCount} · 여우 {PredatorCount} · 곰 {BearCount} · 인간 {HumanCount}");
            if (ActiveEpoch != EcoEpochType.None && ActiveEpochTicks > 0)
            {
                sb.AppendLine($"■ 진행 중 대재앙: {GetEpochKoreanName(ActiveEpoch)} (남은 기간: {FormatDuration(ActiveEpochTicks)})");
            }
            sb.AppendLine();
            sb.AppendLine($"[보유 유물 ({_ownedRelics.Count}종)]");
            if (_ownedRelics.Count == 0) sb.AppendLine("  (10년차 대재앙 선택 후 랜덤 유물 획득)");
            else
            {
                for (int i = 0; i < _ownedRelics.Count; i++)
                {
                    var info = GetRelicInfo(_ownedRelics[i]);
                    string usedTag = (_ownedRelics[i] == EcoRelicId.SeedOfLife && SeedOfLifeUsed) ? " [사용됨]" : "";
                    sb.AppendLine($"  ★ {info.Name}{usedTag} — {info.Description}");
                }
            }
            sb.AppendLine();
            sb.AppendLine("[종족별 누적 세계 법칙 배율]");
            for (int i = 0; i < 4; i++)
            {
                var sp = (EcoSpecies)i;
                var m = _speciesMods[i];
                sb.AppendLine($"  • {GetSpeciesShortName(sp)}: 이속 {m.SpeedMult:P0} · 체력 {m.MaxHpMult:P0} · 공격 {m.DamageMult:P0} · 먹이 {m.FoodGainMult:P0} · 겨울소모 {m.WinterCostMult:P0}");
            }
            sb.AppendLine();
            sb.AppendLine("[선택한 분기 카드 기록]");
            if (_roguelikeCardLog.Count == 0) sb.AppendLine("  (아직 분기 카드 없음)");
            else
            {
                for (int i = 0; i < _roguelikeCardLog.Count; i++) sb.AppendLine("  " + _roguelikeCardLog[i]);
            }
            return sb.ToString();
        }

        private EcoSpeciesModifier Mod(EcoSpecies sp) => _speciesMods[(int)sp];

        private void BoostSpeciesMaxHp(EcoSpecies sp, float delta)
        {
            var m = Mod(sp);
            m.MaxHpMult = Math.Min(3.0f, m.MaxHpMult + delta);
            for (int i = 0; i < _organisms.Count; i++)
            {
                var o = _organisms[i];
                if (o.IsAlive && o.Species == sp)
                {
                    float gain = o.MaxEnergy * delta;
                    o.MaxEnergy += gain;
                    o.Energy = Math.Min(o.MaxEnergy, o.Energy + gain * 0.65f);
                }
            }
        }

        public string GetExtinctionDangerText()
        {
            if (HumanCount > 0 && HumanCount <= 2) return $"인간 {HumanCount}명 남음";
            if (BearCount > 0 && BearCount <= 2) return $"곰 {BearCount}마리 남음";
            if (PredatorCount > 0 && PredatorCount <= 3) return $"여우 {PredatorCount}마리 남음";
            if (PreyCount > 0 && PreyCount <= 10) return $"토끼 {PreyCount}마리 남음";
            return null;
        }

        public static string GetEpochKoreanName(EcoEpochType type)
        {
            switch (type)
            {
                case EcoEpochType.IceAge: return "빙하기";
                case EcoEpochType.VolcanicAsh: return "화산재의 해";
                case EcoEpochType.GreatPlague: return "전염병 대유행";
                case EcoEpochType.AncientLords: return "고대 군주 강림";
                case EcoEpochType.GreatStorm: return "폭풍의 해";
                case EcoEpochType.GreatInvasion: return "대침공의 해";
                case EcoEpochType.GreatFamine: return "대기근의 해";
                default: return "평온";
            }
        }

        public static EcoRelicInfo GetRelicInfo(EcoRelicId id)
        {
            switch (id)
            {
                case EcoRelicId.Hourglass:
                    return new EcoRelicInfo { Id = id, Name = "시간의 모래시계", Description = "관찰자 개입 소환 쿨타임 10초 → 7초 단축", AccentColor = Color.FromArgb(56, 189, 248) };
                case EcoRelicId.EarthBlessing:
                    return new EcoRelicInfo { Id = id, Name = "대지의 축복", Description = "관찰자 개입 소환 시 35% 확률로 2배 소환", AccentColor = Color.FromArgb(74, 222, 128) };
                case EcoRelicId.DestinyDice:
                    return new EcoRelicInfo { Id = id, Name = "운명의 주사위", Description = "상단 [주사위] 버튼 해금 (쿨타임 1년 · 랜덤 종족 무리 투하)", AccentColor = Color.FromArgb(192, 132, 252) };
                case EcoRelicId.SeedOfLife:
                    return new EcoRelicInfo { Id = id, Name = "생명의 씨앗", Description = "4종족 중 1종 멸종 시 1회 한정 자동 긴급 구원 (패배 방어)", AccentColor = Color.FromArgb(34, 197, 94) };
                case EcoRelicId.FireTalisman:
                    return new EcoRelicInfo { Id = id, Name = "소화의 부적", Description = "산불 화선 및 운석 화상 피해 50% 감소", AccentColor = Color.FromArgb(251, 146, 60) };
                case EcoRelicId.PurifyChalice:
                    return new EcoRelicInfo { Id = id, Name = "정화의 성배", Description = "초록 전염병 지속 피해 50% 감소", AccentColor = Color.FromArgb(45, 212, 191) };
                case EcoRelicId.CivProgress:
                    return new EcoRelicInfo { Id = id, Name = "문명 발전", Description = "인간이 채집·낚시로 얻는 나무·돌·고기 50% 증가", AccentColor = Color.FromArgb(250, 204, 21) };
                default:
                    return new EcoRelicInfo { Id = id, Name = "균형의 저울", Description = "현재 가장 위태로운 종족 이속 +10% · 에너지 소모 -15%", AccentColor = Color.FromArgb(129, 140, 248) };
            }
        }

        private void OfferEpochChoices()
        {
            _currentEpochChoices.Clear();
            var pool = new List<EcoEpochCard>
            {
                new EcoEpochCard { Type = EcoEpochType.IceAge, Title = "❄️ 빙하기", EffectText = "1년 내내 혹한의 겨울이 지속됩니다.", CautionText = "겨울 대사 소모 증가 및 식량 성장 급감!", AccentColor = Color.FromArgb(56, 189, 248) },
                new EcoEpochCard { Type = EcoEpochType.VolcanicAsh, Title = "🌋 화산재의 해", EffectText = "1년 동안 주기적으로 대형 산불 화선이 맵을 휩씁니다.", CautionText = "숲과 식물 전소 및 지속 화상 피해!", AccentColor = Color.FromArgb(249, 115, 22) },
                new EcoEpochCard { Type = EcoEpochType.GreatPlague, Title = "☣️ 전염병 대유행", EffectText = "1년 동안 주기적으로 초록 전염병이 재창궐합니다.", CautionText = "먹이사슬 상위 포식자까지 연쇄 감염!", AccentColor = Color.FromArgb(74, 222, 128) },
                new EcoEpochCard { Type = EcoEpochType.AncientLords, Title = "👑 고대 군주 강림", EffectText = "맵 좌우에 강력한 알파 곰 보스 2기가 동시 강림합니다.", CautionText = "보스 2기의 광역 할퀴기가 생태계를 위협합니다!", AccentColor = Color.FromArgb(168, 85, 247) },
                new EcoEpochCard { Type = EcoEpochType.GreatStorm, Title = "🌪️ 폭풍의 해", EffectText = "1년 동안 회오리바람이 빈발하고 연못 범람이 발생합니다.", CautionText = "개체 분산 및 스턴으로 사냥/생존 교란!", AccentColor = Color.FromArgb(148, 163, 184) },
                new EcoEpochCard { Type = EcoEpochType.GreatInvasion, Title = "⚔️ 대침공의 해", EffectText = "1년 동안 외래 곰 무리와 인간 무리가 번갈아 맵을 횡단합니다.", CautionText = "지나가는 토착 개체들이 무차별 사냥당합니다!", AccentColor = Color.FromArgb(239, 68, 68) },
                new EcoEpochCard { Type = EcoEpochType.GreatFamine, Title = "☀️ 대기근의 해", EffectText = "1년 동안 연못이 마르고 식물 자연 성장 속도가 절반으로 떨어집니다.", CautionText = "초식 붕괴 시 전 종족 연쇄 아사 위기!", AccentColor = Color.FromArgb(250, 204, 21) }
            };

            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                var tmp = pool[i]; pool[i] = pool[j]; pool[j] = tmp;
            }
            for (int i = 0; i < 3; i++) _currentEpochChoices.Add(pool[i]);
            PendingEpochChoice = true;
        }

        public EcoRelicInfo ApplyEpochChoice(int choiceIndex)
        {
            if (!PendingEpochChoice || _currentEpochChoices.Count == 0) return null;
            if (choiceIndex < 0 || choiceIndex >= _currentEpochChoices.Count) choiceIndex = 0;

            var chosen = _currentEpochChoices[choiceIndex];
            PendingEpochChoice = false;
            _currentEpochChoices.Clear();

            ActiveEpoch = chosen.Type;
            ActiveEpochTicks = EpochDurationTicks;
            _epochSubTimer = 0;

            // 대재앙 즉시 개시 효과
            switch (chosen.Type)
            {
                case EcoEpochType.IceAge:
                    CurrentSeason = EcoSeason.Winter;
                    break;
                case EcoEpochType.VolcanicAsh:
                    TriggerWildfireLine();
                    break;
                case EcoEpochType.GreatPlague:
                    TriggerPlagueOutbreak();
                    break;
                case EcoEpochType.AncientLords:
                {
                    var b1 = SpawnAlphaBearBoss();
                    if (b1 != null) { b1.X = _config.WorldWidth * 0.25f; b1.Y = _config.WorldHeight * 0.5f; b1.MaxEnergy = 1100f; b1.Energy = 1100f; }
                    var b2 = SpawnAlphaBearBoss();
                    if (b2 != null) { b2.X = _config.WorldWidth * 0.75f; b2.Y = _config.WorldHeight * 0.5f; b2.MaxEnergy = 1100f; b2.Energy = 1100f; }
                    break;
                }
                case EcoEpochType.GreatStorm:
                    TriggerTornado();
                    break;
                case EcoEpochType.GreatInvasion:
                    TriggerMigratingHerdOfSpecies(EcoSpecies.Bear);
                    break;
                case EcoEpochType.GreatFamine:
                    TryTriggerPondDrought();
                    break;
            }

            // 미보유 유물 중 랜덤 1종 획득
            var avail = new List<EcoRelicId>(8);
            foreach (EcoRelicId rid in Enum.GetValues(typeof(EcoRelicId)))
            {
                if (!HasRelic(rid)) avail.Add(rid);
            }
            EcoRelicInfo acquired = null;
            if (avail.Count > 0)
            {
                EcoRelicId pick = avail[_rng.Next(avail.Count)];
                _ownedRelics.Add(pick);
                acquired = GetRelicInfo(pick);
            }

            string epochName = GetEpochKoreanName(chosen.Type);
            _roguelikeCardLog.Add($"[{CurrentYear}년 대재앙] {epochName}" + (acquired != null ? $" → 유물 [{acquired.Name}]" : ""));
            AddChronicle("대재앙", $"{CurrentYear}년차 대재앙 [{epochName}] 개막!" + (acquired != null ? $" 유물 [{acquired.Name}] 획득!" : ""));
            SetRiskBanner($"[대재앙] {epochName} 시작! (1년간 지속)", 180);
            if (acquired != null)
            {
                SetRoguelikeNotice($"★ 유물 획득: [{acquired.Name}] — {acquired.Description}", 180);
            }
            return acquired;
        }
    }
}
