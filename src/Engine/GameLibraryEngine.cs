using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace AspireSense
{
    public class GameSessionRecord
    {
        public string ProcessKey;
        public string DisplayName;
        public long TotalSeconds;
        public double FpsSum;
        public long FpsSampleCount;
        public double LastSessionAvgFps;
        public long LastPlayedUtcTicks;
        public bool IsIgnored;

        // Per-Game Auto-Profile Rules (-1 = Keep Current, 0 = Auto, 1 = Max Turbo, 3 = Quiet)
        public int AutoFanMode = -1;
        public bool AutoLockWinKey = false;
        public bool AutoShowHud = false;

        public double LifetimeAvgFps
        {
            get
            {
                if (FpsSampleCount <= 0) return 0.0;
                return Math.Round(FpsSum / FpsSampleCount, 0);
            }
        }

        public double TotalHours
        {
            get { return TotalSeconds / 3600.0; }
        }

        public string FormatPlaytimeShort()
        {
            if (TotalSeconds < 60)
            {
                return string.Format("{0}s", TotalSeconds);
            }
            long totalMins = TotalSeconds / 60;
            long hours = totalMins / 60;
            long mins = totalMins % 60;
            if (hours <= 0)
            {
                return string.Format("{0}m", mins);
            }
            return string.Format("{0}h {1:D2}m", hours, mins);
        }

        public string FormatHoursSub()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:F1} hrs", TotalHours);
        }

        public string FormatLastPlayed()
        {
            if (LastPlayedUtcTicks <= 0) return "Unknown";
            try
            {
                DateTime local = new DateTime(LastPlayedUtcTicks, DateTimeKind.Utc).ToLocalTime();
                DateTime today = DateTime.Now.Date;
                if (local.Date == today)
                {
                    return "Today " + local.ToString("HH:mm");
                }
                if (local.Date == today.AddDays(-1))
                {
                    return "Yesterday";
                }
                return local.ToString("MMM dd, yyyy");
            }
            catch
            {
                return "Unknown";
            }
        }
    }

    // ==========================================
    // PER-GAME PLAYED HOURS & AVG FPS TRACKER
    // ==========================================
    public static class GameLibraryEngine
    {
        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool CloseHandle(IntPtr hObject);

        private static readonly object stateLock = new object();
        private static readonly Dictionary<string, GameSessionRecord> records = new Dictionary<string, GameSessionRecord>(StringComparer.OrdinalIgnoreCase);
        private static readonly string storageDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AspireSense");
        private static readonly string storageFile = Path.Combine(storageDir, "game_library.tsv");

        private static bool isInitialized = false;
        private static bool isDirty = false;
        private static int unsavedTicks = 0;

        public static bool AutoTrackGamesInBackground = true;
        public static string ActiveGameKey = "";
        public static string ActiveGameTitle = "";
        public static uint ActiveGamePid = 0;
        public static bool IsGameSessionActive = false;

        private static double currentSessionFpsSum = 0.0;
        private static long currentSessionFpsCount = 0;
        private static int activeGraceTicks = 0;
        private static int versionCounter = 0;

        public static int DataVersion
        {
            get { return versionCounter; }
        }

        public static void Initialize()
        {
            lock (stateLock)
            {
                if (isInitialized) return;
                isInitialized = true;
                LoadPreference();
                LoadFromDisk();
            }
        }

        private static void LoadPreference()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\AspireSense"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AutoTrackGameLibrary");
                        if (val != null)
                        {
                            AutoTrackGamesInBackground = Convert.ToInt32(val) != 0;
                        }
                    }
                }
            }
            catch { }
        }

        public static void ToggleBackgroundTracking()
        {
            AutoTrackGamesInBackground = !AutoTrackGamesInBackground;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\AspireSense"))
                {
                    if (key != null)
                    {
                        key.SetValue("AutoTrackGameLibrary", AutoTrackGamesInBackground ? 1 : 0, RegistryValueKind.DWord);
                    }
                }
            }
            catch { }
            versionCounter++;
        }

        public static void RecordTick(float gpuUsage, float gpuWatts)
        {
            Initialize();

            string candidateExe = "";
            string candidateTitle = "";
            uint candidatePid = 0;
            bool etwConfirmed = false;

            if (GameTelemetryEngine.IsGameActive)
            {
                candidateExe = GameTelemetryEngine.ActiveProcessName;
                candidatePid = GameTelemetryEngine.ActiveProcessId;
                etwConfirmed = true;
            }
            else if (AutoTrackGamesInBackground)
            {
                GetForegroundProcessInfo(out candidatePid, out candidateExe, out candidateTitle);
            }

            bool isValidGame = false;
            if (!string.IsNullOrEmpty(candidateExe) && !IsNonGameProcess(candidateExe))
            {
                if (etwConfirmed)
                {
                    isValidGame = true;
                }
                else if (gpuUsage >= 35.0f || gpuWatts >= 25.0f)
                {
                    isValidGame = true;
                }
            }

            if (isValidGame && string.IsNullOrEmpty(candidateTitle) && candidatePid != 0)
            {
                uint fgPid;
                string fgExe, fgTitle;
                GetForegroundProcessInfo(out fgPid, out fgExe, out fgTitle);
                if (fgPid == candidatePid || string.Equals(fgExe, candidateExe, StringComparison.OrdinalIgnoreCase))
                {
                    candidateTitle = fgTitle;
                }
            }

            lock (stateLock)
            {
                string normalizedKey = NormalizeKey(candidateExe);
                GameSessionRecord existing;
                if (isValidGame && records.TryGetValue(normalizedKey, out existing) && existing.IsIgnored)
                {
                    isValidGame = false;
                }

                if (isValidGame)
                {
                    activeGraceTicks = 4; // 4s grace for brief alt-tabs or transitions

                    if (!string.Equals(ActiveGameKey, normalizedKey, StringComparison.OrdinalIgnoreCase))
                    {
                        FinalizeCurrentSessionInternal();
                        ActiveGameKey = normalizedKey;
                        ActiveGamePid = candidatePid;
                        currentSessionFpsSum = 0.0;
                        currentSessionFpsCount = 0;
                    }

                    IsGameSessionActive = true;

                    GameSessionRecord rec;
                    if (!records.TryGetValue(normalizedKey, out rec))
                    {
                        rec = new GameSessionRecord
                        {
                            ProcessKey = normalizedKey,
                            DisplayName = FormatGameName(candidateExe, candidateTitle),
                            TotalSeconds = 0,
                            FpsSum = 0.0,
                            FpsSampleCount = 0,
                            LastSessionAvgFps = 0.0,
                            LastPlayedUtcTicks = DateTime.UtcNow.Ticks,
                            IsIgnored = false
                        };
                        records[normalizedKey] = rec;
                    }
                    else if (!string.IsNullOrEmpty(candidateTitle))
                    {
                        string betterTitle = FormatGameName(candidateExe, candidateTitle);
                        if (!string.IsNullOrEmpty(betterTitle) && betterTitle.Length >= 3)
                        {
                            rec.DisplayName = betterTitle;
                        }
                    }

                    ActiveGameTitle = rec.DisplayName;
                    rec.TotalSeconds++;
                    rec.LastPlayedUtcTicks = DateTime.UtcNow.Ticks;

                    // Record valid gameplay FPS (excludes idle 0 FPS & >260 FPS static loading screens)
                    if (GameTelemetryEngine.IsEtwActive &&
                        string.Equals(NormalizeKey(GameTelemetryEngine.ActiveProcessName), normalizedKey, StringComparison.OrdinalIgnoreCase))
                    {
                        double fps = GameTelemetryEngine.CurrentFps;
                        if (fps >= 5.0 && fps <= 260.0)
                        {
                            rec.FpsSum += fps;
                            rec.FpsSampleCount++;
                            currentSessionFpsSum += fps;
                            currentSessionFpsCount++;
                            rec.LastSessionAvgFps = Math.Round(currentSessionFpsSum / currentSessionFpsCount, 0);
                        }
                    }

                    isDirty = true;
                    unsavedTicks++;
                    versionCounter++;

                    if (unsavedTicks >= 30)
                    {
                        unsavedTicks = 0;
                        SaveToDiskInternal();
                    }
                }
                else
                {
                    if (activeGraceTicks > 0)
                    {
                        activeGraceTicks--;
                    }
                    else if (IsGameSessionActive)
                    {
                        FinalizeCurrentSessionInternal();
                        if (isDirty)
                        {
                            SaveToDiskInternal();
                        }
                        versionCounter++;
                    }
                }
            }
        }

        private static void FinalizeCurrentSessionInternal()
        {
            if (!string.IsNullOrEmpty(ActiveGameKey))
            {
                GameSessionRecord rec;
                if (records.TryGetValue(ActiveGameKey, out rec) && currentSessionFpsCount > 0)
                {
                    rec.LastSessionAvgFps = Math.Round(currentSessionFpsSum / currentSessionFpsCount, 0);
                    isDirty = true;
                }
            }
            ActiveGameKey = "";
            ActiveGameTitle = "";
            ActiveGamePid = 0;
            IsGameSessionActive = false;
            currentSessionFpsSum = 0.0;
            currentSessionFpsCount = 0;
        }

        public static List<GameSessionRecord> GetVisibleGames()
        {
            Initialize();
            lock (stateLock)
            {
                List<GameSessionRecord> list = new List<GameSessionRecord>();
                foreach (GameSessionRecord rec in records.Values)
                {
                    if (rec.IsIgnored) continue;
                    // Clone snapshot so UI renders safely without holding locks
                    list.Add(new GameSessionRecord
                    {
                        ProcessKey = rec.ProcessKey,
                        DisplayName = rec.DisplayName,
                        TotalSeconds = rec.TotalSeconds,
                        FpsSum = rec.FpsSum,
                        FpsSampleCount = rec.FpsSampleCount,
                        LastSessionAvgFps = rec.LastSessionAvgFps,
                        LastPlayedUtcTicks = rec.LastPlayedUtcTicks,
                        IsIgnored = rec.IsIgnored,
                        AutoFanMode = rec.AutoFanMode,
                        AutoLockWinKey = rec.AutoLockWinKey,
                        AutoShowHud = rec.AutoShowHud
                    });
                }

                list.Sort(delegate(GameSessionRecord a, GameSessionRecord b)
                {
                    bool aActive = IsGameSessionActive && string.Equals(a.ProcessKey, ActiveGameKey, StringComparison.OrdinalIgnoreCase);
                    bool bActive = IsGameSessionActive && string.Equals(b.ProcessKey, ActiveGameKey, StringComparison.OrdinalIgnoreCase);
                    if (aActive != bActive) return aActive ? -1 : 1;
                    return b.LastPlayedUtcTicks.CompareTo(a.LastPlayedUtcTicks);
                });

                return list;
            }
        }

        public static GameSessionRecord GetProfileCopy(string processKey)
        {
            if (string.IsNullOrEmpty(processKey)) return null;
            lock (stateLock)
            {
                GameSessionRecord rec;
                if (records.TryGetValue(processKey, out rec))
                {
                    return new GameSessionRecord
                    {
                        ProcessKey = rec.ProcessKey,
                        DisplayName = rec.DisplayName,
                        AutoFanMode = rec.AutoFanMode,
                        AutoLockWinKey = rec.AutoLockWinKey,
                        AutoShowHud = rec.AutoShowHud
                    };
                }
            }
            return null;
        }

        public static void UpdateGameAutoProfile(string processKey, int autoFanMode, bool autoLockWinKey, bool autoShowHud)
        {
            if (string.IsNullOrEmpty(processKey)) return;
            lock (stateLock)
            {
                GameSessionRecord rec;
                if (records.TryGetValue(processKey, out rec))
                {
                    rec.AutoFanMode = autoFanMode;
                    rec.AutoLockWinKey = autoLockWinKey;
                    rec.AutoShowHud = autoShowHud;
                    isDirty = true;
                    SaveToDiskInternal();
                    versionCounter++;
                }
            }
        }

        public static void IgnoreGame(string processKey)
        {
            if (string.IsNullOrEmpty(processKey)) return;
            lock (stateLock)
            {
                GameSessionRecord rec;
                if (records.TryGetValue(processKey, out rec))
                {
                    rec.IsIgnored = true;
                    if (string.Equals(ActiveGameKey, processKey, StringComparison.OrdinalIgnoreCase))
                    {
                        FinalizeCurrentSessionInternal();
                    }
                    isDirty = true;
                    SaveToDiskInternal();
                    versionCounter++;
                }
            }
        }

        public static void RemoveGame(string processKey)
        {
            if (string.IsNullOrEmpty(processKey)) return;
            lock (stateLock)
            {
                if (records.Remove(processKey))
                {
                    if (string.Equals(ActiveGameKey, processKey, StringComparison.OrdinalIgnoreCase))
                    {
                        FinalizeCurrentSessionInternal();
                    }
                    isDirty = true;
                    SaveToDiskInternal();
                    versionCounter++;
                }
            }
        }

        public static void ClearHistory()
        {
            lock (stateLock)
            {
                // Preserve ignored entries so blocked non-game apps stay ignored
                List<string> toRemove = new List<string>();
                foreach (KeyValuePair<string, GameSessionRecord> kv in records)
                {
                    if (!kv.Value.IsIgnored)
                    {
                        toRemove.Add(kv.Key);
                    }
                }
                foreach (string k in toRemove)
                {
                    records.Remove(k);
                }
                FinalizeCurrentSessionInternal();
                isDirty = true;
                SaveToDiskInternal();
                versionCounter++;
            }
        }

        public static void Save()
        {
            lock (stateLock)
            {
                if (!isInitialized) return;
                FinalizeCurrentSessionInternal();
                if (isDirty)
                {
                    SaveToDiskInternal();
                }
            }
        }

        private static void LoadFromDisk()
        {
            try
            {
                if (!File.Exists(storageFile)) return;
                string[] lines = File.ReadAllLines(storageFile, Encoding.UTF8);
                foreach (string line in lines)
                {
                    if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length < 8) continue;

                    string key = NormalizeKey(parts[0]);
                    if (string.IsNullOrEmpty(key)) continue;

                    long totalSec = 0;
                    double fpsSum = 0.0;
                    long sampleCnt = 0;
                    double lastAvg = 0.0;
                    long lastTicks = 0;
                    bool ignored = false;

                    long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out totalSec);
                    double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out fpsSum);
                    long.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out sampleCnt);
                    double.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out lastAvg);
                    long.TryParse(parts[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out lastTicks);
                    ignored = (parts[7] == "1" || parts[7].Equals("true", StringComparison.OrdinalIgnoreCase));

                    int autoFan = -1;
                    bool autoWin = false;
                    bool autoHud = false;
                    if (parts.Length >= 11)
                    {
                        int.TryParse(parts[8], NumberStyles.Integer, CultureInfo.InvariantCulture, out autoFan);
                        autoWin = (parts[9] == "1" || parts[9].Equals("true", StringComparison.OrdinalIgnoreCase));
                        autoHud = (parts[10] == "1" || parts[10].Equals("true", StringComparison.OrdinalIgnoreCase));
                    }

                    records[key] = new GameSessionRecord
                    {
                        ProcessKey = key,
                        DisplayName = parts[1],
                        TotalSeconds = Math.Max(0, totalSec),
                        FpsSum = Math.Max(0.0, fpsSum),
                        FpsSampleCount = Math.Max(0, sampleCnt),
                        LastSessionAvgFps = Math.Max(0.0, lastAvg),
                        LastPlayedUtcTicks = lastTicks,
                        IsIgnored = ignored,
                        AutoFanMode = autoFan,
                        AutoLockWinKey = autoWin,
                        AutoShowHud = autoHud
                    };
                }
            }
            catch { }
        }

        private static void SaveToDiskInternal()
        {
            try
            {
                if (!Directory.Exists(storageDir))
                {
                    Directory.CreateDirectory(storageDir);
                }

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# AspireSense Game Library (Key\tName\tSeconds\tFpsSum\tSamples\tLastAvg\tLastTicks\tIgnored\tAutoFan\tAutoWinKey\tAutoHud)");
                foreach (GameSessionRecord rec in records.Values)
                {
                    string safeName = SanitizeField(rec.DisplayName);
                    string safeKey = SanitizeField(rec.ProcessKey);
                    sb.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3:F2}\t{4}\t{5:F0}\t{6}\t{7}\t{8}\t{9}\t{10}",
                        safeKey, safeName, rec.TotalSeconds, rec.FpsSum, rec.FpsSampleCount,
                        rec.LastSessionAvgFps, rec.LastPlayedUtcTicks, rec.IsIgnored ? "1" : "0",
                        rec.AutoFanMode, rec.AutoLockWinKey ? "1" : "0", rec.AutoShowHud ? "1" : "0");
                    sb.AppendLine();
                }

                string tmpFile = storageFile + ".tmp";
                File.WriteAllText(tmpFile, sb.ToString(), Encoding.UTF8);
                if (File.Exists(storageFile))
                {
                    File.Replace(tmpFile, storageFile, null);
                }
                else
                {
                    File.Move(tmpFile, storageFile);
                }
                isDirty = false;
            }
            catch
            {
                try
                {
                    // Fallback direct write if File.Replace fails across filesystems
                    StringBuilder sb = new StringBuilder();
                    foreach (GameSessionRecord rec in records.Values)
                    {
                        sb.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3:F2}\t{4}\t{5:F0}\t{6}\t{7}\t{8}\t{9}\t{10}",
                            SanitizeField(rec.ProcessKey), SanitizeField(rec.DisplayName), rec.TotalSeconds,
                            rec.FpsSum, rec.FpsSampleCount, rec.LastSessionAvgFps, rec.LastPlayedUtcTicks, rec.IsIgnored ? "1" : "0",
                            rec.AutoFanMode, rec.AutoLockWinKey ? "1" : "0", rec.AutoShowHud ? "1" : "0");
                        sb.AppendLine();
                    }
                    File.WriteAllText(storageFile, sb.ToString(), Encoding.UTF8);
                    isDirty = false;
                }
                catch { }
            }
        }

        private static string SanitizeField(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        private static string NormalizeKey(string exeName)
        {
            if (string.IsNullOrEmpty(exeName)) return "";
            string name = Path.GetFileName(exeName.Trim());
            return name.ToLowerInvariant();
        }

        private static void GetForegroundProcessInfo(out uint pid, out string exeName, out string windowTitle)
        {
            pid = 0;
            exeName = "";
            windowTitle = "";
            try
            {
                IntPtr fgHwnd = GetForegroundWindow();
                if (fgHwnd == IntPtr.Zero) return;

                GetWindowThreadProcessId(fgHwnd, out pid);
                if (pid == 0) return;

                StringBuilder titleSb = new StringBuilder(256);
                if (GetWindowText(fgHwnd, titleSb, titleSb.Capacity) > 0)
                {
                    windowTitle = titleSb.ToString().Trim();
                }

                IntPtr hProc = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
                if (hProc != IntPtr.Zero)
                {
                    try
                    {
                        StringBuilder pathSb = new StringBuilder(1024);
                        int size = pathSb.Capacity;
                        if (QueryFullProcessImageName(hProc, 0, pathSb, ref size))
                        {
                            exeName = Path.GetFileName(pathSb.ToString());
                        }
                    }
                    finally
                    {
                        CloseHandle(hProc);
                    }
                }

                if (string.IsNullOrEmpty(exeName))
                {
                    using (Process p = Process.GetProcessById((int)pid))
                    {
                        exeName = p.ProcessName + ".exe";
                    }
                }
            }
            catch { }
        }

        private static string FormatGameName(string exeName, string windowTitle)
        {
            if (!string.IsNullOrEmpty(windowTitle))
            {
                string t = windowTitle.Trim();
                string low = t.ToLowerInvariant();
                if (t.Length >= 3 && t.Length <= 48 &&
                    !low.Contains("unrealwindow") &&
                    !low.Contains("unitywnd") &&
                    low != "game" &&
                    low != "window")
                {
                    return t;
                }
            }

            if (string.IsNullOrEmpty(exeName)) return "Unknown Game";
            string baseName = Path.GetFileNameWithoutExtension(exeName);
            string[] suffixes = new string[] { "-Win64-Shipping", "-WinGDK-Shipping", "_Win64_Shipping", "_BE", "_EAC", "_x64", "-x64" };
            foreach (string suf in suffixes)
            {
                if (baseName.EndsWith(suf, StringComparison.OrdinalIgnoreCase))
                {
                    baseName = baseName.Substring(0, baseName.Length - suf.Length);
                    break;
                }
            }

            baseName = baseName.Replace('_', ' ').Replace('-', ' ').Trim();
            if (string.IsNullOrEmpty(baseName)) return exeName;

            // Insert spaces on camelCase transitions (e.g., TheCrewMotorfest -> The Crew Motorfest)
            StringBuilder formatted = new StringBuilder();
            for (int i = 0; i < baseName.Length; i++)
            {
                char c = baseName[i];
                if (i > 0 && char.IsUpper(c) && char.IsLower(baseName[i - 1]))
                {
                    formatted.Append(' ');
                }
                formatted.Append(c);
            }
            return formatted.ToString();
        }

        private static bool IsNonGameProcess(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            string low = name.ToLowerInvariant();
            return low.Contains("explorer") ||
                   low.Contains("taskmgr") ||
                   low.Contains("aspiresense") ||
                   low.Contains("firefox") ||
                   low.Contains("chrome") ||
                   low.Contains("msedge") ||
                   low.Contains("brave") ||
                   low.Contains("opera") ||
                   low.Contains("vivaldi") ||
                   low.Contains("discord") ||
                   low.Contains("slack") ||
                   low.Contains("teams") ||
                   low.Contains("spotify") ||
                   low.Contains("steam") ||
                   low.Contains("epicgameslauncher") ||
                   low.Contains("ubisoftgamelauncher") ||
                   low.Contains("uplaywebcore") ||
                   low.Contains("eadesktop") ||
                   low.Contains("battle.net") ||
                   low.Contains("riotclient") ||
                   low.Contains("belauncher") ||
                   low.Contains("easyanticheat") ||
                   low.Contains("gameoverlayui") ||
                   low.Contains("nvidia") ||
                   low.Contains("nvcontainer") ||
                   low.Contains("code.exe") ||
                   low.Contains("devenv") ||
                   low.Contains("antigravity") ||
                   low.Contains("windowsterminal") ||
                   low.Contains("cmd.exe") ||
                   low.Contains("powershell") ||
                   low.Contains("conhost") ||
                   low.Contains("openconsole") ||
                   low.Contains("searchhost") ||
                   low.Contains("textinputhost") ||
                   low.Contains("shellexperiencehost") ||
                   low.Contains("startmenuexperiencehost") ||
                   low.Contains("applicationframehost") ||
                   low.Contains("gamebar") ||
                   low.Contains("xbox") ||
                   low.Contains("systemsettings") ||
                   low.Contains("lockapp") ||
                   low.Contains("dwm") ||
                   low.Contains("obs64") ||
                   low.Contains("vlc") ||
                   low.Contains("python");
        }
    }
}
