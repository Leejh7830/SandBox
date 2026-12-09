using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GateHelper.EcoSim.Rendering;
using GateHelper.EcoSim.Services;

namespace GateHelper.EcoSim.Controls
{
    /// <summary>
    /// 에이지 오브 엠파이어 스타일의 0년~16년 타임라인 및 4행 종별 진화 매트릭스 컨트롤 (호버 상세 바 포함).
    /// </summary>
    public sealed class EcoTechTreeControl : Control
    {
        private struct CardHitInfo
        {
            public RectangleF Rect;
            public string Species;
            public string Title;
            public string Detail;
            public string Badge;
            public bool Unlocked;
        }

        private EcoSimulationEngine _engine;
        private readonly List<CardHitInfo> _cardHits = new List<CardHitInfo>(32);
        private int _hoveredIndex = -1;

        private static readonly SolidBrush CardUnlockedBg = new SolidBrush(Color.FromArgb(28, 38, 54));
        private static readonly SolidBrush CardLockedBg = new SolidBrush(Color.FromArgb(22, 27, 37));
        private static readonly SolidBrush CardHoverBg = new SolidBrush(Color.FromArgb(38, 54, 78));
        private static readonly SolidBrush EraHeaderBg = new SolidBrush(Color.FromArgb(30, 41, 59));
        private static readonly SolidBrush LaneAltBg = new SolidBrush(Color.FromArgb(22, 28, 40));
        private static readonly SolidBrush LaneLabelBg = new SolidBrush(Color.FromArgb(26, 33, 47));
        private static readonly SolidBrush FooterBarBg = new SolidBrush(Color.FromArgb(24, 32, 46));
        private static readonly SolidBrush TrackBgBrush = new SolidBrush(Color.FromArgb(30, 41, 59));
        private static readonly SolidBrush TrackFillBrush = new SolidBrush(Color.FromArgb(217, 119, 6));
        private static readonly SolidBrush BadgeUnlockedBrush = new SolidBrush(Color.FromArgb(34, 197, 94));
        private static readonly SolidBrush BadgeLockedBrush = new SolidBrush(Color.FromArgb(148, 163, 184));
        private static readonly SolidBrush HumanAccentBrush = new SolidBrush(Color.FromArgb(234, 179, 8));
        private static readonly SolidBrush PreyAccentBrush = new SolidBrush(Color.FromArgb(56, 189, 248));
        private static readonly SolidBrush PredAccentBrush = new SolidBrush(Color.FromArgb(248, 113, 113));
        private static readonly SolidBrush BearAccentBrush = new SolidBrush(Color.FromArgb(180, 120, 72));

        private static readonly Pen CardUnlockedPen = new Pen(Color.FromArgb(234, 179, 8), 1.6f);
        private static readonly Pen CardLockedPen = new Pen(Color.FromArgb(51, 65, 85), 1.1f);
        private static readonly Pen CardHoverPen = new Pen(Color.FromArgb(56, 189, 248), 2.0f);
        private static readonly Pen ConnectorUnlockedPen = new Pen(Color.FromArgb(234, 179, 8), 1.5f);
        private static readonly Pen ConnectorLockedPen = new Pen(Color.FromArgb(71, 85, 105), 1.2f) { DashStyle = DashStyle.Dash };
        private static readonly Pen GridLinePen = new Pen(Color.FromArgb(38, 48, 66), 1.0f) { DashStyle = DashStyle.Dot };
        private static readonly Pen NeedlePen = new Pen(Color.FromArgb(250, 204, 21), 2.4f);

        private static readonly Font TitleFont = new Font("Malgun Gothic", 11.2f, FontStyle.Bold);
        private static readonly Font EraFont = new Font("Malgun Gothic", 9.0f, FontStyle.Bold);
        private static readonly Font NodeTitleFont = new Font("Malgun Gothic", 7.8f, FontStyle.Bold);
        private static readonly Font DescFont = new Font("Malgun Gothic", 7.2f, FontStyle.Regular);
        private static readonly Font BadgeFont = new Font("Malgun Gothic", 6.8f, FontStyle.Bold);
        private static readonly StringFormat ClipFormat = new StringFormat { Trimming = StringTrimming.EllipsisCharacter };

        public EcoTechTreeControl()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = Color.FromArgb(18, 22, 30);
        }

        public void BindEngine(EcoSimulationEngine engine)
        {
            _engine = engine;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int nextHover = -1;
            for (int i = 0; i < _cardHits.Count; i++)
            {
                if (_cardHits[i].Rect.Contains(e.X, e.Y))
                {
                    nextHover = i;
                    break;
                }
            }
            if (nextHover != _hoveredIndex)
            {
                _hoveredIndex = nextHover;
                Cursor = nextHover >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoveredIndex != -1)
            {
                _hoveredIndex = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            if (_engine == null || Width < 380 || Height < 280) return;

            _cardHits.Clear();
            float yearsElapsed = _engine.TickCount / 880f;
            bool y1 = _engine.IsYear1EvoUnlocked;
            bool y2 = _engine.IsYear2EvoUnlocked;
            bool y3 = _engine.IsYear3EvoUnlocked;
            bool y4 = _engine.IsYear4EvoUnlocked;
            bool y5 = _engine.IsYear5EvoUnlocked;
            bool y6 = _engine.IsYear6EvoUnlocked;
            bool y7 = _engine.IsYear7EvoUnlocked;
            bool y8 = _engine.IsYear8EvoUnlocked;
            bool y9 = _engine.IsYear9EvoUnlocked;
            bool y10 = _engine.IsYear10EvoUnlocked;
            bool y12 = _engine.IsYear12EvoUnlocked;
            bool y13 = _engine.IsYear13EvoUnlocked;
            bool y14 = _engine.IsYear14EvoUnlocked;
            bool y16 = _engine.IsYear16EvoUnlocked;
            bool y17 = _engine.IsYear17EvoUnlocked;
            bool y18 = _engine.IsYear18EvoUnlocked;
            bool y20 = _engine.IsYear20EvoUnlocked;

            // 1. 상단 헤더 & 현재 연도/시대 배지
            g.DrawString("문명 연대기 & 종별 진화 트리 (1년 ~ 20년 Age & Evolution Matrix)", TitleFont, EcoRenderCache.TextPrimaryBrush, 18f, 10f);
            string eraStatus = $"현재 날짜: {_engine.CurrentYear}년 {_engine.CurrentMonth}월 {_engine.CurrentDay}일  |  시대: {_engine.CurrentEraLabel}  |  카드에 마우스를 올리면 상세 설명이 표시됩니다";
            g.DrawString(eraStatus, EraFont, y5 ? EcoRenderCache.LegendStarBrush : EcoRenderCache.PlayerTagBrush, 18f, 33f);

            // 2. 연도 타임라인 프로그레스 바 (1년 ~ 20년) + 좌측 종별 스윔레인 헤더
            const float minYear = 1f;
            const float maxYear = 20f;
            const float yearSpan = maxYear - minYear; // 19 구간
            const float laneHeaderX = 12f;
            const float laneHeaderW = 64f;
            const float footerH = 38f;
            float rightMargin = Math.Max(36f, Math.Min(48f, Width * 0.04f));
            float leftStart = laneHeaderX + laneHeaderW + 8f;
            float colW = Math.Max(40f, (Width - leftStart - rightMargin) / yearSpan);
            float cardW = Math.Min(82f, Math.Max(38f, colW - 3f));
            float barX = leftStart + cardW * 0.5f;
            float barW = Math.Max(260f, Width - barX - rightMargin);
            float colStep = barW / yearSpan;
            cardW = Math.Min(82f, Math.Max(38f, colStep - 3f));

            Func<int, float> YearX = yr => barX + colStep * (yr - minYear);

            const float barY = 60f;
            const float barH = 14f;
            const float eraBandY = 96f;
            const float eraBandH = 20f;
            const float rowsTop = eraBandY + eraBandH + 8f;
            const float rowGap = 7f;
            float availRowsH = Math.Max(260f, Height - rowsTop - footerH - 12f);
            float cardH = Math.Max(60f, Math.Min(102f, (availRowsH - rowGap * 3f) / 4f));

            float rowY0 = rowsTop;                           // 인간
            float rowY1 = rowY0 + cardH + rowGap;            // 초식(토끼)
            float rowY2 = rowY1 + cardH + rowGap;            // 육식(여우)
            float rowY3 = rowY2 + cardH + rowGap;            // 곰
            float matrixBottom = rowY3 + cardH;

            // 2-1. 종별 가로 스윔레인 배경 스트라이프
            float laneFullW = Math.Max(240f, Width - laneHeaderX * 2f);
            g.FillRectangle(LaneAltBg, laneHeaderX, rowY1 - 2f, laneFullW, cardH + 4f);
            g.FillRectangle(LaneAltBg, laneHeaderX, rowY3 - 2f, laneFullW, cardH + 4f);

            // 2-2. 연도 세로 가이드 라인 (1~20년)
            for (int yr = 1; yr <= 20; yr++)
            {
                float mx = YearX(yr);
                g.DrawLine(GridLinePen, mx, barY + barH + 16f, mx, matrixBottom);
            }

            // 2-3. 5대 시대 배경 밴드
            DrawEraBand(g, YearX(1) - cardW * 0.5f, eraBandY, colStep * 3f + cardW, eraBandH, "I · 원시기", true);
            DrawEraBand(g, YearX(5) - cardW * 0.5f, eraBandY, colStep * 3f + cardW, eraBandH, "II · 정착기", y5);
            DrawEraBand(g, YearX(10) - cardW * 0.5f, eraBandY, colStep * 2f + cardW, eraBandH, "III · 번영기", y10);
            DrawEraBand(g, YearX(14) - cardW * 0.5f, eraBandY, colStep * 2f + cardW, eraBandH, "IV · 철기", y14);
            DrawEraBand(g, YearX(18) - cardW * 0.5f, eraBandY, colStep * 2f + cardW, eraBandH, "V · 강철 성채", y18);

            // 2-4. 프로그레스 바 & 눈금
            g.FillRectangle(TrackBgBrush, barX, barY, barW, barH);
            float fillRatio = Math.Max(0f, Math.Min(1f, (yearsElapsed - minYear) / yearSpan));
            if (fillRatio > 0f)
            {
                g.FillRectangle(TrackFillBrush, barX, barY, barW * fillRatio, barH);
            }
            g.DrawRectangle(CardLockedPen, barX, barY, barW, barH);

            for (int yr = 1; yr <= 20; yr++)
            {
                float mx = YearX(yr);
                bool reached = yearsElapsed >= yr;
                bool milestone = (yr == 1 || yr == 5 || yr == 10 || yr == 14 || yr == 18 || yr == 20);
                g.DrawLine(milestone ? NeedlePen : CardLockedPen, mx, barY - 3f, mx, barY + barH + 3f);
                string yrLabel = $"{yr}년";
                Brush yrBrush = (milestone || reached) ? EcoRenderCache.LegendStarBrush : EcoRenderCache.TextMutedBrush;
                g.DrawString(yrLabel, DescFont, yrBrush, mx - (yr >= 10 ? 11f : 8f), barY + barH + 3f);
            }

            float needleX = barX + barW * fillRatio;
            g.DrawLine(NeedlePen, needleX, barY - 5f, needleX, barY + barH + 5f);

            // 3. 좌측 종별 스윔레인 헤더 카드
            DrawLaneHeader(g, laneHeaderX, rowY0, laneHeaderW, cardH, "인간", "문명", EcoRenderCache.HumanSprite, HumanAccentBrush);
            DrawLaneHeader(g, laneHeaderX, rowY1, laneHeaderW, cardH, "초식", "토끼", EcoRenderCache.PreySprite, PreyAccentBrush);
            DrawLaneHeader(g, laneHeaderX, rowY2, laneHeaderW, cardH, "육식", "여우", EcoRenderCache.PredatorSprite, PredAccentBrush);
            DrawLaneHeader(g, laneHeaderX, rowY3, laneHeaderW, cardH, "곰", "최상위", EcoRenderCache.BearSprite, BearAccentBrush);

            // 4. 행 1: 인간 문명 테크 트리 (1~20년)
            float midY0 = rowY0 + cardH * 0.5f;
            int[] humanYears = { 1, 2, 3, 4, 5, 6, 8, 10, 12, 14, 16, 18, 20 };
            bool[] humanUnlocks = { y1, y2, y3, y4, y5, y6, y8, y10, y12, y14, y16, y18, y20 };
            for (int i = 0; i < humanYears.Length - 1; i++)
            {
                DrawArrow(g, YearX(humanYears[i]) + cardW * 0.5f, midY0, YearX(humanYears[i + 1]) - cardW * 0.5f, midY0, humanUnlocks[i + 1]);
            }

            AddAndDrawCard(g, "인간", YearX(1) - cardW * 0.5f, rowY0, cardW, cardH,
                "채집", "나무+1", "식물 주변에서 나뭇가지 채집 해금 (최대 20개 보유 · 열매 섭취 생존)",
                EcoRenderCache.WoodSprite, y1, y1 ? "✔ 해금" : "1년차");

            AddAndDrawCard(g, "인간", YearX(2) - cardW * 0.5f, rowY0, cardW, cardH,
                "수렵", "사냥·고기", "야생 동물 사냥(창/활) 및 사냥 시 고기 +1 획득 해금",
                EcoRenderCache.MeatSprite, y2, y2 ? "✔ 해금" : "2년차");

            AddAndDrawCard(g, "인간", YearX(3) - cardW * 0.5f, rowY0, cardW, cardH,
                "모닥불", "나무5", "나뭇가지 5개로 거점 모닥불 건설 · 겨울 월동 · 회복 · [F] 건설",
                EcoRenderCache.CampfireSprite, y3, y3 ? "✔ 해금" : "3년차");

            AddAndDrawCard(g, "인간", YearX(4) - cardW * 0.5f, rowY0, cardW, cardH,
                "돌채집", "바위 돌+1", "여유 시 바위 주변에서 돌 채집 해금 (최대 20개 · 오두막 건축 재료)",
                EcoRenderCache.StoneSprite, y4, y4 ? "✔ 해금" : "4년차");

            AddAndDrawCard(g, "인간", YearX(5) - cardW * 0.5f, rowY0, cardW, cardH,
                "오두막", "나무6+돌4", "나무 6 + 돌 4 협동 건축 · 2인 공동소유 · 겨울 보온 · 번식 완화 · [B]",
                EcoRenderCache.HouseSprite, y5, y5 ? "✔ 해금" : "5년차");

            AddAndDrawCard(g, "인간", YearX(6) - cardW * 0.5f, rowY0, cardW, cardH,
                "낚시", "연못 고기", "연못 근처에서 50틱 대기 시 고기 +2 및 체력 회복",
                EcoRenderCache.PondSprite, y6, y6 ? "✔ 해금" : "6년차");

            AddAndDrawCard(g, "인간", YearX(8) - cardW * 0.5f, rowY0, cardW, cardH,
                "울타리", "HP 2배", "나뭇가지 8개로 완공된 오두막을 나무울타리 집으로 증축 (최대 내구도 2배)",
                EcoRenderCache.WoodSprite, y8, y8 ? "✔ 해금" : "8년차");

            AddAndDrawCard(g, "인간", YearX(10) - cardW * 0.5f, rowY0, cardW, cardH,
                "텃밭", "식량 재배", "완공된 집 주변에 주기적으로 새싹 재배 + 집 안 거주자 식량·체력 보충",
                EcoRenderCache.FoodSprite, y10, y10 ? "✔ 해금" : "10년차");

            AddAndDrawCard(g, "인간", YearX(12) - cardW * 0.5f, rowY0, cardW, cardH,
                "협동방어", "사거리·공속", "집 반경 130f 내 마을 방위 전투 시 무기 사거리 +18f · 공격 쿨타임 단축",
                EcoRenderCache.HumanSprite, y12, y12 ? "✔ 해금" : "12년차");

            AddAndDrawCard(g, "인간", YearX(14) - cardW * 0.5f, rowY0, cardW, cardH,
                "해독", "출혈·역병", "완공된 집 안 진입 시 출혈 및 전염병 디버프 즉시 해독",
                EcoRenderCache.HouseSprite, y14, y14 ? "✔ 해금" : "14년차");

            AddAndDrawCard(g, "인간", YearX(16) - cardW * 0.5f, rowY0, cardW, cardH,
                "철무기", "공격+25%", "인간 창병·궁수 공격력 +25% 상승 및 곰 방어력 12%p 관통",
                EcoRenderCache.HumanSpearSprite, y16, y16 ? "✔ 해금" : "16년차");

            AddAndDrawCard(g, "인간", YearX(18) - cardW * 0.5f, rowY0, cardW, cardH,
                "석조성채", "집HP 2배", "신규 건설 오두막의 기본 최대 내구도가 2배(700)로 강화",
                EcoRenderCache.HouseSprite, y18, y18 ? "✔ 해금" : "18년차");

            AddAndDrawCard(g, "인간", YearX(20) - cardW * 0.5f, rowY0, cardW, cardH,
                "정예군단", "공속+20%", "인간 창병·궁수의 공격 쿨타임 20% 단축 (최종 문명 완성)",
                EcoRenderCache.HumanSprite, y20, y20 ? "✔ 해금" : "20년차");

            // 5. 행 2: 초식(토끼) 진화 행 (1→3→5→8→10→12→16년)
            float midY1 = rowY1 + cardH * 0.5f;
            DrawArrow(g, YearX(1) + cardW * 0.5f, midY1, YearX(3) - cardW * 0.5f, midY1, y3);
            DrawArrow(g, YearX(3) + cardW * 0.5f, midY1, YearX(5) - cardW * 0.5f, midY1, y5);
            DrawArrow(g, YearX(5) + cardW * 0.5f, midY1, YearX(8) - cardW * 0.5f, midY1, y8);
            DrawArrow(g, YearX(8) + cardW * 0.5f, midY1, YearX(10) - cardW * 0.5f, midY1, y10);
            DrawArrow(g, YearX(10) + cardW * 0.5f, midY1, YearX(12) - cardW * 0.5f, midY1, y12);
            DrawArrow(g, YearX(12) + cardW * 0.5f, midY1, YearX(16) - cardW * 0.5f, midY1, y16);

            AddAndDrawCard(g, "초식(토끼)", YearX(1) - cardW * 0.5f, rowY1, cardW, cardH,
                "경계울음", "동족 도주", "포식자 발견 시 20% 확률로 경보 울음 → 반경 60f 내 동족 동시 도주",
                EcoRenderCache.PreySprite, y1, y1 ? "✔ 해금" : "1년차");

            AddAndDrawCard(g, "초식(토끼)", YearX(3) - cardW * 0.5f, rowY1, cardW, cardH,
                "회피대시", "순간가속", "포식자 근접(42f) 시 45% 확률로 순간 가속(1.65x) 탈출",
                EcoRenderCache.PreyFastSprite, y3, y3 ? "✔ 해금" : "3년차");

            AddAndDrawCard(g, "초식(토끼)", YearX(5) - cardW * 0.5f, rowY1, cardW, cardH,
                "굴파기", "겨울 대피", "겨울철 체력 35% 이하 위급 개체(약 35% 비율)가 굴 속 대피, 대사 소모 극소화",
                EcoRenderCache.ShelterSprite, y5, y5 ? "✔ 해금" : "5년차");

            AddAndDrawCard(g, "초식(토끼)", YearX(8) - cardW * 0.5f, rowY1, cardW, cardH,
                "다산본능", "번식+15%", "봄·여름 풍요기에 성체 토끼의 번식 에너지 임계치 15% 완화",
                EcoRenderCache.PreySprite, y8, y8 ? "✔ 해금" : "8년차");

            AddAndDrawCard(g, "초식(토끼)", YearX(10) - cardW * 0.5f, rowY1, cardW, cardH,
                "위장도약", "수풀 도약", "체력 45% 이하 위기 시 가장 가까운 수풀 방향으로 1.85x 순간 도약 회피",
                EcoRenderCache.PreyFastSprite, y10, y10 ? "✔ 해금" : "10년차");

            AddAndDrawCard(g, "초식(토끼)", YearX(12) - cardW * 0.5f, rowY1, cardW, cardH,
                "생존본능", "회복+25%", "새싹(먹이) 섭취 시 에너지 회복량 25% 증가",
                EcoRenderCache.FoodSprite, y12, y12 ? "✔ 해금" : "12년차");

            AddAndDrawCard(g, "초식(토끼)", YearX(16) - cardW * 0.5f, rowY1, cardW, cardH,
                "질풍본능", "이속+15%", "성체 토끼의 기본 이동속도 15% 영구 증가",
                EcoRenderCache.PreyFastSprite, y16, y16 ? "✔ 해금" : "16년차");

            // 6. 행 3: 육식(여우) 진화 행 (2→4→6→8→10→13→16년)
            float midY2 = rowY2 + cardH * 0.5f;
            DrawArrow(g, YearX(2) + cardW * 0.5f, midY2, YearX(4) - cardW * 0.5f, midY2, y4);
            DrawArrow(g, YearX(4) + cardW * 0.5f, midY2, YearX(6) - cardW * 0.5f, midY2, y6);
            DrawArrow(g, YearX(6) + cardW * 0.5f, midY2, YearX(8) - cardW * 0.5f, midY2, y8);
            DrawArrow(g, YearX(8) + cardW * 0.5f, midY2, YearX(10) - cardW * 0.5f, midY2, y10);
            DrawArrow(g, YearX(10) + cardW * 0.5f, midY2, YearX(13) - cardW * 0.5f, midY2, y13);
            DrawArrow(g, YearX(13) + cardW * 0.5f, midY2, YearX(16) - cardW * 0.5f, midY2, y16);

            AddAndDrawCard(g, "육식(여우)", YearX(2) - cardW * 0.5f, rowY2, cardW, cardH,
                "무리사냥", "협공 이속", "반경 115f 내 동료 여우와 협공 시 추격 속도 1.32x 및 포획 반경 증가",
                EcoRenderCache.PredatorSprite, y2, y2 ? "✔ 해금" : "2년차");

            AddAndDrawCard(g, "육식(여우)", YearX(4) - cardW * 0.5f, rowY2, cardW, cardH,
                "수풀매복", "은신 돌진", "배고플 때 수풀로 이동해 은신(최대 90틱) → 근접 시 순간 돌진",
                EcoRenderCache.PredatorFastSprite, y4, y4 ? "✔ 해금" : "4년차");

            AddAndDrawCard(g, "육식(여우)", YearX(6) - cardW * 0.5f, rowY2, cardW, cardH,
                "출혈공격", "발악 출혈", "근접 개체(곰·창병)에게 처치당할 때 발악 반격으로 60틱 지속 출혈 도트 피해 부여",
                EcoRenderCache.PredatorFastSprite, y6, y6 ? "✔ 해금" : "6년차");

            AddAndDrawCard(g, "육식(여우)", YearX(8) - cardW * 0.5f, rowY2, cardW, cardH,
                "설원사냥", "겨울 적응", "겨울철 대사 소모 28% 감소 및 눈밭 추격 속도 1.12x 상승",
                EcoRenderCache.PredatorSprite, y8, y8 ? "✔ 해금" : "8년차");

            AddAndDrawCard(g, "육식(여우)", YearX(10) - cardW * 0.5f, rowY2, cardW, cardH,
                "우두머리", "6킬 지휘", "사냥 6회 이상 성체 여우 각성 → 주변 동료 추격 속도 1.38x 및 출혈 피해 강화",
                EcoRenderCache.PredatorFastSprite, y10, y10 ? "✔ 해금" : "10년차");

            AddAndDrawCard(g, "육식(여우)", YearX(13) - cardW * 0.5f, rowY2, cardW, cardH,
                "신경독", "출혈 1.5x", "사망 발악 출혈의 지속시간이 1.5배 증가 (60틱→90틱 / 우두머리 112틱)",
                EcoRenderCache.PredatorFastSprite, y13, y13 ? "✔ 해금" : "13년차");

            AddAndDrawCard(g, "육식(여우)", YearX(16) - cardW * 0.5f, rowY2, cardW, cardH,
                "정점포식", "공격+25%", "성체 여우의 사냥 공격력 25% 영구 증가",
                EcoRenderCache.PredatorFastSprite, y16, y16 ? "✔ 해금" : "16년차");

            // 7. 행 4: 곰 진화 행 (2→4→7→9→12→14→17년)
            float midY3 = rowY3 + cardH * 0.5f;
            DrawArrow(g, YearX(2) + cardW * 0.5f, midY3, YearX(4) - cardW * 0.5f, midY3, y4);
            DrawArrow(g, YearX(4) + cardW * 0.5f, midY3, YearX(7) - cardW * 0.5f, midY3, y7);
            DrawArrow(g, YearX(7) + cardW * 0.5f, midY3, YearX(9) - cardW * 0.5f, midY3, y9);
            DrawArrow(g, YearX(9) + cardW * 0.5f, midY3, YearX(12) - cardW * 0.5f, midY3, y12);
            DrawArrow(g, YearX(12) + cardW * 0.5f, midY3, YearX(14) - cardW * 0.5f, midY3, y14);
            DrawArrow(g, YearX(14) + cardW * 0.5f, midY3, YearX(17) - cardW * 0.5f, midY3, y17);

            AddAndDrawCard(g, "곰(최상위)", YearX(2) - cardW * 0.5f, rowY3, cardW, cardH,
                "두꺼운털", "피해-30%", "인간 창/화살 피해 30% 경감 및 겨울 동면 소모 감소·체력 회복",
                EcoRenderCache.BearSprite, y2, y2 ? "✔ 해금" : "2년차");

            AddAndDrawCard(g, "곰(최상위)", YearX(4) - cardW * 0.5f, rowY3, cardW, cardH,
                "공성", "건물 2배", "인간 모닥불 및 오두막(집) 공격 시 건물 파괴력 2배 증폭",
                EcoRenderCache.BearSprite, y4, y4 ? "✔ 해금" : "4년차");

            AddAndDrawCard(g, "곰(최상위)", YearX(7) - cardW * 0.5f, rowY3, cardW, cardH,
                "포효", "광역 스턴", "전투 중 반경 95f 내 모든 비-곰 개체에게 30틱 광역 스턴(쿨타임 220틱)",
                EcoRenderCache.BearSprite, y7, y7 ? "✔ 해금" : "7년차");

            AddAndDrawCard(g, "곰(최상위)", YearX(9) - cardW * 0.5f, rowY3, cardW, cardH,
                "최상위재생", "자연 회복", "비전투 시 체력 자연 회복(+0.18/틱) 및 여우 출혈 지속시간 50% 단축",
                EcoRenderCache.BearSprite, y9, y9 ? "✔ 해금" : "9년차");

            AddAndDrawCard(g, "곰(최상위)", YearX(12) - cardW * 0.5f, rowY3, cardW, cardH,
                "대지강타", "광역 타격", "체력 50% 이하 전투 시 반경 68f 광역 충격파(피해 55 + 짧은 스턴)",
                EcoRenderCache.BearSprite, y12, y12 ? "✔ 해금" : "12년차");

            AddAndDrawCard(g, "곰(최상위)", YearX(14) - cardW * 0.5f, rowY3, cardW, cardH,
                "고대야성", "피해-20%", "체력 40% 이하일 때 받는 모든 인간 무기 피해 20% 추가 감소",
                EcoRenderCache.AlphaBearSprite, y14, y14 ? "✔ 해금" : "14년차");

            AddAndDrawCard(g, "곰(최상위)", YearX(17) - cardW * 0.5f, rowY3, cardW, cardH,
                "타이탄", "체력+25%", "새로 태어나는 곰 개체의 최대 체력이 25% 영구 증가",
                EcoRenderCache.AlphaBearSprite, y17, y17 ? "✔ 해금" : "17년차");

            // 8. 하단 호버 상세 설명 바
            float footerY = Height - footerH - 4f;
            g.FillRectangle(FooterBarBg, laneHeaderX, footerY, laneFullW, footerH - 2f);
            g.DrawRectangle(_hoveredIndex >= 0 ? CardHoverPen : CardLockedPen, laneHeaderX, footerY, laneFullW, footerH - 2f);
            if (_hoveredIndex >= 0 && _hoveredIndex < _cardHits.Count)
            {
                var h = _cardHits[_hoveredIndex];
                string line = $"[{h.Species}] {h.Title} ({h.Badge})  —  {h.Detail}";
                g.DrawString(line, EraFont, h.Unlocked ? EcoRenderCache.LegendStarBrush : EcoRenderCache.TextPrimaryBrush,
                    new RectangleF(laneHeaderX + 10f, footerY + 9f, laneFullW - 20f, footerH - 12f), ClipFormat);
            }
            else
            {
                g.DrawString("[안내] 각 진화/기술 카드 위에 마우스를 올리면 정확한 수치와 발동 조건이 여기에 표시됩니다. (동물 진화: 연차 도달 + 성체 2개월↑)",
                    DescFont, EcoRenderCache.TextMutedBrush,
                    new RectangleF(laneHeaderX + 10f, footerY + 11f, laneFullW - 20f, footerH - 12f), ClipFormat);
            }

            g.DrawRectangle(EcoRenderCache.BorderPen, 0, 0, Width - 1, Height - 1);
        }

        private void AddAndDrawCard(
            Graphics g, string species, float x, float y, float w, float h,
            string title, string shortDesc, string fullDetail, Bitmap icon, bool unlocked, string badgeText)
        {
            int idx = _cardHits.Count;
            var rect = new RectangleF(x, y, w, h);
            _cardHits.Add(new CardHitInfo
            {
                Rect = rect,
                Species = species,
                Title = title,
                Detail = fullDetail,
                Badge = badgeText,
                Unlocked = unlocked
            });

            bool isHover = idx == _hoveredIndex;
            g.FillRectangle(isHover ? CardHoverBg : (unlocked ? CardUnlockedBg : CardLockedBg), x, y, w, h);
            g.DrawRectangle(isHover ? CardHoverPen : (unlocked ? CardUnlockedPen : CardLockedPen), x, y, w, h);

            if (w >= 64f)
            {
                const float iconBoxSize = 20f;
                float iconX = x + 4f;
                float iconY = y + 4f;
                g.FillRectangle(EcoRenderCache.InvSlotBgBrush, iconX, iconY, iconBoxSize, iconBoxSize);
                g.DrawRectangle(unlocked ? CardUnlockedPen : CardLockedPen, iconX, iconY, iconBoxSize, iconBoxSize);
                if (icon != null)
                {
                    g.DrawImage(icon, iconX + 2f, iconY + 2f, iconBoxSize - 4f, iconBoxSize - 4f);
                }

                float textX = iconX + iconBoxSize + 3f;
                float textW = Math.Max(14f, w - (textX - x) - 2f);
                g.DrawString(title, NodeTitleFont, unlocked ? EcoRenderCache.TextPrimaryBrush : EcoRenderCache.TextMutedBrush,
                    new RectangleF(textX, y + 4f, textW, 14f), ClipFormat);
                g.DrawString(badgeText, BadgeFont, unlocked ? BadgeUnlockedBrush : BadgeLockedBrush,
                    new RectangleF(textX, y + 17f, textW, 13f), ClipFormat);

                float descY = y + 31f;
                float descH = Math.Max(12f, h - 34f);
                g.DrawString(shortDesc, DescFont, unlocked ? EcoRenderCache.TextPrimaryBrush : EcoRenderCache.TextMutedBrush,
                    new RectangleF(x + 4f, descY, w - 8f, descH), ClipFormat);
            }
            else
            {
                // 좁은 창에서도 깨지지 않도록 세로 중앙 미니 카드 레이아웃
                if (icon != null)
                {
                    g.DrawImage(icon, x + (w - 18f) * 0.5f, y + 4f, 18f, 18f);
                }
                g.DrawString(title, NodeTitleFont, unlocked ? EcoRenderCache.TextPrimaryBrush : EcoRenderCache.TextMutedBrush,
                    new RectangleF(x + 2f, y + 24f, w - 4f, 14f), ClipFormat);
                g.DrawString(badgeText, BadgeFont, unlocked ? BadgeUnlockedBrush : BadgeLockedBrush,
                    new RectangleF(x + 2f, y + 39f, w - 4f, 13f), ClipFormat);
            }
        }

        private static void DrawLaneHeader(
            Graphics g, float x, float y, float w, float h,
            string title, string sub, Bitmap icon, Brush accentBrush)
        {
            g.FillRectangle(LaneLabelBg, x, y, w, h);
            g.FillRectangle(accentBrush, x, y, 4f, h);
            g.DrawRectangle(CardLockedPen, x, y, w, h);

            if (icon != null)
            {
                float ix = x + (w - 20f) * 0.5f + 2f;
                g.DrawImage(icon, ix, y + 6f, 20f, 20f);
            }
            g.DrawString(title, NodeTitleFont, EcoRenderCache.TextPrimaryBrush, new RectangleF(x + 6f, y + 29f, w - 8f, 16f), ClipFormat);
            if (h >= 60f)
            {
                g.DrawString(sub, BadgeFont, EcoRenderCache.TextMutedBrush, new RectangleF(x + 6f, y + 45f, w - 8f, 14f), ClipFormat);
            }
        }

        private static void DrawEraBand(Graphics g, float x, float y, float w, float h, string title, bool active)
        {
            g.FillRectangle(EraHeaderBg, x, y, w, h);
            g.DrawRectangle(active ? CardUnlockedPen : CardLockedPen, x, y, w, h);
            g.DrawString(title, DescFont, active ? EcoRenderCache.LegendStarBrush : EcoRenderCache.TextMutedBrush,
                new RectangleF(x + 6f, y + 3f, w - 8f, h - 4f), ClipFormat);
        }

        private static void DrawArrow(Graphics g, float x1, float y1, float x2, float y2, bool unlocked)
        {
            if (x2 - x1 < 4f) return;
            Pen p = unlocked ? ConnectorUnlockedPen : ConnectorLockedPen;
            g.DrawLine(p, x1 + 1f, y1, x2 - 2f, y2);
            g.DrawLine(p, x2 - 5f, y2 - 3f, x2 - 1f, y2);
            g.DrawLine(p, x2 - 5f, y2 + 3f, x2 - 1f, y2);
        }
    }
}
