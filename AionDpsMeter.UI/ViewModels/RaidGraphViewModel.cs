using AionDpsMeter.Services.Models;
using AionDpsMeter.Services.Services.Session;
using AionDpsMeter.Services.Services.Settings;
using AionDpsMeter.UI.Utils;
using AionDpsMeter.UI.Views.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Windows.Media;
using System.Windows.Threading;

namespace AionDpsMeter.UI.ViewModels
{
    /// <summary>A player in the raid graph legend; clicking it hides or shows their line.</summary>
    public sealed partial class RaidLegendItem : ObservableObject
    {
        public long PlayerId { get; }
        public Color Color { get; }
        public SolidColorBrush Brush { get; }
        public bool IsUser { get; }

        [ObservableProperty] private string _name = string.Empty;
        [ObservableProperty] private string _totalDamageDisplay = string.Empty;
        [ObservableProperty] private string _dpsDisplay = string.Empty;
        [ObservableProperty] private bool _isVisible = true;

        internal IReadOnlyList<DpsDataPoint> Points { get; set; } = [];

        public RaidLegendItem(long playerId, Color color, bool isUser)
        {
            PlayerId = playerId;
            Color = color;
            IsUser = isUser;
            Brush = new SolidColorBrush(color);
            Brush.Freeze();
        }
    }

    public enum RaidGraphMode { Cumulative, PerSecond, RaidTotal }

    public sealed partial class RaidGraphViewModel : ViewModelBase, IDisposable
    {
        // Distinct on a dark background; a player keeps their colour for as long as the window is open.
        private static readonly Color[] Palette =
        [
            Color.FromRgb(0x4E, 0x9B, 0xFF), // blue
            Color.FromRgb(0xFF, 0x9A, 0x3C), // orange
            Color.FromRgb(0x3D, 0xC9, 0xB0), // teal
            Color.FromRgb(0xFF, 0x5C, 0x8A), // pink
            Color.FromRgb(0xB3, 0x88, 0xFF), // violet
            Color.FromRgb(0xFF, 0xD5, 0x4F), // yellow
            Color.FromRgb(0x7C, 0xDB, 0x5A), // green
            Color.FromRgb(0xFF, 0x6E, 0x4A), // red-orange
            Color.FromRgb(0x4D, 0xD0, 0xE1), // cyan
            Color.FromRgb(0xE5, 0x7C, 0xFF), // magenta
            Color.FromRgb(0xC0, 0xCA, 0x33), // lime
            Color.FromRgb(0xBC, 0xAA, 0xA4), // taupe
        ];

        private readonly CombatSessionManager? _sessionManager;
        private readonly IAppSettingsService _settingsService;
        private readonly DispatcherTimer? _timer;
        private readonly Dictionary<long, RaidLegendItem> _legendById = [];
        private RaidGraphData _data = RaidGraphData.Empty;

        public bool IsSnapshot => _sessionManager is null;

        public ObservableCollection<RaidLegendItem> Legend { get; } = [];

        [ObservableProperty] private string _targetName = string.Empty;
        [ObservableProperty] private string _durationDisplay = "0:00";
        [ObservableProperty] private string _raidDpsDisplay = "0";
        [ObservableProperty] private string _raidDamageDisplay = "0";
        [ObservableProperty] private IReadOnlyList<RaidChartLine> _lines = [];
        [ObservableProperty] private IReadOnlyList<DpsDataPoint> _raidPoints = [];
        [ObservableProperty] private double _totalDurationSec;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowPerSecond), nameof(ShowRaidTotal), nameof(ShowPlayerLines),
                                  nameof(CumulativeButtonColor), nameof(PerSecondButtonColor), nameof(RaidTotalButtonColor))]
        private RaidGraphMode _mode = RaidGraphMode.Cumulative;

        public bool IsLive           => !IsSnapshot;
        public bool ShowPerSecond    => Mode == RaidGraphMode.PerSecond;
        public bool ShowRaidTotal    => Mode == RaidGraphMode.RaidTotal;
        public bool ShowPlayerLines  => Mode != RaidGraphMode.RaidTotal;

        // Mode buttons: the selected one is lit with the accent colour.
        private const string ActiveButton = "#1F6FEB", InactiveButton = "#21262D";
        public string CumulativeButtonColor => Mode == RaidGraphMode.Cumulative ? ActiveButton : InactiveButton;
        public string PerSecondButtonColor  => Mode == RaidGraphMode.PerSecond  ? ActiveButton : InactiveButton;
        public string RaidTotalButtonColor  => Mode == RaidGraphMode.RaidTotal  ? ActiveButton : InactiveButton;

        /// <summary>Live: follows the current fight and refreshes twice a second.</summary>
        public RaidGraphViewModel(CombatSessionManager sessionManager, IAppSettingsService settingsService)
        {
            _sessionManager = sessionManager;
            _settingsService = settingsService;
            _settingsService.SettingsChanged += OnSettingsChanged;

            Refresh();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _timer.Tick += (_, _) => Refresh();
            _timer.Start();
        }

        /// <summary>Snapshot: a saved fight from history.</summary>
        public RaidGraphViewModel(RaidGraphData data, string targetName, IAppSettingsService settingsService)
        {
            _settingsService = settingsService;
            _settingsService.SettingsChanged += OnSettingsChanged;
            TargetName = targetName;
            Apply(data);
        }

        [RelayCommand]
        private void SetMode(RaidGraphMode mode) => Mode = mode;

        [RelayCommand]
        private void ToggleLegendItem(RaidLegendItem? item)
        {
            if (item is null) return;
            item.IsVisible = !item.IsVisible;
            RebuildLines();
        }

        [RelayCommand]
        private void ShowAll()
        {
            foreach (var item in Legend) item.IsVisible = true;
            RebuildLines();
        }

        private void Refresh()
        {
            if (_sessionManager is null) return;
            var target = _sessionManager.GetActiveTargetInfo();
            if (target is not null && !string.IsNullOrEmpty(target.Name))
                TargetName = target.Name;
            Apply(_sessionManager.GetRaidGraphData());
        }

        private void Apply(RaidGraphData data)
        {
            _data = data;
            TotalDurationSec = data.TotalSec;
            RaidPoints = data.RaidTotal;
            DurationDisplay = DamageFormatter.FormatDuration(TimeSpan.FromSeconds(data.TotalSec));

            long raidDamage = data.Series.Sum(s => s.TotalDamage);
            RaidDamageDisplay = DamageFormatter.FormatFull(raidDamage);
            RaidDpsDisplay = DamageFormatter.Format(data.RaidTotal.Count > 0 ? data.RaidTotal[^1].CumulativeDps : 0);

            SyncLegend(data.Series);
            RebuildLines();
        }

        private void SyncLegend(IReadOnlyList<RaidGraphSeries> series)
        {
            foreach (var s in series)
            {
                if (!_legendById.TryGetValue(s.PlayerId, out var item))
                {
                    item = new RaidLegendItem(s.PlayerId, Palette[_legendById.Count % Palette.Length], s.IsUser);
                    _legendById[s.PlayerId] = item;
                }
                item.Name = DisplayName(s.PlayerName);
                item.TotalDamageDisplay = DamageFormatter.Format(s.TotalDamage);
                item.DpsDisplay = DamageFormatter.Format(s.Points.Count > 0 ? s.Points[^1].CumulativeDps : 0);
                item.Points = s.Points;
            }

            // Keep the legend in damage order (series already are), touching the list only when it changed.
            var wanted = series.Select(s => _legendById[s.PlayerId]).ToList();
            for (int i = Legend.Count - 1; i >= 0; i--)
                if (!wanted.Contains(Legend[i])) Legend.RemoveAt(i);
            for (int i = 0; i < wanted.Count; i++)
            {
                int at = Legend.IndexOf(wanted[i]);
                if (at < 0) Legend.Insert(i, wanted[i]);
                else if (at != i) Legend.Move(at, i);
            }
        }

        private void RebuildLines()
        {
            Lines = Legend.Where(l => l.IsVisible)
                .Select(l => new RaidChartLine(l.Name, l.Color, l.IsUser, l.Points))
                .ToList();
        }

        private string DisplayName(string name) =>
            _settingsService.IsNicknameHidden ? NicknameObfuscator.Mask(name) : name;

        private void OnSettingsChanged(object? sender, EventArgs e)
        {
            // Nickname hiding may have flipped.
            foreach (var s in _data.Series)
                if (_legendById.TryGetValue(s.PlayerId, out var item))
                    item.Name = DisplayName(s.PlayerName);
            RebuildLines();
        }

        public void Dispose()
        {
            _timer?.Stop();
            _settingsService.SettingsChanged -= OnSettingsChanged;
        }
    }
}
