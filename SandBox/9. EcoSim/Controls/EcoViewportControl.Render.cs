using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GateHelper.EcoSim.Models;
using GateHelper.EcoSim.Rendering;
using GateHelper.EcoSim.Services;

namespace GateHelper.EcoSim.Controls
{
    public sealed partial class EcoViewportControl
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (_engine == null || Width <= 0 || Height <= 0)
            {
                g.FillRectangle(EcoRenderCache.SeasonGroundBrushes[0], 0, 0, Width, Height);
                return;
            }

            GetCameraTransform(out float viewLeft, out float viewTop, out float viewW, out float viewH, out float sx, out float sy, out float scaleAvg);
            float viewRight = viewLeft + viewW;
            float viewBottom = viewTop + viewH;
            int tick = _engine.TickCount;

            // 계절별 오프스크린 지면 텍스처 배경 (카메라 패닝에 맞춰 자연스럽게 스크롤, Zero-GC)
            int seasonIdx = (int)_engine.CurrentSeason & 3;
            float offX = -((viewLeft * sx) % 96f);
            float offY = -((viewTop * sy) % 96f);
            g.TranslateTransform(offX, offY);
            g.FillRectangle(EcoRenderCache.SeasonGroundBrushes[seasonIdx], -96f, -96f, Width + 192f, Height + 192f);
            g.ResetTransform();

            // -1. 지형 장애물 (연못 물결 애니메이션 & 바위 그림자) 렌더링
            var terrains = _engine.Terrains;
            for (int i = 0; i < terrains.Count; i++)
            {
                var t = terrains[i];
                if (t.X + t.Radius < viewLeft || t.X - t.Radius > viewRight ||
                    t.Y + t.Radius < viewTop || t.Y - t.Radius > viewBottom) continue;
                float tx = (t.X - viewLeft) * sx;
                float ty = (t.Y - viewTop) * sy;
                float trx = t.Radius * sx;
                float try_ = t.Radius * sy;
                if (t.IsWater)
                {
                    g.DrawImage(EcoRenderCache.PondSprite, tx - trx, ty - try_, trx * 2f, try_ * 2f);
                    // 은은한 연못 물결 파문 링
                    float phase = ((tick + i * 23) % 60) / 60f;
                    float rrx = trx * (0.32f + phase * 0.56f);
                    float rry = try_ * (0.32f + phase * 0.56f);
                    g.DrawEllipse(EcoRenderCache.PondRipplePen, tx - rrx, ty - rry, rrx * 2f, rry * 2f);
                }
                else
                {
                    g.FillEllipse(EcoRenderCache.ShadowBrush, tx - trx * 0.85f, ty + try_ * 0.35f, trx * 1.85f, try_ * 0.85f);
                    g.DrawImage(EcoRenderCache.RockSprite, tx - trx, ty - try_, trx * 2f, try_ * 2f);
                }
            }

            // 0. 은신처(수풀) 지대 렌더링
            if (_engine.EnableShelters)
            {
                var shelters = _engine.Shelters;
                for (int i = 0; i < shelters.Count; i++)
                {
                    var sh = shelters[i];
                    if (sh.X + sh.Radius < viewLeft || sh.X - sh.Radius > viewRight ||
                        sh.Y + sh.Radius < viewTop || sh.Y - sh.Radius > viewBottom) continue;
                    float shX = (sh.X - viewLeft) * sx;
                    float shY = (sh.Y - viewTop) * sy;
                    float shRx = sh.Radius * sx;
                    float shRy = sh.Radius * sy;
                    g.DrawImage(EcoRenderCache.ShelterSprite, shX - shRx, shY - shRy, shRx * 2f, shRy * 2f);
                }
            }

            // 0.5 사체-비료 지점 렌더링
            if (_engine.EnableCompost)
            {
                var composts = _engine.Composts;
                for (int i = 0; i < composts.Count; i++)
                {
                    var c = composts[i];
                    if (c.X < viewLeft - 8f || c.X > viewRight + 8f ||
                        c.Y < viewTop - 8f || c.Y > viewBottom + 8f) continue;
                    float cx = (c.X - viewLeft) * sx;
                    float cy = (c.Y - viewTop) * sy;
                    g.FillEllipse(EcoRenderCache.CompostBrush, cx - 3.2f, cy - 3.2f, 6.4f, 6.4f);
                }
            }

            // 0.6 인간 거점 모닥불 렌더링 (그룹별 고유 색상 + 잔여 수명 바)
            var campfires = _engine.Campfires;
            bool isWinterNow = _engine.EnableSeasons && _engine.CurrentSeason == EcoSeason.Winter;
            for (int i = 0; i < campfires.Count; i++)
            {
                var cf = campfires[i];
                float maxR = cf.Radius * 1.5f;
                if (cf.X + maxR < viewLeft || cf.X - maxR > viewRight ||
                    cf.Y + maxR < viewTop || cf.Y - maxR > viewBottom) continue;
                int gIdx = (cf.GroupId > 0 ? cf.GroupId - 1 : i) & 3;
                float cfx = (cf.X - viewLeft) * sx;
                float cfy = (cf.Y - viewTop) * sy;
                float pulse = 1.0f + 0.055f * (float)Math.Sin(tick * 0.28f + i * 1.7f);
                float cfrx = cf.Radius * sx * pulse;
                float cfry = cf.Radius * sy * pulse;
                g.FillEllipse(EcoRenderCache.CampfireGroupGlowBrushes[gIdx], cfx - cfrx, cfy - cfry, cfrx * 2f, cfry * 2f);
                g.FillEllipse(EcoRenderCache.CampfireFlickerBrush, cfx - 18f * pulse, cfy - 18f * pulse, 36f * pulse, 36f * pulse);
                g.DrawEllipse(EcoRenderCache.CampfireGroupPens[gIdx], cfx - cfrx, cfy - cfry, cfrx * 2f, cfry * 2f);
                if (isWinterNow)
                {
                    float gRx = cf.Radius * 1.45f * sx;
                    float gRy = cf.Radius * 1.45f * sy;
                    g.DrawEllipse(EcoRenderCache.CampfireGroupPens[gIdx], cfx - gRx, cfy - gRy, gRx * 2f, gRy * 2f);
                }

                const float spriteSize = 24f;
                g.FillEllipse(EcoRenderCache.ShadowBrush, cfx - 11f, cfy + 5f, 22f, 9f);
                g.DrawImage(EcoRenderCache.CampfireSprite, cfx - spriteSize * 0.5f, cfy - spriteSize * 0.5f, spriteSize, spriteSize);
                if (cf.MaxTicks > 0)
                {
                    DrawMiniHpBar(g, cfx, cfy + spriteSize * 0.5f + 2f, 24f, 3f, cf.RemainingTicks / (float)cf.MaxTicks, EcoRenderCache.CampfireCoreBrush);
                }
            }

            // 0.7 인간 오두막(집) 렌더링
            var houses = _engine.Houses;
            for (int i = 0; i < houses.Count; i++)
            {
                var h = houses[i];
                if (h.X + h.Radius < viewLeft || h.X - h.Radius > viewRight ||
                    h.Y + h.Radius < viewTop || h.Y - h.Radius > viewBottom) continue;
                float hx = (h.X - viewLeft) * sx;
                float hy = (h.Y - viewTop) * sy;
                float hrx = h.Radius * sx;
                float hry = h.Radius * sy;
                g.FillEllipse(EcoRenderCache.HouseZoneBrush, hx - hrx, hy - hry, hrx * 2f, hry * 2f);
                g.DrawEllipse(EcoRenderCache.HouseZonePen, hx - hrx, hy - hry, hrx * 2f, hry * 2f);
                if (h.HasFence)
                {
                    // 7년차 나무울타리 통나무 목책 스프라이트
                    g.DrawImage(EcoRenderCache.FenceRingSprite, hx - 27f, hy - 27f, 54f, 54f);
                }
                if (h.Id == _selectedHouseId)
                {
                    g.DrawEllipse(EcoRenderCache.SelectionPen, hx - 22f, hy - 22f, 44f, 44f);
                }
                g.FillEllipse(EcoRenderCache.ShadowBrush, hx - 16f, hy + 10f, 34f, 11f);
                g.DrawImage(EcoRenderCache.HouseSprite, hx - 18f, hy - 18f, 36f, 36f);
                if (h.IsComplete)
                {
                    // 완공 오두막 굴뚝 연기 (2개 부드러운 상승 입자)
                    float sm1 = ((tick + h.Id * 19) % 42) / 42f;
                    float sm2 = ((tick + h.Id * 19 + 21) % 42) / 42f;
                    g.FillEllipse(EcoRenderCache.SmokeBrush, hx + 6f + sm1 * 5f, hy - 18f - sm1 * 14f, 4f + sm1 * 4f, 4f + sm1 * 4f);
                    g.FillEllipse(EcoRenderCache.SmokeBrush, hx + 6f + sm2 * 5f, hy - 18f - sm2 * 14f, 4f + sm2 * 4f, 4f + sm2 * 4f);
                }
                float ratio = h.IsComplete ? (h.Hp / Math.Max(1f, h.MaxHp)) : (h.BuildProgress / (float)Math.Max(1, h.BuildTarget));
                DrawMiniHpBar(g, hx, hy + 20f, 32f, 3.5f, ratio, h.IsComplete ? EcoRenderCache.HouseHpBrush : EcoRenderCache.PlayerTagBrush);
            }

            // 1. 먹이 렌더링 (새싹 스프라이트 + 뷰포트 컬링)
            var foods = _engine.Foods;
            for (int i = 0; i < foods.Count; i++)
            {
                var f = foods[i];
                if (f.X < viewLeft - 10f || f.X > viewRight + 10f ||
                    f.Y < viewTop - 10f || f.Y > viewBottom + 10f) continue;
                float fx = (f.X - viewLeft) * sx;
                float fy = (f.Y - viewTop) * sy;
                g.DrawImage(EcoRenderCache.FoodSprite, fx - 5.5f, fy - 5.5f, 11f, 11f);
            }

            // 2. 생명체 렌더링 (진행 방향으로 회전하는 벡터 스프라이트 + 뷰포트 컬링)
            var orgs = _engine.Organisms;
            for (int i = 0; i < orgs.Count; i++)
            {
                var o = orgs[i];
                if (!o.IsAlive) continue;
                float cullMargin = Math.Max(30f, o.Dna.Vision);
                if (o.X < viewLeft - cullMargin || o.X > viewRight + cullMargin ||
                    o.Y < viewTop - cullMargin || o.Y > viewBottom + cullMargin) continue;

                float ox = (o.X - viewLeft) * sx;
                float oy = (o.Y - viewTop) * sy;
                float r = Math.Max(4.8f, o.Dna.Size * 1.25f * scaleAvg);

                bool isSelected = o.Id == _selectedOrganismId;
                if (isSelected)
                {
                    float vr = o.Dna.Vision * scaleAvg;
                    g.FillEllipse(EcoRenderCache.SelectionVisionBrush, ox - vr, oy - vr, vr * 2f, vr * 2f);
                    g.DrawEllipse(EcoRenderCache.SelectionVisionPen, ox - vr, oy - vr, vr * 2f, vr * 2f);
                }

                Bitmap sprite;
                switch (o.Species)
                {
                    case EcoSpecies.Prey:
                        sprite = o.Dna.Speed >= 3.0f ? EcoRenderCache.PreyFastSprite : EcoRenderCache.PreySprite;
                        break;
                    case EcoSpecies.Predator:
                        sprite = o.Dna.Speed >= 3.4f ? EcoRenderCache.PredatorFastSprite : EcoRenderCache.PredatorSprite;
                        break;
                    case EcoSpecies.Bear:
                        sprite = o.IsAlphaBoss ? EcoRenderCache.AlphaBearSprite : EcoRenderCache.BearSprite;
                        break;
                    default:
                        bool isArcher = o.Kills >= 3;
                        if (o.CampfireGroupId > 0)
                        {
                            int gi = (o.CampfireGroupId - 1) & 3;
                            sprite = isArcher ? EcoRenderCache.HumanGroupSprites[gi] : EcoRenderCache.HumanGroupSpearSprites[gi];
                        }
                        else
                        {
                            sprite = isArcher ? EcoRenderCache.HumanSprite : EcoRenderCache.HumanSpearSprite;
                        }
                        break;
                }

                // 바닥 그림자 (2.5D 입체감)
                g.FillEllipse(EcoRenderCache.ShadowBrush, ox - r * 0.82f, oy + r * 0.42f, r * 1.64f, r * 0.72f);

                // 이동 중인 개체에 미세한 발걸음 바운스 적용
                bool isStill = o.IsHibernating || o.IsBurrowing || o.IsAmbushing || o.StunTicks > 0 || o.FishingTicks > 0;
                float bobY = isStill ? 0f : (float)Math.Sin((tick + o.Id * 7) * 0.42f) * 1.25f;

                float angleDeg = (float)(Math.Atan2(o.Vy, o.Vx) * (180.0 / Math.PI));
                g.TranslateTransform(ox, oy + bobY);
                g.RotateTransform(angleDeg);
                g.DrawImage(sprite, -r, -r, r * 2f, r * 2f);
                g.ResetTransform();

                // 스킬 전용 초경량 시각 이펙트
                if (o.Species == EcoSpecies.Prey && o.ActiveSkillDisplayTicks > 25 && o.ActiveSkillName == "경계 울음!")
                {
                    float wave = (50 - o.ActiveSkillDisplayTicks) / 25f;
                    float wr = r + 6f + wave * 22f;
                    g.DrawEllipse(EcoRenderCache.AlarmCryPen, ox - wr, oy - wr, wr * 2f, wr * 2f);
                }
                else if (o.Species == EcoSpecies.Human && o.FishingTicks > 0)
                {
                    // 가장 가까운 연못 방향으로 낚싯대 + 빨간 찌 + 파문
                    float rodX = ox + 16f;
                    float rodY = oy + 4f;
                    float bestD2 = float.MaxValue;
                    for (int ti = 0; ti < terrains.Count; ti++)
                    {
                        if (!terrains[ti].IsWater) continue;
                        float tdx = terrains[ti].X - o.X;
                        float tdy = terrains[ti].Y - o.Y;
                        float d2 = tdx * tdx + tdy * tdy;
                        if (d2 < bestD2 && d2 > 1f)
                        {
                            bestD2 = d2;
                            float inv = 1f / (float)Math.Sqrt(d2);
                            rodX = ox + tdx * inv * 18f;
                            rodY = oy + tdy * inv * 18f;
                        }
                    }
                    g.DrawLine(EcoRenderCache.FishingRodPen, ox, oy, rodX, rodY);
                    g.FillEllipse(EcoRenderCache.BobberBrush, rodX - 2f, rodY - 2f, 4f, 4f);
                    float rip = ((tick + o.Id * 5) % 24) / 24f;
                    float rr = 3f + rip * 7f;
                    g.DrawEllipse(EcoRenderCache.PondRipplePen, rodX - rr, rodY - rr, rr * 2f, rr * 2f);
                }

                if (o.SkillActiveTicks > 0)
                {
                    g.DrawEllipse(EcoRenderCache.BearFrenzyPen, ox - r - 3f, oy - r - 3f, (r + 3f) * 2f, (r + 3f) * 2f);
                }
                else if (o.IsAmbushing)
                {
                    g.DrawEllipse(EcoRenderCache.AmbushRingPen, ox - r - 3f, oy - r - 3f, (r + 3f) * 2f, (r + 3f) * 2f);
                    g.FillEllipse(EcoRenderCache.AmbushEyeBrush, ox - 3.5f, oy - 2f, 2.6f, 2.2f);
                    g.FillEllipse(EcoRenderCache.AmbushEyeBrush, ox + 1.0f, oy - 2f, 2.6f, 2.2f);
                    g.DrawString("은신", EcoRenderCache.SmallFont, EcoRenderCache.TextMutedBrush, ox - 10f, oy - r - 14f);
                }

                if (o.IsPlayer)
                {
                    // 4~5단계 인간 플레이어일 때 공격 사거리 원 표시
                    if (o.Species == EcoSpecies.Human)
                    {
                        float pRange = (_engine.PlayerStage >= 5 ? 128f : 54f) * (_engine.PlayerDamageMult > 1.05f ? 1.15f : 1.0f);
                        float wrx = pRange * sx;
                        float wry = pRange * sy;
                        g.DrawEllipse(EcoRenderCache.PlayerRangePen, ox - wrx, oy - wry, wrx * 2f, wry * 2f);
                    }
                    g.DrawEllipse(EcoRenderCache.PlayerRingPen, ox - r - 4f, oy - r - 4f, (r + 4f) * 2f, (r + 4f) * 2f);
                    g.DrawString("YOU", EcoRenderCache.BoldSmallFont, EcoRenderCache.PlayerTagBrush, ox - 12f, oy - r - 17f);
                    DrawMiniHpBar(g, ox, oy + r + 5f, 28f, 4f, o.Energy / Math.Max(1f, o.MaxEnergy), EcoRenderCache.PlayerHpBrush);
                }
                else if (o.IsAlphaBoss)
                {
                    g.DrawEllipse(EcoRenderCache.AlphaBossRingPen, ox - r - 4f, oy - r - 4f, (r + 4f) * 2f, (r + 4f) * 2f);
                    g.DrawString("BOSS", EcoRenderCache.BoldSmallFont, EcoRenderCache.AlphaBossTagBrush, ox - 15f, oy - r - 17f);
                    DrawMiniHpBar(g, ox, oy + r + 5f, 38f, 5f, o.Energy / Math.Max(1f, o.MaxEnergy), EcoRenderCache.BossHpBrush);
                }
                else if (o.Id == _engine.HallOfFame.LivingLegendId)
                {
                    g.DrawString("★", EcoRenderCache.BoldSmallFont, EcoRenderCache.LegendStarBrush, ox - 5.5f, oy - r - 13f);
                }
                else if (o.Level >= 10)
                {
                    g.DrawString(EcoRenderCache.LevelTagStrings[10], EcoRenderCache.BoldSmallFont, EcoRenderCache.LegendStarBrush, ox - 14f, oy - r - 14f);
                }

                if (o.IsHibernating)
                {
                    g.DrawString("Zzz", EcoRenderCache.BoldSmallFont, EcoRenderCache.TextMutedBrush, ox + r * 0.5f, oy - r - 10f);
                }
                else if (o.IsBurrowing)
                {
                    g.DrawString("굴", EcoRenderCache.BoldSmallFont, EcoRenderCache.TextMutedBrush, ox + r * 0.4f, oy - r - 10f);
                }
                if (o.StunTicks > 0)
                {
                    g.DrawString("⚡", EcoRenderCache.BoldSmallFont, EcoRenderCache.StunTagBrush, ox - 5f, oy - r - 14f);
                }
                else if (o.BirthingTicks > 0)
                {
                    g.DrawString("출산", EcoRenderCache.SmallFont, EcoRenderCache.LegendStarBrush, ox - 10f, oy - r - 14f);
                }
                if (o.BleedTicks > 0)
                {
                    g.FillEllipse(EcoRenderCache.BleedDotBrush, ox + r * 0.6f, oy - r * 0.6f, 4.5f, 4.5f);
                }
                if (o.PlagueTicks > 0)
                {
                    g.FillEllipse(EcoRenderCache.PlagueFillBrush, ox - r - 2.5f, oy - r - 2.5f, (r + 2.5f) * 2f, (r + 2.5f) * 2f);
                    g.DrawEllipse(EcoRenderCache.PlagueRingPen, ox - r - 2.5f, oy - r - 2.5f, (r + 2.5f) * 2f, (r + 2.5f) * 2f);
                }
                if (o.RampageTicks > 0)
                {
                    g.DrawEllipse(EcoRenderCache.BearFrenzyPen, ox - r - 4f, oy - r - 4f, (r + 4f) * 2f, (r + 4f) * 2f);
                    g.DrawString("폭주", EcoRenderCache.BoldSmallFont, EcoRenderCache.BleedDotBrush, ox - 12f, oy - r - 18f);
                }
                else if (o.IsMigrant)
                {
                    g.DrawString("이동", EcoRenderCache.SmallFont, EcoRenderCache.PlayerTagBrush, ox - 10f, oy - r - 14f);
                }

                if (isSelected)
                {
                    g.DrawEllipse(EcoRenderCache.SelectionPen, ox - r - 2f, oy - r - 2f, (r + 2f) * 2f, (r + 2f) * 2f);
                }
            }

            // 3. 인간 사냥꾼 화살/창 궤적 렌더링
            var shots = _engine.HunterShots;
            for (int i = 0; i < shots.Count; i++)
            {
                var sh = shots[i];
                g.DrawLine(EcoRenderCache.HunterShotPen, (sh.X1 - viewLeft) * sx, (sh.Y1 - viewTop) * sy, (sh.X2 - viewLeft) * sx, (sh.Y2 - viewTop) * sy);
            }

            // 4. 계절별 초경량 배경 입자 이펙트 (Zero-GC)
            DrawSeasonWeatherOverlay(g);

            // 4.5 알파 곰 보스 범위 할퀴기 이펙트
            if (_engine.BossSwipeTicks > 0)
            {
                float bx = (_engine.BossSwipeX - viewLeft) * sx;
                float by = (_engine.BossSwipeY - viewTop) * sy;
                float brx = _engine.BossSwipeRadius * sx;
                float bry = _engine.BossSwipeRadius * sy;
                g.FillEllipse(EcoRenderCache.AlphaBossSwipeBrush, bx - brx, by - bry, brx * 2f, bry * 2f);
                g.DrawEllipse(EcoRenderCache.AlphaBossSwipePen, bx - brx, by - bry, brx * 2f, bry * 2f);
            }

            // 4.55 곰 7년차 포효 광역 스턴 충격파 이펙트
            if (_engine.BearRoarTicks > 0)
            {
                float rx = (_engine.BearRoarX - viewLeft) * sx;
                float ry = (_engine.BearRoarY - viewTop) * sy;
                float rrx = _engine.BearRoarRadius * sx;
                float rry = _engine.BearRoarRadius * sy;
                g.FillEllipse(EcoRenderCache.BearRoarBrush, rx - rrx, ry - rry, rrx * 2f, rry * 2f);
                g.DrawEllipse(EcoRenderCache.BearRoarPen, rx - rrx, ry - rry, rrx * 2f, rry * 2f);
            }

            // 4.56 관찰자 로그라이크 카드 발동 파동 이펙트 (Zero-GC)
            var fxs = _engine.ShockwaveFxs;
            for (int i = 0; i < fxs.Count; i++)
            {
                var fx = fxs[i];
                float progress = 1f - (fx.TicksLeft / (float)Math.Max(1, fx.MaxTicks));
                float curR = fx.Radius * (0.35f + 0.65f * progress);
                float fxX = (fx.X - viewLeft) * sx;
                float fxY = (fx.Y - viewTop) * sy;
                float frx = curR * sx;
                float fry = curR * sy;
                int k = Math.Max(0, Math.Min(EcoRenderCache.ShockwavePens.Length - 1, fx.Kind));
                g.FillEllipse(EcoRenderCache.ShockwaveBrushes[k], fxX - frx, fxY - fry, frx * 2f, fry * 2f);
                g.DrawEllipse(EcoRenderCache.ShockwavePens[k], fxX - frx, fxY - fry, frx * 2f, fry * 2f);
            }

            // 4.57 이동하는 산불 화선 & 불꽃 스프라이트 렌더링 (연못 접촉 구간 분할 지원, Zero-GC)
            var wildfires = _engine.ActiveWildfires;
            int tickPhase = _engine.TickCount;
            for (int wi = 0; wi < wildfires.Count; wi++)
            {
                var wf = wildfires[wi];
                if (!wf.Active) continue;
                float x1, y1, w, h;
                if (wf.HorizontalSweep)
                {
                    x1 = (wf.Pos - wf.HalfThickness - viewLeft) * sx;
                    y1 = (wf.SpanStart - viewTop) * sy;
                    w = wf.HalfThickness * 2f * sx;
                    h = (wf.SpanEnd - wf.SpanStart) * sy;
                }
                else
                {
                    x1 = (wf.SpanStart - viewLeft) * sx;
                    y1 = (wf.Pos - wf.HalfThickness - viewTop) * sy;
                    w = (wf.SpanEnd - wf.SpanStart) * sx;
                    h = wf.HalfThickness * 2f * sy;
                }
                g.FillRectangle(EcoRenderCache.WildfireBandBrush, x1, y1, Math.Max(4f, w), Math.Max(4f, h));
                g.DrawRectangle(EcoRenderCache.WildfireBorderPen, x1, y1, Math.Max(4f, w), Math.Max(4f, h));

                float flameSize = Math.Max(14f, Math.Min(26f, 18f * sx));
                int steps = Math.Max(2, Math.Min(36, (int)((wf.HorizontalSweep ? h : w) / Math.Max(12f, flameSize * 0.9f))));
                for (int i = 0; i < steps; i++)
                {
                    float frac = (i + 0.5f) / steps;
                    float jitter = (((tickPhase + i * 7 + wi * 3) % 6) - 3) * 1.4f;
                    float fx = wf.HorizontalSweep ? (x1 + w * 0.5f - flameSize * 0.5f + jitter) : (x1 + w * frac - flameSize * 0.5f);
                    float fy = wf.HorizontalSweep ? (y1 + h * frac - flameSize * 0.5f) : (y1 + h * 0.5f - flameSize * 0.5f + jitter);
                    if (fx + flameSize >= 0 && fx <= Width && fy + flameSize >= 0 && fy <= Height)
                    {
                        g.DrawImage(EcoRenderCache.FlameSprite, fx, fy, flameSize, flameSize * 1.15f);
                    }
                }
            }

            // 4.58 이동하는 회오리바람 & 운석 낙하 경고 렌더링 (Zero-GC)
            var td = _engine.ActiveTornado;
            if (td.Active)
            {
                float tx = (td.X - viewLeft) * sx;
                float ty = (td.Y - viewTop) * sy;
                float trx = td.Radius * sx;
                float tryR = td.Radius * sy;
                g.FillEllipse(EcoRenderCache.TornadoFillBrush, tx - trx, ty - tryR, trx * 2f, tryR * 2f);
                float spinScale = 0.85f + 0.15f * (float)Math.Sin(_engine.TickCount * 0.35);
                g.DrawEllipse(EcoRenderCache.TornadoRingPen, tx - trx * spinScale, ty - tryR * spinScale, trx * 2f * spinScale, tryR * 2f * spinScale);
                g.DrawEllipse(EcoRenderCache.TornadoRingPen, tx - trx * 0.55f, ty - tryR * 0.55f, trx * 1.1f, tryR * 1.1f);
                g.DrawEllipse(EcoRenderCache.TornadoRingPen, tx - trx * 0.25f, ty - tryR * 0.25f, trx * 0.5f, tryR * 0.5f);
            }

            var mt = _engine.ActiveMeteor;
            if (mt.Active)
            {
                float mx = (mt.X - viewLeft) * sx;
                float my = (mt.Y - viewTop) * sy;
                float mrx = mt.Radius * sx;
                float mry = mt.Radius * sy;
                float prog = 1f - (mt.CountdownTicks / (float)Math.Max(1, mt.MaxCountdown));
                g.FillEllipse(EcoRenderCache.MeteorWarnBrush, mx - mrx, my - mry, mrx * 2f, mry * 2f);
                g.DrawEllipse(EcoRenderCache.MeteorWarnPen, mx - mrx, my - mry, mrx * 2f, mry * 2f);
                // 안쪽으로 조여드는 운석 낙하 링
                float inner = Math.Max(0.1f, 1f - prog);
                g.DrawEllipse(EcoRenderCache.BearFrenzyPen, mx - mrx * inner, my - mry * inner, mrx * 2f * inner, mry * 2f * inner);
                g.DrawString("운석 낙하!", EcoRenderCache.BoldSmallFont, EcoRenderCache.BleedDotBrush, mx - 24f, my - 7f);
            }

            // 5. 업적 달성 토스트 배너 & 관찰자 로그라이크 평화 유지 HUD 배너 & 리스크 이벤트 배너
            float nextBannerY = 14f;
            if (_engine.IsRoguelikeMode)
            {
                int nextCardRemMonths = Math.Max(0, (_engine.RoguelikeNextCardTick - _engine.TickCount) * 12 / 880);
                int cdSec = _engine.ObserverSpawnCooldownRemainingSeconds;
                string cdText = cdSec > 0 ? $"개입 {cdSec}초" : "개입 가능";
                string danger = _engine.GetExtinctionDangerText();
                string timingPart = (_engine.ActiveEpoch != EcoEpochType.None && _engine.ActiveEpochTicks > 0)
                    ? $" | 대재앙:{EcoSimulationEngine.GetEpochKoreanName(_engine.ActiveEpoch)}"
                    : $" | 분기 {nextCardRemMonths}개월";
                string hudText = !string.IsNullOrEmpty(danger)
                    ? $"[위기!] {danger} | 토끼 {_engine.PreyCount} · 여우 {_engine.PredatorCount} · 곰 {_engine.BearCount} · 인간 {_engine.HumanCount} | {cdText}"
                    : $"★ 평화전(40년): 토끼 {_engine.PreyCount} · 여우 {_engine.PredatorCount} · 곰 {_engine.BearCount} · 인간 {_engine.HumanCount}{timingPart} | {cdText}";
                Pen hudBorder = !string.IsNullOrEmpty(danger) ? EcoRenderCache.BearFrenzyPen : EcoRenderCache.AlphaBossRingPen;
                Brush hudBrush = !string.IsNullOrEmpty(danger) ? EcoRenderCache.BleedDotBrush : EcoRenderCache.TextPrimaryBrush;
                g.FillRectangle(EcoRenderCache.ToastBgBrush, 14f, nextBannerY, 560f, 28f);
                g.DrawRectangle(hudBorder, 14f, nextBannerY, 560f, 28f);
                g.DrawString(hudText, EcoRenderCache.BoldSmallFont, hudBrush, 22f, nextBannerY + 6f);
                nextBannerY += 34f;

                if (_engine.RoguelikeNoticeTicks > 0 && !string.IsNullOrEmpty(_engine.RoguelikeNotice))
                {
                    g.FillRectangle(EcoRenderCache.ToastBgBrush, 14f, nextBannerY, 480f, 26f);
                    g.DrawRectangle(EcoRenderCache.ToastBorderPen, 14f, nextBannerY, 480f, 26f);
                    g.DrawString(_engine.RoguelikeNotice, EcoRenderCache.BoldSmallFont, EcoRenderCache.LegendStarBrush, 22f, nextBannerY + 5f);
                    nextBannerY += 32f;
                }
            }
            else if (_engine.AchievementToastTicks > 0 && !string.IsNullOrEmpty(_engine.AchievementToastText))
            {
                g.FillRectangle(EcoRenderCache.ToastBgBrush, 14f, nextBannerY, 270f, 30f);
                g.DrawRectangle(EcoRenderCache.ToastBorderPen, 14f, nextBannerY, 270f, 30f);
                g.DrawString(_engine.AchievementToastText, EcoRenderCache.BoldSmallFont, EcoRenderCache.LegendStarBrush, 24f, nextBannerY + 7f);
                nextBannerY += 36f;
            }

            if (_engine.RiskEventBannerTicks > 0 && !string.IsNullOrEmpty(_engine.RiskEventBanner))
            {
                g.FillRectangle(EcoRenderCache.ToastBgBrush, 14f, nextBannerY, 520f, 26f);
                g.DrawRectangle(EcoRenderCache.WildfireBorderPen, 14f, nextBannerY, 520f, 26f);
                g.DrawString(_engine.RiskEventBanner, EcoRenderCache.BoldSmallFont, EcoRenderCache.LegendStarBrush, 22f, nextBannerY + 5f);
            }

            // 6. 상시 인터랙티브 미니맵 (클릭·드래그로 즉시 이동 + 현재 카메라 뷰포트 박스 + 줌 배율)
            if (Width > 240 && Height > 170)
            {
                DrawWorldMinimap(g, viewLeft, viewTop, viewW, viewH);
            }

            g.DrawRectangle(EcoRenderCache.BorderPen, 0, 0, Width - 1, Height - 1);
        }

        private void DrawWorldMinimap(Graphics g, float viewLeft, float viewTop, float viewW, float viewH)
        {
            var rect = GetMinimapRect();
            float mx = rect.X;
            float my = rect.Y;
            float mw = rect.Width;
            float mh = rect.Height;
            float worldW = _engine.Config.WorldWidth;
            float worldH = _engine.Config.WorldHeight;

            g.FillRectangle(EcoRenderCache.InvBagBgBrush, mx, my, mw, mh);
            g.DrawRectangle(EcoRenderCache.InvSlotBorderPen, mx, my, mw, mh);

            float msx = mw / worldW;
            float msy = mh / worldH;

            // 연못 & 숲 지형 표시
            if (_engine.EnableShelters)
            {
                var shelters = _engine.Shelters;
                for (int i = 0; i < shelters.Count; i++)
                {
                    var sh = shelters[i];
                    float srx = Math.Max(2.2f, sh.Radius * msx);
                    float sry = Math.Max(2.2f, sh.Radius * msy);
                    g.FillEllipse(EcoRenderCache.ShelterFillBrush, mx + sh.X * msx - srx, my + sh.Y * msy - sry, srx * 2f, sry * 2f);
                }
            }
            var terrains = _engine.Terrains;
            for (int i = 0; i < terrains.Count; i++)
            {
                var t = terrains[i];
                if (!t.IsWater) continue;
                float rx = Math.Max(2.5f, t.Radius * msx);
                float ry = Math.Max(2.5f, t.Radius * msy);
                g.FillEllipse(EcoRenderCache.PondFillBrush, mx + t.X * msx - rx, my + t.Y * msy - ry, rx * 2f, ry * 2f);
            }

            // 오두막(집) & 모닥불
            var houses = _engine.Houses;
            for (int i = 0; i < houses.Count; i++)
            {
                var h = houses[i];
                g.FillRectangle(EcoRenderCache.HouseHpBrush, mx + h.X * msx - 2.2f, my + h.Y * msy - 2.2f, 4.4f, 4.4f);
            }
            var campfires = _engine.Campfires;
            for (int i = 0; i < campfires.Count; i++)
            {
                var cf = campfires[i];
                g.FillEllipse(EcoRenderCache.CampfireCoreBrush, mx + cf.X * msx - 1.8f, my + cf.Y * msy - 1.8f, 3.6f, 3.6f);
            }

            // 전체 생태계 개체 분포 도트
            var orgs = _engine.Organisms;
            for (int i = 0; i < orgs.Count; i++)
            {
                var o = orgs[i];
                if (!o.IsAlive) continue;
                float ox = mx + o.X * msx;
                float oy = my + o.Y * msy;
                if (o.IsPlayer)
                {
                    g.FillEllipse(EcoRenderCache.PlayerTagBrush, ox - 3f, oy - 3f, 6f, 6f);
                }
                else if (o.IsAlphaBoss)
                {
                    g.FillEllipse(EcoRenderCache.BossHpBrush, ox - 3f, oy - 3f, 6f, 6f);
                }
                else
                {
                    SolidBrush b = o.Species == EcoSpecies.Prey
                        ? EcoRenderCache.PreyBodyBrush
                        : (o.Species == EcoSpecies.Predator ? EcoRenderCache.PredatorBodyBrush
                        : (o.Species == EcoSpecies.Bear ? EcoRenderCache.CompostBrush : EcoRenderCache.LegendStarBrush));
                    g.FillRectangle(b, ox - 1f, oy - 1f, 2f, 2f);
                }
            }

            // 현재 카메라 뷰포트 사각 박스
            g.DrawRectangle(EcoRenderCache.DirectionPen, mx + viewLeft * msx, my + viewTop * msy, viewW * msx, viewH * msy);

            // 미니맵 상단 줌/조작 안내 배지
            float curZoom = _engine.IsPlayerMode ? _playerCameraZoom : _cameraZoom;
            string hint = _engine.IsPlayerMode ? $"내개체 {curZoom:F1}x (휠 줌)" : $"{curZoom:F1}x · 우클릭 이동 · 휠 줌";
            g.DrawString(hint, EcoRenderCache.SmallFont, EcoRenderCache.TextMutedBrush, mx + 2f, my - 16f);
        }

        private static void DrawMiniHpBar(Graphics g, float cx, float topY, float w, float h, float ratio, SolidBrush fillBrush)
        {
            float clamped = ratio < 0f ? 0f : (ratio > 1f ? 1f : ratio);
            float left = cx - w * 0.5f;
            g.FillRectangle(EcoRenderCache.HpBgBrush, left, topY, w, h);
            if (clamped > 0f)
            {
                g.FillRectangle(fillBrush, left, topY, w * clamped, h);
            }
            g.DrawRectangle(EcoRenderCache.HpBorderPen, left, topY, w, h);
        }

        private void DrawSeasonWeatherOverlay(Graphics g)
        {
            if (!_engine.EnableSeasons || _engine.CurrentSeason != EcoSeason.Winter) return;

            g.FillRectangle(EcoRenderCache.WinterTintBrush, 0, 0, Width, Height);

            bool tickMoved = _engine.TickCount != _lastWeatherTick;
            _lastWeatherTick = _engine.TickCount;

            for (int i = 0; i < _weatherParticles.Length; i++)
            {
                if (tickMoved)
                {
                    _weatherParticles[i].X += _weatherParticles[i].Vx;
                    _weatherParticles[i].Y += _weatherParticles[i].Vy * 1.15f;

                    if (_weatherParticles[i].X < 0f) _weatherParticles[i].X += 1f;
                    else if (_weatherParticles[i].X > 1f) _weatherParticles[i].X -= 1f;

                    if (_weatherParticles[i].Y > 1f) _weatherParticles[i].Y -= 1f;
                }

                float px = _weatherParticles[i].X * Width;
                float py = _weatherParticles[i].Y * Height;
                float sz = _weatherParticles[i].Size;
                g.FillEllipse(EcoRenderCache.WinterSnowBrush, px, py, sz, sz);
            }
        }
    }
}
