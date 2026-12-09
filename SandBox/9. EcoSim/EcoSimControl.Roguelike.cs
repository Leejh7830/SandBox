using System;
using System.Drawing;
using System.Windows.Forms;
using GateHelper.EcoSim.Models;
using GateHelper.EcoSim.Services;

namespace GateHelper.EcoSim
{
    public partial class EcoSimControl
    {
        private void OnRoguelikeButtonClick()
        {
            if (_engine.IsRoguelikeMode)
            {
                var menu = new ContextMenuStrip
                {
                    BackColor = Color.FromArgb(24, 30, 41),
                    ForeColor = Color.FromArgb(226, 232, 240)
                };
                var buildItem = new ToolStripMenuItem("📋 세계 법칙 & 선택 기록 보기");
                buildItem.Click += (s, e) => ShowRoguelikeBuildDialog();
                var restartItem = new ToolStripMenuItem("⚖️ 새 관찰자 로그라이크 시작");
                restartItem.Click += (s, e) => StartObserverRoguelikeFromUi();
                var stopItem = new ToolStripMenuItem("👁 일반 관전 모드로 전환");
                stopItem.Click += (s, e) =>
                {
                    _engine.StopRoguelikeRun();
                    UpdateRoguelikeButtonVisual();
                    RefreshUiLabels();
                    _viewport.Invalidate();
                };
                menu.Items.Add(buildItem);
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(restartItem);
                menu.Items.Add(stopItem);
                menu.Show(_btnRoguelike, new Point(0, _btnRoguelike.Height));
            }
            else
            {
                ShowRoguelikeStartDialog(isInitialLaunch: false);
            }
        }

        private void StartObserverRoguelikeFromUi()
        {
            _engine.StartObserverRoguelikeRun();
            _selectedOrganismId = -1;
            _selectedHouseId = -1;
            _viewport.SetSelectedOrganism(-1);
            _chart.SetHistory(_engine.History);
            SyncRuleCheckboxesFromEngine();
            UpdateRoguelikeButtonVisual();
            UpdatePlayerModeButtonVisual();
            RefreshUiLabels();
            _viewport.Invalidate();
            UpdateTimerState();
        }

        private void ShowRoguelikeBuildDialog()
        {
            using (var dlg = new Form())
            {
                dlg.Text = "📋 관찰자 로그라이크 — 세계 법칙 현황";
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ClientSize = new Size(500, 350);
                dlg.BackColor = Color.FromArgb(16, 21, 30);
                dlg.ForeColor = Color.FromArgb(226, 232, 240);

                var box = new TextBox
                {
                    Location = new Point(16, 16),
                    Size = new Size(468, 276),
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    BackColor = Color.FromArgb(24, 31, 44),
                    ForeColor = Color.FromArgb(226, 232, 240),
                    BorderStyle = BorderStyle.FixedSingle,
                    Font = new Font("Malgun Gothic", 9f),
                    Text = _engine.GetRoguelikeBuildSummary()
                };
                var btnClose = CreateBarButton("닫기", 84, Color.FromArgb(37, 99, 235));
                btnClose.Location = new Point(400, 304);
                btnClose.Click += (s, e) => dlg.Close();
                dlg.Controls.Add(box);
                dlg.Controls.Add(btnClose);
                dlg.AcceptButton = btnClose;
                dlg.CancelButton = btnClose;
                dlg.ShowDialog(this);
            }
        }

        private void UpdateDestinyDiceButtonVisual()
        {
            if (_btnDestinyDice == null) return;
            bool hasDice = _engine.IsRoguelikeMode && _engine.HasRelic(EcoRelicId.DestinyDice);
            if (_btnDestinyDice.Visible != hasDice) _btnDestinyDice.Visible = hasDice;
            if (!hasDice) return;

            if (_engine.CanUseDestinyDice)
            {
                _btnDestinyDice.Text = "🎲 주사위";
                _btnDestinyDice.BackColor = Color.FromArgb(109, 40, 217);
                _btnDestinyDice.Enabled = true;
            }
            else
            {
                int remMonths = Math.Max(1, (int)Math.Ceiling(_engine.DestinyDiceCooldownTicksLeft * 12.0 / 880.0));
                _btnDestinyDice.Text = $"🎲 {remMonths}개월";
                _btnDestinyDice.BackColor = Color.FromArgb(51, 65, 85);
                _btnDestinyDice.Enabled = false;
            }
        }

        private void UpdateRoguelikeButtonVisual()
        {
            if (_btnRoguelike == null) return;
            if (_engine.IsRoguelikeMode)
            {
                _btnRoguelike.Text = "⚖️ 평화전";
                _btnRoguelike.BackColor = Color.FromArgb(126, 34, 206);
                _btnRoguelike.FlatAppearance.BorderColor = Color.FromArgb(192, 132, 252);
            }
            else
            {
                _btnRoguelike.Text = "⚖️ 로그라이크";
                _btnRoguelike.BackColor = Color.FromArgb(51, 65, 85);
                _btnRoguelike.FlatAppearance.BorderColor = Color.FromArgb(139, 92, 246);
            }
        }

        private void ShowRoguelikeStartDialog(bool isInitialLaunch = false)
        {
            _simTimer.Stop();
            bool? pickRoguelike = null;

            using (var dlg = new Form())
            {
                dlg.Text = "EcoSim — 플레이 모드 선택";
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ClientSize = new Size(560, 320);
                dlg.BackColor = Color.FromArgb(16, 21, 30);
                dlg.ForeColor = Color.FromArgb(226, 232, 240);

                var lblHead = new Label
                {
                    Location = new Point(20, 16),
                    Size = new Size(520, 26),
                    Font = new Font("Malgun Gothic", 11f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(250, 204, 21),
                    Text = "원하는 생태계 관찰 방식을 선택하세요"
                };
                dlg.Controls.Add(lblHead);

                var modes = new[]
                {
                    new
                    {
                        IsRogue = false,
                        Title = "👁 일반 관전 모드",
                        Sub = "자유 샌드박스 · 연대기 자동 해금",
                        Desc = "• 1~20년차 진화 트리가 자동으로 해금됩니다.\n• 야생 이주·프리셋·도구로 자유롭게 실험하고\n  생태계의 흐름을 편안하게 감상합니다.",
                        Btn = "관전 모드로 시작",
                        Accent = Color.FromArgb(56, 189, 248)
                    },
                    new
                    {
                        IsRogue = true,
                        Title = "⚖️ 관찰자 로그라이크",
                        Sub = "목표: 4종족 평화 공존 40년 유지",
                        Desc = "• 2년마다 [이로운 축복] 또는 [해로운 시련]\n  3지선다 카드가 등장합니다.\n• 10년마다 대재앙을 선택하고 영구 유물을\n  획득하며 40년 평화 공존에 도전합니다!",
                        Btn = "로그라이크 시작",
                        Accent = Color.FromArgb(168, 85, 247)
                    }
                };

                for (int i = 0; i < modes.Length; i++)
                {
                    var m = modes[i];
                    var card = new Panel
                    {
                        Location = new Point(20 + i * 268, 56),
                        Size = new Size(252, 212),
                        BackColor = Color.FromArgb(24, 31, 44),
                        Cursor = Cursors.Hand
                    };
                    card.Paint += (s, pe) =>
                    {
                        using (var p = new Pen(m.Accent, 2f))
                            pe.Graphics.DrawRectangle(p, 1, 1, card.Width - 2, card.Height - 2);
                    };

                    var lblTitle = new Label
                    {
                        Location = new Point(12, 14),
                        Size = new Size(228, 26),
                        Font = new Font("Malgun Gothic", 11f, FontStyle.Bold),
                        ForeColor = m.Accent,
                        Text = m.Title,
                        Cursor = Cursors.Hand
                    };
                    var lblSub = new Label
                    {
                        Location = new Point(12, 42),
                        Size = new Size(228, 20),
                        Font = new Font("Malgun Gothic", 8.5f, FontStyle.Bold),
                        ForeColor = Color.White,
                        Text = m.Sub,
                        Cursor = Cursors.Hand
                    };
                    var lblDesc = new Label
                    {
                        Location = new Point(12, 70),
                        Size = new Size(228, 92),
                        Font = new Font("Malgun Gothic", 8.5f, FontStyle.Regular),
                        ForeColor = Color.FromArgb(148, 163, 184),
                        Text = m.Desc,
                        Cursor = Cursors.Hand
                    };
                    var btn = CreateBarButton(m.Btn, 224, m.Accent);
                    btn.Location = new Point(14, 168);
                    btn.Height = 32;
                    btn.ForeColor = Color.FromArgb(15, 23, 42);
                    EventHandler pick = (s, e) =>
                    {
                        pickRoguelike = m.IsRogue;
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    };
                    btn.Click += pick;
                    card.Click += pick;
                    lblTitle.Click += pick;
                    lblSub.Click += pick;
                    lblDesc.Click += pick;

                    card.Controls.AddRange(new Control[] { lblTitle, lblSub, lblDesc, btn });
                    dlg.Controls.Add(card);
                }

                if (!isInitialLaunch)
                {
                    var btnCancel = CreateBarButton("취소", 80, Color.FromArgb(51, 65, 85));
                    btnCancel.Location = new Point(460, 278);
                    btnCancel.Click += (s, e) => dlg.Close();
                    dlg.Controls.Add(btnCancel);
                    dlg.CancelButton = btnCancel;
                }

                dlg.ShowDialog(this);
            }

            if (pickRoguelike == true)
            {
                StartObserverRoguelikeFromUi();
                return;
            }
            else if (pickRoguelike == false && _engine.IsRoguelikeMode)
            {
                _engine.StopRoguelikeRun();
                UpdateRoguelikeButtonVisual();
                RefreshUiLabels();
                _viewport.Invalidate();
            }

            UpdateTimerState();
        }

        private void ShowRoguelikeCardDialog()
        {
            var choices = _engine.CurrentRoguelikeChoices;
            if (choices == null || choices.Count == 0) return;

            bool isBlessing = _engine.CurrentRoundKind == EcoObserverCardKind.Blessing;
            int pickedIndex = 0;

            using (var dlg = new Form())
            {
                dlg.Text = isBlessing
                    ? $"✨ 라운드 {_engine.RoguelikeRound} — 이로운 축복 분기 (균형 강화)"
                    : $"⚠ 라운드 {_engine.RoguelikeRound} — 해로운 시련 분기 (밸런스 위기)";
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ControlBox = false;
                dlg.ClientSize = new Size(650, 392);
                dlg.BackColor = isBlessing ? Color.FromArgb(14, 24, 24) : Color.FromArgb(28, 16, 20);
                dlg.ForeColor = Color.FromArgb(226, 232, 240);

                var lblTop = new Label
                {
                    Location = new Point(20, 14),
                    Size = new Size(610, 26),
                    Font = new Font("Malgun Gothic", 10.5f, FontStyle.Bold),
                    ForeColor = isBlessing ? Color.FromArgb(74, 222, 128) : Color.FromArgb(248, 113, 113),
                    Text = isBlessing
                        ? $"✨ [이로운 분기] 라운드 {_engine.RoguelikeRound} ({_engine.CurrentYear}년차) — 생태계를 도울 축복 1장을 선택하세요"
                        : $"⚠ [해로운 분기] 라운드 {_engine.RoguelikeRound} ({_engine.CurrentYear}년차) — 감당할 시련 1장을 선택하세요"
                };
                dlg.Controls.Add(lblTop);

                var lblPop = new Label
                {
                    Location = new Point(20, 42),
                    Size = new Size(610, 22),
                    Font = new Font("Malgun Gothic", 8.8f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(203, 213, 225),
                    Text = $"현재 생태계 현황 ▶  토끼 {_engine.PreyCount}마리  |  여우 {_engine.PredatorCount}마리  |  곰 {_engine.BearCount}마리  |  인간 {_engine.HumanCount}명"
                };
                dlg.Controls.Add(lblPop);

                DateTime dialogOpenedUtc = DateTime.UtcNow;

                for (int i = 0; i < choices.Count; i++)
                {
                    int idx = i;
                    var c = choices[i];
                    var pnl = new Panel
                    {
                        Location = new Point(20 + i * 208, 72),
                        Size = new Size(196, 272),
                        BackColor = Color.FromArgb(24, 32, 46)
                    };
                    pnl.Paint += (s, pe) =>
                    {
                        using (var p = new Pen(c.AccentColor, 2.2f))
                            pe.Graphics.DrawRectangle(p, 1, 1, pnl.Width - 2, pnl.Height - 2);
                    };

                    var lblBadge = new Label
                    {
                        Location = new Point(10, 12),
                        Size = new Size(176, 20),
                        Font = new Font("Malgun Gothic", 8.2f, FontStyle.Bold),
                        ForeColor = c.AccentColor,
                        Text = c.BadgeText
                    };
                    var lblTitle = new Label
                    {
                        Location = new Point(10, 36),
                        Size = new Size(176, 36),
                        Font = new Font("Malgun Gothic", 10.5f, FontStyle.Bold),
                        ForeColor = Color.White,
                        Text = c.Title
                    };
                    var lblEffect = new Label
                    {
                        Location = new Point(10, 78),
                        Size = new Size(176, 84),
                        Font = new Font("Malgun Gothic", 9f, FontStyle.Regular),
                        ForeColor = Color.FromArgb(226, 232, 240),
                        Text = c.EffectText
                    };
                    var lblCaution = new Label
                    {
                        Location = new Point(10, 168),
                        Size = new Size(176, 46),
                        Font = new Font("Malgun Gothic", 8.2f, FontStyle.Regular),
                        ForeColor = isBlessing ? Color.FromArgb(134, 239, 172) : Color.FromArgb(252, 165, 165),
                        Text = c.CautionText
                    };

                    var btnSelect = CreateBarButton(isBlessing ? "축복 선택" : "시련 감수", 174, c.AccentColor);
                    btnSelect.Location = new Point(11, 226);
                    btnSelect.Height = 32;
                    btnSelect.ForeColor = Color.FromArgb(15, 23, 42);
                    // 오클릭 방지: 카드 본문 클릭은 무시하고 오직 확인(선택) 버튼 클릭 + 팝업 직후 0.4초 경과 후에만 진행
                    btnSelect.Click += (s, e) =>
                    {
                        if ((DateTime.UtcNow - dialogOpenedUtc).TotalMilliseconds < 400.0) return;
                        pickedIndex = idx;
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    };

                    pnl.Controls.AddRange(new Control[] { lblBadge, lblTitle, lblEffect, lblCaution, btnSelect });
                    dlg.Controls.Add(pnl);
                }

                var lblFoot = new Label
                {
                    Location = new Point(20, 354),
                    Size = new Size(610, 26),
                    Font = new Font("Malgun Gothic", 8.2f, FontStyle.Regular),
                    ForeColor = Color.FromArgb(148, 163, 184),
                    Text = _engine.RoguelikeCardLog.Count > 0
                        ? "최근 선택: " + _engine.RoguelikeCardLog[_engine.RoguelikeCardLog.Count - 1]
                        : "4종족 중 단 1종도 멸종하지 않도록 균형을 지켜내세요!"
                };
                dlg.Controls.Add(lblFoot);

                dlg.ShowDialog(this);
            }

            _engine.ApplyRoguelikeCard(pickedIndex);
            _viewport.Invalidate();
            RefreshUiLabels();
        }

        private void ShowRoguelikeResultDialog()
        {
            bool win = _engine.RoguelikeVictory;
            using (var dlg = new Form())
            {
                dlg.Text = win ? $"🏆 {EcoSimulationEngine.RoguelikeVictoryYear}년 평화 유지 성공!" : "💀 생태계 균형 붕괴 (멸종 발생)";
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ControlBox = false;
                dlg.ClientSize = new Size(470, 330);
                dlg.BackColor = Color.FromArgb(16, 21, 30);
                dlg.ForeColor = Color.FromArgb(226, 232, 240);

                string failName = _engine.ExtinctSpecies.HasValue
                    ? EcoSimulationEngine.GetSpeciesKoreanName(_engine.ExtinctSpecies.Value)
                    : "일부 종족";

                var lblTitle = new Label
                {
                    Location = new Point(20, 18),
                    Size = new Size(430, 30),
                    Font = new Font("Malgun Gothic", 12.5f, FontStyle.Bold),
                    ForeColor = win ? Color.FromArgb(250, 204, 21) : Color.FromArgb(248, 113, 113),
                    Text = win
                        ? $"🏆 4종족 공존 {EcoSimulationEngine.RoguelikeVictoryYear}년 평화 달성!"
                        : $"💀 {failName} 멸종! ({_engine.CurrentYear}년 {_engine.CurrentMonth}월)"
                };

                var txtLog = new TextBox
                {
                    Location = new Point(20, 58),
                    Size = new Size(430, 202),
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    BackColor = Color.FromArgb(24, 31, 44),
                    ForeColor = Color.FromArgb(203, 213, 225),
                    BorderStyle = BorderStyle.FixedSingle,
                    Font = new Font("Malgun Gothic", 8.8f),
                    Text = _engine.GetRoguelikeBuildSummary()
                };

                dlg.Controls.Add(lblTitle);
                dlg.Controls.Add(txtLog);

                if (win)
                {
                    var btnEndless = CreateBarButton("무한 모드 계속", 125, Color.FromArgb(22, 163, 74));
                    btnEndless.Location = new Point(20, 276);
                    btnEndless.Click += (s, e) =>
                    {
                        _engine.ContinueRoguelikeEndless();
                        dlg.Close();
                    };
                    dlg.Controls.Add(btnEndless);
                }

                var btnRetry = CreateBarButton("새 평화전 시작", 112, Color.FromArgb(126, 34, 206));
                btnRetry.Location = new Point(win ? 155 : 20, 276);
                btnRetry.Click += (s, e) =>
                {
                    dlg.DialogResult = DialogResult.Retry;
                    dlg.Close();
                };

                var btnExit = CreateBarButton("일반 관전 복귀", 115, Color.FromArgb(51, 65, 85));
                btnExit.Location = new Point(335, 276);
                btnExit.Click += (s, e) =>
                {
                    _engine.StopRoguelikeRun();
                    UpdateRoguelikeButtonVisual();
                    dlg.Close();
                };

                dlg.Controls.Add(btnRetry);
                dlg.Controls.Add(btnExit);

                var res = dlg.ShowDialog(this);
                if (res == DialogResult.Retry)
                {
                    StartObserverRoguelikeFromUi();
                }
                else if (_engine.PendingRoguelikeResult)
                {
                    _engine.StopRoguelikeRun();
                    UpdateRoguelikeButtonVisual();
                }
            }
        }

        private void ShowEpochChoiceDialog()
        {
            var choices = _engine.CurrentEpochChoices;
            if (choices == null || choices.Count == 0) return;

            int pickedIndex = 0;
            using (var dlg = new Form())
            {
                dlg.Text = $"🌋 {_engine.CurrentYear}년차 세기말 대재앙 선택 (1년 지속 + 랜덤 유물 획득)";
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ControlBox = false;
                dlg.ClientSize = new Size(650, 392);
                dlg.BackColor = Color.FromArgb(26, 14, 18);
                dlg.ForeColor = Color.FromArgb(226, 232, 240);

                var lblTop = new Label
                {
                    Location = new Point(20, 14),
                    Size = new Size(610, 26),
                    Font = new Font("Malgun Gothic", 10.5f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(251, 146, 60),
                    Text = $"🌋 [{_engine.CurrentYear}년차 대재앙] 1년간 감당할 대재앙 1종을 선택하세요 (선택 후 랜덤 유물 획득!)"
                };
                dlg.Controls.Add(lblTop);

                var lblPop = new Label
                {
                    Location = new Point(20, 42),
                    Size = new Size(610, 22),
                    Font = new Font("Malgun Gothic", 8.8f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(203, 213, 225),
                    Text = $"현재 생태계 ▶  토끼 {_engine.PreyCount}  |  여우 {_engine.PredatorCount}  |  곰 {_engine.BearCount}  |  인간 {_engine.HumanCount}  |  보유 유물 {_engine.OwnedRelics.Count}종"
                };
                dlg.Controls.Add(lblPop);

                DateTime openUtc = DateTime.UtcNow;
                for (int i = 0; i < choices.Count; i++)
                {
                    int idx = i;
                    var c = choices[i];
                    var pnl = new Panel
                    {
                        Location = new Point(20 + i * 208, 72),
                        Size = new Size(196, 272),
                        BackColor = Color.FromArgb(32, 22, 30)
                    };
                    pnl.Paint += (s, pe) =>
                    {
                        using (var p = new Pen(c.AccentColor, 2.2f))
                            pe.Graphics.DrawRectangle(p, 1, 1, pnl.Width - 2, pnl.Height - 2);
                    };

                    var lblBadge = new Label
                    {
                        Location = new Point(10, 12),
                        Size = new Size(176, 20),
                        Font = new Font("Malgun Gothic", 8.2f, FontStyle.Bold),
                        ForeColor = c.AccentColor,
                        Text = "10년 주기 대재앙 (1년 지속)"
                    };
                    var lblTitle = new Label
                    {
                        Location = new Point(10, 36),
                        Size = new Size(176, 36),
                        Font = new Font("Malgun Gothic", 10.5f, FontStyle.Bold),
                        ForeColor = Color.White,
                        Text = c.Title
                    };
                    var lblEffect = new Label
                    {
                        Location = new Point(10, 78),
                        Size = new Size(176, 84),
                        Font = new Font("Malgun Gothic", 9f, FontStyle.Regular),
                        ForeColor = Color.FromArgb(226, 232, 240),
                        Text = c.EffectText
                    };
                    var lblCaution = new Label
                    {
                        Location = new Point(10, 168),
                        Size = new Size(176, 46),
                        Font = new Font("Malgun Gothic", 8.2f, FontStyle.Regular),
                        ForeColor = Color.FromArgb(252, 165, 165),
                        Text = c.CautionText
                    };

                    var btnSelect = CreateBarButton("대재앙 선택", 174, c.AccentColor);
                    btnSelect.Location = new Point(11, 226);
                    btnSelect.Height = 32;
                    btnSelect.ForeColor = Color.FromArgb(15, 23, 42);
                    btnSelect.Click += (s, e) =>
                    {
                        if ((DateTime.UtcNow - openUtc).TotalMilliseconds < 400.0) return;
                        pickedIndex = idx;
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    };

                    pnl.Controls.AddRange(new Control[] { lblBadge, lblTitle, lblEffect, lblCaution, btnSelect });
                    dlg.Controls.Add(pnl);
                }

                var lblFoot = new Label
                {
                    Location = new Point(20, 354),
                    Size = new Size(610, 26),
                    Font = new Font("Malgun Gothic", 8.2f, FontStyle.Regular),
                    ForeColor = Color.FromArgb(250, 204, 21),
                    Text = "★ 대재앙을 선택하면 즉시 랜덤 영구 유물 1종을 획득합니다!"
                };
                dlg.Controls.Add(lblFoot);

                dlg.ShowDialog(this);
            }

            EcoRelicInfo acquired = _engine.ApplyEpochChoice(pickedIndex);
            UpdateDestinyDiceButtonVisual();
            _viewport.Invalidate();
            RefreshUiLabels();

            if (acquired != null)
            {
                using (var rdlg = new Form())
                {
                    rdlg.Text = "★ 랜덤 유물 획득!";
                    rdlg.StartPosition = FormStartPosition.CenterParent;
                    rdlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                    rdlg.MaximizeBox = false;
                    rdlg.MinimizeBox = false;
                    rdlg.ClientSize = new Size(420, 200);
                    rdlg.BackColor = Color.FromArgb(18, 24, 38);
                    rdlg.ForeColor = Color.FromArgb(226, 232, 240);

                    var lblKind = new Label
                    {
                        Location = new Point(20, 18),
                        Size = new Size(380, 22),
                        Font = new Font("Malgun Gothic", 9f, FontStyle.Bold),
                        ForeColor = acquired.AccentColor,
                        Text = "★ 10년차 대재앙 보상 — 영구 유물 획득!"
                    };
                    var lblName = new Label
                    {
                        Location = new Point(20, 46),
                        Size = new Size(380, 32),
                        Font = new Font("Malgun Gothic", 13f, FontStyle.Bold),
                        ForeColor = Color.White,
                        Text = acquired.Name
                    };
                    var lblDesc = new Label
                    {
                        Location = new Point(20, 86),
                        Size = new Size(380, 48),
                        Font = new Font("Malgun Gothic", 9.5f, FontStyle.Regular),
                        ForeColor = Color.FromArgb(203, 213, 225),
                        Text = acquired.Description
                    };
                    var btnOk = CreateBarButton("확인", 96, acquired.AccentColor);
                    btnOk.Location = new Point(304, 148);
                    btnOk.Height = 32;
                    btnOk.ForeColor = Color.FromArgb(15, 23, 42);
                    btnOk.Click += (s, e) => rdlg.Close();

                    rdlg.Controls.AddRange(new Control[] { lblKind, lblName, lblDesc, btnOk });
                    rdlg.AcceptButton = btnOk;
                    rdlg.CancelButton = btnOk;
                    rdlg.ShowDialog(this);
                }
            }
        }
    }
}
