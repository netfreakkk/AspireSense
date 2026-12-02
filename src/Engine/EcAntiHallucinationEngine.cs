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
    // ==========================================
    // EC ANTI-HALLUCINATION ARBITER ENGINE
    // ==========================================
    public static class EcAntiHallucinationEngine
    {
        public static bool IsEnabled = true;
        public static int AcousticClampDuty = 35; // Default 35% duty cycle (~2,000-2,200 RPM whisper acoustic floor)
        public static int SustainedThresholdSeconds = 4; // Default 4 seconds
        public static int FailsafeTemp = 86; // 86°C emergency override
        public static bool AutoUnclampGaming = true;
        public static bool UseCustomClampDuty = false; // false = Acer OEM Mode 3, true = Custom ClampDuty %
        public static bool PowerBoostTamed = false;
        private static bool prefsLoaded = false;

        public static void LoadPreferences()
        {
            if (prefsLoaded) return;
            prefsLoaded = true;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\AspireSense"))
                {
                    if (key != null)
                    {
                        object vEn = key.GetValue("ArbiterEnabled");
                        if (vEn != null) IsEnabled = Convert.ToInt32(vEn) != 0;

                        object vDuty = key.GetValue("ArbiterClampDuty");
                        if (vDuty != null) AcousticClampDuty = Math.Max(25, Math.Min(60, Convert.ToInt32(vDuty)));

                        object vHyst = key.GetValue("ArbiterHysteresisSec");
                        if (vHyst != null) SustainedThresholdSeconds = Math.Max(1, Math.Min(15, Convert.ToInt32(vHyst)));

                        object vFail = key.GetValue("ArbiterFailsafeTemp");
                        if (vFail != null) FailsafeTemp = Math.Max(75, Math.Min(95, Convert.ToInt32(vFail)));

                        object vGame = key.GetValue("ArbiterAutoUnclampGaming");
                        if (vGame != null) AutoUnclampGaming = Convert.ToInt32(vGame) != 0;

                        object vCustom = key.GetValue("ArbiterUseCustomClamp");
                        if (vCustom != null) UseCustomClampDuty = Convert.ToInt32(vCustom) != 0;
                    }
                }
            }
            catch { }
        }

        public static void SavePreferences()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\AspireSense"))
                {
                    if (key != null)
                    {
                        key.SetValue("ArbiterEnabled", IsEnabled ? 1 : 0, RegistryValueKind.DWord);
                        key.SetValue("ArbiterClampDuty", AcousticClampDuty, RegistryValueKind.DWord);
                        key.SetValue("ArbiterHysteresisSec", SustainedThresholdSeconds, RegistryValueKind.DWord);
                        key.SetValue("ArbiterFailsafeTemp", FailsafeTemp, RegistryValueKind.DWord);
                        key.SetValue("ArbiterAutoUnclampGaming", AutoUnclampGaming ? 1 : 0, RegistryValueKind.DWord);
                        key.SetValue("ArbiterUseCustomClamp", UseCustomClampDuty ? 1 : 0, RegistryValueKind.DWord);
                    }
                }
            }
            catch { }
        }

        // Live Telemetry State
        public static double RawCpuTemp = 0;
        public static double FilteredThermalEma = 0;
        public static double HeatsinkSaturationPct = 0;
        public static int InterceptedSpikeCount = 0;
        public static int SustainedLoadDurationSec = 0;
        public static string CurrentClassifierState = "Awaiting Sensor Data...";
        public static bool IsCurrentlyClamped = false;
        public static int CurrentAppliedMode = -1;
        public static bool IsEstimatedSensor = false;

        private static int emergencySustainCounter = 0;
        private static bool isEmergencyActive = false;
        private static int gamingHoldCounter = 0;

        private static List<string> decisionLogs = new List<string>();
        private static readonly object logLock = new object();

        public static void LogDecision(string entry)
        {
            lock (logLock)
            {
                string timeStr = DateTime.Now.ToString("HH:mm:ss");
                decisionLogs.Add(string.Format("[{0}] {1}", timeStr, entry));
                if (decisionLogs.Count > 60) decisionLogs.RemoveAt(0);
            }
        }

        public static List<string> GetRecentLogs(int count)
        {
            lock (logLock)
            {
                int start = Math.Max(0, decisionLogs.Count - count);
                return decisionLogs.GetRange(start, decisionLogs.Count - start);
            }
        }

        public static void ClearLogs()
        {
            lock (logLock)
            {
                decisionLogs.Clear();
                LogDecision("Decision stream cleared by user");
            }
        }

        public static void Toggle()
        {
            IsEnabled = !IsEnabled;
            if (!IsEnabled)
            {
                IsCurrentlyClamped = false;
                CurrentAppliedMode = 0;
                emergencySustainCounter = 0;
                isEmergencyActive = false;
                gamingHoldCounter = 0;
                SustainedLoadDurationSec = 0;
                HardwareBridge.ResetToAuto();
                LogDecision("GUARD DISABLED: Manual toggle -> Restored factory EC Auto Mode");
            }
            else
            {
                CurrentAppliedMode = -1;
                emergencySustainCounter = 0;
                isEmergencyActive = false;
                gamingHoldCounter = 0;
                SustainedLoadDurationSec = 0;
                LogDecision("GUARD ENABLED: Acoustic arbiter active -> Suppressing transient micro-spikes");
            }
            SavePreferences();
        }

        public static void SetClampDuty(int duty)
        {
            AcousticClampDuty = Math.Max(25, Math.Min(60, duty));
            if (IsEnabled && IsCurrentlyClamped && UseCustomClampDuty)
            {
                CurrentAppliedMode = -1; // Force immediate re-apply
            }
            SavePreferences();
            LogDecision(string.Format("CONFIG: Acoustic clamp ceiling set to {0}% duty", AcousticClampDuty));
        }

        public static void SetUseCustomClamp(bool useCustom)
        {
            UseCustomClampDuty = useCustom;
            if (IsEnabled && IsCurrentlyClamped) CurrentAppliedMode = -1;
            SavePreferences();
            LogDecision("CONFIG: Acoustic clamp mode -> " + (useCustom ? string.Format("Custom Duty ({0}%)", AcousticClampDuty) : "OEM Silent Mode (3)"));
        }

        public static void SetHysteresisSeconds(int seconds)
        {
            SustainedThresholdSeconds = Math.Max(1, Math.Min(15, seconds));
            SavePreferences();
            LogDecision(string.Format("CONFIG: Sustained hysteresis delay set to {0} seconds", SustainedThresholdSeconds));
        }

        public static void SetFailsafeTemp(int temp)
        {
            FailsafeTemp = Math.Max(75, Math.Min(95, temp));
            SavePreferences();
            LogDecision(string.Format("CONFIG: Failsafe emergency temperature set to {0}°C", FailsafeTemp));
        }

        public static void TogglePowerBoostTamer()
        {
            try
            {
                string powercfg = System.IO.Path.Combine(Environment.SystemDirectory, "powercfg.exe");
                PowerBoostTamed = !PowerBoostTamed;
                int targetState = PowerBoostTamed ? 99 : 100;
                string argsAc = string.Format("/setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX {0}", targetState);
                string argsDc = string.Format("/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX {0}", targetState);

                ProcessStartInfo psi1 = new ProcessStartInfo(powercfg, argsAc) { CreateNoWindow = true, UseShellExecute = false };
                using (Process p1 = Process.Start(psi1))
                {
                    if (p1 != null) p1.WaitForExit(1000);
                }

                ProcessStartInfo psi2 = new ProcessStartInfo(powercfg, argsDc) { CreateNoWindow = true, UseShellExecute = false };
                using (Process p2 = Process.Start(psi2))
                {
                    if (p2 != null) p2.WaitForExit(1000);
                }

                ProcessStartInfo psiAct = new ProcessStartInfo(powercfg, "/setactive SCHEME_CURRENT") { CreateNoWindow = true, UseShellExecute = false };
                using (Process pAct = Process.Start(psiAct))
                {
                    if (pAct != null) pAct.WaitForExit(1000);
                }

                if (PowerBoostTamed)
                {
                    LogDecision("POWER TAMER: Maximum processor state set to 99% (Micro-burst overvolt eliminated)");
                }
                else
                {
                    LogDecision("POWER TAMER: Maximum processor state restored to 100% (Default Windows turbo)");
                }
            }
            catch (Exception ex)
            {
                LogDecision("POWER TAMER ERROR: " + ex.Message);
            }
        }

        public static void CheckCurrentPowerPlanState()
        {
            try
            {
                string powercfg = System.IO.Path.Combine(Environment.SystemDirectory, "powercfg.exe");
                ProcessStartInfo psi = new ProcessStartInfo(powercfg, "/query SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX")
                {
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                using (Process p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        string output = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(1000);
                        if (output.IndexOf("0x00000063", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            PowerBoostTamed = true;
                        }
                        else
                        {
                            PowerBoostTamed = false;
                        }
                    }
                }
            }
            catch { }
        }

        public static void Update(int cpuTemp, int gpuTemp, float cpuUsage, float gpuUsage, float cpuWatts, bool isGaming)
        {
            RawCpuTemp = cpuTemp;

            // 1. Calculate Physical Heatsink Thermal EMA (alpha = 0.15)
            // Models thermal inertia of physical copper heatpipes & fin stack
            if (FilteredThermalEma <= 0) FilteredThermalEma = cpuTemp;
            else FilteredThermalEma = (0.15 * cpuTemp) + (0.85 * FilteredThermalEma);

            // Physical heatsink thermal saturation (40°C = 0%, 85°C = 100%)
            HeatsinkSaturationPct = Math.Max(0.0, Math.Min(100.0, ((FilteredThermalEma - 40.0) / 45.0) * 100.0));

            // 2. Track workload sustain duration with rapid recovery when returning to idle
            // Capped accumulation prevents fans from continuing to spin fast for minutes after a task ends!
            bool isHeavyLoad = (cpuUsage >= 45.0f || gpuUsage >= 50.0f || cpuWatts >= 38.0f);
            if (isHeavyLoad)
            {
                // Upper bound: SustainedThresholdSeconds + 2
                SustainedLoadDurationSec = Math.Min(SustainedThresholdSeconds + 2, SustainedLoadDurationSec + 1);
            }
            else
            {
                // When system drops back to idle (< 25% CPU & GPU with cool heatsink), reset immediately!
                if (cpuUsage < 25.0f && gpuUsage < 25.0f && FilteredThermalEma < 70.0)
                {
                    SustainedLoadDurationSec = 0;
                }
                else if (SustainedLoadDurationSec > 0)
                {
                    SustainedLoadDurationSec--;
                }
            }

            // 3. Classify and Decide
            if (!IsEnabled)
            {
                CurrentClassifierState = "⚪ GUARD DISABLED (RAW EC FIRMWARE CONTROL)";
                if (CurrentAppliedMode != 0)
                {
                    CurrentAppliedMode = 0;
                    IsCurrentlyClamped = false;
                    HardwareBridge.ResetToAuto();
                }
                return;
            }

            // Rule 1: Emergency Thermal Failsafe (Safety First with Debounce & Cool-down Hysteresis)
            // Eliminates "fans spinning fast out of nowhere" by ignoring momentary <1s silicon spikes,
            // while instantly catching catastrophic heat (>= 94°C) or sustained heat (>= FailsafeTemp for 2+ sec).
            bool isExtremeHeat = (cpuTemp >= 94 || gpuTemp >= 88);
            bool isFailsafeThreshold = (cpuTemp >= FailsafeTemp || gpuTemp >= 85 || FilteredThermalEma >= 84.0);

            if (isExtremeHeat || isFailsafeThreshold)
            {
                emergencySustainCounter++;
            }
            else
            {
                if (emergencySustainCounter > 0) emergencySustainCounter--;
            }

            if (isEmergencyActive)
            {
                // Cool-down recovery hysteresis: require safe drop (CPU <= 74°C, GPU <= 70°C, EMA <= 72°C) before releasing Turbo!
                // Eliminates the violent 85°C <-> 86°C flapping loop.
                if (cpuTemp <= 74 && gpuTemp <= 70 && FilteredThermalEma <= 72.0)
                {
                    isEmergencyActive = false;
                    emergencySustainCounter = 0;
                    CurrentAppliedMode = 0;
                    HardwareBridge.ResetToAuto();
                    LogDecision("FAILSAFE RECOVERY: Silicon & heatsink cooled safely -> Restoring balanced curves");
                }
                else
                {
                    CurrentClassifierState = string.Format("🚨 EMERGENCY COOLDOWN ({0}°C / EMA {1:F0}°C) - TURBO HELD", cpuTemp, FilteredThermalEma);
                    IsCurrentlyClamped = false;
                    if (CurrentAppliedMode != 1)
                    {
                        CurrentAppliedMode = 1;
                        HardwareBridge.SetFanMode(1);
                    }
                    return;
                }
            }
            else if (isExtremeHeat || emergencySustainCounter >= 2)
            {
                isEmergencyActive = true;
                CurrentClassifierState = string.Format("🚨 EMERGENCY FAILSAFE ({0}°C >= {1}°C) - TURBO ENGAGED", cpuTemp, FailsafeTemp);
                IsCurrentlyClamped = false;
                if (CurrentAppliedMode != 1)
                {
                    CurrentAppliedMode = 1;
                    HardwareBridge.SetFanMode(1);
                    LogDecision(string.Format("EMERGENCY FAILSAFE: Sustained heat ({0}°C >= {1}°C) -> Fans 100% Turbo engaged", cpuTemp, FailsafeTemp));
                }
                return;
            }

            // Rule 2: Active 3D Gaming Unclamp (with Scene/Menu Hold Buffer)
            if (isGaming && AutoUnclampGaming)
            {
                gamingHoldCounter = 6; // 6-second hold buffer for loading screens, cutscenes, and pause menus
            }
            else if (gamingHoldCounter > 0)
            {
                gamingHoldCounter--;
            }

            if (gamingHoldCounter > 0 && AutoUnclampGaming)
            {
                CurrentClassifierState = (gamingHoldCounter == 6)
                    ? "🎮 3D GAMING ACTIVE - FANS UNRESTRICTED"
                    : string.Format("🎮 GAMING TRANSITION HOLD ({0}s) - AUTO CURVES HELD", gamingHoldCounter);

                if (CurrentAppliedMode != 0)
                {
                    CurrentAppliedMode = 0;
                    IsCurrentlyClamped = false;
                    HardwareBridge.ResetToAuto();
                    string details = GameTelemetryEngine.IsGameActive ?
                        string.Format("{0} ({1:F0} FPS)", GameTelemetryEngine.ActiveProcessName, GameTelemetryEngine.CurrentFps) :
                        string.Format("GPU Load {0:F0}%", gpuUsage);
                    LogDecision("GAMING DETECTED: " + details + " -> Unclamped to EC Auto curves");
                }
                return;
            }

            // Rule 3: Sustained Compute (Legitimate Render / Compile / Sustained Heavy Load)
            if (SustainedLoadDurationSec >= SustainedThresholdSeconds)
            {
                CurrentClassifierState = string.Format("🔥 SUSTAINED LOAD ({0}s >= {1}s) - ADAPTIVE COOLING", SustainedLoadDurationSec, SustainedThresholdSeconds);
                if (CurrentAppliedMode != 0)
                {
                    CurrentAppliedMode = 0;
                    IsCurrentlyClamped = false;
                    HardwareBridge.ResetToAuto();
                    LogDecision(string.Format("SUSTAINED LOAD: Sustained workload ({0}s) -> Unclamped to EC Auto curves", SustainedLoadDurationSec));
                }
                return;
            }

            // Rule 4: Desktop Browsing & Transient Micro-Burst Suppression
            // Uses physical heatsink EMA to decide:
            // If heatsink itself is hot (EMA >= 74°C), let Auto mode smoothly pull heat out.
            // If heatsink is cool (EMA < 74°C), raw silicon micro-spikes (e.g. 70°C for 500ms) are safely dampened in Silent Mode.
            if (FilteredThermalEma >= 74.0)
            {
                CurrentClassifierState = string.Format("🌡️ HEATSINK WARM (EMA {0:F0}°C) - ADAPTIVE COOLING", FilteredThermalEma);
                if (CurrentAppliedMode != 0)
                {
                    CurrentAppliedMode = 0;
                    IsCurrentlyClamped = false;
                    HardwareBridge.ResetToAuto();
                    LogDecision(string.Format("HEATSINK THERMALS: Heatsink EMA {0:F0}°C -> Auto cooling engaged", FilteredThermalEma));
                }
            }
            else
            {
                bool isTransientSpike = (cpuTemp >= 65 && cpuUsage < 40.0f);
                if (isTransientSpike)
                {
                    InterceptedSpikeCount++;
                    CurrentClassifierState = string.Format("⚡ TRANSIENT SPIKE BLOCKED ({0}°C Die / {1:F0}°C Heatsink) - {2}",
                        cpuTemp, FilteredThermalEma, UseCustomClampDuty ? (AcousticClampDuty + "% CLAMP") : "SILENT MODE");
                }
                else
                {
                    CurrentClassifierState = UseCustomClampDuty
                        ? string.Format("🛡️ BROWSING PROTECTED - CUSTOM CLAMP ({0}%)", AcousticClampDuty)
                        : "🛡️ BROWSING PROTECTED - HARDWARE SILENT MODE (3)";
                }

                int desiredClampId = UseCustomClampDuty ? (300 + AcousticClampDuty) : 3;
                if (CurrentAppliedMode != desiredClampId)
                {
                    CurrentAppliedMode = desiredClampId;
                    IsCurrentlyClamped = true;
                    if (UseCustomClampDuty)
                    {
                        HardwareBridge.SetCustomSpeed(AcousticClampDuty);
                        HardwareBridge.CurrentFanMode = 3; // Keep logical clamp state rather than locking manual slider
                    }
                    else
                    {
                        HardwareBridge.SetFanMode(3); // Native Hardware Silent Mode
                    }
                    if (isTransientSpike)
                    {
                        LogDecision(string.Format("SPIKE BLOCKED: {0}°C burst absorbed (Heatsink: {1:F0}°C) -> {2}",
                            cpuTemp, FilteredThermalEma, UseCustomClampDuty ? (AcousticClampDuty + "% Clamp") : "Mode 3 Held"));
                    }
                    else
                    {
                        LogDecision("DESKTOP BROWSING: Engaged " + (UseCustomClampDuty ? (AcousticClampDuty + "% Custom Clamp") : "EC Silent Mode (3)") + " - Fan revving suppressed");
                    }
                }
            }
        }
    }
}
