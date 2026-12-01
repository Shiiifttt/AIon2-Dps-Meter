using AionDpsMeter.Services.Models;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace AionDpsMeter.UI.Views.Controls
{
    /// <summary>One line on the raid chart.</summary>
    public sealed record RaidChartLine(string Name, Color Color, bool IsUser, IReadOnlyList<DpsDataPoint> Points);

    /// <summary>
    /// Every player's DPS as its own line on a shared timeline. Hovering shows where everyone was at that second.
    /// </summary>
    public sealed class RaidDpsChartControl : FrameworkElement
    {
        public static readonly DependencyProperty LinesProperty =
            DependencyProperty.Register(nameof(Lines), typeof(IReadOnlyList<RaidChartLine>),
                typeof(RaidDpsChartControl), new FrameworkPropertyMetadata(null,
                    FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty TotalDurationSecProperty =
            DependencyProperty.Register(nameof(TotalDurationSec), typeof(double),
                typeof(RaidDpsChartControl), new FrameworkPropertyMetadata(0.0,
                    FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>True: smoothed damage per second. False: cumulative DPS (damage so far / time so far).</summary>
        public static readonly DependencyProperty ShowPerSecondProperty =
            DependencyProperty.Register(nameof(ShowPerSecond), typeof(bool),
                typeof(RaidDpsChartControl), new FrameworkPropertyMetadata(false,
                    FrameworkPropertyMetadataOptions.AffectsRender));

        public IReadOnlyList<RaidChartLine>? Lines { get => (IReadOnlyList<RaidChartLine>?)GetValue(LinesProperty); set => SetValue(LinesProperty, value); }
        public double TotalDurationSec             { get => (double)GetValue(TotalDurationSecProperty);              set => SetValue(TotalDurationSecProperty, value); }
        public bool ShowPerSecond                  { get => (bool)GetValue(ShowPerSecondProperty);                   set => SetValue(ShowPerSecondProperty, value); }

        // ── Layout ────────────────────────────────────────────────────────────
        private const double PadLeft   = 54;
        private const double PadRight  = 12;
        private const double PadTop    = 14;
        private const double XAxisH    = 18;

        // ── Brushes / pens ────────────────────────────────────────────────────
        private static readonly Pen GridPen  = MakePen(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF), 1.0);
        private static readonly Pen AxisPen  = MakePen(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF), 1.0);
        private static readonly Pen CrosshairPen;
        private static readonly SolidColorBrush BgBrush       = Frozen(Color.FromArgb(0x18, 0x00, 0x00, 0x00));
        private static readonly SolidColorBrush LabelBrush    = Frozen(Color.FromArgb(0xCC, 0xCC, 0xCC, 0xCC));
        private static readonly SolidColorBrush TooltipBg     = Frozen(Color.FromArgb(0xE8, 0x0D, 0x11, 0x17));
        private static readonly SolidColorBrush TooltipBorder = Frozen(Color.FromArgb(0xFF, 0x30, 0x36, 0x3D));
        private static readonly Typeface Mono = new("Consolas");
        private static readonly Typeface Ui   = new("Segoe UI");

        static RaidDpsChartControl()
        {
            var dash = new Pen(Frozen(Color.FromArgb(0x88, 0xFF, 0xFF, 0xFF)), 1) { DashStyle = new DashStyle([4, 3], 0) };
            dash.Freeze();
            CrosshairPen = dash;
        }

        private Point _mouse = new(-1, -1);

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _mouse = e.GetPosition(this);
            InvalidateVisual();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            _mouse = new(-1, -1);
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);

            double totalW = ActualWidth, totalH = ActualHeight;
            if (totalW < 30 || totalH < 30) return;

            dc.DrawRectangle(BgBrush, null, new Rect(0, 0, totalW, totalH));

            var lines  = Lines ?? [];
            double dur = TotalDurationSec;
            bool perSec = ShowPerSecond;

            double x0 = PadLeft, y0 = PadTop;
            double chartW = totalW - PadLeft - PadRight;
            double chartBottom = totalH - XAxisH;
            double chartH = chartBottom - PadTop;

            bool hasData = dur > 0 && lines.Any(l => l.Points.Count >= 2);

            double yMax = 1;
            foreach (var l in lines)
                foreach (var p in l.Points)
                    yMax = Math.Max(yMax, Value(p, perSec));
            yMax = NiceCeiling(yMax);

            DrawGrid(dc, x0, y0, chartW, chartH, yMax);

            if (!hasData)
            {
                var ft = MakeText("No combat data", 11);
                dc.DrawText(ft, new Point(totalW / 2 - ft.Width / 2, y0 + chartH / 2 - ft.Height / 2));
            }
            else
            {
                // Draw the user's line last so it sits on top.
                foreach (var line in lines.Where(l => !l.IsUser)) DrawLine(dc, line, perSec, dur, x0, y0, chartW, chartH, yMax);
                foreach (var line in lines.Where(l => l.IsUser))  DrawLine(dc, line, perSec, dur, x0, y0, chartW, chartH, yMax);

                if (_mouse.X >= x0 && _mouse.X <= x0 + chartW && _mouse.Y >= y0 && _mouse.Y <= chartBottom)
                    DrawHover(dc, lines, perSec, dur, x0, y0, chartW, chartH, yMax, chartBottom, totalW);
            }

            dc.DrawLine(AxisPen, new Point(x0, y0), new Point(x0, chartBottom));
            dc.DrawLine(AxisPen, new Point(x0, chartBottom), new Point(x0 + chartW, chartBottom));
            DrawXLabels(dc, dur, x0, chartBottom, chartW);
        }

        private static void DrawLine(DrawingContext dc, RaidChartLine line, bool perSec,
            double dur, double x0, double y0, double w, double h, double yMax)
        {
            if (line.Points.Count < 2) return;

            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(Pt(line.Points[0], perSec, dur, x0, y0, w, h, yMax), false, false);
                for (int i = 1; i < line.Points.Count; i++)
                    ctx.LineTo(Pt(line.Points[i], perSec, dur, x0, y0, w, h, yMax), true, true);
            }
            geo.Freeze();

            var pen = new Pen(new SolidColorBrush(line.Color), line.IsUser ? 2.6 : 1.6) { LineJoin = PenLineJoin.Round };
            pen.Freeze();
            dc.DrawGeometry(null, pen, geo);
        }

        private void DrawHover(DrawingContext dc, IReadOnlyList<RaidChartLine> lines, bool perSec,
            double dur, double x0, double y0, double w, double h, double yMax, double chartBottom, double totalW)
        {
            int sec = (int)Math.Round((_mouse.X - x0) / w * dur);
            double px = x0 + Math.Min(sec, dur) / dur * w;
            dc.DrawLine(CrosshairPen, new Point(px, y0), new Point(px, chartBottom));

            // Each line's value at this second, highest first.
            var rows = new List<(RaidChartLine Line, double Value)>();
            foreach (var line in lines)
            {
                if (line.Points.Count == 0) continue;
                var p = line.Points[Math.Clamp(sec, 0, line.Points.Count - 1)];
                rows.Add((line, Value(p, perSec)));
                DrawDot(dc, Pt(p, perSec, dur, x0, y0, w, h, yMax), line.Color);
            }
            rows.Sort((a, b) => b.Value.CompareTo(a.Value));

            var ftTime = MakeText($"{FormatTime(sec)}  ·  {(perSec ? "per second" : "cumulative DPS")}", 8.5);
            var texts = rows.Select(r => (r.Line,
                Name: MakeTextColored(r.Line.Name, 9.5, r.Line.Color, r.Line.IsUser),
                Val:  MakeTextColored(FormatDmg((long)r.Value), 9.5, Color.FromRgb(0xE6, 0xED, 0xF3), r.Line.IsUser))).ToList();

            double rowH  = texts.Count > 0 ? texts.Max(t => t.Name.Height) + 1 : 0;
            double nameW = texts.Count > 0 ? texts.Max(t => t.Name.Width) : 0;
            double valW  = texts.Count > 0 ? texts.Max(t => t.Val.Width) : 0;

            double boxW = Math.Max(ftTime.Width, 18 + nameW + 14 + valW) + 14;
            double boxH = ftTime.Height + 6 + texts.Count * rowH + 10;

            double bx = px + 10;
            if (bx + boxW > totalW - PadRight) bx = px - boxW - 10;
            bx = Math.Max(2, bx);
            double by = Math.Max(2, Math.Min(_mouse.Y - boxH / 2, ActualHeight - boxH - 2));

            dc.DrawRoundedRectangle(TooltipBg, new Pen(TooltipBorder, 1), new Rect(bx, by, boxW, boxH), 4, 4);
            dc.DrawText(ftTime, new Point(bx + 7, by + 5));

            double ry = by + 5 + ftTime.Height + 4;
            foreach (var (line, name, val) in texts)
            {
                dc.DrawRectangle(new SolidColorBrush(line.Color), null, new Rect(bx + 7, ry + (rowH - 8) / 2, 8, 8));
                dc.DrawText(name, new Point(bx + 21, ry));
                dc.DrawText(val,  new Point(bx + boxW - 7 - val.Width, ry));
                ry += rowH;
            }
        }

        private static void DrawGrid(DrawingContext dc, double x0, double y0, double w, double h, double yMax)
        {
            for (int i = 0; i <= 5; i++)
            {
                double fy = i / 5.0;
                double y  = y0 + h - fy * h;
                dc.DrawLine(GridPen, new Point(x0, y), new Point(x0 + w, y));
                var ft = MakeText(FormatDmg((long)(fy * yMax)), 8.5);
                dc.DrawText(ft, new Point(x0 - ft.Width - 3, y - ft.Height / 2));
            }
        }

        private static void DrawXLabels(DrawingContext dc, double dur, double x0, double chartBottom, double w)
        {
            if (dur <= 0) return;
            int step = dur > 600 ? 120 : dur > 240 ? 60 : dur > 120 ? 30 : dur > 60 ? 10 : 5;
            for (int s = 0; s <= (int)dur; s += step)
            {
                double x = x0 + s / dur * w;
                var ft = MakeText(FormatTime(s), 8);
                dc.DrawText(ft, new Point(x - ft.Width / 2, chartBottom + 3));
            }
        }

        private static void DrawDot(DrawingContext dc, Point pt, Color c) =>
            dc.DrawEllipse(new SolidColorBrush(c), new Pen(Brushes.White, 1), pt, 3.5, 3.5);

        // ── Helpers ───────────────────────────────────────────────────────────
        private static double Value(DpsDataPoint p, bool perSec) => perSec ? p.PerSecondDamage : p.CumulativeDps;

        private static Point Pt(DpsDataPoint p, bool perSec, double dur, double x0, double y0, double w, double h, double yMax)
        {
            double xf = p.SecondOffset / dur;
            double yf = yMax > 0 ? Value(p, perSec) / yMax : 0;
            return new Point(x0 + Math.Min(xf, 1) * w, y0 + h - yf * h);
        }

        /// <summary>Rounds the top of the axis up so grid labels land on round-ish numbers.</summary>
        private static double NiceCeiling(double v)
        {
            if (v <= 0) return 1;
            double mag = Math.Pow(10, Math.Floor(Math.Log10(v)));
            foreach (var step in new[] { 1.0, 1.5, 2.0, 2.5, 3.0, 4.0, 5.0, 6.0, 8.0, 10.0 })
                if (step * mag >= v) return step * mag;
            return 10 * mag;
        }

        private static Pen MakePen(Color c, double thickness)
        {
            var p = new Pen(new SolidColorBrush(c), thickness);
            p.Freeze();
            return p;
        }

        private static SolidColorBrush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private static FormattedText MakeText(string text, double size) =>
            new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Mono, size, LabelBrush, 96);

        private static FormattedText MakeTextColored(string text, double size, Color c, bool bold)
        {
            var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ui, size, new SolidColorBrush(c), 96);
            if (bold) ft.SetFontWeight(FontWeights.Bold);
            return ft;
        }

        private static string FormatDmg(long v)
        {
            if (v >= 1_000_000) return $"{v / 1_000_000.0:F1}M";
            if (v >= 1_000)     return $"{v / 1_000.0:F1}K";
            return v.ToString();
        }

        private static string FormatTime(int sec) => $"{sec / 60}:{sec % 60:D2}";
    }
}
