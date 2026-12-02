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
        // PAGE 3: GAMING HUB VIEW
        // ==========================================
        private Grid CreateGamingView()
        {
            Grid rootGrid = new Grid();

            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(35, 6, 35, 6)
            };
            ApplyDarkScrollbar(sv);

            StackPanel mainSp = new StackPanel();

            // ==========================================
            // 1. IN-GAME OVERLAY CONTROL CENTER
            // ==========================================
            StackPanel ocSp = new StackPanel { Margin = new Thickness(0, 6, 0, 4) };

            Grid ocGrid = new Grid();
            ocGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ocGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left: Master Toggle
            StackPanel ocLeft = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

            btnOverlayMasterToggle = new Border
            {
                Background = DesignTokens.BrushBgInput,
                BorderBrush = DesignTokens.BrushBorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16, 10, 16, 10),
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            lblOverlayMasterToggleText = new TextBlock
            {
                Text = "⚪ In-Game Overlay: Standby (Off)",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushTextSecondary
            };
            btnOverlayMasterToggle.Child = lblOverlayMasterToggleText;
            btnOverlayMasterToggle.MouseEnter += (s, e) => {
                if (!isOverlayActive) btnOverlayMasterToggle.Background = DesignTokens.BrushBgCardHover;
            };
            btnOverlayMasterToggle.MouseLeave += (s, e) => {
                if (!isOverlayActive) btnOverlayMasterToggle.Background = DesignTokens.BrushBgInput;
            };
            btnOverlayMasterToggle.MouseDown += (s, e) => { ToggleOverlay(); };
            ocLeft.Children.Add(btnOverlayMasterToggle);

            lblOverlayStatusSub = new TextBlock
            {
                Text = "Global shortcut: Press [Ctrl + Shift + O] to toggle anytime in-game",
                FontSize = 10,
                Foreground = DesignTokens.BrushTextMuted,
                Margin = new Thickness(2, 6, 0, 0)
            };
            ocLeft.Children.Add(lblOverlayStatusSub);
            Grid.SetColumn(ocLeft, 0);
            ocGrid.Children.Add(ocLeft);

            // Right: Position and Style Selectors
            StackPanel ocRight = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

            // Position Pills Row
            StackPanel posRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 0, 6) };
            posRow.Children.Add(new TextBlock
            {
                Text = "Position: ",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushTextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            });

            btnPosTL = CreatePillButton("Top-Left", true, () => { SetOverlayPosition(OverlayPosition.TopLeft); });
            btnPosTR = CreatePillButton("Top-Right", false, () => { SetOverlayPosition(OverlayPosition.TopRight); });
            btnPosTC = CreatePillButton("Center-Top", false, () => { SetOverlayPosition(OverlayPosition.CenterTop); });
            btnPosBL = CreatePillButton("Bottom-Left", false, () => { SetOverlayPosition(OverlayPosition.BottomLeft); });
            btnPosBR = CreatePillButton("Bottom-Right", false, () => { SetOverlayPosition(OverlayPosition.BottomRight); });

            posRow.Children.Add(btnPosTL);
            posRow.Children.Add(btnPosTR);
            posRow.Children.Add(btnPosTC);
            posRow.Children.Add(btnPosBL);
            posRow.Children.Add(btnPosBR);
            ocRight.Children.Add(posRow);

            // Style Pills Row
            StackPanel styleRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            styleRow.Children.Add(new TextBlock
            {
                Text = "HUD Style: ",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushTextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            });

            btnStyleHoriz = CreatePillButton("Horizontal Bar", true, () => { SetOverlayStyle(OverlayStyle.HorizontalBar); });
            btnStyleMatrix = CreatePillButton("Compact Matrix", false, () => { SetOverlayStyle(OverlayStyle.CompactMatrix); });

            styleRow.Children.Add(btnStyleHoriz);
            styleRow.Children.Add(btnStyleMatrix);
            ocRight.Children.Add(styleRow);

            Grid.SetColumn(ocRight, 1);
            ocGrid.Children.Add(ocRight);

            ocSp.Children.Add(ocGrid);
            Border overlayCtrlCard = CreateSectionCard("In-Game Metrics Overlay & Cockpit HUD", "Zero-hook kernel telemetry, FPS counter, 1% lows & hardware vitals (Zero anti-cheat impact)", ocSp);
            mainSp.Children.Add(overlayCtrlCard);

            // ==========================================
            // 2. LIVE GAME OVERLAY STATISTICS PREVIEW DASHBOARD
            // ==========================================
            StackPanel hudSp = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };

            // Sub-header showing active process target
            Grid targetBar = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            targetBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            targetBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            lblHubTargetApp = new TextBlock
            {
                Text = "Active Target: Desktop Window Manager",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushAccentCyan,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(lblHubTargetApp, 0);
            targetBar.Children.Add(lblHubTargetApp);

            lblHubEngineStatus = new TextBlock
            {
                Text = "⚡ Zero-Hook ETW DirectX Active",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushAccentGreen,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(lblHubEngineStatus, 1);
            targetBar.Children.Add(lblHubEngineStatus);
            hudSp.Children.Add(targetBar);

            // 4-Card Live Stats Grid
            UniformGrid statsGrid = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 0) };

            // Block 1: FRAMERATE & 1% LOW
            Border cardFps = CreateTelemetryPod("Framerate & Stability", DesignTokens.AccentGreen);
            StackPanel spCardFps = new StackPanel();
            spCardFps.Children.Add(new TextBlock { Text = "Framerate & Stability", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = DesignTokens.BrushAccentGreen, Margin = new Thickness(0, 0, 0, 4) });
            lblHubFpsVal = new TextBlock
            {
                Text = "-- FPS",
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushAccentGreen,
                Margin = new Thickness(0, 0, 0, 2)
            };
            spCardFps.Children.Add(lblHubFpsVal);

            lblHubOneLowVal = new TextBlock
            {
                Text = "Avg: -- | 1% Low: -- FPS",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushAccentCyan,
                Margin = new Thickness(0, 0, 0, 2)
            };
            spCardFps.Children.Add(lblHubOneLowVal);

            lblHubFrameTimeVal = new TextBlock
            {
                Text = "-- ms Delivery Latency",
                FontSize = 10,
                Foreground = DesignTokens.BrushTextSecondary,
                Margin = new Thickness(0, 0, 0, 6)
            };
            spCardFps.Children.Add(lblHubFrameTimeVal);

            meterHubStability = new SegmentedMeter(12, DesignTokens.AccentGreen, 12, 4);
            spCardFps.Children.Add(meterHubStability);
            cardFps.Child = spCardFps;
            statsGrid.Children.Add(cardFps);

            // Block 2: GPU TELEMETRY
            Border cardGpu = CreateTelemetryPod("GPU Telemetry", DesignTokens.AccentCyan);
            StackPanel spCardGpu = new StackPanel();
            spCardGpu.Children.Add(new TextBlock { Text = "GPU Telemetry", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = DesignTokens.BrushAccentCyan, Margin = new Thickness(0, 0, 0, 4) });
            lblHubGpuVal = new TextBlock
            {
                Text = "--°C | 0% | 0W",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushTextPrimary,
                Margin = new Thickness(0, 2, 0, 2)
            };
            spCardGpu.Children.Add(lblHubGpuVal);

            TextBlock lblGpuSub = new TextBlock
            {
                Text = HardwareBridge.ChassisGpuName,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushAccentCyan,
                Margin = new Thickness(0, 0, 0, 4)
            };
            spCardGpu.Children.Add(lblGpuSub);

            meterHubGpu = new SegmentedMeter(12, DesignTokens.AccentCyan, 12, 4);
            spCardGpu.Children.Add(meterHubGpu);

            TextBlock lblGpuStatSub = new TextBlock
            {
                Text = "Core Clock & Dynamic Boost Active",
                FontSize = 10,
                Foreground = DesignTokens.BrushTextMuted,
                Margin = new Thickness(0, 4, 0, 0)
            };
            spCardGpu.Children.Add(lblGpuStatSub);
            cardGpu.Child = spCardGpu;
            statsGrid.Children.Add(cardGpu);

            // Block 3: CPU TELEMETRY
            Border cardCpu = CreateTelemetryPod("CPU Telemetry", DesignTokens.AccentBlue);
            StackPanel spCardCpu = new StackPanel();
            spCardCpu.Children.Add(new TextBlock { Text = "CPU Telemetry", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = DesignTokens.BrushAccentBlue, Margin = new Thickness(0, 0, 0, 4) });
            lblHubCpuVal = new TextBlock
            {
                Text = "--°C | 0% | 0W",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushTextPrimary,
                Margin = new Thickness(0, 2, 0, 2)
            };
            spCardCpu.Children.Add(lblHubCpuVal);

            TextBlock lblCpuSub = new TextBlock
            {
                Text = HardwareBridge.ChassisCpuName,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushAccentBlue,
                Margin = new Thickness(0, 0, 0, 4)
            };
            spCardCpu.Children.Add(lblCpuSub);

            meterHubCpu = new SegmentedMeter(12, DesignTokens.AccentBlue, 12, 4);
            spCardCpu.Children.Add(meterHubCpu);

            TextBlock lblCpuStatSub = new TextBlock
            {
                Text = "Thread Execution Unconstrained",
                FontSize = 10,
                Foreground = DesignTokens.BrushTextMuted,
                Margin = new Thickness(0, 4, 0, 0)
            };
            spCardCpu.Children.Add(lblCpuStatSub);
            cardCpu.Child = spCardCpu;
            statsGrid.Children.Add(cardCpu);

            // Block 4: RAM TELEMETRY
            Border cardRam = CreateTelemetryPod("Memory (RAM)", DesignTokens.AccentPurple);
            StackPanel spCardRam = new StackPanel();
            spCardRam.Children.Add(new TextBlock { Text = "Memory (RAM)", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = DesignTokens.BrushAccentPurple, Margin = new Thickness(0, 0, 0, 4) });
            lblHubRamVal = new TextBlock
            {
                Text = "-- / -- GB (0%)",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushTextPrimary,
                Margin = new Thickness(0, 3, 0, 2)
            };
            spCardRam.Children.Add(lblHubRamVal);

            meterHubRam = new SegmentedMeter(12, DesignTokens.AccentPurple, 12, 4);
            spCardRam.Children.Add(meterHubRam);

            Border btnPurgeRam = new Border
            {
                Background = DesignTokens.BrushBgInput,
                BorderBrush = DesignTokens.BrushAccentPurple,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 6, 0, 0),
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            btnPurgeRam.Child = new TextBlock
            {
                Text = "🧹 Purge Standby RAM",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(216, 180, 254))
            };
            btnPurgeRam.MouseEnter += (s, e) => { btnPurgeRam.Background = DesignTokens.BrushBgCardHover; };
            btnPurgeRam.MouseLeave += (s, e) => { btnPurgeRam.Background = DesignTokens.BrushBgInput; };
            btnPurgeRam.MouseDown += (s, e) =>
            {
                HardwareBridge.OptimizeMemory();
                if (lblStatusMsg != null)
                {
                    lblStatusMsg.Text = "System Working Set & Standby RAM Purged";
                    lblStatusMsg.Foreground = DesignTokens.BrushAccentGreen;
                }
            };
            spCardRam.Children.Add(btnPurgeRam);
            cardRam.Child = spCardRam;
            statsGrid.Children.Add(cardRam);

            hudSp.Children.Add(statsGrid);

            Border hudPreviewCard = CreateSectionCard("Live In-Game HUD Telemetry Stream", "Real-time replica of the active in-game overlay metrics", hudSp);
            hudPreviewCard.Margin = new Thickness(0, 8, 0, 0);
            mainSp.Children.Add(hudPreviewCard);

            // ==========================================
            // 2b. GAME LIBRARY & PLAYTIME / AVG FPS HISTORY
            // ==========================================
            StackPanel libSp = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };

            Grid libHeader = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            libHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            libHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            lblGameLibSummary = new TextBlock
            {
                Text = "0 Games Tracked  •  Total Playtime: 0m",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushAccentCyan,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(lblGameLibSummary, 0);
            libHeader.Children.Add(lblGameLibSummary);

            StackPanel libActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

            btnGameLibAutoTrack = new Border
            {
                Background = DesignTokens.BrushBgInput,
                BorderBrush = DesignTokens.BrushBorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand
            };
            lblGameLibAutoTrack = new TextBlock
            {
                Text = "🟢 Background Tracking: ON",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushAccentGreen
            };
            btnGameLibAutoTrack.Child = lblGameLibAutoTrack;
            btnGameLibAutoTrack.MouseDown += (s, e) =>
            {
                GameLibraryEngine.ToggleBackgroundTracking();
                UpdateAutoTrackPill();
                EnsureTelemetryState();
            };
            libActions.Children.Add(btnGameLibAutoTrack);

            Border btnClearLib = CreatePillButton("🗑️ Clear History", false, () =>
            {
                GameLibraryEngine.ClearHistory();
                RefreshGameLibraryUi(true);
            });
            btnClearLib.Margin = new Thickness(0);
            libActions.Children.Add(btnClearLib);

            Grid.SetColumn(libActions, 1);
            libHeader.Children.Add(libActions);
            libSp.Children.Add(libHeader);

            gameLibraryListPanel = new StackPanel();
            libSp.Children.Add(gameLibraryListPanel);

            Border gameLibraryCard = CreateSectionCard("Played Games & Performance History", "Automatic played hours & lifetime average FPS recorded per game", libSp);
            gameLibraryCard.Margin = new Thickness(0, 8, 0, 0);
            mainSp.Children.Add(gameLibraryCard);
            UpdateAutoTrackPill();

            // ==========================================
            // 3. PERFORMANCE & GAMING SCENARIOS
            // ==========================================
            StackPanel scenSp = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };

            Grid scenHeader = new Grid();
            scenHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            scenHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });

            lblScenarioStatus = new TextBlock
            {
                Text = "Current Profile: Dynamic Auto (Balanced)",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushAccentCyan,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(lblScenarioStatus, 0);
            scenHeader.Children.Add(lblScenarioStatus);

            // 1-Click ULTRA GAME BOOST Button
            Border btnUltraBoost = new Border
            {
                Background = DesignTokens.BrushAccentRed,
                BorderBrush = new SolidColorBrush(Color.FromRgb(255, 100, 140)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 6, 12, 6),
                Cursor = Cursors.Hand
            };
            btnUltraBoost.Child = new TextBlock
            {
                Text = "🚀 Ultra Game Boost",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            btnUltraBoost.MouseEnter += (s, e) => { btnUltraBoost.Background = new SolidColorBrush(Color.FromRgb(220, 38, 38)); };
            btnUltraBoost.MouseLeave += (s, e) => { btnUltraBoost.Background = DesignTokens.BrushAccentRed; };
            btnUltraBoost.MouseDown += (s, e) =>
            {
                ApplyMode(1, "Ultra Game Boost Active (100% Turbo Cooling)");
                HardwareBridge.OptimizeMemory();
                SetWinKeyLockState(true);
                SystemTweaksEngine.ActivateBestPerformanceScheme();

                lblScenarioStatus.Text = "🚀 Ultra Game Boost Active (100% Fan + Standby Purged + Win-Key Locked)";
                lblScenarioStatus.Foreground = DesignTokens.BrushAccentGreen;
            };
            Grid.SetColumn(btnUltraBoost, 1);
            scenHeader.Children.Add(btnUltraBoost);
            scenSp.Children.Add(scenHeader);

            UniformGrid scenGrid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 10, 0, 0) };
            scenGrid.Children.Add(CreateScenarioBtn("Max (Turbo Boost)", "Maximum cooling, full performance, zero thermal throttling", () =>
            {
                ApplyMode(1, "Max (100% Turbo Boost)");
                lblScenarioStatus.Text = "Active Profile: Max Turbo Boost Mode";
                lblScenarioStatus.Foreground = DesignTokens.BrushAccentRed;
            }));
            scenGrid.Children.Add(CreateScenarioBtn("Auto (Balanced)", "Intelligent dynamic thermal and power balance", () =>
            {
                ApplyMode(0, "Auto (Balanced adaptive)");
                lblScenarioStatus.Text = "Active Profile: Auto Balanced Mode";
                lblScenarioStatus.Foreground = DesignTokens.BrushAccentCyan;
            }));
            scenGrid.Children.Add(CreateScenarioBtn("Quiet (Silent)", "Whisper-quiet acoustic profile, maximum efficiency", () =>
            {
                ApplyMode(3, "Quiet (Silent acoustic)");
                lblScenarioStatus.Text = "Active Profile: Quiet Silent Mode";
                lblScenarioStatus.Foreground = DesignTokens.BrushAccentGreen;
            }));
            scenSp.Children.Add(scenGrid);

            Border scenCard = CreateSectionCard("Performance & Gaming Scenarios", "Instant system clock and cooling profiles", scenSp);
            scenCard.Margin = new Thickness(0, 8, 0, 0);
            mainSp.Children.Add(scenCard);

            // ==========================================
            // 3b. SYSTEM & DISPLAY GAMING OPTIMIZATIONS
            // ==========================================
            UniformGrid sysTweaksGrid = new UniformGrid { Columns = 5, Margin = new Thickness(0, 4, 0, 4) };

            btnGameRefreshRate = CreateTweakTile("🖥️ Panel Hz", "Loading...", out lblGameRefreshRate, () =>
            {
                int newHz = SystemTweaksEngine.ToggleRefreshRate();
                RefreshSystemTweaksUi();
                if (lblStatusMsg != null) lblStatusMsg.Text = string.Format("Display Refresh Rate switched to {0} Hz", newHz);
            });
            sysTweaksGrid.Children.Add(btnGameRefreshRate);

            btnGameAutoHz = CreateTweakTile("🔋 Auto 60Hz", "Loading...", out lblGameAutoHz, () =>
            {
                SystemTweaksEngine.SetAutoHzOnPower(!SystemTweaksEngine.AutoHzOnPower);
                RefreshSystemTweaksUi();
            });
            sysTweaksGrid.Children.Add(btnGameAutoHz);

            btnGameNetLatency = CreateTweakTile("🌐 Net Throttling", "Loading...", out lblGameNetLatency, () =>
            {
                SystemTweaksEngine.ToggleLowLatencyNetwork();
                RefreshSystemTweaksUi();
            });
            sysTweaksGrid.Children.Add(btnGameNetLatency);

            btnGameBoostMode = CreateTweakTile("⚡ CPU Boost", "Loading...", out lblGameBoostMode, () =>
            {
                SystemTweaksEngine.CycleCpuBoostMode();
                RefreshSystemTweaksUi();
            });
            sysTweaksGrid.Children.Add(btnGameBoostMode);

            btnGameStartup = CreateTweakTile("🚀 Auto-Start", "Loading...", out lblGameStartup, () =>
            {
                bool target = !SystemTweaksEngine.IsAutoStartEnabled();
                SystemTweaksEngine.SetAutoStart(target);
                RefreshSystemTweaksUi();
            });
            sysTweaksGrid.Children.Add(btnGameStartup);

            Border sysTweaksCard = CreateSectionCard("System & Display Hardware Tweaks", "Panel refresh rate, battery saver Hz, network latency, CPU boost & silent startup (bypass UAC)", sysTweaksGrid);
            sysTweaksCard.Margin = new Thickness(0, 8, 0, 0);
            mainSp.Children.Add(sysTweaksCard);
            RefreshSystemTweaksUi();

            // ==========================================
            // 4. LIVE GAMING NETWORK PING TELEMETRY RIBBON
            // ==========================================
            Border pingRibbon = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(190, 15, 23, 42)),
                CornerRadius = new CornerRadius(14),
                BorderBrush = new SolidColorBrush(Color.FromArgb(120, 51, 65, 85)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 8, 0, 0),
                Padding = new Thickness(18, 10, 18, 10),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 14, ShadowDepth = 2, Opacity = 0.35 }
            };
            Grid pingGrid = new Grid();
            pingGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pingGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });

            StackPanel pLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            pLeft.Children.Add(new TextBlock
            {
                Text = "🌐 Multiplayer Network Telemetry:  ",
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushTextSecondary
            });
            lblGamePing = new TextBlock
            {
                Text = "Checking latency...",
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushAccentGreen
            };
            pLeft.Children.Add(lblGamePing);
            Grid.SetColumn(pLeft, 0);
            pingGrid.Children.Add(pLeft);

            Border btnPingNow = new Border
            {
                Background = DesignTokens.BrushBgInput,
                BorderBrush = DesignTokens.BrushBorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(10, 5, 10, 5),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            btnPingNow.Child = new TextBlock
            {
                Text = "⚡ Ping Now",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushAccentCyan,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            btnPingNow.MouseEnter += (s, e) => { btnPingNow.Background = DesignTokens.BrushBgCardHover; };
            btnPingNow.MouseLeave += (s, e) => { btnPingNow.Background = DesignTokens.BrushBgInput; };
            btnPingNow.MouseDown += (s, e) => { CheckPingAsync(); };
            Grid.SetColumn(btnPingNow, 1);
            pingGrid.Children.Add(btnPingNow);

            pingRibbon.Child = pingGrid;
            mainSp.Children.Add(pingRibbon);

            // ==========================================
            // 5. TOOLS & SYSTEM LAUNCHERS
            // ==========================================
            StackPanel tSp = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };

            UniformGrid utilGrid = new UniformGrid { Columns = 2 };
            utilGrid.Children.Add(CreateLauncherTile("🎮 NVIDIA Control Panel", "Tweak 3D settings, G-Sync & Max Frame Rates", () =>
            {
                try { Process.Start(System.IO.Path.Combine(Environment.SystemDirectory, "control.exe"), "/name Microsoft.NvidiaControlPanel"); } catch { }
            }));
            utilGrid.Children.Add(CreateLauncherTile("📊 Windows Task Manager", "Inspect process execution & background tasks", () =>
            {
                try { Process.Start(System.IO.Path.Combine(Environment.SystemDirectory, "taskmgr.exe")); } catch { }
            }));
            utilGrid.Children.Add(CreateLauncherTile("🎯 DirectX Diagnostics (DxDiag)", "View direct 3D hardware & display driver specs", () =>
            {
                try { Process.Start(System.IO.Path.Combine(Environment.SystemDirectory, "dxdiag.exe")); } catch { }
            }));
            utilGrid.Children.Add(CreateLauncherTile("⚡ Windows Power & Battery", "Adjust screen sleep and power management", () =>
            {
                try { Process.Start("ms-settings:powersleep"); } catch { }
            }));
            utilGrid.Children.Add(CreateLauncherTile("🖥️ Windows Graphics Settings", "Configure Hardware-Accelerated GPU Scheduling (HAGS)", () =>
            {
                try { Process.Start("ms-settings:display-advancedgraphicsettings"); } catch { }
            }));
            utilGrid.Children.Add(CreateLauncherTile("📁 AspireSense Folder", "Open application install location & logs", () =>
            {
                try { Process.Start(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), AppDomain.CurrentDomain.BaseDirectory); } catch { }
            }));

            tSp.Children.Add(utilGrid);
            Border toolsCard = CreateSectionCard("Gaming Utilities & Acceleration", "Fast access to critical performance tools", tSp);
            toolsCard.Margin = new Thickness(0, 8, 0, 0);
            mainSp.Children.Add(toolsCard);

            sv.Content = mainSp;
            rootGrid.Children.Add(sv);
            return rootGrid;
        }

        private Border CreatePillButton(string text, bool isActive, Action act)
        {
            Border b = new Border
            {
                Background = isActive ? DesignTokens.BrushBgCardActive : DesignTokens.BrushBgInput,
                BorderBrush = isActive ? DesignTokens.BrushBorderFocus : DesignTokens.BrushBorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(11, 4, 11, 4),
                Margin = new Thickness(0, 0, 5, 0),
                Cursor = Cursors.Hand
            };
            TextBlock tb = new TextBlock
            {
                Text = text,
                FontSize = 10,
                FontWeight = isActive ? FontWeights.Bold : FontWeights.Normal,
                Foreground = isActive ? Brushes.White : DesignTokens.BrushTextSecondary
            };
            b.Child = tb;

            b.MouseEnter += (s, e) => {
                if (b.BorderBrush != DesignTokens.BrushBorderFocus)
                {
                    b.Background = DesignTokens.BrushBgCardHover;
                    tb.Foreground = DesignTokens.BrushTextPrimary;
                }
            };
            b.MouseLeave += (s, e) => {
                if (b.BorderBrush != DesignTokens.BrushBorderFocus)
                {
                    b.Background = DesignTokens.BrushBgInput;
                    tb.Foreground = DesignTokens.BrushTextSecondary;
                }
            };

            b.MouseDown += (s, e) => { act(); };
            return b;
        }

        private Border CreateTelemetryPod(string title, Color accent)
        {
            Border b = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(185, 17, 24, 39)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(110, 51, 65, 85)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(4)
            };
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(accent),
                Margin = new Thickness(0, 0, 0, 4)
            });
            b.Tag = sp;
            return b;
        }

        private void CheckPingAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                try
                {
                    using (System.Net.NetworkInformation.Ping p = new System.Net.NetworkInformation.Ping())
                    {
                        System.Net.NetworkInformation.PingReply reply = p.Send("1.1.1.1", 1200);
                        if (reply != null && reply.Status == System.Net.NetworkInformation.IPStatus.Success)
                        {
                            int rtt = (int)reply.RoundtripTime;
                            this.Dispatcher.BeginInvoke((Action)delegate
                            {
                                lastPingMs = rtt;
                                UpdatePingDisplay(rtt);
                            });
                        }
                        else
                        {
                            this.Dispatcher.BeginInvoke((Action)delegate
                            {
                                UpdatePingDisplay(-1);
                            });
                        }
                    }
                }
                catch
                {
                    this.Dispatcher.BeginInvoke((Action)delegate
                    {
                        UpdatePingDisplay(-1);
                    });
                }
            });
        }

        private void UpdatePingDisplay(int rtt)
        {
            if (lblGamePing == null) return;
            if (rtt >= 0)
            {
                string qual = (rtt < 40) ? "Optimal low latency" : ((rtt < 80) ? "Good" : "High latency");
                lblGamePing.Text = string.Format("{0} ms ({1})", rtt, qual);
                if (rtt < 40) lblGamePing.Foreground = DesignTokens.BrushAccentGreen;
                else if (rtt < 80) lblGamePing.Foreground = DesignTokens.BrushAccentCyan;
                else lblGamePing.Foreground = DesignTokens.BrushAccentAmber;
            }
            else
            {
                lblGamePing.Text = "Ping timeout / offline";
                lblGamePing.Foreground = DesignTokens.BrushAccentRed;
            }
        }

        private Border CreateScenarioBtn(string title, string desc, Action act)
        {
            Border b = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(185, 17, 24, 39)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(110, 51, 65, 85)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(4),
                Cursor = Cursors.Hand
            };
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = DesignTokens.BrushTextPrimary });
            sp.Children.Add(new TextBlock { Text = desc, FontSize = 10, Foreground = DesignTokens.BrushTextSecondary, Margin = new Thickness(0, 3, 0, 0) });
            b.Child = sp;

            b.MouseEnter += (s, e) => {
                b.Background = DesignTokens.BrushBgCardHover;
                b.BorderBrush = DesignTokens.BrushBorderSubtleLight;
            };
            b.MouseLeave += (s, e) => {
                b.Background = DesignTokens.BrushBgInput;
                b.BorderBrush = DesignTokens.BrushBorderSubtle;
            };

            b.MouseDown += (s, e) => { act(); };
            return b;
        }

        private Border CreateLauncherTile(string title, string desc, Action act)
        {
            Border b = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(185, 17, 24, 39)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(110, 51, 65, 85)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(5),
                Cursor = Cursors.Hand
            };
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = DesignTokens.BrushAccentCyan });
            sp.Children.Add(new TextBlock { Text = desc, FontSize = 10, Foreground = DesignTokens.BrushTextSecondary, Margin = new Thickness(0, 4, 0, 0) });
            b.Child = sp;

            b.MouseEnter += (s, e) => {
                b.Background = DesignTokens.BrushBgCardHover;
                b.BorderBrush = DesignTokens.BrushBorderSubtleLight;
            };
            b.MouseLeave += (s, e) => {
                b.Background = DesignTokens.BrushBgInput;
                b.BorderBrush = DesignTokens.BrushBorderSubtle;
            };

            b.MouseDown += (s, e) => { act(); };
            return b;
        }

        private void UpdateAutoTrackPill()
        {
            if (btnGameLibAutoTrack == null || lblGameLibAutoTrack == null) return;
            bool on = GameLibraryEngine.AutoTrackGamesInBackground;
            btnGameLibAutoTrack.Background = on ? new SolidColorBrush(Color.FromArgb(40, 16, 185, 129)) : DesignTokens.BrushBgInput;
            btnGameLibAutoTrack.BorderBrush = on ? DesignTokens.BrushAccentGreen : DesignTokens.BrushBorderSubtle;
            lblGameLibAutoTrack.Text = on ? "🟢 Background Tracking: ON" : "⚪ Background Tracking: OFF";
            lblGameLibAutoTrack.Foreground = on ? DesignTokens.BrushAccentGreen : DesignTokens.BrushTextSecondary;
        }

        private void RefreshGameLibraryUi(bool force)
        {
            if (gameLibraryListPanel == null) return;
            int currentVer = GameLibraryEngine.DataVersion;
            if (!force && currentVer == lastRenderedGameLibVersion) return;
            lastRenderedGameLibVersion = currentVer;

            List<GameSessionRecord> games = GameLibraryEngine.GetVisibleGames();
            gameLibraryListPanel.Children.Clear();

            long totalSecondsAll = 0;
            foreach (GameSessionRecord g in games)
            {
                totalSecondsAll += g.TotalSeconds;
            }

            if (lblGameLibSummary != null)
            {
                double totalHrs = totalSecondsAll / 3600.0;
                lblGameLibSummary.Text = string.Format("{0} {1} Tracked  •  Total Playtime: {2:F1} hrs",
                    games.Count, games.Count == 1 ? "Game" : "Games", totalHrs);
            }

            if (games.Count == 0)
            {
                Border emptyBox = new Border
                {
                    Background = DesignTokens.BrushBgInput,
                    BorderBrush = DesignTokens.BrushBorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(16, 14, 16, 14)
                };
                emptyBox.Child = new TextBlock
                {
                    Text = "No game sessions recorded yet. Launch any 3D game and AspireSense will automatically log your played hours and average FPS here.",
                    FontSize = 11,
                    Foreground = DesignTokens.BrushTextSecondary,
                    TextWrapping = TextWrapping.Wrap,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                gameLibraryListPanel.Children.Add(emptyBox);
                return;
            }

            foreach (GameSessionRecord rec in games)
            {
                gameLibraryListPanel.Children.Add(CreateGameLibraryRow(rec));
            }
        }

        private Border CreateGameLibraryRow(GameSessionRecord rec)
        {
            bool isPlayingNow = GameLibraryEngine.IsGameSessionActive &&
                string.Equals(rec.ProcessKey, GameLibraryEngine.ActiveGameKey, StringComparison.OrdinalIgnoreCase);

            Border row = new Border
            {
                Background = isPlayingNow ? new SolidColorBrush(Color.FromArgb(30, 16, 185, 129)) : DesignTokens.BrushBgInput,
                BorderBrush = isPlayingNow ? DesignTokens.BrushAccentGreen : DesignTokens.BrushBorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 6)
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Column 0: Game Title, Live Badge & Process Subtitle
            StackPanel leftSp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock
            {
                Text = "🎮 " + rec.DisplayName,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushTextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            if (isPlayingNow)
            {
                Border liveBadge = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(55, 16, 185, 129)),
                    BorderBrush = DesignTokens.BrushAccentGreen,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(8, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                liveBadge.Child = new TextBlock
                {
                    Text = "PLAYING",
                    FontSize = 8.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = DesignTokens.BrushAccentGreen
                };
                titleRow.Children.Add(liveBadge);
            }
            leftSp.Children.Add(titleRow);

            leftSp.Children.Add(new TextBlock
            {
                Text = string.Format("{0}  •  Last played: {1}", rec.ProcessKey, rec.FormatLastPlayed()),
                FontSize = 10,
                Foreground = DesignTokens.BrushTextMuted,
                Margin = new Thickness(0, 2, 0, 0)
            });
            Grid.SetColumn(leftSp, 0);
            g.Children.Add(leftSp);

            // Column 1: Played Hours
            StackPanel timeSp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
            timeSp.Children.Add(new TextBlock
            {
                Text = "PLAYED TIME",
                FontSize = 8.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushTextMuted
            });
            timeSp.Children.Add(new TextBlock
            {
                Text = rec.FormatPlaytimeShort(),
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushAccentCyan
            });
            timeSp.Children.Add(new TextBlock
            {
                Text = rec.FormatHoursSub(),
                FontSize = 9.5,
                Foreground = DesignTokens.BrushTextSecondary
            });
            Grid.SetColumn(timeSp, 1);
            g.Children.Add(timeSp);

            // Column 2: Avg FPS
            StackPanel fpsSp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
            fpsSp.Children.Add(new TextBlock
            {
                Text = "LIFETIME AVG FPS",
                FontSize = 8.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushTextMuted
            });

            double avgFps = rec.LifetimeAvgFps;
            Brush fpsBrush = DesignTokens.BrushTextSecondary;
            if (avgFps >= 60) fpsBrush = DesignTokens.BrushAccentGreen;
            else if (avgFps >= 40) fpsBrush = DesignTokens.BrushAccentCyan;
            else if (avgFps > 0) fpsBrush = DesignTokens.BrushAccentAmber;

            fpsSp.Children.Add(new TextBlock
            {
                Text = avgFps > 0 ? string.Format("{0:F0} FPS", avgFps) : "-- FPS",
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = fpsBrush
            });
            fpsSp.Children.Add(new TextBlock
            {
                Text = rec.LastSessionAvgFps > 0 ? string.Format("Last session: {0:F0} FPS", rec.LastSessionAvgFps) : "Awaiting frame data",
                FontSize = 9.5,
                Foreground = DesignTokens.BrushTextSecondary
            });
            Grid.SetColumn(fpsSp, 2);
            g.Children.Add(fpsSp);

            // Column 3: Per-Game Auto-Profile & Ignore/Remove Actions
            StackPanel actSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            string keyCopy = rec.ProcessKey;
            int fanModeCopy = rec.AutoFanMode;
            bool winKeyCopy = rec.AutoLockWinKey;
            bool hudCopy = rec.AutoShowHud;

            string fanLabel = (fanModeCopy == 1) ? "Fan: Max" : ((fanModeCopy == 0) ? "Fan: Auto" : ((fanModeCopy == 3) ? "Fan: Quiet" : "Fan: Keep"));
            Border btnGameFan = new Border
            {
                Background = (fanModeCopy != -1) ? new SolidColorBrush(Color.FromArgb(40, 0, 163, 255)) : DesignTokens.BrushBgCard,
                BorderBrush = (fanModeCopy != -1) ? DesignTokens.BrushAccentBlue : DesignTokens.BrushBorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 4, 7, 4),
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Auto-Profile Fan Mode when this game launches (Click to cycle: Keep / Auto / Max / Quiet)"
            };
            btnGameFan.Child = new TextBlock
            {
                Text = fanLabel,
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = (fanModeCopy != -1) ? DesignTokens.BrushAccentCyan : DesignTokens.BrushTextSecondary
            };
            btnGameFan.MouseDown += (s, e) =>
            {
                int nextFan = (fanModeCopy == -1) ? 0 : ((fanModeCopy == 0) ? 1 : ((fanModeCopy == 1) ? 3 : -1));
                GameLibraryEngine.UpdateGameAutoProfile(keyCopy, nextFan, winKeyCopy, hudCopy);
                RefreshGameLibraryUi(true);
            };
            actSp.Children.Add(btnGameFan);

            Border btnGameWin = new Border
            {
                Background = winKeyCopy ? new SolidColorBrush(Color.FromArgb(40, 16, 185, 129)) : DesignTokens.BrushBgCard,
                BorderBrush = winKeyCopy ? DesignTokens.BrushAccentGreen : DesignTokens.BrushBorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 4, 6, 4),
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Auto-lock Windows key while playing this game"
            };
            btnGameWin.Child = new TextBlock
            {
                Text = winKeyCopy ? "🔒 Win" : "🔓 Win",
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = winKeyCopy ? DesignTokens.BrushAccentGreen : DesignTokens.BrushTextMuted
            };
            btnGameWin.MouseDown += (s, e) =>
            {
                GameLibraryEngine.UpdateGameAutoProfile(keyCopy, fanModeCopy, !winKeyCopy, hudCopy);
                RefreshGameLibraryUi(true);
            };
            actSp.Children.Add(btnGameWin);

            Border btnGameHud = new Border
            {
                Background = hudCopy ? new SolidColorBrush(Color.FromArgb(40, 168, 85, 247)) : DesignTokens.BrushBgCard,
                BorderBrush = hudCopy ? DesignTokens.BrushAccentPurple : DesignTokens.BrushBorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 4, 6, 4),
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Auto-show In-Game HUD overlay while playing this game"
            };
            btnGameHud.Child = new TextBlock
            {
                Text = hudCopy ? "HUD: On" : "HUD: Off",
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = hudCopy ? DesignTokens.BrushAccentPurple : DesignTokens.BrushTextMuted
            };
            btnGameHud.MouseDown += (s, e) =>
            {
                GameLibraryEngine.UpdateGameAutoProfile(keyCopy, fanModeCopy, winKeyCopy, !hudCopy);
                RefreshGameLibraryUi(true);
            };
            actSp.Children.Add(btnGameHud);

            Border btnIgnore = new Border
            {
                Background = DesignTokens.BrushBgCard,
                BorderBrush = DesignTokens.BrushBorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 4, 7, 4),
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Hide & ignore this app permanently"
            };
            btnIgnore.Child = new TextBlock { Text = "🚫", FontSize = 10, Foreground = DesignTokens.BrushTextMuted };
            btnIgnore.MouseEnter += (s, e) => { btnIgnore.Background = DesignTokens.BrushBgCardHover; };
            btnIgnore.MouseLeave += (s, e) => { btnIgnore.Background = DesignTokens.BrushBgCard; };
            btnIgnore.MouseDown += (s, e) =>
            {
                GameLibraryEngine.IgnoreGame(keyCopy);
                RefreshGameLibraryUi(true);
            };
            actSp.Children.Add(btnIgnore);

            Border btnRemove = new Border
            {
                Background = DesignTokens.BrushBgCard,
                BorderBrush = DesignTokens.BrushBorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 4, 7, 4),
                Cursor = Cursors.Hand,
                ToolTip = "Remove entry from history"
            };
            btnRemove.Child = new TextBlock { Text = "✕", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = DesignTokens.BrushAccentRed };
            btnRemove.MouseEnter += (s, e) => { btnRemove.Background = DesignTokens.BrushBgCardHover; };
            btnRemove.MouseLeave += (s, e) => { btnRemove.Background = DesignTokens.BrushBgCard; };
            btnRemove.MouseDown += (s, e) =>
            {
                GameLibraryEngine.RemoveGame(keyCopy);
                RefreshGameLibraryUi(true);
            };
            actSp.Children.Add(btnRemove);

            Grid.SetColumn(actSp, 3);
            g.Children.Add(actSp);

            row.Child = g;
            return row;
        }

        private Border CreateTweakTile(string title, string initialStatus, out TextBlock statusTb, Action onClick)
        {
            Border b = new Border
            {
                Background = DesignTokens.BrushBgInput,
                BorderBrush = DesignTokens.BrushBorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(3),
                Cursor = Cursors.Hand
            };
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = DesignTokens.BrushTextPrimary
            });
            statusTb = new TextBlock
            {
                Text = initialStatus,
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = DesignTokens.BrushTextSecondary,
                Margin = new Thickness(0, 3, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            sp.Children.Add(statusTb);
            b.Child = sp;
            b.MouseEnter += (s, e) => { b.Background = DesignTokens.BrushBgCardHover; };
            b.MouseLeave += (s, e) => { b.Background = DesignTokens.BrushBgInput; };
            b.MouseDown += (s, e) => { onClick(); };
            return b;
        }

        private void RefreshSystemTweaksUi()
        {
            int curHz = SystemTweaksEngine.GetCurrentRefreshRate();
            if (lblGameRefreshRate != null && btnGameRefreshRate != null)
            {
                lblGameRefreshRate.Text = string.Format("{0} Hz (Click Toggle)", curHz);
                lblGameRefreshRate.Foreground = (curHz >= 100) ? DesignTokens.BrushAccentCyan : DesignTokens.BrushAccentAmber;
                btnGameRefreshRate.BorderBrush = (curHz >= 100) ? DesignTokens.BrushAccentCyan : DesignTokens.BrushBorderSubtle;
            }
            if (itemTrayRefreshRate != null)
            {
                itemTrayRefreshRate.Text = string.Format("🖥️ Display Hz ({0} Hz)", curHz);
            }

            if (lblGameAutoHz != null && btnGameAutoHz != null)
            {
                bool autoHz = SystemTweaksEngine.AutoHzOnPower;
                lblGameAutoHz.Text = autoHz ? "ON (60Hz Bat / Max AC)" : "OFF (Manual Hz)";
                lblGameAutoHz.Foreground = autoHz ? DesignTokens.BrushAccentGreen : DesignTokens.BrushTextSecondary;
                btnGameAutoHz.BorderBrush = autoHz ? DesignTokens.BrushAccentGreen : DesignTokens.BrushBorderSubtle;
            }

            if (lblGameNetLatency != null && btnGameNetLatency != null)
            {
                bool lowNet = SystemTweaksEngine.IsLowLatencyNetEnabled();
                lblGameNetLatency.Text = lowNet ? "Unthrottled (Gaming)" : "Windows Default";
                lblGameNetLatency.Foreground = lowNet ? DesignTokens.BrushAccentGreen : DesignTokens.BrushTextSecondary;
                btnGameNetLatency.BorderBrush = lowNet ? DesignTokens.BrushAccentGreen : DesignTokens.BrushBorderSubtle;
            }

            int boostMode = SystemTweaksEngine.QueryCpuBoostMode();
            if (lblGameBoostMode != null)
            {
                lblGameBoostMode.Text = SystemTweaksEngine.FormatBoostModeLabel(boostMode);
            }
            if (lblEcCpuBoostMode != null)
            {
                lblEcCpuBoostMode.Text = "🔥 CPU Boost Policy: " + SystemTweaksEngine.FormatBoostModeLabel(boostMode);
            }

            bool autoStart = SystemTweaksEngine.IsAutoStartEnabled();
            if (lblGameStartup != null && btnGameStartup != null)
            {
                lblGameStartup.Text = autoStart ? "ON (Silent / No UAC)" : "OFF (Manual Launch)";
                lblGameStartup.Foreground = autoStart ? DesignTokens.BrushAccentGreen : DesignTokens.BrushTextSecondary;
                btnGameStartup.BorderBrush = autoStart ? DesignTokens.BrushAccentGreen : DesignTokens.BrushBorderSubtle;
            }
            if (itemTrayAutoStart != null)
            {
                itemTrayAutoStart.Checked = autoStart;
            }
        }

    }
}