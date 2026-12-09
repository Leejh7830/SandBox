using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using GateHelper.EcoSim.Models;
using GateHelper.EcoSim.Services;

namespace GateHelper.EcoSim
{
    /// <summary>
    /// SandBox 9번 모듈: 미니 생태계 진화 시뮬레이터 메인 컨트롤.
    /// </summary>
    public partial class EcoSimControl : UserControl
    {
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private readonly EcoSimulationEngine _engine;
        private readonly EcoBgmService _bgmService;
        private readonly Timer _simTimer;

        private bool _isTabVisible;
        private bool _isPaused;
        private bool _initialPromptShown;
        private int _speedMultiplier = 1;
        private int _selectedOrganismId = -1;
        private int _selectedHouseId = -1;
        private int _uiRefreshCounter;

        public EcoSimControl()
        {
            InitializeLayout();

            _engine = new EcoSimulationEngine();
            _bgmService = new EcoBgmService();
            _viewport.BindEngine(_engine);
            _techTree.BindEngine(_engine);
            _chart.SetHistory(_engine.History);

            _simTimer = new Timer { Interval = 33 };
            _simTimer.Tick += SimTimer_Tick;

            WireEvents();
            UpdateBgmButtonVisual(_bgmService.IsMuted);
            RefreshUiLabels();
        }

        private void WireEvents()
        {
            _btnPlayPause.Click += (s, e) => TogglePause();
            _btnReset.Click += (s, e) =>
            {
                _engine.Reset();
                _selectedOrganismId = -1;
                _selectedHouseId = -1;
                _viewport.SetSelectedOrganism(-1);
                _chart.SetHistory(_engine.History);
                SyncRuleCheckboxesFromEngine();
                UpdateRoguelikeButtonVisual();
                UpdatePlayerModeButtonVisual();
                _viewport.Invalidate();
                RefreshUiLabels();
            };

            _btnPreset.Click += (s, e) => ShowPresetMenu();

            _btnSpeed1x.Click += (s, e) => SetSpeed(1);
            _btnSpeed2x.Click += (s, e) => SetSpeed(2);
            _btnSpeed5x.Click += (s, e) => SetSpeed(5);
            _btnSpeed10x.Click += (s, e) => SetSpeed(10);

            _btnToolInspect.Click += (s, e) => SetTool(EcoToolMode.Inspect);
            _btnToolFood.Click += (s, e) => SetTool(EcoToolMode.DropFood);
            _btnToolPrey.Click += (s, e) => SetTool(EcoToolMode.SpawnPrey);
            _btnToolPredator.Click += (s, e) => SetTool(EcoToolMode.SpawnPredator);
            _btnToolBear.Click += (s, e) => SetTool(EcoToolMode.SpawnBear);
            _btnToolHuman.Click += (s, e) => SetTool(EcoToolMode.SpawnHuman);

            _btnEventAbundance.Click += (s, e) => ToggleEnvironmentEvent(EcoEnvironmentEvent.Abundance);
            _btnEventDrought.Click += (s, e) => ToggleEnvironmentEvent(EcoEnvironmentEvent.Drought);
            _btnEventMutation.Click += (s, e) => ToggleEnvironmentEvent(EcoEnvironmentEvent.HighMutation);
            _btnRoguelike.Click += (s, e) => OnRoguelikeButtonClick();
            _btnDestinyDice.Click += (s, e) =>
            {
                if (_engine.TryUseDestinyDice())
                {
                    UpdateDestinyDiceButtonVisual();
                    _viewport.Invalidate();
                    RefreshUiLabels();
                }
            };
            _btnPlayerMode.Click += (s, e) => TogglePlayerMode();
            _btnWorldSave.Click += (s, e) => ShowWorldSaveMenu();
            _btnBgm.Click += (s, e) => ToggleBgm();
            _btnHallOfFame.Click += (s, e) => ShowHallOfFameDialog();
            _btnTechTree.Click += (s, e) => ToggleTechTreeTab();
            _btnHelp.Click += (s, e) => ShowHelpDialog();

            _chkShelters.CheckedChanged += (s, e) =>
            {
                _engine.EnableShelters = _chkShelters.Checked;
                _viewport.Invalidate();
            };
            _chkCompost.CheckedChanged += (s, e) =>
            {
                _engine.EnableCompost = _chkCompost.Checked;
                _viewport.Invalidate();
            };
            _chkSeasons.CheckedChanged += (s, e) =>
            {
                _engine.EnableSeasons = _chkSeasons.Checked;
                RefreshUiLabels();
            };
            _chkWildMigration.CheckedChanged += (s, e) =>
            {
                _engine.EnableWildMigration = _chkWildMigration.Checked;
            };
            _chkDisasters.CheckedChanged += (s, e) =>
            {
                _engine.EnableDisasters = _chkDisasters.Checked;
            };

            _viewport.OrganismSelected += id =>
            {
                _selectedOrganismId = id;
                _selectedHouseId = -1;
                RefreshInspectorLabel();
            };
            _viewport.HouseSelected += houseId =>
            {
                _selectedHouseId = houseId;
                _selectedOrganismId = -1;
                RefreshInspectorLabel();
            };
            _viewport.WorldMutatedByUser += () => RefreshUiLabels();
        }

        /// <summary>
        /// 탭 비활성화/창 최소화 시 타이머를 즉시 중지하여 백그라운드 CPU 0.0%를 보장합니다.
        /// </summary>
        public void OnTabVisibilityChanged(bool isVisible)
        {
            _isTabVisible = isVisible;
            if (isVisible && !_initialPromptShown)
            {
                _initialPromptShown = true;
                _simTimer.Stop();
                _bgmService.UpdatePlayback(true);
                if (IsHandleCreated)
                {
                    BeginInvoke(new Action(() => ShowRoguelikeStartDialog(isInitialLaunch: true)));
                }
                else
                {
                    ShowRoguelikeStartDialog(isInitialLaunch: true);
                }
                return;
            }
            UpdateTimerState();
            _bgmService.UpdatePlayback(isVisible);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _simTimer.Stop();
                _simTimer.Dispose();
                _bgmService.Dispose();
            }
            base.Dispose(disposing);
        }

        private void TogglePlayerMode()
        {
            if (_engine.IsPlayerMode)
            {
                _engine.StopPlayerMode();
            }
            else
            {
                _engine.StartPlayerMode();
                UpdateRoguelikeButtonVisual();
                _viewport.Focus();
            }
            UpdatePlayerModeButtonVisual();
            _viewport.Invalidate();
            RefreshUiLabels();
        }

        private void UpdatePlayerModeButtonVisual()
        {
            if (_btnPlayerMode == null) return;
            if (_engine.IsPlayerMode)
            {
                _btnPlayerMode.Text = "★ 조종중";
                _btnPlayerMode.BackColor = Color.FromArgb(8, 145, 178);
                _btnPlayerMode.FlatAppearance.BorderColor = Color.FromArgb(34, 211, 238);
            }
            else
            {
                _btnPlayerMode.Text = "★ 조종";
                _btnPlayerMode.BackColor = Color.FromArgb(51, 65, 85);
                _btnPlayerMode.FlatAppearance.BorderColor = Color.FromArgb(71, 85, 105);
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_engine.IsPlayerMode && _isTabVisible)
            {
                Keys k = keyData & Keys.KeyCode;
                if (k == Keys.Up || k == Keys.Down || k == Keys.Left || k == Keys.Right ||
                    k == Keys.W || k == Keys.A || k == Keys.S || k == Keys.D || k == Keys.Space || k == Keys.F || k == Keys.B)
                {
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void PollPlayerKeyboardInput()
        {
            if (Form.ActiveForm == null)
            {
                _engine.SetPlayerInput(0f, 0f, false);
                return;
            }

            float dx = 0f, dy = 0f;
            if (IsKeyDown(Keys.Left) || IsKeyDown(Keys.A)) dx -= 1f;
            if (IsKeyDown(Keys.Right) || IsKeyDown(Keys.D)) dx += 1f;
            if (IsKeyDown(Keys.Up) || IsKeyDown(Keys.W)) dy -= 1f;
            if (IsKeyDown(Keys.Down) || IsKeyDown(Keys.S)) dy += 1f;
            bool space = IsKeyDown(Keys.Space);
            bool buildFire = IsKeyDown(Keys.F);
            bool buildHouse = IsKeyDown(Keys.B);

            _engine.SetPlayerInput(dx, dy, space, buildFire, buildHouse);
        }

        private static bool IsKeyDown(Keys key) => (GetAsyncKeyState((int)key) & 0x8000) != 0;

        private void ShowWorldSaveMenu()
        {
            var summary = EcoSimulationEngine.PeekWorldSave();
            var menu = new ContextMenuStrip
            {
                BackColor = Color.FromArgb(24, 30, 41),
                ForeColor = Color.FromArgb(226, 232, 240)
            };

            var saveItem = new ToolStripMenuItem($"💾 현재 월드 저장 ({_engine.CurrentYear}년 {_engine.CurrentMonth}월)");
            saveItem.Click += (s, e) =>
            {
                try
                {
                    _engine.SaveWorld();
                    _viewport.Invalidate();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"월드 저장 실패: {ex.Message}", "EcoSim", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            menu.Items.Add(saveItem);

            string loadLabel = summary.Exists
                ? $"📂 저장된 월드 불러오기 ({summary.Year}년 {summary.Month}월 · {summary.OrganismCount}마리 · {summary.FileSizeBytes / 1024.0:F1} KB)"
                : "📂 저장된 월드 없음";
            var loadItem = new ToolStripMenuItem(loadLabel) { Enabled = summary.Exists };
            loadItem.Click += (s, e) =>
            {
                try
                {
                    if (_engine.LoadWorld())
                    {
                        _selectedOrganismId = -1;
                        _selectedHouseId = -1;
                        _viewport.SetSelectedOrganism(-1);
                        _chart.SetHistory(_engine.History);
                        SyncRuleCheckboxesFromEngine();
                        UpdateRoguelikeButtonVisual();
                        UpdatePlayerModeButtonVisual();
                        RefreshUiLabels();
                        _viewport.Invalidate();
                        _techTree.Invalidate();
                        _chart.Invalidate();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"월드 불러오기 실패: {ex.Message}", "EcoSim", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            menu.Items.Add(loadItem);
            menu.Show(_btnWorldSave, new Point(0, _btnWorldSave.Height));
        }

        private void SyncRuleCheckboxesFromEngine()
        {
            if (_chkShelters != null) _chkShelters.Checked = _engine.EnableShelters;
            if (_chkCompost != null) _chkCompost.Checked = _engine.EnableCompost;
            if (_chkSeasons != null) _chkSeasons.Checked = _engine.EnableSeasons;
            if (_chkWildMigration != null) _chkWildMigration.Checked = _engine.EnableWildMigration;
            if (_chkDisasters != null) _chkDisasters.Checked = _engine.EnableDisasters;
        }

        private void ToggleBgm()
        {
            using (var dlg = new Form())
            {
                dlg.Text = "♪ BGM 설정";
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ClientSize = new Size(340, 200);
                dlg.BackColor = Color.FromArgb(20, 25, 35);
                dlg.ForeColor = Color.FromArgb(226, 232, 240);

                var lblTrack = new Label
                {
                    Location = new Point(16, 16),
                    Size = new Size(308, 22),
                    Font = new Font("Malgun Gothic", 9f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(148, 163, 184),
                    Text = $"트랙: {_bgmService.CurrentTrackName}"
                };

                var chkEnable = new CheckBox
                {
                    Location = new Point(16, 48),
                    AutoSize = true,
                    Text = "BGM 재생 (ON/OFF)",
                    Checked = !_bgmService.IsMuted,
                    Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(226, 232, 240),
                    Cursor = Cursors.Hand
                };

                var btnNext = CreateBarButton("▶ 다음 곡", 86, Color.FromArgb(51, 65, 85));
                btnNext.Location = new Point(238, 44);
                btnNext.Height = 26;

                var lblVol = new Label
                {
                    Location = new Point(16, 84),
                    Size = new Size(308, 20),
                    Font = new Font("Malgun Gothic", 9f, FontStyle.Regular),
                    ForeColor = Color.FromArgb(203, 213, 225),
                    Text = $"볼륨: {_bgmService.VolumePercent}%"
                };

                var slider = new TrackBar
                {
                    Location = new Point(14, 106),
                    Size = new Size(312, 42),
                    Minimum = 0,
                    Maximum = 100,
                    TickFrequency = 10,
                    Value = _bgmService.VolumePercent,
                    BackColor = Color.FromArgb(20, 25, 35)
                };

                var btnClose = CreateBarButton("닫기", 80, Color.FromArgb(37, 99, 235));
                btnClose.Location = new Point(244, 158);
                btnClose.Click += (s, e) => dlg.Close();

                chkEnable.CheckedChanged += (s, e) =>
                {
                    bool muted = !chkEnable.Checked;
                    _bgmService.SetMuted(muted, _isTabVisible);
                    UpdateBgmButtonVisual(muted);
                };

                btnNext.Click += (s, e) =>
                {
                    _bgmService.NextTrack(_isTabVisible);
                    lblTrack.Text = $"트랙: {_bgmService.CurrentTrackName}";
                };

                slider.Scroll += (s, e) =>
                {
                    _bgmService.SetVolume(slider.Value);
                    lblVol.Text = $"볼륨: {slider.Value}%";
                };

                dlg.Controls.AddRange(new Control[] { lblTrack, chkEnable, btnNext, lblVol, slider, btnClose });
                dlg.AcceptButton = btnClose;
                dlg.CancelButton = btnClose;
                dlg.ShowDialog(this);
                _bgmService.SaveSettings();
            }
        }

        private void UpdateBgmButtonVisual(bool muted)
        {
            _btnBgm.Text = muted ? "♪ OFF" : "♪ BGM";
            _btnBgm.BackColor = muted ? Color.FromArgb(51, 65, 85) : Color.FromArgb(22, 101, 52);
            _btnBgm.FlatAppearance.BorderColor = muted ? Color.FromArgb(71, 85, 105) : Color.FromArgb(34, 197, 94);
        }

        private void SimTimer_Tick(object sender, EventArgs e)
        {
            if (_engine.IsPlayerMode)
            {
                PollPlayerKeyboardInput();
            }

            for (int i = 0; i < _speedMultiplier; i++)
            {
                _engine.Step();
                if (_engine.PendingPerkChoice || _engine.PendingEpochChoice || _engine.PendingRoguelikeCard || _engine.PendingRoguelikeResult)
                {
                    break;
                }
            }

            _viewport.Invalidate();

            if (_engine.PendingRoguelikeResult)
            {
                _simTimer.Stop();
                ShowRoguelikeResultDialog();
                UpdateTimerState();
                RefreshUiLabels();
                return;
            }

            if (_engine.PendingEpochChoice)
            {
                _simTimer.Stop();
                ShowEpochChoiceDialog();
                UpdateTimerState();
                RefreshUiLabels();
                return;
            }

            if (_engine.PendingRoguelikeCard)
            {
                _simTimer.Stop();
                ShowRoguelikeCardDialog();
                UpdateTimerState();
                RefreshUiLabels();
                return;
            }

            if (_engine.PendingPerkChoice)
            {
                _simTimer.Stop();
                ShowPerkChoiceDialog();
                UpdateTimerState();
                RefreshUiLabels();
                return;
            }

            _uiRefreshCounter++;
            if (_uiRefreshCounter >= 3)
            {
                _uiRefreshCounter = 0;
                _chart.Invalidate();
                if (_techTree.Visible) _techTree.Invalidate();
                RefreshUiLabels();
            }
        }

        private void ToggleTechTreeTab()
        {
            bool showTech = !_techTree.Visible;
            _techTree.Visible = showTech;
            _viewport.Visible = !showTech;
            _btnTechTree.Text = showTech ? "🗺 생태계" : "📜 기술";
            _btnTechTree.BackColor = showTech ? Color.FromArgb(217, 119, 6) : Color.FromArgb(30, 58, 138);
            if (showTech) _techTree.Invalidate();
            else _viewport.Invalidate();
        }

        private void TogglePause()
        {
            _isPaused = !_isPaused;
            _btnPlayPause.Text = _isPaused ? "▶ 재개" : "❚❚ 정지";
            _btnPlayPause.BackColor = _isPaused ? Color.FromArgb(22, 163, 74) : Color.FromArgb(37, 99, 235);
            UpdateTimerState();
        }

        private void SetSpeed(int mult)
        {
            _speedMultiplier = mult;
            Color active = Color.FromArgb(37, 99, 235);
            Color idle = Color.FromArgb(51, 65, 85);

            _btnSpeed1x.BackColor = mult == 1 ? active : idle;
            _btnSpeed2x.BackColor = mult == 2 ? active : idle;
            _btnSpeed5x.BackColor = mult == 5 ? active : idle;
            _btnSpeed10x.BackColor = mult == 10 ? active : idle;
        }

        private void SetTool(EcoToolMode mode)
        {
            _viewport.SetToolMode(mode);
            Color active = Color.FromArgb(14, 116, 144);
            Color idle = Color.FromArgb(51, 65, 85);

            _btnToolInspect.BackColor = mode == EcoToolMode.Inspect ? active : idle;
            _btnToolFood.BackColor = mode == EcoToolMode.DropFood ? active : idle;
            _btnToolPrey.BackColor = mode == EcoToolMode.SpawnPrey ? active : idle;
            _btnToolPredator.BackColor = mode == EcoToolMode.SpawnPredator ? active : idle;
            _btnToolBear.BackColor = mode == EcoToolMode.SpawnBear ? active : idle;
            _btnToolHuman.BackColor = mode == EcoToolMode.SpawnHuman ? active : idle;
        }

        private void ToggleEnvironmentEvent(EcoEnvironmentEvent envEvent)
        {
            _engine.ToggleEvent(envEvent);
            UpdateEventButtonStyles();
            UpdateDestinyDiceButtonVisual();
            RefreshUiLabels();
        }

        private void UpdateEventButtonStyles()
        {
            Color idle = Color.FromArgb(51, 65, 85);
            _btnEventAbundance.BackColor = _engine.IsAbundance ? Color.FromArgb(22, 163, 74) : idle;
            _btnEventDrought.BackColor = _engine.IsDrought ? Color.FromArgb(217, 119, 6) : idle;
            _btnEventMutation.BackColor = _engine.IsHighMutation ? Color.FromArgb(147, 51, 234) : idle;
        }

        private void UpdateTimerState()
        {
            if (_isTabVisible && !_isPaused)
            {
                if (!_simTimer.Enabled) _simTimer.Start();
            }
            else
            {
                if (_simTimer.Enabled) _simTimer.Stop();
            }
        }

        private void RefreshUiLabels()
        {
            var hist = _engine.History;
            float avgPreySpd = hist.Count > 0 ? hist[hist.Count - 1].AvgPreySpeed : 0f;
            float avgPredSpd = hist.Count > 0 ? hist[hist.Count - 1].AvgPredatorSpeed : 0f;

            string nextStats =
                $"날짜: {_engine.CurrentYear}년 {_engine.CurrentMonth}월 {_engine.CurrentDay}일 ({_engine.CurrentEraLabel}) | {_engine.MaxGeneration}세대\n" +
                $"초식: {_engine.PreyCount} (속도 {avgPreySpd:F2})  |  육식: {_engine.PredatorCount} (속도 {avgPredSpd:F2})\n" +
                $"곰: {_engine.BearCount}마리   |   인간: {_engine.HumanCount}명\n" +
                $"식물 먹이: {_engine.Foods.Count}개   |   배속: {_speedMultiplier}x";
            if (_lblStatsSummary.Text != nextStats)
            {
                _lblStatsSummary.Text = nextStats;
            }

            UpdateEventButtonStyles();
            UpdateDestinyDiceButtonVisual();

            string seasonLabel = _engine.EnableSeasons ? GetSeasonKorean(_engine.CurrentSeason) : "고정";
            string nextEventText;
            Color nextEventColor;
            if (!_engine.IsAbundance && !_engine.IsDrought && !_engine.IsHighMutation)
            {
                nextEventText = $"계절: {seasonLabel}  |  특수: 평온";
                nextEventColor = GetSeasonColor(_engine.EnableSeasons ? _engine.CurrentSeason : EcoSeason.Spring);
            }
            else
            {
                string foodPart = _engine.IsAbundance ? "풍년 ON" : (_engine.IsDrought ? "가뭄 ON" : "");
                string mutPart = _engine.IsHighMutation ? "변이3x ON" : "";
                string joined = (foodPart != "" && mutPart != "") ? $"{foodPart}·{mutPart}" : (foodPart + mutPart);
                nextEventText = $"계절: {seasonLabel}  |  {joined}";
                nextEventColor = _engine.IsDrought
                    ? Color.FromArgb(251, 146, 60)
                    : (_engine.IsAbundance ? Color.FromArgb(74, 222, 128) : Color.FromArgb(192, 132, 252));
            }

            if (_lblEventStatus.Text != nextEventText)
            {
                _lblEventStatus.Text = nextEventText;
            }
            if (_lblEventStatus.ForeColor != nextEventColor)
            {
                _lblEventStatus.ForeColor = nextEventColor;
            }

            RefreshInspectorLabel();
        }

        private void RefreshInspectorLabel()
        {
            string nextInspector;
            bool bagVisible = false;
            int bagMeat = 0;
            int bagWood = 0;
            int bagStone = 0;
            bool bagPlayerHuman = false;

            if (_engine.IsPlayerMode)
            {
                var p = _engine.FindOrganismById(_engine.PlayerId);
                string stageName = GetSpeciesKorean(p != null ? p.Species : EcoSpecies.Prey);
                if (p != null && p.Species == EcoSpecies.Human)
                {
                    stageName = _engine.PlayerStage >= 5 ? "인간 (궁수)" : "인간 (창병)";
                    bagVisible = true;
                    bagMeat = p.MeatCount;
                    bagWood = p.WoodCount;
                    bagStone = p.StoneCount;
                    bagPlayerHuman = true;
                }
                string expLine = _engine.PlayerStage >= 5
                    ? "EXP: MAX (최종 진화!)"
                    : $"EXP: {_engine.PlayerExp:F0} / {_engine.PlayerNextExp:F0}";
                string skillReady = (p != null && p.AttackCooldown == 0) ? "준비 완료!" : $"쿨타임 {p?.AttackCooldown ?? 0}";
                string energyLine = p != null ? $"{p.Energy:F0} / {p.MaxEnergy:F0}" : "-";

                nextInspector =
                    $"[내 개체] {_engine.PlayerStage}단계 {stageName}\n" +
                    $"체력: {energyLine}  |  사냥: {p?.Kills ?? 0}회\n" +
                    $"{expLine}  |  스킬: {skillReady}\n" +
                    $"{_engine.PlayerPerkSummary}\n" +
                    $"최고: {_engine.PlayerBestStage}단계  |  사망: {_engine.PlayerDeathCount}회\n" +
                    $"──────────────\n" +
                    $"{_engine.PlayerNotice}";
            }
            else if (_selectedHouseId >= 0)
            {
                int hIdx = _engine.FindHouseIndexById(_selectedHouseId);
                if (hIdx < 0)
                {
                    nextInspector = $"오두막 #{_selectedHouseId}\n상태: 수명 만료 또는 파괴됨";
                }
                else
                {
                    var h = _engine.Houses[hIdx];
                    string stateStr = h.IsComplete ? (h.HasFence ? "완공 · 나무울타리" : "완공") : $"공사중 ({h.BuildProgress}%)";
                    string o1 = h.Owner1Id > 0 ? $"#{h.Owner1Id}" : "빈 자리";
                    string o2 = h.Owner2Id > 0 ? $"#{h.Owner2Id}" : "빈 자리";
                    string upkeepStr = (h.Owner1Id > 0 || h.Owner2Id > 0)
                        ? "관리 상태: 주인 거주 (내구도 서서히 회복)"
                        : "관리 상태: 빈집 방치 (내구도 서서히 감소)";
                    nextInspector =
                        $"🏠 오두막 #{h.Id} ({stateStr})\n" +
                        $"내구도: {h.Hp:F0} / {h.MaxHp:F0}\n" +
                        $"{upkeepStr}\n" +
                        $"집주인 1: {o1}  |  집주인 2: {o2}\n" +
                        $"──────────────\n" +
                        (h.HasFence ? "나무울타리 증축 완료 (내구도 2배)\n" : "") +
                        $"겨울 월동 · 체력 회복 보너스\n" +
                        $"대사 소모 45% · 번식 완화";
                }
            }
            else if (_selectedOrganismId < 0)
            {
                nextInspector = "뷰포트에서 개체·집을 클릭하면\n유전자(DNA) 또는 집 정보를\n추적합니다.";
            }
            else
            {
                var org = _engine.FindOrganismById(_selectedOrganismId);
                if (org == null)
                {
                    nextInspector = $"개체 #{_selectedOrganismId}\n상태: 자연사 또는 포식됨";
                }
                else
                {
                    string speciesName;
                    switch (org.Species)
                    {
                        case EcoSpecies.Prey: speciesName = "초식(토끼)"; break;
                        case EcoSpecies.Predator: speciesName = "육식(여우)"; break;
                        case EcoSpecies.Bear: speciesName = org.IsHibernating ? "곰 (겨울잠)" : "곰 (최상위)"; break;
                        default: speciesName = org.Kills >= 3 ? "인간 (궁수)" : "인간 (창병)"; break;
                    }
                    if (org.Species == EcoSpecies.Human)
                    {
                        bagVisible = true;
                        bagMeat = org.MeatCount;
                        bagWood = org.WoodCount;
                        bagStone = org.StoneCount;
                    }
                    string ageStr = EcoSimulationEngine.FormatDuration(org.AgeTicks);
                    string evoLine = FormatOrganismEvolutionLine(org);
                    string levelLine = org.Level >= EcoSimulationEngine.MaxOrganismLevel
                        ? $"레벨: Lv.{org.Level} (MAX · 이속+{(org.Level - 1) * 1.5f:F0}%)"
                        : $"레벨: Lv.{org.Level} (EXP {org.Exp:F0}/{EcoSimulationEngine.GetNextLevelExp(org.Level):F0})";
                    string statusTag = org.StunTicks > 0 ? "⚡ 스턴" : (org.BleedTicks > 0 ? "🩸 출혈" : "");
                    string skillLine = (org.ActiveSkillDisplayTicks > 0 && !string.IsNullOrEmpty(org.ActiveSkillName))
                        ? $"스킬: ★ {org.ActiveSkillName}" + (string.IsNullOrEmpty(statusTag) ? "" : $" ({statusTag})")
                        : (!string.IsNullOrEmpty(statusTag) ? $"상태: {statusTag}" : (org.Species == EcoSpecies.Human ? "" : "스킬: 대기 중"));

                    nextInspector =
                        $"개체 #{org.Id} · {speciesName} [Lv.{org.Level}]\n" +
                        $"세대: {org.Generation}세대  |  나이: {ageStr}\n" +
                        $"{levelLine}\n" +
                        $"에너지: {org.Energy:F1} / {org.MaxEnergy:F1}\n" +
                        $"자손: {org.OffspringCount}마리" +
                        (org.Species != EcoSpecies.Prey ? $"  |  사냥: {org.Kills}회\n" : "\n") +
                        (string.IsNullOrEmpty(evoLine) ? "" : evoLine + "\n") +
                        (string.IsNullOrEmpty(skillLine) ? "" : skillLine + "\n") +
                        $"──────────────\n" +
                        $"[DNA] 속도 {org.Dna.Speed:F2} · 시야 {org.Dna.Vision:F0} · 크기 {org.Dna.Size:F2}";
                }
            }

            _inventoryBag.SetState(bagVisible, bagMeat, bagWood, bagStone, bagPlayerHuman, _engine.IsHouseAgeUnlocked);

            if (_lblInspector.Text != nextInspector)
            {
                _lblInspector.Text = nextInspector;
            }
        }

        private string FormatOrganismEvolutionLine(Organism org)
        {
            if (org.Species == EcoSpecies.Human)
            {
                if (_engine.IsHumanEliteLegionUnlocked) return "기술: 철무기·석조성채·정예군단";
                if (_engine.IsHumanStoneFortUnlocked) return "기술: 해독·철무기·석조성채";
                if (_engine.IsHumanIronWeaponUnlocked) return "기술: 협동방어·해독·철무기";
                if (_engine.IsHumanRepairCureUnlocked) return "기술: 텃밭·협동방어·해독";
                if (_engine.IsHumanCoopDefenseUnlocked) return "기술: 울타리·텃밭·협동방어";
                if (_engine.IsHumanFarmUnlocked) return "기술: 낚시·울타리·텃밭";
                if (_engine.IsHumanFenceUnlocked) return "기술: 오두막·낚시·나무울타리";
                if (_engine.IsHumanFishingUnlocked) return "기술: 돌·오두막·낚시";
                if (_engine.IsHouseAgeUnlocked) return "기술: 모닥불·돌·오두막";
                if (_engine.IsStoneAgeUnlocked) return "기술: 수렵·모닥불·돌채집";
                if (_engine.IsCampfireAgeUnlocked) return "기술: 채집·수렵·모닥불";
                if (_engine.IsHumanHuntUnlocked) return "기술: 채집 · 수렵";
                if (_engine.IsHumanGatherUnlocked) return "기술: 채집";
                return "기술: 없음 (1년차 채집)";
            }
            if (org.AgeTicks < EcoSimulationEngine.AdultAgeTicks)
            {
                return "진화: 유체 (2개월↑ 활성화)";
            }

            switch (org.Species)
            {
                case EcoSpecies.Prey:
                    if (_engine.IsYear16EvoUnlocked) return "진화: 굴·다산·도약·생존·질풍";
                    if (_engine.IsYear12EvoUnlocked) return "진화: 대시·굴·다산·도약·생존";
                    if (_engine.IsYear10EvoUnlocked) return "진화: 경계·대시·굴·다산·도약";
                    if (_engine.IsYear8EvoUnlocked) return "진화: 경계·대시·굴파기·다산";
                    if (_engine.IsYear5EvoUnlocked) return "진화: 경계울음·회피대시·굴파기";
                    if (_engine.IsYear3EvoUnlocked) return "진화: 경계울음 · 회피대시";
                    if (_engine.IsYear1EvoUnlocked) return "진화: 경계울음";
                    return "진화: 없음 (1년차 해금)";
                case EcoSpecies.Predator:
                    if (_engine.IsYear16EvoUnlocked) return "진화: 출혈·설원·우두머리·신경독·정점";
                    if (_engine.IsYear13EvoUnlocked) return "진화: 매복·출혈·설원·우두머리·신경독";
                    if (_engine.IsYear10EvoUnlocked) return "진화: 무리·매복·출혈·설원·우두머리";
                    if (_engine.IsYear8EvoUnlocked) return "진화: 무리·매복·출혈·설원";
                    if (_engine.IsYear6EvoUnlocked) return "진화: 무리사냥·수풀매복·출혈";
                    if (_engine.IsYear4EvoUnlocked) return "진화: 무리사냥 · 수풀매복";
                    if (_engine.IsYear2EvoUnlocked) return "진화: 무리사냥";
                    return "진화: 없음 (2년차 해금)";
                case EcoSpecies.Bear:
                    if (_engine.IsYear17EvoUnlocked) return "진화: 포효·재생·강타·고대야성·타이탄";
                    if (_engine.IsYear14EvoUnlocked) return "진화: 공성·포효·재생·강타·고대야성";
                    if (_engine.IsYear12EvoUnlocked) return "진화: 털·공성·포효·재생·강타";
                    if (_engine.IsYear9EvoUnlocked) return "진화: 두꺼운털·공성·포효·재생";
                    if (_engine.IsYear7EvoUnlocked) return "진화: 두꺼운털·공성·포효";
                    if (_engine.IsYear4EvoUnlocked) return "진화: 두꺼운털 · 공성";
                    if (_engine.IsYear2EvoUnlocked) return "진화: 두꺼운털";
                    return "진화: 없음 (2년차 해금)";
                default:
                    return "";
            }
        }

        private static string GetSpeciesKorean(EcoSpecies species)
        {
            switch (species)
            {
                case EcoSpecies.Prey: return "초식(토끼)";
                case EcoSpecies.Predator: return "육식(여우)";
                case EcoSpecies.Bear: return "곰";
                case EcoSpecies.Human: return "인간";
                default: return "-";
            }
        }

        private static string GetSeasonKorean(EcoSeason season)
        {
            switch (season)
            {
                case EcoSeason.Spring: return "봄(성장)";
                case EcoSeason.Summer: return "여름(풍요)";
                case EcoSeason.Autumn: return "가을(수확)";
                case EcoSeason.Winter: return "겨울(혹한)";
                default: return "평온";
            }
        }

        private static Color GetSeasonColor(EcoSeason season)
        {
            switch (season)
            {
                case EcoSeason.Spring: return Color.FromArgb(74, 222, 128);
                case EcoSeason.Summer: return Color.FromArgb(250, 204, 21);
                case EcoSeason.Autumn: return Color.FromArgb(251, 146, 60);
                case EcoSeason.Winter: return Color.FromArgb(125, 211, 252);
                default: return Color.FromArgb(148, 163, 184);
            }
        }
    }
}
