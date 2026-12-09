using System.Drawing;
using System.Drawing.Drawing2D;

namespace GateHelper.EcoSim.Rendering
{
    /// <summary>
    /// OnPaint 내부에서 프레임당 GC 할당을 0으로 유지하기 위한 정적 GDI+ 리소스 캐시.
    /// </summary>
    internal static class EcoRenderCache
    {
        public static readonly SolidBrush BgBrush = new SolidBrush(Color.FromArgb(18, 22, 30));
        public static readonly SolidBrush PanelBgBrush = new SolidBrush(Color.FromArgb(24, 30, 41));
        public static readonly SolidBrush PondFillBrush = new SolidBrush(Color.FromArgb(75, 14, 116, 144));
        public static readonly SolidBrush RockFillBrush = new SolidBrush(Color.FromArgb(71, 85, 105));
        public static readonly SolidBrush CampfireGlowBrush = new SolidBrush(Color.FromArgb(28, 251, 146, 60));
        public static readonly SolidBrush CampfireCoreBrush = new SolidBrush(Color.FromArgb(249, 115, 22));
        public static readonly SolidBrush LegendStarBrush = new SolidBrush(Color.FromArgb(250, 204, 21));
        public static readonly SolidBrush PlayerTagBrush = new SolidBrush(Color.FromArgb(34, 211, 238));
        public static readonly SolidBrush AlphaBossTagBrush = new SolidBrush(Color.FromArgb(216, 180, 254));
        public static readonly SolidBrush HpBgBrush = new SolidBrush(Color.FromArgb(200, 15, 23, 42));
        public static readonly SolidBrush PlayerHpBrush = new SolidBrush(Color.FromArgb(34, 197, 94));
        public static readonly SolidBrush BossHpBrush = new SolidBrush(Color.FromArgb(217, 70, 239));
        public static readonly SolidBrush ToastBgBrush = new SolidBrush(Color.FromArgb(220, 30, 41, 59));
        public static readonly SolidBrush InvBagBgBrush = new SolidBrush(Color.FromArgb(215, 15, 23, 42));
        public static readonly SolidBrush InvSlotBgBrush = new SolidBrush(Color.FromArgb(235, 30, 41, 59));
        public static readonly SolidBrush HouseZoneBrush = new SolidBrush(Color.FromArgb(26, 217, 119, 6));
        public static readonly SolidBrush HouseHpBrush = new SolidBrush(Color.FromArgb(245, 158, 11));
        public static readonly SolidBrush AlphaBossSwipeBrush = new SolidBrush(Color.FromArgb(46, 217, 70, 239));
        public static readonly SolidBrush BearRoarBrush = new SolidBrush(Color.FromArgb(36, 245, 158, 11));
        public static readonly SolidBrush BleedDotBrush = new SolidBrush(Color.FromArgb(239, 68, 68));
        public static readonly SolidBrush StunTagBrush = new SolidBrush(Color.FromArgb(250, 204, 21));
        public static readonly SolidBrush ShadowBrush = new SolidBrush(Color.FromArgb(68, 4, 8, 16));
        public static readonly SolidBrush CampfireFlickerBrush = new SolidBrush(Color.FromArgb(38, 251, 146, 60));
        public static readonly SolidBrush AmbushEyeBrush = new SolidBrush(Color.FromArgb(245, 250, 204, 21));
        public static readonly SolidBrush SmokeBrush = new SolidBrush(Color.FromArgb(62, 203, 213, 225));
        public static readonly SolidBrush BobberBrush = new SolidBrush(Color.FromArgb(239, 68, 68));
        public static readonly SolidBrush[] CampfireGroupGlowBrushes = new[]
        {
            new SolidBrush(Color.FromArgb(28, 251, 146, 60)),
            new SolidBrush(Color.FromArgb(28, 45, 212, 191)),
            new SolidBrush(Color.FromArgb(28, 129, 140, 248)),
            new SolidBrush(Color.FromArgb(28, 244, 114, 182))
        };
        public static readonly SolidBrush WinterSnowBrush = new SolidBrush(Color.FromArgb(170, 224, 242, 254));
        public static readonly SolidBrush WinterTintBrush = new SolidBrush(Color.FromArgb(14, 186, 230, 253));
        public static readonly SolidBrush ShelterFillBrush = new SolidBrush(Color.FromArgb(26, 34, 197, 94));
        public static readonly SolidBrush CompostBrush = new SolidBrush(Color.FromArgb(180, 180, 120, 60));
        public static readonly SolidBrush FoodBrush = new SolidBrush(Color.FromArgb(74, 222, 128));
        public static readonly SolidBrush FoodGlowBrush = new SolidBrush(Color.FromArgb(45, 74, 222, 128));

        public static readonly SolidBrush PreyBodyBrush = new SolidBrush(Color.FromArgb(56, 189, 248));
        public static readonly SolidBrush PreyFastBrush = new SolidBrush(Color.FromArgb(125, 211, 252));
        public static readonly SolidBrush PredatorBodyBrush = new SolidBrush(Color.FromArgb(248, 113, 113));
        public static readonly SolidBrush PredatorFastBrush = new SolidBrush(Color.FromArgb(251, 146, 60));

        public static readonly SolidBrush SelectionVisionBrush = new SolidBrush(Color.FromArgb(24, 250, 204, 21));
        public static readonly SolidBrush TextPrimaryBrush = new SolidBrush(Color.FromArgb(226, 232, 240));
        public static readonly SolidBrush TextMutedBrush = new SolidBrush(Color.FromArgb(148, 163, 184));

        public static readonly Pen GridPen = new Pen(Color.FromArgb(28, 36, 50), 1f);
        public static readonly Pen PondBorderPen = new Pen(Color.FromArgb(130, 56, 189, 248), 1.8f);
        public static readonly Pen RockBorderPen = new Pen(Color.FromArgb(100, 116, 139), 1.8f);
        public static readonly Pen CampfireRingPen = new Pen(Color.FromArgb(80, 251, 146, 60), 1.2f);
        public static readonly Pen ShelterBorderPen = new Pen(Color.FromArgb(65, 34, 197, 94), 1.4f);
        public static readonly Pen BorderPen = new Pen(Color.FromArgb(45, 55, 72), 1f);
        public static readonly Pen DirectionPen = new Pen(Color.FromArgb(220, 255, 255, 255), 1.4f);
        public static readonly Pen SelectionPen = new Pen(Color.FromArgb(250, 204, 21), 2f);
        public static readonly Pen PlayerRingPen = new Pen(Color.FromArgb(34, 211, 238), 2.4f);
        public static readonly Pen PlayerRangePen = new Pen(Color.FromArgb(70, 56, 189, 248), 1.3f) { DashStyle = DashStyle.Dash };
        public static readonly Pen HpBorderPen = new Pen(Color.FromArgb(140, 100, 116, 139), 1f);
        public static readonly Pen ToastBorderPen = new Pen(Color.FromArgb(250, 204, 21), 1.5f);
        public static readonly Pen InvSlotBorderPen = new Pen(Color.FromArgb(180, 71, 85, 105), 1.2f);
        public static readonly Pen InvSlotReadyPen = new Pen(Color.FromArgb(220, 251, 146, 60), 1.6f);
        public static readonly Pen HouseZonePen = new Pen(Color.FromArgb(120, 217, 119, 6), 1.5f) { DashStyle = DashStyle.Dash };
        public static readonly Pen FencePen = new Pen(Color.FromArgb(235, 180, 120, 56), 2.8f) { DashStyle = DashStyle.Dash };
        public static readonly Pen BearRoarPen = new Pen(Color.FromArgb(215, 251, 146, 60), 2.4f);
        public static readonly Pen PondRipplePen = new Pen(Color.FromArgb(95, 186, 230, 253), 1.3f);
        public static readonly Pen AlarmCryPen = new Pen(Color.FromArgb(65, 56, 189, 248), 0.9f);
        public static readonly Pen AmbushRingPen = new Pen(Color.FromArgb(120, 251, 191, 36), 1.4f) { DashStyle = DashStyle.Dot };
        public static readonly Pen FishingRodPen = new Pen(Color.FromArgb(215, 217, 168, 108), 1.5f);
        public static readonly Pen AlphaBossRingPen = new Pen(Color.FromArgb(220, 168, 85, 247), 2.8f);
        public static readonly Pen AlphaBossSwipePen = new Pen(Color.FromArgb(210, 232, 121, 249), 2.4f);
        public static readonly Pen[] CampfireGroupPens = new[]
        {
            new Pen(Color.FromArgb(115, 251, 146, 60), 1.4f),
            new Pen(Color.FromArgb(115, 45, 212, 191), 1.4f),
            new Pen(Color.FromArgb(115, 129, 140, 248), 1.4f),
            new Pen(Color.FromArgb(115, 244, 114, 182), 1.4f)
        };
        public static readonly Pen BearFrenzyPen = new Pen(Color.FromArgb(220, 239, 68, 68), 2.2f);
        public static readonly Pen SelectionVisionPen = new Pen(Color.FromArgb(120, 250, 204, 21), 1.2f);
        public static readonly Pen PlagueRingPen = new Pen(Color.FromArgb(230, 34, 197, 94), 2.2f);
        public static readonly SolidBrush PlagueFillBrush = new SolidBrush(Color.FromArgb(72, 34, 197, 94));
        public static readonly SolidBrush WildfireBandBrush = new SolidBrush(Color.FromArgb(78, 239, 68, 68));
        public static readonly Pen WildfireBorderPen = new Pen(Color.FromArgb(220, 251, 146, 60), 2.2f);
        public static readonly SolidBrush TornadoFillBrush = new SolidBrush(Color.FromArgb(52, 148, 163, 184));
        public static readonly Pen TornadoRingPen = new Pen(Color.FromArgb(195, 226, 232, 240), 2.0f) { DashStyle = DashStyle.Dash };
        public static readonly SolidBrush MeteorWarnBrush = new SolidBrush(Color.FromArgb(55, 239, 68, 68));
        public static readonly Pen MeteorWarnPen = new Pen(Color.FromArgb(235, 239, 68, 68), 2.4f) { DashStyle = DashStyle.Dash };
        public static readonly Bitmap FlameSprite = CreateFlameSprite();
        public static readonly Pen[] ShockwavePens = new[]
        {
            new Pen(Color.FromArgb(215, 249, 115, 22), 2.4f), // 0: 폭발(주황)
            new Pen(Color.FromArgb(200, 34, 197, 94), 2.0f),  // 1: 독성(초록)
            new Pen(Color.FromArgb(210, 239, 68, 68), 2.0f),  // 2: 흡혈(적색)
            new Pen(Color.FromArgb(215, 34, 211, 238), 2.0f), // 3: 순간이동/도약(시안)
            new Pen(Color.FromArgb(230, 250, 204, 21), 2.6f)  // 4: 불사/영웅(황금)
        };
        public static readonly SolidBrush[] ShockwaveBrushes = new[]
        {
            new SolidBrush(Color.FromArgb(40, 249, 115, 22)),
            new SolidBrush(Color.FromArgb(34, 34, 197, 94)),
            new SolidBrush(Color.FromArgb(36, 239, 68, 68)),
            new SolidBrush(Color.FromArgb(32, 34, 211, 238)),
            new SolidBrush(Color.FromArgb(40, 250, 204, 21))
        };

        public static readonly Pen ChartPreyPen = new Pen(Color.FromArgb(56, 189, 248), 2f);
        public static readonly Pen ChartPredPen = new Pen(Color.FromArgb(248, 113, 113), 2f);
        public static readonly Pen ChartBearPen = new Pen(Color.FromArgb(180, 120, 68), 2f);
        public static readonly Pen ChartHumanPen = new Pen(Color.FromArgb(250, 204, 21), 2f);
        public static readonly Pen HunterShotPen = new Pen(Color.FromArgb(230, 250, 204, 21), 2f);
        public static readonly Pen ChartSpeedPreyPen = new Pen(Color.FromArgb(167, 139, 250), 1.8f);
        public static readonly Pen ChartSpeedPredPen = new Pen(Color.FromArgb(251, 191, 36), 1.8f);
        public static readonly Pen ChartGridPen = new Pen(Color.FromArgb(36, 44, 58), 1f);

        public static readonly Font SmallFont = new Font("Malgun Gothic", 8.5f, FontStyle.Regular);
        public static readonly Font BoldSmallFont = new Font("Malgun Gothic", 8.5f, FontStyle.Bold);
        public static readonly string[] LevelTagStrings = new[]
        {
            "", "Lv.1", "Lv.2", "Lv.3", "Lv.4", "Lv.5", "Lv.6", "Lv.7", "Lv.8", "Lv.9", "Lv.10"
        };

        // 계절별 오프스크린 지면 텍스처 브러시 (시작 시 1회 생성, 프레임당 GC 0)
        public static readonly TextureBrush[] SeasonGroundBrushes = new[]
        {
            CreateGroundTextureBrush(Color.FromArgb(20, 28, 26), Color.FromArgb(30, 46, 38), Color.FromArgb(46, 78, 56), 0), // 봄
            CreateGroundTextureBrush(Color.FromArgb(18, 26, 23), Color.FromArgb(24, 42, 34), Color.FromArgb(38, 72, 48), 1), // 여름
            CreateGroundTextureBrush(Color.FromArgb(25, 24, 22), Color.FromArgb(40, 34, 27), Color.FromArgb(96, 64, 34), 2), // 가을
            CreateGroundTextureBrush(Color.FromArgb(20, 26, 36), Color.FromArgb(30, 40, 54), Color.FromArgb(62, 82, 108), 3) // 겨울
        };

        // 프로그램 시작 시 1회만 생성되는 2x 고해상도 벡터 스프라이트 캐시 (프레임당 GC 0 Byte)
        public static readonly Bitmap FoodSprite = CreateFoodSprite();
        public static readonly Bitmap PreySprite = CreatePreySprite(Color.FromArgb(56, 189, 248), Color.FromArgb(14, 116, 144));
        public static readonly Bitmap PreyFastSprite = CreatePreySprite(Color.FromArgb(125, 211, 252), Color.FromArgb(56, 189, 248));
        public static readonly Bitmap PredatorSprite = CreatePredatorSprite(Color.FromArgb(248, 113, 113), Color.FromArgb(185, 28, 28));
        public static readonly Bitmap PredatorFastSprite = CreatePredatorSprite(Color.FromArgb(251, 146, 60), Color.FromArgb(194, 65, 12));
        public static readonly Bitmap BearSprite = CreateBearSprite(isAlphaBoss: false);
        public static readonly Bitmap AlphaBearSprite = CreateBearSprite(isAlphaBoss: true);
        public static readonly Bitmap HumanSprite = CreateHumanSprite(Color.FromArgb(234, 179, 8), Color.FromArgb(133, 77, 14), isArcher: true);
        public static readonly Bitmap HumanSpearSprite = CreateHumanSprite(Color.FromArgb(234, 179, 8), Color.FromArgb(133, 77, 14), isArcher: false);
        public static readonly Bitmap[] HumanGroupSprites = new[]
        {
            CreateHumanSprite(Color.FromArgb(249, 115, 22), Color.FromArgb(154, 52, 18), isArcher: true),
            CreateHumanSprite(Color.FromArgb(20, 184, 166), Color.FromArgb(17, 94, 89), isArcher: true),
            CreateHumanSprite(Color.FromArgb(99, 102, 241), Color.FromArgb(55, 48, 163), isArcher: true),
            CreateHumanSprite(Color.FromArgb(236, 72, 153), Color.FromArgb(157, 23, 77), isArcher: true)
        };
        public static readonly Bitmap[] HumanGroupSpearSprites = new[]
        {
            CreateHumanSprite(Color.FromArgb(249, 115, 22), Color.FromArgb(154, 52, 18), isArcher: false),
            CreateHumanSprite(Color.FromArgb(20, 184, 166), Color.FromArgb(17, 94, 89), isArcher: false),
            CreateHumanSprite(Color.FromArgb(99, 102, 241), Color.FromArgb(55, 48, 163), isArcher: false),
            CreateHumanSprite(Color.FromArgb(236, 72, 153), Color.FromArgb(157, 23, 77), isArcher: false)
        };
        public static readonly Bitmap CampfireSprite = CreateCampfireSprite();
        public static readonly Bitmap MeatSprite = CreateMeatSprite();
        public static readonly Bitmap WoodSprite = CreateWoodSprite();
        public static readonly Bitmap RockSprite = CreateRockSprite();
        public static readonly Bitmap PondSprite = CreatePondSprite();
        public static readonly Bitmap ShelterSprite = CreateShelterSprite();
        public static readonly Bitmap StoneSprite = CreateStoneSprite();
        public static readonly Bitmap HouseSprite = CreateHouseSprite();
        public static readonly Bitmap FenceRingSprite = CreateFenceRingSprite();

        private static Bitmap CreateFoodSprite()
        {
            var bmp = new Bitmap(24, 24);
            using (var g = Graphics.FromImage(bmp))
            using (var leafBrush = new SolidBrush(Color.FromArgb(74, 222, 128)))
            using (var stemPen = new Pen(Color.FromArgb(34, 197, 94), 2f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawLine(stemPen, 12, 20, 12, 10);
                g.FillEllipse(leafBrush, 4, 6, 9, 6);
                g.FillEllipse(leafBrush, 11, 6, 9, 6);
                g.FillEllipse(leafBrush, 8, 3, 8, 7);
            }
            return bmp;
        }

        private static Bitmap CreateFlameSprite()
        {
            var bmp = new Bitmap(24, 28);
            using (var g = Graphics.FromImage(bmp))
            using (var outerBrush = new SolidBrush(Color.FromArgb(235, 239, 68, 68)))
            using (var midBrush = new SolidBrush(Color.FromArgb(240, 249, 115, 22)))
            using (var coreBrush = new SolidBrush(Color.FromArgb(250, 250, 204, 21)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPolygon(outerBrush, new[]
                {
                    new PointF(12f, 2f), new PointF(19f, 11f), new PointF(21f, 20f),
                    new PointF(16f, 26f), new PointF(8f, 26f), new PointF(3f, 20f), new PointF(5f, 11f)
                });
                g.FillPolygon(midBrush, new[]
                {
                    new PointF(12f, 6f), new PointF(17f, 14f), new PointF(16f, 24f),
                    new PointF(8f, 24f), new PointF(7f, 14f)
                });
                g.FillEllipse(coreBrush, 8.5f, 15f, 7f, 9f);
            }
            return bmp;
        }

        private static TextureBrush CreateGroundTextureBrush(Color baseColor, Color patchColor, Color speckColor, int seedOffset)
        {
            var bmp = new Bitmap(96, 96);
            using (var g = Graphics.FromImage(bmp))
            using (var baseBrush = new SolidBrush(baseColor))
            using (var patchBrush = new SolidBrush(Color.FromArgb(95, patchColor)))
            using (var speckPen = new Pen(Color.FromArgb(110, speckColor), 1.2f))
            using (var dotBrush = new SolidBrush(Color.FromArgb(85, speckColor)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillRectangle(baseBrush, 0, 0, 96, 96);
                // 부드러운 지면 명암 패치
                g.FillEllipse(patchBrush, 8, 10, 34, 24);
                g.FillEllipse(patchBrush, 52, 54, 36, 26);
                g.FillEllipse(patchBrush, 60, 6, 26, 20);
                // 계절별 잔디/낙엽/눈 결정 디테일
                int s = 17 + seedOffset * 31;
                for (int i = 0; i < 14; i++)
                {
                    s = (s * 73 + 19) & 0x7FFF;
                    int x = 6 + (s % 84);
                    s = (s * 73 + 19) & 0x7FFF;
                    int y = 6 + (s % 84);
                    if (seedOffset == 3)
                    {
                        g.FillEllipse(dotBrush, x, y, 2.8f, 2.8f);
                    }
                    else if (seedOffset == 2)
                    {
                        g.FillEllipse(dotBrush, x, y, 4.2f, 2.4f);
                    }
                    else
                    {
                        g.DrawLine(speckPen, x, y + 4, x - 2, y);
                        g.DrawLine(speckPen, x, y + 4, x + 2, y - 1);
                    }
                }
            }
            return new TextureBrush(bmp, WrapMode.Tile);
        }

        private static Bitmap CreateFenceRingSprite()
        {
            var bmp = new Bitmap(96, 96);
            using (var g = Graphics.FromImage(bmp))
            using (var railPen = new Pen(Color.FromArgb(215, 146, 90, 42), 3.4f))
            using (var railHiPen = new Pen(Color.FromArgb(150, 217, 168, 108), 1.4f))
            using (var postBrush = new SolidBrush(Color.FromArgb(180, 114, 54)))
            using (var postHiBrush = new SolidBrush(Color.FromArgb(232, 184, 126)))
            using (var postOutline = new Pen(Color.FromArgb(84, 46, 20), 1.4f))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                const float cx = 48f;
                const float cy = 48f;
                const float r = 40f;
                g.DrawEllipse(railPen, cx - r, cy - r, r * 2f, r * 2f);
                g.DrawEllipse(railHiPen, cx - r + 1.5f, cy - r + 1.5f, (r - 1.5f) * 2f, (r - 1.5f) * 2f);

                const int posts = 16;
                for (int i = 0; i < posts; i++)
                {
                    double a = (i * System.Math.PI * 2.0) / posts;
                    float px = cx + (float)System.Math.Cos(a) * r;
                    float py = cy + (float)System.Math.Sin(a) * r;
                    g.FillEllipse(postBrush, px - 4.2f, py - 4.2f, 8.4f, 8.4f);
                    g.FillEllipse(postHiBrush, px - 2.2f, py - 2.6f, 3.6f, 3.6f);
                    g.DrawEllipse(postOutline, px - 4.2f, py - 4.2f, 8.4f, 8.4f);
                }
            }
            return bmp;
        }

        private static Bitmap CreatePreySprite(Color fillColor, Color outlineColor)
        {
            // 2x 슈퍼샘플링 고해상도(64x64) 토끼 스프라이트
            var bmp = new Bitmap(64, 64);
            using (var g = Graphics.FromImage(bmp))
            using (var bodyBrush = new SolidBrush(fillColor))
            using (var highlightBrush = new SolidBrush(Color.FromArgb(75, 255, 255, 255)))
            using (var earBrush = new SolidBrush(Color.FromArgb(224, 242, 254)))
            using (var tailBrush = new SolidBrush(Color.FromArgb(240, 249, 255)))
            using (var eyeBrush = new SolidBrush(Color.FromArgb(15, 23, 42)))
            using (var outlinePen = new Pen(outlineColor, 2.8f))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                // 솜털 꼬리
                g.FillEllipse(tailBrush, 6, 24, 12, 16);
                g.DrawEllipse(outlinePen, 6, 24, 12, 16);
                // 몸통 + 등 하이라이트
                g.FillEllipse(bodyBrush, 12, 14, 38, 36);
                g.FillEllipse(highlightBrush, 18, 18, 22, 14);
                g.DrawEllipse(outlinePen, 12, 14, 38, 36);
                // 귀 2개
                g.FillEllipse(bodyBrush, 22, 6, 17, 11);
                g.FillEllipse(earBrush, 26, 9, 10, 6);
                g.DrawEllipse(outlinePen, 22, 6, 17, 11);
                g.FillEllipse(bodyBrush, 22, 47, 17, 11);
                g.FillEllipse(earBrush, 26, 49, 10, 6);
                g.DrawEllipse(outlinePen, 22, 47, 17, 11);
                // 눈 2개 + 반짝임
                g.FillEllipse(eyeBrush, 39, 21, 6.5f, 6.5f);
                g.FillEllipse(eyeBrush, 39, 36, 6.5f, 6.5f);
                g.FillEllipse(tailBrush, 41, 22, 2.2f, 2.2f);
                g.FillEllipse(tailBrush, 41, 37, 2.2f, 2.2f);
            }
            return bmp;
        }

        private static Bitmap CreatePredatorSprite(Color fillColor, Color outlineColor)
        {
            // 2x 슈퍼샘플링 고해상도(64x64) 여우 스프라이트 (흰 꼬리 끝 + 음영)
            var bmp = new Bitmap(64, 64);
            using (var g = Graphics.FromImage(bmp))
            using (var bodyBrush = new SolidBrush(fillColor))
            using (var tailTipBrush = new SolidBrush(Color.FromArgb(248, 250, 252)))
            using (var highlightBrush = new SolidBrush(Color.FromArgb(60, 255, 255, 255)))
            using (var eyeBrush = new SolidBrush(Color.FromArgb(254, 240, 138)))
            using (var outlinePen = new Pen(outlineColor, 2.8f))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                // 꼬리 (흰 끝부분)
                g.FillEllipse(tailTipBrush, 3, 26, 14, 12);
                var bodyPts = new PointF[]
                {
                    new PointF(10f, 32f),
                    new PointF(22f, 14f),
                    new PointF(40f, 16f),
                    new PointF(58f, 32f),
                    new PointF(40f, 48f),
                    new PointF(22f, 50f)
                };
                g.FillPolygon(bodyBrush, bodyPts);
                g.FillEllipse(highlightBrush, 22, 20, 22, 12);
                g.DrawPolygon(outlinePen, bodyPts);
                // 뾰족한 귀 2개
                g.FillPolygon(bodyBrush, new[] { new PointF(24f, 16f), new PointF(18f, 5f), new PointF(33f, 14f) });
                g.FillPolygon(bodyBrush, new[] { new PointF(24f, 48f), new PointF(18f, 59f), new PointF(33f, 50f) });
                // 날카로운 눈 + 코
                g.FillEllipse(eyeBrush, 39, 21, 6.4f, 5.4f);
                g.FillEllipse(eyeBrush, 39, 37, 6.4f, 5.4f);
                g.FillEllipse(outlinePen.Brush, 54, 29.5f, 5f, 5f);
            }
            return bmp;
        }

        private static Bitmap CreateBearSprite(bool isAlphaBoss)
        {
            // 2x 슈퍼샘플링 고해상도(72x72) 곰 / 알파곰 보스 스프라이트
            var bmp = new Bitmap(72, 72);
            Color fur = isAlphaBoss ? Color.FromArgb(72, 42, 82) : Color.FromArgb(146, 92, 48);
            Color outline = isAlphaBoss ? Color.FromArgb(168, 85, 247) : Color.FromArgb(92, 54, 24);
            Color snout = isAlphaBoss ? Color.FromArgb(196, 160, 212) : Color.FromArgb(214, 174, 130);
            using (var g = Graphics.FromImage(bmp))
            using (var furBrush = new SolidBrush(fur))
            using (var hiBrush = new SolidBrush(Color.FromArgb(55, 255, 255, 255)))
            using (var snoutBrush = new SolidBrush(snout))
            using (var noseBrush = new SolidBrush(Color.FromArgb(15, 23, 42)))
            using (var eyeBrush = new SolidBrush(isAlphaBoss ? Color.FromArgb(250, 204, 21) : Color.FromArgb(15, 23, 42)))
            using (var scarPen = new Pen(Color.FromArgb(239, 68, 68), 2.4f))
            using (var outlinePen = new Pen(outline, 3.2f))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                // 둥근 곰 귀 2개
                g.FillEllipse(furBrush, 24, 6, 18, 16);
                g.DrawEllipse(outlinePen, 24, 6, 18, 16);
                g.FillEllipse(furBrush, 24, 50, 18, 16);
                g.DrawEllipse(outlinePen, 24, 50, 18, 16);
                // 묵직한 몸통 + 어깨 하이라이트
                g.FillEllipse(furBrush, 8, 12, 52, 48);
                g.FillEllipse(hiBrush, 16, 18, 28, 16);
                g.DrawEllipse(outlinePen, 8, 12, 52, 48);
                // 주둥이
                g.FillEllipse(snoutBrush, 44, 26, 20, 20);
                g.FillEllipse(noseBrush, 58, 33, 6, 6);
                // 눈
                g.FillEllipse(eyeBrush, 42, 23, 6.2f, 6.2f);
                g.FillEllipse(eyeBrush, 42, 42, 6.2f, 6.2f);
                if (isAlphaBoss)
                {
                    // 알파곰 보스 전용 붉은 전투 흉터
                    g.DrawLine(scarPen, 24, 24, 38, 34);
                    g.DrawLine(scarPen, 26, 30, 36, 38);
                }
            }
            return bmp;
        }

        private static Bitmap CreateHumanSprite(Color cloakColor, Color outlineColor, bool isArcher)
        {
            // 2x 슈퍼샘플링 고해상도(64x64) 인간 (궁수 활 vs 창병 창 구분)
            var bmp = new Bitmap(64, 64);
            using (var g = Graphics.FromImage(bmp))
            using (var cloakBrush = new SolidBrush(cloakColor))
            using (var hiBrush = new SolidBrush(Color.FromArgb(65, 255, 255, 255)))
            using (var headBrush = new SolidBrush(Color.FromArgb(254, 243, 199)))
            using (var bowPen = new Pen(Color.FromArgb(56, 189, 248), 3.6f))
            using (var spearShaftPen = new Pen(Color.FromArgb(217, 168, 108), 3.2f))
            using (var spearTipBrush = new SolidBrush(Color.FromArgb(226, 232, 240)))
            using (var outlinePen = new Pen(outlineColor, 2.8f))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                // 망토/몸통
                g.FillEllipse(cloakBrush, 10, 14, 34, 36);
                g.FillEllipse(hiBrush, 14, 18, 18, 12);
                g.DrawEllipse(outlinePen, 10, 14, 34, 36);
                // 머리
                g.FillEllipse(headBrush, 20, 20, 24, 24);
                g.DrawEllipse(outlinePen, 20, 20, 24, 24);
                if (isArcher)
                {
                    // 전방(+X) 활 아크
                    g.DrawArc(bowPen, 34, 12, 22, 40, -70, 140);
                }
                else
                {
                    // 전방(+X) 목재 창 + 은빛 창날
                    g.DrawLine(spearShaftPen, 26, 46, 56, 46);
                    g.FillPolygon(spearTipBrush, new[] { new PointF(52f, 41f), new PointF(63f, 46f), new PointF(52f, 51f) });
                }
            }
            return bmp;
        }

        private static Bitmap CreateCampfireSprite()
        {
            var bmp = new Bitmap(36, 36);
            using (var g = Graphics.FromImage(bmp))
            using (var logBrush = new SolidBrush(Color.FromArgb(120, 68, 32)))
            using (var logPen = new Pen(Color.FromArgb(78, 42, 18), 1.4f))
            using (var outerFlame = new SolidBrush(Color.FromArgb(239, 68, 68)))
            using (var midFlame = new SolidBrush(Color.FromArgb(249, 115, 22)))
            using (var innerFlame = new SolidBrush(Color.FromArgb(254, 240, 138)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // 교차된 장작 2개
                g.TranslateTransform(18, 25);
                g.RotateTransform(26);
                g.FillRectangle(logBrush, -13, -3, 26, 6);
                g.DrawRectangle(logPen, -13, -3, 26, 6);
                g.RotateTransform(-52);
                g.FillRectangle(logBrush, -13, -3, 26, 6);
                g.DrawRectangle(logPen, -13, -3, 26, 6);
                g.ResetTransform();

                // 외곽 붉은 불꽃
                var outerPts = new[]
                {
                    new PointF(18f, 3f),
                    new PointF(27f, 15f),
                    new PointF(25f, 25f),
                    new PointF(11f, 25f),
                    new PointF(9f, 15f)
                };
                g.FillPolygon(outerFlame, outerPts);

                // 중간 주황 불꽃
                var midPts = new[]
                {
                    new PointF(18f, 8f),
                    new PointF(24f, 17f),
                    new PointF(22f, 24f),
                    new PointF(14f, 24f),
                    new PointF(12f, 17f)
                };
                g.FillPolygon(midFlame, midPts);

                // 중심 노란 불꽃 코어
                g.FillEllipse(innerFlame, 14.5f, 15f, 7f, 9f);
            }
            return bmp;
        }

        private static Bitmap CreateMeatSprite()
        {
            var bmp = new Bitmap(24, 24);
            using (var g = Graphics.FromImage(bmp))
            using (var boneBrush = new SolidBrush(Color.FromArgb(241, 245, 249)))
            using (var meatBrush = new SolidBrush(Color.FromArgb(220, 38, 38)))
            using (var fatBrush = new SolidBrush(Color.FromArgb(254, 202, 202)))
            using (var outlinePen = new Pen(Color.FromArgb(127, 29, 29), 1.4f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // 뼈 손잡이
                g.TranslateTransform(12, 12);
                g.RotateTransform(-35);
                g.FillRectangle(boneBrush, 2, -2.5f, 8, 5);
                g.FillEllipse(boneBrush, 8, -4f, 4.5f, 4.5f);
                g.FillEllipse(boneBrush, 8, -0.5f, 4.5f, 4.5f);
                // 고기 본체
                g.FillEllipse(meatBrush, -10, -6.5f, 14, 13);
                g.DrawEllipse(outlinePen, -10, -6.5f, 14, 13);
                g.FillEllipse(fatBrush, -6.5f, -3.5f, 4.5f, 3.5f);
                g.ResetTransform();
            }
            return bmp;
        }

        private static Bitmap CreateWoodSprite()
        {
            var bmp = new Bitmap(24, 24);
            using (var g = Graphics.FromImage(bmp))
            using (var barkBrush = new SolidBrush(Color.FromArgb(146, 64, 14)))
            using (var barkPen = new Pen(Color.FromArgb(92, 40, 12), 1.2f))
            using (var cutBrush = new SolidBrush(Color.FromArgb(217, 160, 91)))
            using (var leafBrush = new SolidBrush(Color.FromArgb(74, 222, 128)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // 교차된 나뭇가지 2개
                g.TranslateTransform(12, 12);
                g.RotateTransform(-30);
                g.FillRectangle(barkBrush, -9, -2.2f, 18, 4.4f);
                g.DrawRectangle(barkPen, -9, -2.2f, 18, 4.4f);
                g.FillEllipse(cutBrush, 7, -2.2f, 3.5f, 4.4f);
                g.RotateTransform(58);
                g.FillRectangle(barkBrush, -8, -2f, 16, 4f);
                g.DrawRectangle(barkPen, -8, -2f, 16, 4f);
                g.FillEllipse(leafBrush, 4, -5.5f, 5f, 3.5f);
                g.ResetTransform();
            }
            return bmp;
        }

        private static Bitmap CreateRockSprite()
        {
            var bmp = new Bitmap(64, 64);
            using (var g = Graphics.FromImage(bmp))
            using (var shadowBrush = new SolidBrush(Color.FromArgb(45, 55, 72)))
            using (var baseBrush = new SolidBrush(Color.FromArgb(82, 96, 117)))
            using (var lightFacet = new SolidBrush(Color.FromArgb(124, 140, 163)))
            using (var darkFacet = new SolidBrush(Color.FromArgb(58, 70, 88)))
            using (var outlinePen = new Pen(Color.FromArgb(30, 41, 59), 2.2f))
            using (var crackPen = new Pen(Color.FromArgb(45, 55, 72), 1.6f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // 바닥 그림자
                g.FillEllipse(shadowBrush, 6, 44, 52, 14);

                // 다각형 큰 바위 외형
                var rockPts = new[]
                {
                    new PointF(10f, 44f),
                    new PointF(6f, 28f),
                    new PointF(16f, 12f),
                    new PointF(35f, 8f),
                    new PointF(52f, 16f),
                    new PointF(58f, 32f),
                    new PointF(50f, 48f),
                    new PointF(26f, 52f)
                };
                g.FillPolygon(baseBrush, rockPts);

                // 좌상단 밝은 암석 면
                var topFacet = new[]
                {
                    new PointF(16f, 12f),
                    new PointF(35f, 8f),
                    new PointF(42f, 22f),
                    new PointF(24f, 28f),
                    new PointF(10f, 26f)
                };
                g.FillPolygon(lightFacet, topFacet);

                // 우하단 어두운 음영 면
                var rightFacet = new[]
                {
                    new PointF(42f, 22f),
                    new PointF(52f, 16f),
                    new PointF(58f, 32f),
                    new PointF(50f, 48f),
                    new PointF(34f, 44f)
                };
                g.FillPolygon(darkFacet, rightFacet);

                // 암석 균열선 및 외곽선
                g.DrawPolygon(outlinePen, rockPts);
                g.DrawLine(crackPen, 24f, 28f, 34f, 44f);
                g.DrawLine(crackPen, 24f, 28f, 13f, 39f);
                g.DrawLine(crackPen, 42f, 22f, 24f, 28f);
            }
            return bmp;
        }

        private static Bitmap CreatePondSprite()
        {
            var bmp = new Bitmap(96, 96);
            using (var g = Graphics.FromImage(bmp))
            using (var shoreBrush = new SolidBrush(Color.FromArgb(65, 56, 189, 248)))
            using (var waterBrush = new SolidBrush(Color.FromArgb(115, 14, 116, 144)))
            using (var deepBrush = new SolidBrush(Color.FromArgb(135, 12, 74, 110)))
            using (var shorePen = new Pen(Color.FromArgb(165, 56, 189, 248), 2.0f))
            using (var ripplePen = new Pen(Color.FromArgb(150, 186, 230, 253), 1.8f))
            using (var padBrush = new SolidBrush(Color.FromArgb(185, 34, 197, 94)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // 얕은 물가 외곽 + 깊은 수면
                g.FillEllipse(shoreBrush, 4, 6, 88, 84);
                g.FillEllipse(waterBrush, 10, 12, 76, 72);
                g.FillEllipse(deepBrush, 22, 24, 52, 48);
                g.DrawEllipse(shorePen, 4, 6, 88, 84);

                // 물결 하이라이트 호
                g.DrawArc(ripplePen, 22, 24, 34, 22, 200, 105);
                g.DrawArc(ripplePen, 42, 46, 28, 18, 25, 115);

                // 수련 잎 2개
                g.FillPie(padBrush, 20, 56, 14, 12, 30, 310);
                g.FillPie(padBrush, 62, 26, 12, 11, 200, 310);
            }
            return bmp;
        }

        private static Bitmap CreateShelterSprite()
        {
            var bmp = new Bitmap(96, 96);
            using (var g = Graphics.FromImage(bmp))
            using (var zoneBrush = new SolidBrush(Color.FromArgb(30, 34, 197, 94)))
            using (var zonePen = new Pen(Color.FromArgb(90, 74, 222, 128), 1.6f) { DashStyle = DashStyle.Dash })
            using (var bushDark = new SolidBrush(Color.FromArgb(75, 21, 128, 61)))
            using (var bushLight = new SolidBrush(Color.FromArgb(85, 74, 222, 128)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // 은신처 영역 원
                g.FillEllipse(zoneBrush, 4, 4, 88, 88);
                g.DrawEllipse(zonePen, 4, 4, 88, 88);

                // 가장자리·내부에 겹쳐진 반투명 수풀/나무 잎사귀 클러스터 (내부 토끼 시인성 유지)
                g.FillEllipse(bushDark, 14, 14, 26, 24);
                g.FillEllipse(bushLight, 18, 16, 18, 16);

                g.FillEllipse(bushDark, 56, 16, 24, 22);
                g.FillEllipse(bushLight, 60, 18, 16, 15);

                g.FillEllipse(bushDark, 16, 58, 25, 22);
                g.FillEllipse(bushLight, 20, 60, 17, 15);

                g.FillEllipse(bushDark, 54, 56, 26, 24);
                g.FillEllipse(bushLight, 58, 59, 18, 16);

                g.FillEllipse(bushDark, 38, 36, 20, 18);
                g.FillEllipse(bushLight, 41, 38, 13, 12);
            }
            return bmp;
        }

        private static Bitmap CreateStoneSprite()
        {
            var bmp = new Bitmap(24, 24);
            using (var g = Graphics.FromImage(bmp))
            using (var baseBrush = new SolidBrush(Color.FromArgb(100, 116, 139)))
            using (var lightBrush = new SolidBrush(Color.FromArgb(148, 163, 184)))
            using (var darkPen = new Pen(Color.FromArgb(51, 65, 85), 1.3f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var pts = new[]
                {
                    new PointF(5f, 16f),
                    new PointF(4f, 10f),
                    new PointF(10f, 5f),
                    new PointF(18f, 6f),
                    new PointF(20f, 13f),
                    new PointF(15f, 19f),
                    new PointF(8f, 19f)
                };
                g.FillPolygon(baseBrush, pts);
                g.FillPolygon(lightBrush, new[] { new PointF(10f, 5f), new PointF(18f, 6f), new PointF(15f, 12f), new PointF(8f, 11f) });
                g.DrawPolygon(darkPen, pts);
            }
            return bmp;
        }

        private static Bitmap CreateHouseSprite()
        {
            var bmp = new Bitmap(48, 48);
            using (var g = Graphics.FromImage(bmp))
            using (var wallBrush = new SolidBrush(Color.FromArgb(180, 120, 68)))
            using (var roofBrush = new SolidBrush(Color.FromArgb(185, 28, 28)))
            using (var roofHighlight = new SolidBrush(Color.FromArgb(220, 38, 38)))
            using (var doorBrush = new SolidBrush(Color.FromArgb(69, 39, 18)))
            using (var windowBrush = new SolidBrush(Color.FromArgb(253, 224, 71)))
            using (var outlinePen = new Pen(Color.FromArgb(41, 24, 12), 1.6f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // 통나무 벽체
                g.FillRectangle(wallBrush, 10, 22, 28, 20);
                g.DrawRectangle(outlinePen, 10, 22, 28, 20);

                // 지붕 삼각형
                var roofPts = new[] { new PointF(24f, 6f), new PointF(42f, 23f), new PointF(6f, 23f) };
                g.FillPolygon(roofBrush, roofPts);
                g.FillPolygon(roofHighlight, new[] { new PointF(24f, 6f), new PointF(24f, 23f), new PointF(6f, 23f) });
                g.DrawPolygon(outlinePen, roofPts);

                // 문 & 따뜻한 불빛 창문
                g.FillRectangle(doorBrush, 20, 30, 8, 12);
                g.FillRectangle(windowBrush, 13, 26, 5, 5);
                g.FillRectangle(windowBrush, 30, 26, 5, 5);
            }
            return bmp;
        }
    }
}
