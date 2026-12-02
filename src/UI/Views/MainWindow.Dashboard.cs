using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Interop;
using Path = System.Windows.Shapes.Path;

namespace AspireSense
{
    public partial class MainWindow
    {
        // ==========================================
        // PAGE 1: FLOATING SYMMETRIC COCKPIT DASHBOARD
        // ==========================================
        private Grid CreateDashboardView()
        {
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(62) });

            Grid g = new Grid { Margin = new Thickness(28, 6, 28, 4) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.12, GridUnitType.Star), MinWidth = 380 });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            string cpuGaugeTitle = "Intel Core™ Processor";
            if (!string.IsNullOrEmpty(HardwareBridge.ChassisCpuName))
            {
                if (HardwareBridge.ChassisCpuName.IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0)
                    cpuGaugeTitle = "AMD Ryzen™ Processor";
                else if (HardwareBridge.ChassisCpuName.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0)
                    cpuGaugeTitle = "Intel Core™ Processor";
                else
                    cpuGaugeTitle = HardwareBridge.ChassisCpuName;
            }

            string gpuGaugeTitle = !string.IsNullOrEmpty(HardwareBridge.ChassisGpuName)
                ? HardwareBridge.ChassisGpuName
                : "NVIDIA GeForce GPU";

            // Subtle ambient radial wing backdrops behind left & right tachometers
            dashLeftHalo = new Ellipse
            {
                IsHitTestVisible = false,
                Width = 420,
                Height = 420,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Fill = new RadialGradientBrush
                {
                    Center = new Point(0.5, 0.5),
                    RadiusX = 0.5,
                    RadiusY = 0.5,
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(24, 6, 182, 212), 0.0),
                        new GradientStop(Colors.Transparent, 1.0)
                    }
                }
            };
            Grid.SetColumn(dashLeftHalo, 0);
            g.Children.Add(dashLeftHalo);

            dashRightHalo = new Ellipse
            {
                IsHitTestVisible = false,
                Width = 420,
                Height = 420,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Fill = new RadialGradientBrush
                {
                    Center = new Point(0.5, 0.5),
                    RadiusX = 0.5,
                    RadiusY = 0.5,
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(24, 16, 185, 129), 0.0),
                        new GradientStop(Colors.Transparent, 1.0)
                    }
                }
            };
            Grid.SetColumn(dashRightHalo, 2);
            g.Children.Add(dashRightHalo);

            // Left Open 270° CPU Tachometer
            cpuSpeedo = new SpeedometerGauge(cpuGaugeTitle, "CPU package & workload sensor", 360, false);
            Grid.SetColumn(cpuSpeedo, 0);
            g.Children.Add(cpuSpeedo);

            // Center Borderless Floating Controls
            StackPanel centerFloating = CreateFloatingCenterControls();
            Grid.SetColumn(centerFloating, 1);
            g.Children.Add(centerFloating);

            // Right Open 270° GPU Tachometer
            gpuSpeedo = new SpeedometerGauge(gpuGaugeTitle, "Hardware sensor via NVML", 360, true);
            Grid.SetColumn(gpuSpeedo, 2);
            g.Children.Add(gpuSpeedo);

            Grid.SetRow(g, 0);
            root.Children.Add(g);

            Grid toolsBar = CreateGamingToolsHub();
            Grid.SetRow(toolsBar, 1);
            root.Children.Add(toolsBar);

            return root;
        }

        private StackPanel CreateFloatingCenterControls()
        {
            StackPanel sp = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(10, 0, 10, 0),
                MaxWidth = 420
            };

            // 1. Live Package & Control Center Header
            lblDashControlHdr = new TextBlock
            {
                Text = "CONTROL CENTER",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushTextMuted,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 4)
            };
            sp.Children.Add(lblDashControlHdr);

            lblDashPackagePower = new TextBlock
            {
                Text = "Total Silicon Power: --W  •  Dual Blowers Synced",
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushAccentCyan,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 12)
            };
            sp.Children.Add(lblDashPackagePower);

            // 2. Floating EC Guard Capsule
            btnDashboardEcGuard = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(44, 16, 185, 129)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(175, 16, 185, 129)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(19),
                Padding = new Thickness(16, 8, 12, 8),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 20),
                Cursor = Cursors.Hand,
                Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(16, 185, 129),
                    BlurRadius = 16,
                    ShadowDepth = 0,
                    Opacity = 0.28
                }
            };

            StackPanel ecRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            lblDashboardEcGuardIndicator = new TextBlock
            {
                Text = "🛡️ EC Guard: ACTIVE",
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushAccentGreen,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            ecRow.Children.Add(lblDashboardEcGuardIndicator);

            lblDashboardEcGuardStatus = new TextBlock
            {
                Text = "Silent Clamp",
                FontSize = 10.5,
                Foreground = DesignTokens.BrushTextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            ecRow.Children.Add(lblDashboardEcGuardStatus);

            dashBtnArbiter = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(190, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(150, 6, 182, 212)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(9, 3, 9, 3),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            lblDashBtnArbiter = new TextBlock
            {
                Text = "Arbiter ❯",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushAccentCyan
            };
            dashBtnArbiter.Child = lblDashBtnArbiter;
            dashBtnArbiter.MouseDown += (s, e) => { SwitchTab(4); e.Handled = true; };
            ecRow.Children.Add(dashBtnArbiter);

            btnDashboardEcGuard.Child = ecRow;
            btnDashboardEcGuard.MouseDown += (s, e) =>
            {
                EcAntiHallucinationEngine.Toggle();
                UpdateDashboardEcGuardUi();
            };
            sp.Children.Add(btnDashboardEcGuard);

            // 3. Three Independent Floating Mode Tiles (QUIET | AUTO | MAX)
            Grid modeGrid = new Grid { Margin = new Thickness(0, 0, 0, 20), HorizontalAlignment = HorizontalAlignment.Center };
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116) });

            btnQuiet = CreateFloatingModeTile("🌙 QUIET", "Silent", DesignTokens.AccentCyan, false, () => ApplyMode(3, "Quiet: Whisper-quiet acoustic profile"));
            btnAuto = CreateFloatingModeTile("⚡ AUTO", "Adaptive", DesignTokens.AccentBlue, true, () => ApplyMode(0, "Auto: Adaptive closed-loop cooling"));
            btnMax = CreateFloatingModeTile("🔥 MAX", "Turbo", DesignTokens.AccentRed, false, () => ApplyMode(1, "Max: 100% emergency turbo cooling"));

            Grid.SetColumn(btnQuiet, 0);
            Grid.SetColumn(btnAuto, 2);
            Grid.SetColumn(btnMax, 4);

            modeGrid.Children.Add(btnQuiet);
            modeGrid.Children.Add(btnAuto);
            modeGrid.Children.Add(btnMax);
            sp.Children.Add(modeGrid);

            // 4. Floating Manual Fan Override Capsule (with precision tick ruler)
            dashOverrideCapsule = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(205, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(140, 51, 65, 85)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(18, 13, 16, 13),
                Margin = new Thickness(0, 0, 0, 18),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 18,
                    ShadowDepth = 3,
                    Opacity = 0.45
                }
            };
            Border overrideCapsule = dashOverrideCapsule;

            Grid overGrid = new Grid();
            overGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            overGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid sliderHeader = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            sliderHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sliderHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock txtOverTitle = new TextBlock
            {
                Text = "Manual Fan Override",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushTextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(txtOverTitle, 0);
            sliderHeader.Children.Add(txtOverTitle);

            dashCustomValPill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(55, 6, 182, 212)),
                BorderBrush = DesignTokens.BrushAccentCyan,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 2, 10, 2),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Border customValPill = dashCustomValPill;
            lblCustomVal = new TextBlock
            {
                Text = "75% Duty",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushAccentCyan
            };
            customValPill.Child = lblCustomVal;
            Grid.SetColumn(customValPill, 1);
            sliderHeader.Children.Add(customValPill);
            Grid.SetRow(sliderHeader, 0);
            overGrid.Children.Add(sliderHeader);

            Grid sliderActionRow = new Grid();
            sliderActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sliderActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            sliderActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel sliderWithRuler = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sliderCustom = new Slider
            {
                Minimum = 30,
                Maximum = 100,
                Value = 75,
                TickFrequency = 5,
                IsSnapToTickEnabled = true,
                VerticalAlignment = VerticalAlignment.Center,
                Style = CreateCustomSliderStyle()
            };
            sliderCustom.ValueChanged += (s, e) => { lblCustomVal.Text = string.Format("{0:F0}% Duty", sliderCustom.Value); };
            sliderWithRuler.Children.Add(sliderCustom);

            // Precision Tick Ruler below the slider track
            UniformGrid ruler = new UniformGrid { Columns = 15, Margin = new Thickness(4, 2, 4, 0) };
            for (int rIdx = 0; rIdx < 15; rIdx++)
            {
                ruler.Children.Add(new Border
                {
                    Width = 1,
                    Height = (rIdx % 3 == 0) ? 5 : 3,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top,
                    Background = new SolidColorBrush(Color.FromArgb((rIdx % 3 == 0) ? (byte)150 : (byte)75, 148, 163, 184))
                });
            }
            sliderWithRuler.Children.Add(ruler);

            Grid.SetColumn(sliderWithRuler, 0);
            sliderActionRow.Children.Add(sliderWithRuler);

            Border btnApplyCustom = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(160, 100, 116, 139)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(18, 7, 18, 7),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            TextBlock txtApply = new TextBlock
            {
                Text = "Apply",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushTextPrimary
            };
            btnApplyCustom.Child = txtApply;
            btnApplyCustom.MouseEnter += (s, e) =>
            {
                btnApplyCustom.Background = DesignTokens.BrushAccentBlue;
                btnApplyCustom.BorderBrush = DesignTokens.BrushAccentCyan;
            };
            btnApplyCustom.MouseLeave += (s, e) =>
            {
                btnApplyCustom.Background = new SolidColorBrush(Color.FromRgb(30, 41, 59));
                btnApplyCustom.BorderBrush = new SolidColorBrush(Color.FromArgb(160, 100, 116, 139));
            };
            btnApplyCustom.MouseDown += (s, e) =>
            {
                int target = (int)sliderCustom.Value;
                bool ok = HardwareBridge.SetCustomSpeed(target);
                if (ok)
                {
                    currentFanMode = 6;
                    currentCustomDuty = target;
                    CancelPendingMaxThemeAndReset();
                    if (lblStatusMsg != null) lblStatusMsg.Text = string.Format("Manual Override ({0}%) Active", target);
                    UpdateDriveModeButton(btnAuto, false, DesignTokens.AccentBlue);
                    UpdateDriveModeButton(btnQuiet, false, DesignTokens.AccentCyan);
                    UpdateDriveModeButton(btnMax, false, DesignTokens.AccentRed);
                }
            };
            Grid.SetColumn(btnApplyCustom, 2);
            sliderActionRow.Children.Add(btnApplyCustom);

            Grid.SetRow(sliderActionRow, 1);
            overGrid.Children.Add(sliderActionRow);
            overrideCapsule.Child = overGrid;
            sp.Children.Add(overrideCapsule);

            // 5. Two Rows of Floating Micro Telemetry Chips
            StackPanel diagRow1 = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8)
            };
            Border podPower = CreateFloatingDiagChip("⚡ AC Power", out lblDiagPower);
            Border podBattery = CreateFloatingDiagChip("🔋 Bat 100%", out lblDiagBattery);
            Border podHeatsink = CreateFloatingDiagChip("🌡️ Heatsink --°C", out lblDiagUptime);
            diagRow1.Children.Add(podPower);
            diagRow1.Children.Add(podBattery);
            diagRow1.Children.Add(podHeatsink);
            sp.Children.Add(diagRow1);

            StackPanel diagRow2 = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Border podHz = CreateFloatingDiagChip(string.Format("🖥️ {0} Hz", SystemTweaksEngine.GetCurrentRefreshRate()), out lblDashHzChip);
            podHz.Cursor = Cursors.Hand;
            podHz.ToolTip = "Click to switch panel refresh rate";
            podHz.MouseDown += (s, e) =>
            {
                int newHz = SystemTweaksEngine.ToggleRefreshRate();
                lblDashHzChip.Text = string.Format("🖥️ {0} Hz", newHz);
                RefreshSystemTweaksUi();
            };

            Border podGame = CreateFloatingDiagChip("🎮 Desktop Idle", out lblDashGameChip);
            Border podTime = CreateFloatingDiagChip("⏱️ Uptime 0:00", out lblDashTimeChip);

            diagRow2.Children.Add(podHz);
            diagRow2.Children.Add(podGame);
            diagRow2.Children.Add(podTime);
            sp.Children.Add(diagRow2);

            return sp;
        }

        private Border CreateFloatingDiagChip(string initialText, out TextBlock tb)
        {
            Border b = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(170, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(110, 51, 65, 85)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(4, 0, 4, 0)
            };
            tb = new TextBlock
            {
                Text = initialText,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushTextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            b.Child = tb;
            return b;
        }

        private Border CreateFloatingModeTile(string text, string subtitle, Color accent, bool isSelected, Action onClick)
        {
            Border b = new Border
            {
                Height = 92,
                Background = isSelected
                    ? new SolidColorBrush(Color.FromArgb(80, accent.R, accent.G, accent.B))
                    : new SolidColorBrush(Color.FromArgb(185, 17, 24, 39)),
                BorderBrush = isSelected
                    ? new SolidColorBrush(accent)
                    : new SolidColorBrush(Color.FromArgb(120, 51, 65, 85)),
                BorderThickness = new Thickness(isSelected ? 1.5 : 1),
                CornerRadius = new CornerRadius(15),
                Cursor = Cursors.Hand,
                Tag = isSelected,
                Effect = isSelected
                    ? new DropShadowEffect { Color = accent, BlurRadius = 18, ShadowDepth = 0, Opacity = 0.55 }
                    : new DropShadowEffect { Color = Colors.Black, BlurRadius = 12, ShadowDepth = 2, Opacity = 0.35 }
            };

            StackPanel sp = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            TextBlock tb = new TextBlock
            {
                Text = text,
                FontSize = 15,
                FontWeight = isSelected ? FontWeights.Bold : FontWeights.SemiBold,
                Foreground = isSelected ? Brushes.White : DesignTokens.BrushTextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            sp.Children.Add(tb);

            TextBlock sub = new TextBlock
            {
                Text = subtitle,
                FontSize = 10,
                Foreground = isSelected ? new SolidColorBrush(Color.FromArgb(230, 224, 242, 254)) : DesignTokens.BrushTextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 3, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            sp.Children.Add(sub);

            b.Child = sp;

            b.MouseEnter += (s, e) =>
            {
                if (b.Tag == null || !(bool)b.Tag)
                {
                    b.Background = DesignTokens.BrushBgCardHover;
                    b.BorderBrush = new SolidColorBrush(Color.FromArgb(180, accent.R, accent.G, accent.B));
                }
            };
            b.MouseLeave += (s, e) =>
            {
                if (b.Tag == null || !(bool)b.Tag)
                {
                    b.Background = new SolidColorBrush(Color.FromArgb(185, 17, 24, 39));
                    b.BorderBrush = new SolidColorBrush(Color.FromArgb(120, 51, 65, 85));
                }
            };

            b.MouseDown += (s, e) => { onClick(); };
            return b;
        }

        private void UpdateDriveModeButton(Border b, bool isSelected, Color accent)
        {
            if (b == null) return;
            b.Tag = isSelected;
            b.Background = isSelected
                ? new SolidColorBrush(Color.FromArgb(80, accent.R, accent.G, accent.B))
                : new SolidColorBrush(Color.FromArgb(185, 17, 24, 39));
            b.BorderBrush = isSelected
                ? new SolidColorBrush(accent)
                : new SolidColorBrush(Color.FromArgb(120, 51, 65, 85));
            b.BorderThickness = new Thickness(isSelected ? 1.5 : 1);
            b.Effect = isSelected
                ? new DropShadowEffect { Color = accent, BlurRadius = 18, ShadowDepth = 0, Opacity = 0.55 }
                : new DropShadowEffect { Color = Colors.Black, BlurRadius = 12, ShadowDepth = 2, Opacity = 0.35 };

            StackPanel sp = b.Child as StackPanel;
            if (sp != null && sp.Children.Count >= 2)
            {
                TextBlock tb = sp.Children[0] as TextBlock;
                TextBlock sub = sp.Children[1] as TextBlock;
                if (tb != null)
                {
                    tb.Foreground = isSelected ? Brushes.White : DesignTokens.BrushTextPrimary;
                    tb.FontWeight = isSelected ? FontWeights.Bold : FontWeights.SemiBold;
                }
                if (sub != null)
                {
                    sub.Foreground = isSelected
                        ? new SolidColorBrush(Color.FromArgb(230, 224, 242, 254))
                        : DesignTokens.BrushTextSecondary;
                }
            }
        }

        private void ApplyMode(int mode, string desc)
        {
            currentFanMode = mode;
            HardwareBridge.SetFanMode(mode);
            if (lblStatusMsg != null) lblStatusMsg.Text = desc;

            UpdateDriveModeButton(btnQuiet, mode == 3, DesignTokens.AccentCyan);
            UpdateDriveModeButton(btnAuto, mode == 0, DesignTokens.AccentBlue);
            UpdateDriveModeButton(btnMax, mode == 1, DesignTokens.AccentRed);

            if (mode == 1)
            {
                TriggerMaxTurboEffects();
            }
            else
            {
                CancelPendingMaxThemeAndReset();
            }
        }

        private void CancelPendingMaxThemeAndReset()
        {
            if (maxThemeDelayTimer != null)
            {
                maxThemeDelayTimer.Stop();
            }
            ApplyCockpitMaxTheme(false);
        }

        private void TriggerMaxTurboEffects()
        {
            SystemTweaksEngine.PlayMaxTurboSound();

            if (cpuSpeedo != null) cpuSpeedo.TriggerTurboAnimation();
            if (gpuSpeedo != null) gpuSpeedo.TriggerTurboAnimation();

            if (btnMax != null)
            {
                try
                {
                    ScaleTransform st = btnMax.RenderTransform as ScaleTransform;
                    if (st == null)
                    {
                        st = new ScaleTransform(1.0, 1.0);
                        btnMax.RenderTransformOrigin = new Point(0.5, 0.5);
                        btnMax.RenderTransform = st;
                    }
                    System.Windows.Media.Animation.DoubleAnimation punchAnim = new System.Windows.Media.Animation.DoubleAnimation
                    {
                        From = 1.0,
                        To = 1.09,
                        Duration = TimeSpan.FromMilliseconds(150),
                        AutoReverse = true,
                        EasingFunction = new System.Windows.Media.Animation.QuadraticEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
                    };
                    st.BeginAnimation(ScaleTransform.ScaleXProperty, punchAnim);
                    st.BeginAnimation(ScaleTransform.ScaleYProperty, punchAnim);

                    DropShadowEffect dse = btnMax.Effect as DropShadowEffect;
                    if (dse != null)
                    {
                        System.Windows.Media.Animation.DoubleAnimation glowAnim = new System.Windows.Media.Animation.DoubleAnimation
                        {
                            From = 18.0,
                            To = 38.0,
                            Duration = TimeSpan.FromMilliseconds(220),
                            AutoReverse = true,
                            EasingFunction = new System.Windows.Media.Animation.QuadraticEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
                        };
                        dse.BeginAnimation(DropShadowEffect.BlurRadiusProperty, glowAnim);
                    }
                }
                catch { }
            }

            // Transition entire cockpit UI to crimson redline theme right as the needle sweep completes
            if (maxThemeDelayTimer == null)
            {
                maxThemeDelayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(360) };
                maxThemeDelayTimer.Tick += (s, e) =>
                {
                    maxThemeDelayTimer.Stop();
                    if (currentFanMode == 1)
                    {
                        ApplyCockpitMaxTheme(true);
                    }
                };
            }
            maxThemeDelayTimer.Stop();
            maxThemeDelayTimer.Start();
        }

        private void ApplyCockpitMaxTheme(bool enable)
        {
            isMaxRedTheme = enable;

            this.BorderBrush = enable
                ? new SolidColorBrush(Color.FromRgb(239, 68, 68))
                : new SolidColorBrush(Color.FromRgb(0, 140, 240));

            if (mainRootGrid != null)
            {
                mainRootGrid.Background = new RadialGradientBrush
                {
                    Center = new Point(0.5, 0.4),
                    RadiusX = 0.9,
                    RadiusY = 0.8,
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(enable ? Color.FromArgb(52, 220, 38, 38) : Color.FromArgb(30, 0, 100, 200), 0.0),
                        new GradientStop(enable ? Color.FromRgb(20, 10, 14) : Color.FromRgb(12, 16, 28), 0.6),
                        new GradientStop(DesignTokens.BgWindow, 1.0)
                    }
                };
            }

            if (brandVectorLogo != null)
            {
                brandVectorLogo.Fill = enable ? DesignTokens.BrushAccentRed : DesignTokens.BrushAccentCyan;
            }

            if (navPillContainer != null)
            {
                navPillContainer.BorderBrush = enable
                    ? new SolidColorBrush(Color.FromArgb(165, 239, 68, 68))
                    : new SolidColorBrush(Color.FromArgb(120, 51, 65, 85));
            }

            // Refresh active tab pill styling to reflect current theme
            SwitchTab(activeTabIndex);

            if (dashLeftHalo != null)
            {
                dashLeftHalo.Fill = new RadialGradientBrush
                {
                    Center = new Point(0.5, 0.5),
                    RadiusX = 0.5,
                    RadiusY = 0.5,
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(enable ? Color.FromArgb(40, 239, 68, 68) : Color.FromArgb(24, 6, 182, 212), 0.0),
                        new GradientStop(Colors.Transparent, 1.0)
                    }
                };
            }

            if (dashRightHalo != null)
            {
                dashRightHalo.Fill = new RadialGradientBrush
                {
                    Center = new Point(0.5, 0.5),
                    RadiusX = 0.5,
                    RadiusY = 0.5,
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(enable ? Color.FromArgb(40, 239, 68, 68) : Color.FromArgb(24, 16, 185, 129), 0.0),
                        new GradientStop(Colors.Transparent, 1.0)
                    }
                };
            }

            if (cpuSpeedo != null) cpuSpeedo.SetTurboTheme(enable);
            if (gpuSpeedo != null) gpuSpeedo.SetTurboTheme(enable);

            if (lblDashControlHdr != null)
            {
                lblDashControlHdr.Text = enable ? "🔥 MAX OVERDRIVE" : "CONTROL CENTER";
                lblDashControlHdr.Foreground = enable ? DesignTokens.BrushAccentRed : DesignTokens.BrushTextMuted;
            }

            if (lblDashPackagePower != null)
            {
                lblDashPackagePower.Foreground = enable ? new SolidColorBrush(Color.FromRgb(252, 165, 165)) : DesignTokens.BrushAccentCyan;
            }

            if (dashBtnArbiter != null && lblDashBtnArbiter != null)
            {
                dashBtnArbiter.BorderBrush = enable
                    ? new SolidColorBrush(Color.FromArgb(180, 239, 68, 68))
                    : new SolidColorBrush(Color.FromArgb(150, 6, 182, 212));
                lblDashBtnArbiter.Foreground = enable ? DesignTokens.BrushAccentRed : DesignTokens.BrushAccentCyan;
            }

            if (dashOverrideCapsule != null)
            {
                dashOverrideCapsule.BorderBrush = enable
                    ? new SolidColorBrush(Color.FromArgb(150, 239, 68, 68))
                    : new SolidColorBrush(Color.FromArgb(140, 51, 65, 85));
            }

            if (dashCustomValPill != null && lblCustomVal != null)
            {
                dashCustomValPill.Background = enable
                    ? new SolidColorBrush(Color.FromArgb(65, 239, 68, 68))
                    : new SolidColorBrush(Color.FromArgb(55, 6, 182, 212));
                dashCustomValPill.BorderBrush = enable ? DesignTokens.BrushAccentRed : DesignTokens.BrushAccentCyan;
                lblCustomVal.Foreground = enable ? DesignTokens.BrushAccentRed : DesignTokens.BrushAccentCyan;
            }

            if (sliderCustom != null)
            {
                sliderCustom.Style = CreateCustomSliderStyle(enable);
            }

            if (pbRamFill != null)
            {
                pbRamFill.Background = enable ? DesignTokens.BrushAccentRed : DesignTokens.BrushAccentPurple;
            }

            if (lblStatusMsg != null)
            {
                lblStatusMsg.Foreground = enable ? DesignTokens.BrushAccentRed : DesignTokens.BrushAccentCyan;
            }
        }

        private Style CreateCustomSliderStyle()
        {
            return CreateCustomSliderStyle(false);
        }

        private Style CreateCustomSliderStyle(bool redMode)
        {
            string fillHex = redMode ? "#EF4444" : "#06B6D4";
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Slider'>" +
                "  <Setter Property='Template'>" +
                "    <Setter.Value>" +
                "      <ControlTemplate TargetType='Slider'>" +
                "        <Grid VerticalAlignment='Center' Height='22'>" +
                "          <Border Height='5' CornerRadius='2.5' Background='#1E293B' VerticalAlignment='Center'/>" +
                "          <Track Name='PART_Track'>" +
                "            <Track.DecreaseRepeatButton>" +
                "              <RepeatButton Command='Slider.DecreaseLarge'>" +
                "                <RepeatButton.Template>" +
                "                  <ControlTemplate TargetType='RepeatButton'>" +
                "                    <Border Height='5' CornerRadius='2.5' Background='" + fillHex + "' VerticalAlignment='Center'/>" +
                "                  </ControlTemplate>" +
                "                </RepeatButton.Template>" +
                "              </RepeatButton>" +
                "            </Track.DecreaseRepeatButton>" +
                "            <Track.IncreaseRepeatButton>" +
                "              <RepeatButton Command='Slider.IncreaseLarge'>" +
                "                <RepeatButton.Template>" +
                "                  <ControlTemplate TargetType='RepeatButton'>" +
                "                    <Border Height='5' Background='Transparent'/>" +
                "                  </ControlTemplate>" +
                "                </RepeatButton.Template>" +
                "              </RepeatButton>" +
                "            </Track.IncreaseRepeatButton>" +
                "            <Track.Thumb>" +
                "              <Thumb>" +
                "                <Thumb.Template>" +
                "                  <ControlTemplate TargetType='Thumb'>" +
                "                    <Ellipse Width='14' Height='14' Fill='" + fillHex + "' Stroke='#FFFFFF' StrokeThickness='1.5' Cursor='Hand'/>" +
                "                  </ControlTemplate>" +
                "                </Thumb.Template>" +
                "              </Thumb>" +
                "            </Track.Thumb>" +
                "          </Track>" +
                "        </Grid>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            return (Style)System.Windows.Markup.XamlReader.Parse(xaml);
        }

        private void ApplyDarkScrollbar(ScrollViewer sv)
        {
            if (sv == null) return;
            try
            {
                string sbStyleXaml =
                    "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>" +
                    "  <Setter Property='Width' Value='6'/>" +
                    "  <Setter Property='Background' Value='Transparent'/>" +
                    "  <Setter Property='Template'>" +
                    "    <Setter.Value>" +
                    "      <ControlTemplate TargetType='ScrollBar'>" +
                    "        <Grid Background='Transparent'>" +
                    "          <Track Name='PART_Track' IsDirectionReversed='True'>" +
                    "            <Track.Thumb>" +
                    "              <Thumb>" +
                    "                <Thumb.Template>" +
                    "                  <ControlTemplate TargetType='Thumb'>" +
                    "                    <Border CornerRadius='3' Background='#475569' Margin='1,0,1,0'/>" +
                    "                  </ControlTemplate>" +
                    "                </Thumb.Template>" +
                    "              </Thumb>" +
                    "            </Track.Thumb>" +
                    "          </Track>" +
                    "        </Grid>" +
                    "      </ControlTemplate>" +
                    "    </Setter.Value>" +
                    "  </Setter>" +
                    "</Style>";
                sv.Resources[typeof(ScrollBar)] = (Style)System.Windows.Markup.XamlReader.Parse(sbStyleXaml);
            }
            catch { }
        }

        private Grid CreateGamingToolsHub()
        {
            Grid g = new Grid { Margin = new Thickness(30, 0, 30, 6) };
            Grid inner = new Grid();
            inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
            inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left: RAM Usage + Thin Purple Bar
            StackPanel ramSp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            lblRamStats = new TextBlock
            {
                Text = "RAM: --% (-- / -- GB)",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushTextPrimary,
                Margin = new Thickness(0, 0, 0, 4)
            };
            ramSp.Children.Add(lblRamStats);

            Border ramTrack = new Border
            {
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(Color.FromRgb(25, 34, 52)),
                Width = 200,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            pbRamFill = new Border
            {
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = DesignTokens.BrushAccentPurple,
                Width = 80,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            ramTrack.Child = pbRamFill;
            ramSp.Children.Add(ramTrack);
            Grid.SetColumn(ramSp, 0);
            inner.Children.Add(ramSp);

            // Right: Sleek Floating Quick Toggles
            StackPanel btnSp = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            btnWinLock = CreateToolButton("🔓 Win-Key", () =>
            {
                SetWinKeyLockState(!winKeyLocked);
            });
            btnSp.Children.Add(btnWinLock);

            Border btnFlush = CreateToolButton("❄️ 60s Flush", () =>
            {
                if (heatFlushRemaining > 0)
                {
                    heatFlushRemaining = 0;
                    ApplyMode(0, "Auto (Balanced adaptive)");
                    if (lblHeatFlushText != null) lblHeatFlushText.Text = "❄️ Engage Turbo Flush";
                }
                else
                {
                    heatFlushRemaining = 60;
                    ApplyMode(1, "Max (60s Turbo Heat Flush Engaged)");
                    if (lblHeatFlushText != null) lblHeatFlushText.Text = "❄️ Flushing... (60s Left)";
                }
            });
            btnSp.Children.Add(btnFlush);

            Border btnRamBoost = CreateToolButton("🧹 Purge RAM", () =>
            {
                HardwareBridge.OptimizeMemory();
                if (lblStatusMsg != null) lblStatusMsg.Text = "Standby & working-set RAM purged";
            });
            btnSp.Children.Add(btnRamBoost);

            Border btnHudToggle = CreateToolButton("🎮 HUD", () =>
            {
                ToggleOverlay();
            });
            btnSp.Children.Add(btnHudToggle);

            Border btnTaskMgr = CreateToolButton("📊 Task Mgr", () =>
            {
                try { Process.Start(System.IO.Path.Combine(Environment.SystemDirectory, "taskmgr.exe")); } catch { }
            });
            btnSp.Children.Add(btnTaskMgr);

            btnToolSleepShield = new Border
            {
                Background = HardwareBridge.SleepWakeShieldEnabled ? new SolidColorBrush(Color.FromArgb(45, 16, 185, 129)) : DesignTokens.BrushBgInput,
                BorderBrush = HardwareBridge.SleepWakeShieldEnabled ? DesignTokens.BrushAccentGreen : DesignTokens.BrushBorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(12, 5, 12, 5),
                Margin = new Thickness(4, 0, 0, 0),
                Cursor = Cursors.Hand
            };
            lblToolSleepShieldText = new TextBlock
            {
                Text = HardwareBridge.SleepWakeShieldEnabled ? "🌙 Sleep Shield: ON" : "🌙 Sleep Shield: OFF",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = HardwareBridge.SleepWakeShieldEnabled ? DesignTokens.BrushAccentGreen : DesignTokens.BrushTextSecondary
            };
            btnToolSleepShield.Child = lblToolSleepShieldText;
            btnToolSleepShield.MouseDown += (s, e) =>
            {
                HardwareBridge.ToggleSleepWakeProtection();
                UpdateSleepShieldUi();
                if (lblStatusMsg != null)
                {
                    lblStatusMsg.Text = HardwareBridge.SleepWakeShieldEnabled
                        ? "Sleep Shield Active: Rogue wakeups blocked"
                        : "Sleep Shield Disabled: Peripherals can wake PC";
                }
            };
            btnSp.Children.Add(btnToolSleepShield);

            Grid.SetColumn(btnSp, 1);
            inner.Children.Add(btnSp);

            g.Children.Add(inner);
            return g;
        }

        private Border CreateToolButton(string label, Action action)
        {
            Border b = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(180, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(120, 51, 65, 85)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(11, 5, 11, 5),
                Margin = new Thickness(4, 0, 4, 0),
                Cursor = Cursors.Hand
            };
            TextBlock t = new TextBlock
            {
                Text = label,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushTextSecondary
            };
            b.Child = t;

            b.MouseEnter += (s, e) =>
            {
                b.Background = DesignTokens.BrushBgCardHover;
                b.BorderBrush = DesignTokens.BrushBorderSubtleLight;
                t.Foreground = DesignTokens.BrushTextPrimary;
            };
            b.MouseLeave += (s, e) =>
            {
                b.Background = new SolidColorBrush(Color.FromArgb(180, 15, 23, 42));
                b.BorderBrush = new SolidColorBrush(Color.FromArgb(120, 51, 65, 85));
                t.Foreground = DesignTokens.BrushTextSecondary;
            };

            b.MouseDown += (s, e) => { action(); };
            return b;
        }
    }
}
