using System;
using System.Drawing;
using System.Windows.Forms;
using GateHelper.EcoSim.Models;
using GateHelper.EcoSim.Services;

namespace GateHelper.EcoSim
{
    public partial class EcoSimControl
    {
        private void ShowHelpDialog()
        {
            using (var dlg = new Form())
            {
                dlg.Text = "EcoSim — 미니 생태계 진화 시뮬레이터 도움말";
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ClientSize = new Size(560, 470);
                dlg.BackColor = Color.FromArgb(20, 25, 35);
                dlg.ForeColor = Color.FromArgb(226, 232, 240);

                var box = new RichTextBox
                {
                    Dock = DockStyle.Fill,
                    ReadOnly = true,
                    BorderStyle = BorderStyle.None,
                    BackColor = Color.FromArgb(24, 30, 41),
                    ForeColor = Color.FromArgb(226, 232, 240),
                    Font = new Font("Malgun Gothic", 9.5f, FontStyle.Regular),
                    Padding = new Padding(14),
                    Text =
                        "■ 1. 생태계 구성 요소\n" +
                        "  ● 초록 풀(먹이) : 주기적으로 자라며 풍년/가뭄 이벤트와 계절의 영향을 받습니다.\n" +
                        "  ● 토끼(초식) : 풀을 먹고 번식하며, 경계울음·회피대시·굴파기·다산·위장도약·생존본능·질풍본능으로 진화합니다.\n" +
                        "  ● 여우(육식) : 토끼를 사냥하며 무리사냥·수풀매복·출혈·설원적응·우두머리·신경독·정점포식으로 진화합니다.\n" +
                        "  ● 곰(최상위) : 여우·인간·토끼를 사냥하며 겨울잠, 두꺼운털·공성·포효·재생·대지강타·고대야성·타이탄으로 진화합니다.\n" +
                        "  ● 인간(문명) : 1~20년차에 걸쳐 채집·수렵·모닥불·돌·오두막·낚시·울타리·텃밭·협동방어·해독·철무기·석조성채·정예군단으로 발전합니다.\n\n" +
                        "■ 2. 관찰자 로그라이크 (⚖️ 평화전) & 10년 대재앙 · 유물\n" +
                        "  - 4종족 중 단 1종도 멸종시키지 않고 균형을 유지하며 40년 평화 공존에 도전합니다.\n" +
                        "  - 매 2년마다 [이로운 축복] 또는 [해로운 시련] 3지선다 카드가 랜덤으로 등장합니다.\n" +
                        "  - 10년마다 7대 대재앙(빙하기·화산재·전염병·고대군주·폭풍·대침공·대기근) 중 1종을 선택하고 영구 유물 1종을 랜덤 획득합니다.\n" +
                        "  - 먹이+·개체+ 도구는 10초(모래시계 보유 시 7초) 쿨타임으로 긴급 개입할 수 있습니다.\n\n" +
                        "■ 3. 카메라 · 조작 · 저장\n" +
                        "  - 마우스 휠: 줌 인/아웃 (1.0x ~ 4.8x)  |  우클릭/휠 드래그: 자유 이동\n" +
                        "  - 우측 하단 미니맵 클릭·드래그로 원하는 위치로 즉시 점프합니다.\n" +
                        "  - [💾 월드]에서 현재 생태계 상태를 저장/불러오기 할 수 있습니다.\n\n" +
                        "■ 4. 내 개체 직접 조종 (★ 조종)\n" +
                        "  - 토끼 → 여우 → 곰 → 인간(창) → 인간(활)으로 진화하며 방향키/WASD 이동, Space 대시/공격, F 모닥불, B 오두막 건설!"
                };

                var bottomPanel = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = 46,
                    BackColor = Color.FromArgb(20, 25, 35),
                    Padding = new Padding(10, 8, 12, 8)
                };

                var btnClose = CreateBarButton("닫기", 84, Color.FromArgb(37, 99, 235));
                btnClose.Dock = DockStyle.Right;
                btnClose.Click += (s, e) => dlg.Close();
                bottomPanel.Controls.Add(btnClose);

                dlg.Controls.Add(box);
                dlg.Controls.Add(bottomPanel);
                dlg.AcceptButton = btnClose;
                dlg.CancelButton = btnClose;
                dlg.ShowDialog(this);
            }
        }

        private void ShowPresetMenu()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("기본 생태계 (균형)", null, (s, e) => ApplyPresetAndRefresh(EcoPreset.Default));
            menu.Items.Add("곰 vs 인간 전면전 (10:10)", null, (s, e) => ApplyPresetAndRefresh(EcoPreset.BearVsHumanWar));
            menu.Items.Add("극한 빙하기 (겨울 고정 + 가뭄)", null, (s, e) => ApplyPresetAndRefresh(EcoPreset.IceAge));
            menu.Items.Add("초고속 진화 실험 (풍년 + 변이3x)", null, (s, e) => ApplyPresetAndRefresh(EcoPreset.HyperEvolution));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("★ 알파 곰 보스 즉시 소환", null, (s, e) =>
            {
                _engine.SpawnAlphaBearBoss();
                _viewport.Invalidate();
                RefreshUiLabels();
            });
            menu.Show(_btnPreset, new Point(0, _btnPreset.Height));
        }

        private void ApplyPresetAndRefresh(EcoPreset preset)
        {
            _engine.ApplyPreset(preset);
            _selectedOrganismId = -1;
            _selectedHouseId = -1;
            _viewport.SetSelectedOrganism(-1);
            _chart.SetHistory(_engine.History);
            SyncRuleCheckboxesFromEngine();
            UpdateRoguelikeButtonVisual();
            UpdatePlayerModeButtonVisual();
            _viewport.Invalidate();
            RefreshUiLabels();
        }

        private void ShowPerkChoiceDialog()
        {
            var choices = _engine.RollPerkChoices(3);
            using (var dlg = new Form())
            {
                dlg.Text = $"★ 진화 축하! {_engine.PlayerStage}단계 특성 선택";
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ControlBox = false;
                dlg.ClientSize = new Size(460, 220);
                dlg.BackColor = Color.FromArgb(20, 25, 35);
                dlg.ForeColor = Color.FromArgb(226, 232, 240);

                var lblTitle = new Label
                {
                    Dock = DockStyle.Top,
                    Height = 38,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Malgun Gothic", 10f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(250, 204, 21),
                    Text = $"{_engine.PlayerStage}단계 진화! 3가지 특성 중 1개를 선택하세요"
                };

                var cardPanel = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 3,
                    RowCount = 1,
                    Padding = new Padding(12, 8, 12, 14)
                };
                cardPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
                cardPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
                cardPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));

                for (int i = 0; i < choices.Length; i++)
                {
                    PlayerPerk perk = choices[i];
                    var btn = new Button
                    {
                        Dock = DockStyle.Fill,
                        FlatStyle = FlatStyle.Flat,
                        BackColor = Color.FromArgb(30, 41, 59),
                        ForeColor = Color.FromArgb(226, 232, 240),
                        Font = new Font("Malgun Gothic", 9.2f, FontStyle.Bold),
                        Margin = new Padding(5),
                        Cursor = Cursors.Hand,
                        Text = GetPerkDescription(perk)
                    };
                    btn.FlatAppearance.BorderColor = Color.FromArgb(56, 189, 248);
                    btn.FlatAppearance.BorderSize = 1;
                    btn.Click += (s, e) =>
                    {
                        _engine.ApplyPlayerPerk(perk);
                        dlg.Close();
                    };
                    cardPanel.Controls.Add(btn, i, 0);
                }

                dlg.Controls.Add(cardPanel);
                dlg.Controls.Add(lblTitle);
                dlg.ShowDialog(this);
            }
            if (_engine.PendingPerkChoice && choices.Length > 0)
            {
                _engine.ApplyPlayerPerk(choices[0]);
            }
            _viewport.Focus();
        }

        private static string GetPerkDescription(PlayerPerk perk)
        {
            switch (perk)
            {
                case PlayerPerk.Swiftness: return "⚡ 날렵한 발놀림\n\n이동 속도 +15%";
                case PlayerPerk.Vitality: return "♥ 강인한 생명력\n\n최대 체력 +25%\n& 즉시 회복";
                case PlayerPerk.PredatorInstinct: return "★ 야수의 본능\n\n사냥·섭식 시\n회복/EXP +30%";
                case PlayerPerk.QuickCooldown: return "↻ 숙련된 사냥꾼\n\nSpace 스킬 쿨타임\n25% 감소";
                default: return "✦ 예리한 무기\n\n창/활 공격력 +30%\n& 사거리 +15%";
            }
        }

        private void ShowHallOfFameDialog()
        {
            var hof = _engine.HallOfFame;
            var legend = hof.LivingLegendId >= 0 ? _engine.FindOrganismById(hof.LivingLegendId) : null;
            string legendInfo = legend != null
                ? $"#{legend.Id} ({GetSpeciesKorean(legend.Species)}) — 나이 {legend.AgeTicks / 880}년, 사냥 {legend.Kills}회, 자손 {legend.OffspringCount}마리"
                : "현재 생존 중인 전설 개체 없음";

            var sbAch = new System.Text.StringBuilder();
            int unlockedCount = 0;
            for (int i = 0; i < _engine.Achievements.Count; i++)
            {
                var a = _engine.Achievements[i];
                if (a.Unlocked) unlockedCount++;
                string mark = a.Unlocked ? "[완료]" : "[미달성]";
                sbAch.AppendLine($"  {mark} {a.Title} — {a.Description}");
            }

            using (var dlg = new Form())
            {
                dlg.Text = "★ EcoSim — 주요 연대기 · 명예의 전당";
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ClientSize = new Size(560, 520);
                dlg.BackColor = Color.FromArgb(20, 25, 35);
                dlg.ForeColor = Color.FromArgb(226, 232, 240);

                var tabs = new TabControl
                {
                    Dock = DockStyle.Fill,
                    Font = new Font("Malgun Gothic", 9.2f, FontStyle.Bold)
                };

                var tabChronicle = new TabPage("📜 주요 연대기")
                {
                    BackColor = Color.FromArgb(24, 30, 41),
                    ForeColor = Color.FromArgb(226, 232, 240),
                    Padding = new Padding(8)
                };

                var listBox = new ListBox
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.FromArgb(18, 22, 30),
                    ForeColor = Color.FromArgb(226, 232, 240),
                    BorderStyle = BorderStyle.FixedSingle,
                    Font = new Font("Malgun Gothic", 9.2f, FontStyle.Regular),
                    ItemHeight = 22
                };

                var entries = new System.Collections.Generic.List<EcoChronicleEntry>();
                for (int i = _engine.Chronicles.Count - 1; i >= 0; i--)
                {
                    var c = _engine.Chronicles[i];
                    entries.Add(c);
                    string pin = c.HasLocation ? " 📍" : "";
                    listBox.Items.Add($"[{c.Year}년 {c.Month}월 · {c.Category}] {c.Message}{pin}");
                }
                if (entries.Count == 0)
                {
                    listBox.Items.Add("아직 기록된 주요 사건이 없습니다. (시대 도약 · 첫 건축 · 보스 · Lv.8+ 전설 달성 시 기록)");
                }

                Action jumpToSelected = () =>
                {
                    int idx = listBox.SelectedIndex;
                    if (idx >= 0 && idx < entries.Count && entries[idx].HasLocation)
                    {
                        _viewport.FocusWorldPoint(entries[idx].WorldX, entries[idx].WorldY);
                        dlg.Close();
                    }
                };
                listBox.DoubleClick += (s, e) => jumpToSelected();
                tabChronicle.Controls.Add(listBox);

                var tabHof = new TabPage("★ 명예의 전당 & 업적")
                {
                    BackColor = Color.FromArgb(24, 30, 41),
                    ForeColor = Color.FromArgb(226, 232, 240)
                };
                var lbl = new Label
                {
                    Dock = DockStyle.Fill,
                    Padding = new Padding(14),
                    Font = new Font("Malgun Gothic", 9.2f, FontStyle.Regular),
                    BackColor = Color.FromArgb(24, 30, 41),
                    ForeColor = Color.FromArgb(226, 232, 240),
                    Text =
                        "★ 현재 생존 전설 (맵 위 황금 ★ 표시)\n" +
                        $"   {legendInfo}\n\n" +
                        "────────────────────────────────────\n" +
                        $"● 역대 최고령 (장수왕) : #{hof.OldestId} ({GetSpeciesKorean(hof.OldestSpecies)}) — {EcoSimulationEngine.FormatDuration(hof.OldestAgeTicks)}\n" +
                        $"● 역대 최다 사냥꾼 : #{hof.TopKillerId} ({GetSpeciesKorean(hof.TopKillerSpecies)}) — {hof.MostKills}회\n" +
                        $"● 역대 최다 번식왕 : #{hof.TopParentId} ({GetSpeciesKorean(hof.TopParentSpecies)}) — {hof.MostOffspring}마리\n" +
                        $"● 역대 최고 속도 진화 : #{hof.FastestId} ({GetSpeciesKorean(hof.FastestSpecies)}) — 속도 {hof.FastestSpeed:F2}\n\n" +
                        $"■ 생태계 업적 ({unlockedCount} / {_engine.Achievements.Count})\n" +
                        sbAch.ToString()
                };
                tabHof.Controls.Add(lbl);

                tabs.TabPages.Add(tabChronicle);
                tabs.TabPages.Add(tabHof);

                var bottomPanel = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = 46,
                    BackColor = Color.FromArgb(20, 25, 35),
                    Padding = new Padding(10, 8, 12, 8)
                };

                var btnJump = CreateBarButton("📍 현장 이동", 96, Color.FromArgb(14, 116, 144));
                btnJump.Dock = DockStyle.Left;
                btnJump.Click += (s, e) => jumpToSelected();

                var btnClose = CreateBarButton("닫기", 84, Color.FromArgb(161, 98, 7));
                btnClose.Dock = DockStyle.Right;
                btnClose.Click += (s, e) => dlg.Close();

                bottomPanel.Controls.Add(btnJump);
                bottomPanel.Controls.Add(btnClose);

                dlg.Controls.Add(tabs);
                dlg.Controls.Add(bottomPanel);
                dlg.AcceptButton = btnClose;
                dlg.CancelButton = btnClose;
                dlg.ShowDialog(this);
            }
        }
    }
}
