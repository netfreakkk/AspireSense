using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace AspireSense
{
    // ==========================================
    // SYMMETRIC 270-DEGREE AUTOMOTIVE TACHOMETER GAUGE
    // ==========================================
    public class SpeedometerGauge : Grid
    {
        private Path bgArc;
        private Path redlineArc;
        private Path valArc;
        private Ellipse outerHalo;
        private Ellipse innerGlow;
        private DropShadowEffect valArcShadow;
        private DropShadowEffect needleShadow;
        private LinearGradientBrush needleBrush;
        private Ellipse turboPulseRing;
        private ScaleTransform turboPulseScale;
        private Polygon needlePoly;
        private RotateTransform needleRotate;
        private TextBlock txtHeader;
        private TextBlock txtTemp;
        private TextBlock txtRpm;
        private TextBlock txtLoadPill;

        private readonly double dialSize = 360.0;
        private readonly double radius = 148.0;
        private readonly double cx = 180.0;
        private readonly double cy = 180.0;
        private readonly double startAngle = 225.0; // Bottom-left (7:30)
        private readonly double sweepAngle = 270.0; // Sweeps clockwise through 12:00 to bottom-right (4:30)
        private LinearGradientBrush ringGrad;
        private LinearGradientBrush turboRingGrad;
        private bool isGpuDevice = false;
        private bool isTurboThemeActive = false;
        private double currentNeedleAngle = 225.0;

        public SpeedometerGauge(string hardwareName, string modelSub, double size, bool isGpu = false)
        {
            this.isGpuDevice = isGpu;
            this.HorizontalAlignment = HorizontalAlignment.Center;
            this.VerticalAlignment = VerticalAlignment.Center;

            // Responsive Viewbox scales the crisp 360x360 instrument dial smoothly to fill the cockpit wing
            Viewbox vb = new Viewbox
            {
                Stretch = Stretch.Uniform,
                MaxWidth = 440,
                MaxHeight = 440,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            Grid ringHost = new Grid
            {
                Width = dialSize,
                Height = dialSize,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            Canvas arcCanvas = new Canvas { Width = dialSize, Height = dialSize };

            // Outer Subtle Instrument Halo Ring
            outerHalo = new Ellipse
            {
                Width = (radius + 14.0) * 2.0,
                Height = (radius + 14.0) * 2.0,
                Stroke = new SolidColorBrush(Color.FromArgb(48, isGpu ? (byte)16 : (byte)6, isGpu ? (byte)185 : (byte)182, isGpu ? (byte)129 : (byte)212)),
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 4, 6 }
            };
            Canvas.SetLeft(outerHalo, cx - (radius + 14.0));
            Canvas.SetTop(outerHalo, cy - (radius + 14.0));
            arcCanvas.Children.Add(outerHalo);

            // Ambient radial glow inside the dial
            innerGlow = new Ellipse
            {
                Width = radius * 2.05,
                Height = radius * 2.05,
                Fill = new RadialGradientBrush
                {
                    Center = new Point(0.5, 0.5),
                    RadiusX = 0.5,
                    RadiusY = 0.5,
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(isGpu ? Color.FromArgb(34, 16, 185, 129) : Color.FromArgb(34, 6, 182, 212), 0.0),
                        new GradientStop(Color.FromArgb(14, 15, 23, 42), 0.68),
                        new GradientStop(Colors.Transparent, 1.0)
                    }
                }
            };
            Canvas.SetLeft(innerGlow, cx - (innerGlow.Width / 2.0));
            Canvas.SetTop(innerGlow, cy - (innerGlow.Height / 2.0));
            arcCanvas.Children.Add(innerGlow);

            // Outer 270° Track Arc
            bgArc = new Path
            {
                Stroke = new SolidColorBrush(Color.FromArgb(200, 20, 31, 52)),
                StrokeThickness = 8,
                Data = CreateArcGeometry(cx, cy, radius, startAngle, startAngle + sweepAngle)
            };
            arcCanvas.Children.Add(bgArc);

            // Fine Inner Hairline Ring
            Path innerRing = new Path
            {
                Stroke = new SolidColorBrush(Color.FromArgb(100, 51, 65, 85)),
                StrokeThickness = 1,
                Data = CreateArcGeometry(cx, cy, radius - 24, startAngle, startAngle + sweepAngle)
            };
            arcCanvas.Children.Add(innerRing);

            // Crimson Redline Zone Arc (Final 22% of 270° sweep)
            double redStart = startAngle + (sweepAngle * 0.78);
            double redEnd = startAngle + sweepAngle;
            redlineArc = new Path
            {
                Stroke = new SolidColorBrush(Color.FromArgb(225, 239, 68, 68)),
                StrokeThickness = 8,
                Data = CreateArcGeometry(cx, cy, radius, redStart, redEnd),
                Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(239, 68, 68),
                    BlurRadius = 12,
                    ShadowDepth = 0,
                    Opacity = 0.6
                }
            };
            arcCanvas.Children.Add(redlineArc);

            // Active Illuminated Progress Arc
            ringGrad = new LinearGradientBrush
            {
                StartPoint = new Point(0, 1),
                EndPoint = new Point(1, 0)
            };
            if (isGpu)
            {
                ringGrad.GradientStops.Add(new GradientStop(Color.FromRgb(16, 185, 129), 0.0));
                ringGrad.GradientStops.Add(new GradientStop(Color.FromRgb(6, 182, 212), 0.75));
                ringGrad.GradientStops.Add(new GradientStop(Color.FromRgb(56, 189, 248), 1.0));
            }
            else
            {
                ringGrad.GradientStops.Add(new GradientStop(Color.FromRgb(6, 182, 212), 0.0));
                ringGrad.GradientStops.Add(new GradientStop(Color.FromRgb(59, 130, 246), 0.7));
                ringGrad.GradientStops.Add(new GradientStop(Color.FromRgb(139, 92, 246), 1.0));
            }

            turboRingGrad = new LinearGradientBrush
            {
                StartPoint = new Point(0, 1),
                EndPoint = new Point(1, 0),
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(239, 68, 68), 0.0),
                    new GradientStop(Color.FromRgb(249, 115, 22), 0.65),
                    new GradientStop(Color.FromRgb(255, 42, 85), 1.0)
                }
            };

            valArcShadow = new DropShadowEffect
            {
                Color = isGpu ? Color.FromRgb(16, 185, 129) : Color.FromRgb(6, 182, 212),
                BlurRadius = 16,
                ShadowDepth = 0,
                Opacity = 0.7
            };
            valArc = new Path
            {
                Stroke = ringGrad,
                StrokeThickness = 8,
                Effect = valArcShadow
            };
            arcCanvas.Children.Add(valArc);

            // 40 Illuminated Radial Tick Marks + Scale Numbers (0, 20, 40, 60, 80, MAX)
            int totalTicks = 40;
            string[] scaleLabels = new string[] { "0", "25", "50", "75", "MAX" };
            for (int i = 0; i <= totalTicks; i++)
            {
                double frac = i / (double)totalTicks;
                double angDeg = startAngle + (sweepAngle * frac);
                double rad = (angDeg - 90.0) * Math.PI / 180.0;

                bool isMajor = (i % 5 == 0);
                bool isRedZone = (frac >= 0.78);

                double outerR = radius - 6.0;
                double innerR = isMajor ? (radius - 22.0) : (radius - 14.0);

                Line tick = new Line
                {
                    X1 = cx + outerR * Math.Cos(rad),
                    Y1 = cy + outerR * Math.Sin(rad),
                    X2 = cx + innerR * Math.Cos(rad),
                    Y2 = cy + innerR * Math.Sin(rad),
                    StrokeThickness = isMajor ? 2.0 : 1.0,
                    Stroke = isRedZone
                        ? new SolidColorBrush(Color.FromArgb(isMajor ? (byte)245 : (byte)175, 239, 68, 68))
                        : (isMajor
                            ? new SolidColorBrush(isGpu ? Color.FromArgb(240, 110, 231, 183) : Color.FromArgb(240, 125, 211, 252))
                            : new SolidColorBrush(Color.FromArgb(140, 148, 163, 184)))
                };
                arcCanvas.Children.Add(tick);

                if (i % 10 == 0)
                {
                    int labelIdx = i / 10;
                    if (labelIdx < scaleLabels.Length)
                    {
                        double labelR = radius - 34.0;
                        double lx = cx + labelR * Math.Cos(rad);
                        double ly = cy + labelR * Math.Sin(rad);
                        TextBlock scaleTxt = new TextBlock
                        {
                            Text = scaleLabels[labelIdx],
                            FontSize = 9.0,
                            FontWeight = FontWeights.Bold,
                            Foreground = isRedZone ? DesignTokens.BrushAccentRed : DesignTokens.BrushTextMuted,
                            Width = 26,
                            TextAlignment = TextAlignment.Center
                        };
                        Canvas.SetLeft(scaleTxt, lx - 13);
                        Canvas.SetTop(scaleTxt, ly - 6);
                        arcCanvas.Children.Add(scaleTxt);
                    }
                }
            }

            // Sleek Glowing Tapered Pointer Needle
            needleRotate = new RotateTransform(startAngle, cx, cy);
            Color needleColor = isGpu ? Color.FromRgb(52, 211, 153) : Color.FromRgb(56, 189, 248);
            needleBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0.5, 1),
                EndPoint = new Point(0.5, 0),
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(70, needleColor.R, needleColor.G, needleColor.B), 0.0),
                    new GradientStop(Color.FromRgb(235, 250, 255), 1.0)
                }
            };
            needleShadow = new DropShadowEffect
            {
                Color = needleColor,
                BlurRadius = 14,
                ShadowDepth = 0,
                Opacity = 0.95
            };
            needlePoly = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(cx - 3.4, cy - (radius - 60.0)),
                    new Point(cx + 3.4, cy - (radius - 60.0)),
                    new Point(cx + 0.8, cy - (radius - 7.0)),
                    new Point(cx - 0.8, cy - (radius - 7.0))
                },
                Fill = needleBrush,
                RenderTransform = needleRotate,
                Effect = needleShadow
            };
            arcCanvas.Children.Add(needlePoly);

            // Expanding Crimson Shockwave Ring for Max Turbo Engage Animation
            turboPulseScale = new ScaleTransform(0.85, 0.85);
            turboPulseRing = new Ellipse
            {
                Width = radius * 2.0,
                Height = radius * 2.0,
                Stroke = new SolidColorBrush(Color.FromRgb(255, 42, 85)),
                StrokeThickness = 4.0,
                Opacity = 0.0,
                IsHitTestVisible = false,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = turboPulseScale,
                Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(255, 42, 85),
                    BlurRadius = 22,
                    ShadowDepth = 0,
                    Opacity = 0.95
                }
            };
            Canvas.SetLeft(turboPulseRing, cx - radius);
            Canvas.SetTop(turboPulseRing, cy - radius);
            arcCanvas.Children.Add(turboPulseRing);

            ringHost.Children.Add(arcCanvas);

            // Centered Open Telemetry Stack
            StackPanel ringCenterSp = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 6, 0, 0)
            };

            string shortLabel = FormatCompactLabel(hardwareName, isGpu);
            txtHeader = new TextBlock
            {
                Text = shortLabel,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = isGpu ? DesignTokens.BrushAccentGreen : DesignTokens.BrushAccentCyan,
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 185
            };
            ringCenterSp.Children.Add(txtHeader);

            txtTemp = new TextBlock
            {
                Text = "--°C",
                FontSize = 48,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushTextPrimary,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            };
            ringCenterSp.Children.Add(txtTemp);

            txtRpm = new TextBlock
            {
                Text = "-- RPM",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = isGpu ? DesignTokens.BrushAccentGreen : DesignTokens.BrushAccentCyan,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            };
            ringCenterSp.Children.Add(txtRpm);

            ringHost.Children.Add(ringCenterSp);

            // Floating Load & Watts Pill in the bottom 90° dial opening
            Border loadPill = new Border
            {
                CornerRadius = new CornerRadius(13),
                Background = new SolidColorBrush(Color.FromArgb(205, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(145, 51, 65, 85)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 5, 14, 5),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 14),
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 12,
                    ShadowDepth = 1,
                    Opacity = 0.55
                }
            };
            txtLoadPill = new TextBlock
            {
                Text = "0% Load • 0W",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushTextPrimary
            };
            loadPill.Child = txtLoadPill;
            ringHost.Children.Add(loadPill);

            vb.Child = ringHost;
            this.Children.Add(vb);

            Update(0, 40, 0, 0, 0);
        }

        private static string FormatCompactLabel(string hardwareName, bool isGpu)
        {
            if (string.IsNullOrEmpty(hardwareName)) return isGpu ? "GPU • DEDICATED" : "CPU • PROCESSOR";
            string upper = hardwareName.ToUpperInvariant();
            if (isGpu)
            {
                string clean = upper.Replace("NVIDIA GEFORCE ", "").Replace(" LAPTOP GPU", "").Trim();
                return "GPU • " + clean;
            }
            if (upper.Contains("INTEL")) return "CPU • INTEL CORE";
            if (upper.Contains("AMD") || upper.Contains("RYZEN")) return "CPU • AMD RYZEN";
            return "CPU • " + upper;
        }

        public void TriggerTurboAnimation()
        {
            try
            {
                if (turboPulseRing != null && turboPulseScale != null)
                {
                    DoubleAnimation opAnim = new DoubleAnimation
                    {
                        From = 0.95,
                        To = 0.0,
                        Duration = TimeSpan.FromMilliseconds(600),
                        EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                    };
                    DoubleAnimation scAnim = new DoubleAnimation
                    {
                        From = 0.85,
                        To = 1.18,
                        Duration = TimeSpan.FromMilliseconds(560),
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    };
                    turboPulseRing.BeginAnimation(UIElement.OpacityProperty, opAnim);
                    turboPulseScale.BeginAnimation(ScaleTransform.ScaleXProperty, scAnim);
                    turboPulseScale.BeginAnimation(ScaleTransform.ScaleYProperty, scAnim);
                }

                double redlineAngle = startAngle + sweepAngle;
                DoubleAnimation sweepAnim = new DoubleAnimation
                {
                    From = currentNeedleAngle,
                    To = redlineAngle,
                    Duration = TimeSpan.FromMilliseconds(360),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                needleRotate.BeginAnimation(RotateTransform.AngleProperty, sweepAnim);
                currentNeedleAngle = redlineAngle;
                valArc.Stroke = DesignTokens.BrushAccentRed;
            }
            catch { }
        }

        public void SetTurboTheme(bool enabled)
        {
            isTurboThemeActive = enabled;
            if (enabled)
            {
                if (outerHalo != null) outerHalo.Stroke = new SolidColorBrush(Color.FromArgb(105, 239, 68, 68));
                if (innerGlow != null)
                {
                    innerGlow.Fill = new RadialGradientBrush
                    {
                        Center = new Point(0.5, 0.5),
                        RadiusX = 0.5,
                        RadiusY = 0.5,
                        GradientStops = new GradientStopCollection
                        {
                            new GradientStop(Color.FromArgb(46, 239, 68, 68), 0.0),
                            new GradientStop(Color.FromArgb(18, 45, 10, 15), 0.68),
                            new GradientStop(Colors.Transparent, 1.0)
                        }
                    };
                }
                if (valArc != null && turboRingGrad != null) valArc.Stroke = turboRingGrad;
                if (valArcShadow != null) valArcShadow.Color = Color.FromRgb(239, 68, 68);
                if (needleBrush != null && needleBrush.GradientStops.Count >= 2)
                {
                    needleBrush.GradientStops[0].Color = Color.FromArgb(115, 255, 42, 85);
                    needleBrush.GradientStops[1].Color = Color.FromRgb(255, 228, 230);
                }
                if (needleShadow != null) needleShadow.Color = Color.FromRgb(239, 68, 68);
                if (txtHeader != null) txtHeader.Foreground = DesignTokens.BrushAccentRed;
                if (txtRpm != null) txtRpm.Foreground = new SolidColorBrush(Color.FromRgb(252, 165, 165));
            }
            else
            {
                Color accentColor = isGpuDevice ? Color.FromRgb(16, 185, 129) : Color.FromRgb(6, 182, 212);
                Color needleColor = isGpuDevice ? Color.FromRgb(52, 211, 153) : Color.FromRgb(56, 189, 248);

                if (outerHalo != null) outerHalo.Stroke = new SolidColorBrush(Color.FromArgb(48, accentColor.R, accentColor.G, accentColor.B));
                if (innerGlow != null)
                {
                    innerGlow.Fill = new RadialGradientBrush
                    {
                        Center = new Point(0.5, 0.5),
                        RadiusX = 0.5,
                        RadiusY = 0.5,
                        GradientStops = new GradientStopCollection
                        {
                            new GradientStop(Color.FromArgb(34, accentColor.R, accentColor.G, accentColor.B), 0.0),
                            new GradientStop(Color.FromArgb(14, 15, 23, 42), 0.68),
                            new GradientStop(Colors.Transparent, 1.0)
                        }
                    };
                }
                if (valArc != null && ringGrad != null) valArc.Stroke = ringGrad;
                if (valArcShadow != null) valArcShadow.Color = accentColor;
                if (needleBrush != null && needleBrush.GradientStops.Count >= 2)
                {
                    needleBrush.GradientStops[0].Color = Color.FromArgb(70, needleColor.R, needleColor.G, needleColor.B);
                    needleBrush.GradientStops[1].Color = Color.FromRgb(235, 250, 255);
                }
                if (needleShadow != null) needleShadow.Color = needleColor;
                if (txtHeader != null) txtHeader.Foreground = isGpuDevice ? DesignTokens.BrushAccentGreen : DesignTokens.BrushAccentCyan;
                if (txtRpm != null) txtRpm.Foreground = isGpuDevice ? DesignTokens.BrushAccentGreen : DesignTokens.BrushAccentCyan;
            }
        }

        public void Update(float usage, int temp, int rpm, int duty)
        {
            Update(usage, temp, rpm, duty, 0);
        }

        public void Update(float usage, int temp, int rpm, int duty, float watts)
        {
            txtTemp.Text = string.Format("{0}°C", temp);
            txtRpm.Text = (rpm > 0) ? string.Format("{0:N0} RPM  •  {1}%", rpm, duty) : "Passive Idle";
            string wStr = (watts > 0) ? string.Format("{0:F0}W", watts) : "0W";
            txtLoadPill.Text = string.Format("{0:F0}% Load • {1}", usage, wStr);

            if (isTurboThemeActive)
            {
                txtTemp.Foreground = (temp >= 85) ? DesignTokens.BrushAccentRed : DesignTokens.BrushTextPrimary;
                if (turboRingGrad != null) valArc.Stroke = turboRingGrad;
            }
            else if (temp >= 85)
            {
                txtTemp.Foreground = DesignTokens.BrushAccentRed;
                valArc.Stroke = DesignTokens.BrushAccentRed;
            }
            else if (temp >= 72)
            {
                txtTemp.Foreground = DesignTokens.BrushAccentAmber;
                valArc.Stroke = DesignTokens.BrushAccentAmber;
            }
            else
            {
                txtTemp.Foreground = DesignTokens.BrushTextPrimary;
                valArc.Stroke = ringGrad;
            }

            double arcRatio = Math.Max(0.02, Math.Min(1.0, temp / 100.0));
            double arcEndAngle = startAngle + (sweepAngle * arcRatio);
            valArc.Data = CreateArcGeometry(cx, cy, radius, startAngle, arcEndAngle);

            double needleRatio = (rpm > 0)
                ? Math.Min(1.0, rpm / 5500.0)
                : Math.Max(0.02, Math.Min(1.0, duty / 100.0));
            double targetNeedleAngle = startAngle + (sweepAngle * needleRatio);

            if (Math.Abs(targetNeedleAngle - currentNeedleAngle) > 0.4)
            {
                DoubleAnimation anim = new DoubleAnimation
                {
                    From = currentNeedleAngle,
                    To = targetNeedleAngle,
                    Duration = TimeSpan.FromMilliseconds(420),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                needleRotate.BeginAnimation(RotateTransform.AngleProperty, anim);
                currentNeedleAngle = targetNeedleAngle;
            }
        }

        private static PathGeometry CreateArcGeometry(double cx, double cy, double r, double sAngle, double eAngle)
        {
            double sRad = (sAngle - 90) * Math.PI / 180.0;
            double eRad = (eAngle - 90) * Math.PI / 180.0;

            Point startP = new Point(cx + r * Math.Cos(sRad), cy + r * Math.Sin(sRad));
            Point endP = new Point(cx + r * Math.Cos(eRad), cy + r * Math.Sin(eRad));

            bool isLarge = Math.Abs(eAngle - sAngle) > 180.0;

            PathFigure figure = new PathFigure { StartPoint = startP, IsClosed = false, IsFilled = false };
            figure.Segments.Add(new ArcSegment(endP, new Size(r, r), 0, isLarge, SweepDirection.Clockwise, true));

            PathGeometry geo = new PathGeometry();
            geo.Figures.Add(figure);
            return geo;
        }
    }
}
