using System.Drawing;

namespace GateHelper.EcoSim.Models
{
    public enum EcoObserverCardKind
    {
        Blessing, // 이로운 카드 (밸런스 강화 · 공존 지원)
        Calamity  // 해로운 카드 (밸런스 파괴 · 시련)
    }

    public enum EcoObserverCardId
    {
        // 이로운 카드 (10종)
        BlessAbundance,       // 대지의 풍요 (새싹 +50, 토끼 먹이 +15%)
        BlessPreyShield,      // 초식 보호령 (토끼 이속 +12%, 체력 +15%)
        BlessPredSurvival,    // 여우 생존 본능 (여우 체력 +20%, 먹이 +20%)
        BlessBearHibernation, // 곰 동면의 축복 (곰 체력 +18%, 겨울 대사 -25%)
        BlessHumanRevival,    // 인간 마을 부흥 (인간 체력 +20%, 공격 +15%, 나무2·돌2)
        BlessRescueWeakest,   // 약자 구원 (최소 개체 종족 긴급 지원 + 회복)
        BlessSpringPeace,     // 평화의 봄바람 (전 종족 체력 40% 회복 + 디버프 해제)
        BlessMildClimate,     // 온화한 기후 (전 종족 겨울 대사 -20%)
        BlessBalancedBirth,   // 조화로운 번식 (하위 2개 종족 번식 조건 -15%)
        BlessEliteGuardian,   // 수호의 성물 (최소 포식/문명 종족에 Lv.7 정예 1기)

        // 해로운 카드 (10종)
        CalamityPredFrenzy,   // 포식자 광란 (여우 이속 +25%, 공격 +35%)
        CalamityBearRampage,  // 거대 곰 폭주 (곰 공격 +40%, 체력 +25%, 곰 2마리 출현)
        CalamityHumanCrusade, // 인간 토벌령 (인간 공격 +40%, 궁수 2명 출현)
        CalamityPreySwarm,    // 토끼 대폭발 (토끼 번식 -30%, 토끼 25마리 출현)
        CalamityDrought,      // 대가뭄 도래 (맵 먹이 50% 소멸, 토끼 먹이 -20%)
        CalamityFrostCurse,   // 혹한의 저주 (전 종족 겨울 대사 +35%)
        CalamityBloodlust,    // 피의 갈증 (전 종족 공격 +30%, 최대 체력 -15%)
        CalamityAlphaLord,    // 알파 군주 강림 (알파 곰 보스 1기 즉시 출현)
        CalamityPlagueTop,    // 생태계 역병 (최다 개체 종족 체력 45% 감소)
        CalamityFamineWind    // 기근의 바람 (전 종족 먹이 회복 -18%)
    }

    /// <summary>
    /// 10년마다 1년간 지속되는 대재앙(Epoch) 종류.
    /// </summary>
    public enum EcoEpochType
    {
        None,
        IceAge,        // 빙하기 (1년 겨울 고정)
        VolcanicAsh,   // 화산재의 해 (주기적 산불 화선)
        GreatPlague,   // 전염병 대유행 (주기적 초록 전염병)
        AncientLords,  // 고대 군주 강림 (알파 곰 보스 2기 출현)
        GreatStorm,    // 폭풍의 해 (주기적 회오리바람 + 연못 범람)
        GreatInvasion, // 대침공의 해 (외래 곰/인간 무리 연속 횡단)
        GreatFamine    // 대기근 (연못 가뭄 + 식물 성장 속도 저하)
    }

    public sealed class EcoEpochCard
    {
        public EcoEpochType Type { get; set; }
        public string Title { get; set; }
        public string EffectText { get; set; }
        public string CautionText { get; set; }
        public Color AccentColor { get; set; }
    }

    /// <summary>
    /// 10년차 대재앙 선택 후 획득하는 관찰자 전용 영구 유물(8종).
    /// </summary>
    public enum EcoRelicId
    {
        Hourglass,     // 시간의 모래시계: 개입 소환 쿨타임 10초 → 7초
        EarthBlessing, // 대지의 축복: 개입 소환 시 35% 확률로 2배 소환
        DestinyDice,   // 운명의 주사위: 상단 [🎲 주사위] 버튼 해금 (쿨타임 1년, 랜덤 개체 무리 투하)
        SeedOfLife,    // 생명의 씨앗: 멸종 시 1회 한정 자동 긴급 구원 보험
        FireTalisman,  // 소화의 부적: 산불·운석 화상 피해 50% 감소
        PurifyChalice, // 정화의 성배: 전염병 피해 50% 감소
        CivProgress,   // 문명 발전: 인간 재료(나무·돌·고기) 수집량 50% 증가
        BalanceScale   // 균형의 저울: 가장 개체수 비율이 적은 종족 이속 +10% · 대사 -15%
    }

    public sealed class EcoRelicInfo
    {
        public EcoRelicId Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public Color AccentColor { get; set; }
    }

    /// <summary>
    /// 관찰자 로그라이크 3지선다 카드 1장 정보.
    /// </summary>
    public sealed class EcoObserverCard
    {
        public EcoObserverCardId Id { get; set; }
        public EcoObserverCardKind Kind { get; set; }
        public string BadgeText { get; set; }
        public string Title { get; set; }
        public string EffectText { get; set; }
        public string CautionText { get; set; }
        public Color AccentColor { get; set; }
    }

    /// <summary>
    /// 종족별 로그라이크 누적 배율.
    /// </summary>
    public sealed class EcoSpeciesModifier
    {
        public float SpeedMult { get; set; } = 1f;
        public float MaxHpMult { get; set; } = 1f;
        public float DamageMult { get; set; } = 1f;
        public float FoodGainMult { get; set; } = 1f;
        public float WinterCostMult { get; set; } = 1f;
        public float ReproThresholdMult { get; set; } = 1f;

        public void Reset()
        {
            SpeedMult = 1f;
            MaxHpMult = 1f;
            DamageMult = 1f;
            FoodGainMult = 1f;
            WinterCostMult = 1f;
            ReproThresholdMult = 1f;
        }
    }

    /// <summary>
    /// 카드 발동 시 뷰포트에 그리는 경량 파동 이펙트 (Zero-GC struct).
    /// Kind: 0=시련/폭발(주황), 1=축복/풍요(초록), 2=피해/역병(적색), 3=기후/보호(시안), 4=정예/보스(황금)
    /// </summary>
    public struct EcoShockwaveFx
    {
        public float X;
        public float Y;
        public float Radius;
        public int TicksLeft;
        public int MaxTicks;
        public int Kind;

        public EcoShockwaveFx(float x, float y, float radius, int ticks, int kind)
        {
            X = x;
            Y = y;
            Radius = radius;
            TicksLeft = ticks;
            MaxTicks = ticks;
            Kind = kind;
        }
    }
}
