using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using GateHelper.EcoSim.Models;
using GateHelper.EcoSim.Rendering;
using GateHelper.EcoSim.Services;

namespace GateHelper.EcoSim.Controls
{
    /// <summary>
    /// 생태계 개체와 먹이, 선택 시야 반경을 렌더링하고 마우스 개입 입력을 받는 GDI+ 뷰포트.
    /// </summary>
    public sealed partial class EcoViewportControl : Control
    {
        private EcoSimulationEngine _engine;
        private EcoToolMode _toolMode = EcoToolMode.Inspect;
        private int _selectedOrganismId = -1;
        private int _selectedHouseId = -1;
        private bool _isMouseDown;
        private bool _isPanning;
        private bool _isMinimapDragging;
        private Point _panLastMouse;
        private int _lastWeatherTick = -1;
        private float _cameraZoom = 2.0f;        // 평소 관전 기본 2.0x (전체 16 : 뷰 4)
        private float _playerCameraZoom = 3.8f;  // 내 개체 키우기 기본 3.8x (전체 16 : 뷰 ~1)
        private float _cameraCenterX = 1920f;
        private float _cameraCenterY = 1280f;

        private const float MinimapW = 162f;
        private const float MinimapH = 108f;
        private const float MinimapMargin = 14f;

        private struct WeatherParticle
        {
            public float X;
            public float Y;
            public float Vx;
            public float Vy;
            public float Size;
        }

        private readonly WeatherParticle[] _weatherParticles = new WeatherParticle[24];

        public event Action<int> OrganismSelected;
        public event Action<int> HouseSelected;
        public event Action WorldMutatedByUser;

        public EcoViewportControl()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = Color.FromArgb(18, 22, 30);
            InitWeatherParticles();
        }

        private void InitWeatherParticles()
        {
            var rng = new Random(77);
            for (int i = 0; i < _weatherParticles.Length; i++)
            {
                _weatherParticles[i] = new WeatherParticle
                {
                    X = (float)rng.NextDouble(),
                    Y = (float)rng.NextDouble(),
                    Vx = ((float)rng.NextDouble() - 0.35f) * 0.0025f,
                    Vy = 0.0018f + (float)rng.NextDouble() * 0.0024f,
                    Size = 2.4f + (float)rng.NextDouble() * 2.2f
                };
            }
        }

        public void BindEngine(EcoSimulationEngine engine)
        {
            _engine = engine;
            if (_engine != null)
            {
                _cameraCenterX = _engine.Config.WorldWidth * 0.5f;
                _cameraCenterY = _engine.Config.WorldHeight * 0.5f;
            }
            Invalidate();
        }

        public void SetToolMode(EcoToolMode mode)
        {
            _toolMode = mode;
            Cursor = mode == EcoToolMode.Inspect ? Cursors.Hand : Cursors.Cross;
        }

        public void SetSelectedOrganism(int organismId)
        {
            _selectedOrganismId = organismId;
            Invalidate();
        }

        public void FocusWorldPoint(float worldX, float worldY)
        {
            if (_engine == null) return;
            _cameraCenterX = worldX;
            _cameraCenterY = worldY;
            if (_cameraZoom < 2.0f) _cameraZoom = 2.0f;
            ClampCameraCenter();
            Invalidate();
        }

        private RectangleF GetMinimapRect()
        {
            return new RectangleF(Width - MinimapW - MinimapMargin, Height - MinimapH - MinimapMargin, MinimapW, MinimapH);
        }

        private void MoveCameraFromMinimapPoint(int px, int py)
        {
            if (_engine == null) return;
            var rect = GetMinimapRect();
            float rx = (px - rect.X) / rect.Width;
            float ry = (py - rect.Y) / rect.Height;
            if (rx < 0f) rx = 0f; else if (rx > 1f) rx = 1f;
            if (ry < 0f) ry = 0f; else if (ry > 1f) ry = 1f;
            _cameraCenterX = rx * _engine.Config.WorldWidth;
            _cameraCenterY = ry * _engine.Config.WorldHeight;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_engine == null) return;

            if (e.Button == MouseButtons.Right || e.Button == MouseButtons.Middle)
            {
                if (!_engine.IsPlayerMode)
                {
                    _isPanning = true;
                    _panLastMouse = e.Location;
                    Cursor = Cursors.SizeAll;
                }
                return;
            }

            if (e.Button != MouseButtons.Left) return;

            // 미니맵 클릭 시 해당 월드 좌표로 즉시 카메라 이동
            if (!_engine.IsPlayerMode && Width > 240 && Height > 170 && GetMinimapRect().Contains(e.X, e.Y))
            {
                _isMinimapDragging = true;
                MoveCameraFromMinimapPoint(e.X, e.Y);
                return;
            }

            _isMouseDown = true;
            HandleMouseAction(e.X, e.Y, isInitialClick: true);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_engine == null) return;

            if (_isPanning)
            {
                GetCameraTransform(out _, out _, out _, out _, out float sx, out float sy, out _);
                float dx = (e.X - _panLastMouse.X) / Math.Max(0.01f, sx);
                float dy = (e.Y - _panLastMouse.Y) / Math.Max(0.01f, sy);
                _cameraCenterX -= dx;
                _cameraCenterY -= dy;
                ClampCameraCenter();
                _panLastMouse = e.Location;
                Invalidate();
                return;
            }

            if (_isMinimapDragging)
            {
                MoveCameraFromMinimapPoint(e.X, e.Y);
                return;
            }

            if (!_isMouseDown) return;
            if (_toolMode == EcoToolMode.DropFood)
            {
                HandleMouseAction(e.X, e.Y, isInitialClick: false);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_isPanning && (e.Button == MouseButtons.Right || e.Button == MouseButtons.Middle))
            {
                _isPanning = false;
                Cursor = _toolMode == EcoToolMode.Inspect ? Cursors.Hand : Cursors.Cross;
            }
            if (_isMinimapDragging && e.Button == MouseButtons.Left)
            {
                _isMinimapDragging = false;
            }
            if (e.Button == MouseButtons.Left)
            {
                _isMouseDown = false;
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_engine == null) return;
            float delta = e.Delta > 0 ? 0.25f : -0.25f;
            if (_engine.IsPlayerMode)
            {
                _playerCameraZoom += delta;
                if (_playerCameraZoom < 1.4f) _playerCameraZoom = 1.4f;
                else if (_playerCameraZoom > 4.8f) _playerCameraZoom = 4.8f;
            }
            else
            {
                _cameraZoom += delta;
                if (_cameraZoom < 1.0f) _cameraZoom = 1.0f;
                else if (_cameraZoom > 4.5f) _cameraZoom = 4.5f;
                ClampCameraCenter();
            }
            Invalidate();
        }

        private void ClampCameraCenter()
        {
            if (_engine == null) return;
            float worldW = _engine.Config.WorldWidth;
            float worldH = _engine.Config.WorldHeight;
            float halfW = (worldW / _cameraZoom) * 0.5f;
            float halfH = (worldH / _cameraZoom) * 0.5f;
            if (_cameraCenterX < halfW) _cameraCenterX = halfW;
            else if (_cameraCenterX > worldW - halfW) _cameraCenterX = worldW - halfW;
            if (_cameraCenterY < halfH) _cameraCenterY = halfH;
            else if (_cameraCenterY > worldH - halfH) _cameraCenterY = worldH - halfH;
        }

        private void GetCameraTransform(out float viewLeft, out float viewTop, out float viewW, out float viewH, out float sx, out float sy, out float scaleAvg)
        {
            float worldW = _engine.Config.WorldWidth;
            float worldH = _engine.Config.WorldHeight;
            Organism player = _engine.IsPlayerMode ? _engine.FindOrganismById(_engine.PlayerId) : null;

            float zoom;
            float cx;
            float cy;
            if (player != null)
            {
                zoom = _playerCameraZoom;
                cx = player.X;
                cy = player.Y;
            }
            else
            {
                zoom = _cameraZoom;
                cx = _cameraCenterX;
                cy = _cameraCenterY;
            }

            if (zoom > 1.01f)
            {
                viewW = worldW / zoom;
                viewH = worldH / zoom;
                viewLeft = cx - viewW * 0.5f;
                viewTop = cy - viewH * 0.5f;
                if (viewLeft < 0f) viewLeft = 0f;
                else if (viewLeft > worldW - viewW) viewLeft = worldW - viewW;
                if (viewTop < 0f) viewTop = 0f;
                else if (viewTop > worldH - viewH) viewTop = worldH - viewH;
            }
            else
            {
                viewLeft = 0f;
                viewTop = 0f;
                viewW = worldW;
                viewH = worldH;
            }

            sx = Width / viewW;
            sy = Height / viewH;
            scaleAvg = (sx + sy) * 0.5f;
        }

        private void HandleMouseAction(int px, int py, bool isInitialClick)
        {
            if (Width <= 0 || Height <= 0 || _engine == null) return;

            GetCameraTransform(out float viewLeft, out float viewTop, out _, out _, out float sx, out float sy, out _);
            float wx = viewLeft + px / sx;
            float wy = viewTop + py / sy;

            if (_toolMode == EcoToolMode.Inspect)
            {
                if (!isInitialClick) return;
                var found = _engine.FindOrganismAt(wx, wy, 14f);
                if (found != null)
                {
                    _selectedOrganismId = found.Id;
                    _selectedHouseId = -1;
                    OrganismSelected?.Invoke(_selectedOrganismId);
                }
                else
                {
                    int houseId = _engine.FindHouseAt(wx, wy, 14f);
                    if (houseId > 0)
                    {
                        _selectedOrganismId = -1;
                        _selectedHouseId = houseId;
                        HouseSelected?.Invoke(_selectedHouseId);
                    }
                    else
                    {
                        _selectedOrganismId = -1;
                        _selectedHouseId = -1;
                        OrganismSelected?.Invoke(-1);
                    }
                }
                Invalidate();
            }
            else if (_toolMode == EcoToolMode.DropFood)
            {
                if (_engine.IsRoguelikeMode)
                {
                    if (!isInitialClick) return;
                    if (!_engine.TryConsumeObserverSpawn(wx, wy, "풀 무리(16)"))
                    {
                        Invalidate();
                        return;
                    }
                    bool dbl = _engine.ShouldDoubleObserverSpawn();
                    _engine.DropFoodCluster(wx, wy, dbl ? 32 : 16, dbl ? 88f : 68f);
                }
                else
                {
                    _engine.DropFoodCluster(wx, wy, isInitialClick ? 12 : 4, 56f);
                }
                WorldMutatedByUser?.Invoke();
                Invalidate();
            }
            else if (_toolMode == EcoToolMode.SpawnPrey && isInitialClick)
            {
                if (_engine.Organisms.Count >= _engine.Config.MaxOrganismCount) return;
                if (!_engine.TryConsumeObserverSpawn(wx, wy, "토끼"))
                {
                    Invalidate();
                    return;
                }
                var rng = new Random();
                var org = _engine.SpawnOrganism(EcoSpecies.Prey, wx, wy, Genome.CreateDefaultPrey(rng), 1);
                if (org != null)
                {
                    if (_engine.ShouldDoubleObserverSpawn())
                    {
                        _engine.SpawnOrganism(EcoSpecies.Prey, wx + 16f, wy + 12f, Genome.CreateDefaultPrey(rng), 1);
                    }
                    _selectedOrganismId = org.Id;
                    OrganismSelected?.Invoke(org.Id);
                    WorldMutatedByUser?.Invoke();
                    Invalidate();
                }
            }
            else if ((_toolMode == EcoToolMode.SpawnPredator ||
                      _toolMode == EcoToolMode.SpawnBear ||
                      _toolMode == EcoToolMode.SpawnHuman) && isInitialClick)
            {
                if (_engine.Organisms.Count >= _engine.Config.MaxOrganismCount) return;
                var rng = new Random();
                EcoSpecies sp;
                Genome dna;
                if (_toolMode == EcoToolMode.SpawnBear)
                {
                    sp = EcoSpecies.Bear;
                    dna = Genome.CreateDefaultBear(rng);
                }
                else if (_toolMode == EcoToolMode.SpawnHuman)
                {
                    sp = EcoSpecies.Human;
                    dna = Genome.CreateDefaultHuman(rng);
                }
                else
                {
                    sp = EcoSpecies.Predator;
                    dna = Genome.CreateDefaultPredator(rng);
                }

                if (!_engine.TryConsumeObserverSpawn(wx, wy, EcoSimulationEngine.GetSpeciesShortName(sp)))
                {
                    Invalidate();
                    return;
                }

                var org = _engine.SpawnOrganism(sp, wx, wy, dna, 1);
                if (org != null)
                {
                    if (_engine.ShouldDoubleObserverSpawn())
                    {
                        Genome dna2 = sp == EcoSpecies.Bear ? Genome.CreateDefaultBear(rng)
                            : (sp == EcoSpecies.Human ? Genome.CreateDefaultHuman(rng) : Genome.CreateDefaultPredator(rng));
                        _engine.SpawnOrganism(sp, wx + 18f, wy + 14f, dna2, 1);
                    }
                    _selectedOrganismId = org.Id;
                    OrganismSelected?.Invoke(org.Id);
                    WorldMutatedByUser?.Invoke();
                    Invalidate();
                }
            }
        }

    }
}
