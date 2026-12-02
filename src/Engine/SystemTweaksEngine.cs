using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace AspireSense
{
    // ==========================================
    // SYSTEM TWEAKS, HOOKS, DISPLAY HZ & POWER ENGINE
    // ==========================================
    public static class SystemTweaksEngine
    {
        // --- 1. Low-Level Keyboard Hook (Real Win-Key Lock) ---
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int VK_LWIN = 0x5B;
        private const int VK_RWIN = 0x5C;

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        private static LowLevelKeyboardProc kbHookCallback = HookCallback;
        private static IntPtr kbHookHandle = IntPtr.Zero;
        public static bool IsWinKeyLocked = false;

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        public static void SetWinKeyLock(bool enable)
        {
            IsWinKeyLocked = enable;
            try
            {
                if (enable)
                {
                    if (kbHookHandle == IntPtr.Zero)
                    {
                        using (Process curProc = Process.GetCurrentProcess())
                        using (ProcessModule curMod = curProc.MainModule)
                        {
                            IntPtr hMod = GetModuleHandle(curMod != null ? curMod.ModuleName : null);
                            kbHookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, kbHookCallback, hMod, 0);
                        }
                    }
                }
                else
                {
                    if (kbHookHandle != IntPtr.Zero)
                    {
                        UnhookWindowsHookEx(kbHookHandle);
                        kbHookHandle = IntPtr.Zero;
                    }
                }
            }
            catch { }
        }

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && IsWinKeyLocked)
            {
                int msg = wParam.ToInt32();
                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    KBDLLHOOKSTRUCT info = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                    if (info.vkCode == VK_LWIN || info.vkCode == VK_RWIN)
                    {
                        return new IntPtr(1);
                    }
                }
            }
            return CallNextHookEx(kbHookHandle, nCode, wParam, lParam);
        }

        // --- 2. Windows Task Scheduler Silent Auto-Start (Zero UAC Prompt) ---
        private const string StartupTaskName = "AspireSenseAutoStart";

        public static bool IsAutoStartEnabled()
        {
            try
            {
                string schtasks = System.IO.Path.Combine(Environment.SystemDirectory, "schtasks.exe");
                ProcessStartInfo psi = new ProcessStartInfo(schtasks, "/query /tn \"" + StartupTaskName + "\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (Process p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        p.WaitForExit(1500);
                        return p.ExitCode == 0;
                    }
                }
            }
            catch { }
            return false;
        }

        public static bool SetAutoStart(bool enable)
        {
            try
            {
                string schtasks = System.IO.Path.Combine(Environment.SystemDirectory, "schtasks.exe");
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                string args = enable
                    ? string.Format("/create /tn \"{0}\" /tr \"\\\"{1}\\\" --minimized\" /sc onlogon /rl highest /f", StartupTaskName, exePath)
                    : string.Format("/delete /tn \"{0}\" /f", StartupTaskName);

                ProcessStartInfo psi = new ProcessStartInfo(schtasks, args)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (Process p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        p.WaitForExit(2500);
                        return p.ExitCode == 0;
                    }
                }
            }
            catch { }
            return false;
        }

        // --- 3. Display Refresh Rate Switcher & Auto-Hz on Power ---
        private const int ENUM_CURRENT_SETTINGS = -1;
        private const int CDS_UPDATEREGISTRY = 0x00000001;
        private const int DISP_CHANGE_SUCCESSFUL = 0;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;
            public ushort dmSpecVersion;
            public ushort dmDriverVersion;
            public ushort dmSize;
            public ushort dmDriverExtra;
            public uint dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public uint dmDisplayOrientation;
            public uint dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;
            public ushort dmLogPixels;
            public uint dmBitsPerPel;
            public uint dmPelsWidth;
            public uint dmPelsHeight;
            public uint dmDisplayFlags;
            public uint dmDisplayFrequency;
            public uint dmICMMethod;
            public uint dmICMIntent;
            public uint dmMediaType;
            public uint dmDitherType;
            public uint dmReserved1;
            public uint dmReserved2;
            public uint dmPanningWidth;
            public uint dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int ChangeDisplaySettingsEx(string lpszDeviceName, ref DEVMODE lpDevMode, IntPtr hwnd, uint dwflags, IntPtr lParam);

        public static bool AutoHzOnPower = false;
        private static bool autoHzLoaded = false;
        private static int lastAutoPowerState = -1; // -1=unknown, 0=battery, 1=AC

        public static void LoadPreferences()
        {
            if (autoHzLoaded) return;
            autoHzLoaded = true;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\AspireSense"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AutoHzOnPower");
                        if (val != null) AutoHzOnPower = Convert.ToInt32(val) != 0;
                    }
                }
            }
            catch { }
        }

        public static void SetAutoHzOnPower(bool enable)
        {
            AutoHzOnPower = enable;
            lastAutoPowerState = -1;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\AspireSense"))
                {
                    if (key != null) key.SetValue("AutoHzOnPower", enable ? 1 : 0, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        public static int GetCurrentRefreshRate()
        {
            try
            {
                DEVMODE dm = new DEVMODE();
                dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
                if (EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm))
                {
                    return (int)dm.dmDisplayFrequency;
                }
            }
            catch { }
            return 60;
        }

        public static List<int> GetAvailableRefreshRatesForCurrentRes()
        {
            List<int> rates = new List<int>();
            try
            {
                DEVMODE cur = new DEVMODE();
                cur.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
                if (!EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref cur)) return rates;

                DEVMODE mode = new DEVMODE();
                mode.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
                int i = 0;
                while (EnumDisplaySettings(null, i++, ref mode))
                {
                    if (mode.dmPelsWidth == cur.dmPelsWidth &&
                        mode.dmPelsHeight == cur.dmPelsHeight &&
                        mode.dmBitsPerPel == cur.dmBitsPerPel)
                    {
                        int hz = (int)mode.dmDisplayFrequency;
                        if (hz >= 40 && !rates.Contains(hz))
                        {
                            rates.Add(hz);
                        }
                    }
                }
                rates.Sort();
            }
            catch { }
            return rates;
        }

        public static bool SetRefreshRate(int targetHz)
        {
            try
            {
                DEVMODE dm = new DEVMODE();
                dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
                if (!EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm)) return false;
                if ((int)dm.dmDisplayFrequency == targetHz) return true;

                dm.dmDisplayFrequency = (uint)targetHz;
                dm.dmFields = 0x00400000; // DM_DISPLAYFREQUENCY
                int res = ChangeDisplaySettingsEx(null, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero);
                return res == DISP_CHANGE_SUCCESSFUL;
            }
            catch { return false; }
        }

        public static int ToggleRefreshRate()
        {
            int cur = GetCurrentRefreshRate();
            List<int> rates = GetAvailableRefreshRatesForCurrentRes();
            if (rates.Count <= 1) return cur;

            int minHz = rates[0];
            int maxHz = rates[rates.Count - 1];
            int target = (cur > minHz + 5) ? minHz : maxHz;
            if (SetRefreshRate(target)) return target;
            return cur;
        }

        public static void EvaluateAutoHz(bool isAcPlugged)
        {
            LoadPreferences();
            if (!AutoHzOnPower) return;

            int state = isAcPlugged ? 1 : 0;
            if (state == lastAutoPowerState) return;
            lastAutoPowerState = state;

            List<int> rates = GetAvailableRefreshRatesForCurrentRes();
            if (rates.Count <= 1) return;

            int target = isAcPlugged ? rates[rates.Count - 1] : rates[0];
            if (GetCurrentRefreshRate() != target)
            {
                if (SetRefreshRate(target))
                {
                    EcAntiHallucinationEngine.LogDecision(string.Format("AUTO DISPLAY HZ: {0} -> Switched panel to {1} Hz",
                        isAcPlugged ? "AC Connected" : "On Battery", target));
                }
            }
        }

        // --- 4. True Standby Memory Purge (NtSetSystemInformation) ---
        private const int SystemMemoryListInformation = 80;
        private const int MemoryPurgeStandbyList = 4;
        private const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
        private const uint TOKEN_QUERY = 0x0008;
        private const uint SE_PRIVILEGE_ENABLED = 0x00000002;

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct TOKEN_PRIVILEGES
        {
            public uint PrivilegeCount;
            public LUID Luid;
            public uint Attributes;
        }

        [DllImport("ntdll.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int NtSetSystemInformation(int SystemInformationClass, ref int SystemInformation, int SystemInformationLength);

        [DllImport("advapi32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool LookupPrivilegeValue(string lpSystemName, string lpName, out LUID lpLuid);

        [DllImport("advapi32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool AdjustTokenPrivileges(IntPtr TokenHandle, bool DisableAllPrivileges, ref TOKEN_PRIVILEGES NewState, uint BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool CloseHandle(IntPtr hObject);

        public static bool PurgeStandbyMemory()
        {
            IntPtr hToken = IntPtr.Zero;
            try
            {
                if (OpenProcessToken(Process.GetCurrentProcess().Handle, TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out hToken))
                {
                    LUID luid;
                    if (LookupPrivilegeValue(null, "SeProfileSingleProcessPrivilege", out luid))
                    {
                        TOKEN_PRIVILEGES tp = new TOKEN_PRIVILEGES();
                        tp.PrivilegeCount = 1;
                        tp.Luid = luid;
                        tp.Attributes = SE_PRIVILEGE_ENABLED;
                        AdjustTokenPrivileges(hToken, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
                    }
                }

                int cmd = MemoryPurgeStandbyList;
                int status = NtSetSystemInformation(SystemMemoryListInformation, ref cmd, Marshal.SizeOf(typeof(int)));
                return status == 0;
            }
            catch { return false; }
            finally
            {
                if (hToken != IntPtr.Zero) CloseHandle(hToken);
            }
        }

        // --- 5. CPU Boost Mode (PERFBOOSTMODE) & Dynamic Power Plan ---
        // 0 = Disabled, 2 = Aggressive, 4 = Efficient Enabled
        public static int QueryCpuBoostMode()
        {
            try
            {
                string powercfg = System.IO.Path.Combine(Environment.SystemDirectory, "powercfg.exe");
                ProcessStartInfo psi = new ProcessStartInfo(powercfg, "/query SCHEME_CURRENT SUB_PROCESSOR PERFBOOSTMODE")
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
                        int acIdx = output.LastIndexOf("Current AC Power Setting Index:", StringComparison.OrdinalIgnoreCase);
                        if (acIdx >= 0)
                        {
                            string sub = output.Substring(acIdx);
                            if (sub.IndexOf("0x00000000", StringComparison.OrdinalIgnoreCase) >= 0) return 0;
                            if (sub.IndexOf("0x00000004", StringComparison.OrdinalIgnoreCase) >= 0) return 4;
                            if (sub.IndexOf("0x00000002", StringComparison.OrdinalIgnoreCase) >= 0) return 2;
                        }
                    }
                }
            }
            catch { }
            return 2;
        }

        public static int CycleCpuBoostMode()
        {
            int cur = QueryCpuBoostMode();
            int next = (cur == 2) ? 4 : ((cur == 4) ? 0 : 2);
            try
            {
                string powercfg = System.IO.Path.Combine(Environment.SystemDirectory, "powercfg.exe");
                RunPowerCfg(powercfg, string.Format("/setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PERFBOOSTMODE {0}", next));
                RunPowerCfg(powercfg, string.Format("/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR PERFBOOSTMODE {0}", next));
                RunPowerCfg(powercfg, "/setactive SCHEME_CURRENT");
                EcAntiHallucinationEngine.LogDecision("CPU BOOST MODE: Switched to " + FormatBoostModeLabel(next));
                return next;
            }
            catch { return cur; }
        }

        public static string FormatBoostModeLabel(int mode)
        {
            if (mode == 0) return "Disabled (Cool & Quiet)";
            if (mode == 4) return "Efficient Enabled (Balanced)";
            return "Aggressive (Max Turbo)";
        }

        public static void ActivateBestPerformanceScheme()
        {
            try
            {
                string powercfg = System.IO.Path.Combine(Environment.SystemDirectory, "powercfg.exe");
                ProcessStartInfo psi = new ProcessStartInfo(powercfg, "/list")
                {
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                string targetGuid = "381b4222-f694-41f0-9685-ff5bb260df2e"; // Balanced fallback
                using (Process p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        string output = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(1000);
                        string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        foreach (string line in lines)
                        {
                            if (line.IndexOf("High performance", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                line.IndexOf("Ultimate Performance", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                int gStart = line.IndexOf(": ");
                                if (gStart >= 0 && line.Length >= gStart + 38)
                                {
                                    targetGuid = line.Substring(gStart + 2, 36).Trim();
                                    break;
                                }
                            }
                        }
                    }
                }
                RunPowerCfg(powercfg, "/setactive " + targetGuid);
            }
            catch { }
        }

        private static void RunPowerCfg(string powercfg, string args)
        {
            ProcessStartInfo psi = new ProcessStartInfo(powercfg, args)
            {
                CreateNoWindow = true,
                UseShellExecute = false
            };
            using (Process p = Process.Start(psi))
            {
                if (p != null) p.WaitForExit(1000);
            }
        }

        // --- 6. Low-Latency Gaming Network Optimization ---
        private const string MultimediaRegPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";

        public static bool IsLowLatencyNetEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(MultimediaRegPath))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("NetworkThrottlingIndex");
                        if (val != null)
                        {
                            uint nti = unchecked((uint)Convert.ToInt32(val));
                            return nti == 0xFFFFFFFF;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        public static bool ToggleLowLatencyNetwork()
        {
            bool target = !IsLowLatencyNetEnabled();
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(MultimediaRegPath, true))
                {
                    if (key != null)
                    {
                        if (target)
                        {
                            key.SetValue("NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord);
                            key.SetValue("SystemResponsiveness", 0, RegistryValueKind.DWord);
                        }
                        else
                        {
                            key.SetValue("NetworkThrottlingIndex", 10, RegistryValueKind.DWord);
                            key.SetValue("SystemResponsiveness", 20, RegistryValueKind.DWord);
                        }
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static void Cleanup()
        {
            SetWinKeyLock(false);
        }

        // --- 7. Synthesized Futuristic Turbine Spool Sound (Zero External Asset Files) ---
        private static byte[] cachedMaxTurboWav = null;

        public static void PlayMaxTurboSound()
        {
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                try
                {
                    if (cachedMaxTurboWav == null)
                    {
                        cachedMaxTurboWav = BuildMaxTurboWav();
                    }
                    using (MemoryStream ms = new MemoryStream(cachedMaxTurboWav))
                    using (SoundPlayer player = new SoundPlayer(ms))
                    {
                        player.PlaySync();
                    }
                }
                catch { }
            });
        }

        private static byte[] BuildMaxTurboWav()
        {
            const int sampleRate = 44100;
            const double durationSec = 0.72;
            int numSamples = (int)(sampleRate * durationSec);
            int dataBytes = numSamples * 2;
            byte[] wav = new byte[44 + dataBytes];

            // RIFF/WAV PCM header (44100 Hz, 16-bit Mono)
            WriteAscii(wav, 0, "RIFF");
            WriteInt32(wav, 4, 36 + dataBytes);
            WriteAscii(wav, 8, "WAVE");
            WriteAscii(wav, 12, "fmt ");
            WriteInt32(wav, 16, 16);
            WriteInt16(wav, 20, 1);
            WriteInt16(wav, 22, 1);
            WriteInt32(wav, 24, sampleRate);
            WriteInt32(wav, 28, sampleRate * 2);
            WriteInt16(wav, 32, 2);
            WriteInt16(wav, 34, 16);
            WriteAscii(wav, 36, "data");
            WriteInt32(wav, 40, dataBytes);

            // Clean futuristic cockpit boost chime (ascending A-major arpeggio + smooth high turbine shimmer)
            double sweepPhase = 0.0;
            double twoPiOverSr = (2.0 * Math.PI) / sampleRate;

            for (int i = 0; i < numSamples; i++)
            {
                double t = i / (double)sampleRate;

                // Note 1: A4 (440 Hz) at 0.00s
                double n1 = Math.Exp(-t / 0.18) * (0.65 * Math.Sin(2.0 * Math.PI * 440.0 * t) + 0.15 * Math.Sin(2.0 * Math.PI * 880.0 * t));

                // Note 2: E5 (659.25 Hz) at 0.07s
                double t2 = t - 0.07;
                double n2 = (t2 > 0.0)
                    ? Math.Exp(-t2 / 0.20) * (1.0 - Math.Exp(-t2 / 0.005)) * (0.62 * Math.Sin(2.0 * Math.PI * 659.25 * t2) + 0.14 * Math.Sin(2.0 * Math.PI * 1318.51 * t2))
                    : 0.0;

                // Note 3: A5 (880 Hz) + crystalline fifth shimmer at 0.15s
                double t3 = t - 0.15;
                double n3 = (t3 > 0.0)
                    ? Math.Exp(-t3 / 0.28) * (1.0 - Math.Exp(-t3 / 0.006)) * (0.68 * Math.Sin(2.0 * Math.PI * 880.0 * t3) + 0.28 * Math.Sin(2.0 * Math.PI * 1108.73 * t3))
                    : 0.0;

                // Subtle pure sine power-up glide underneath (440 Hz -> 1320 Hz, no buzz/distortion)
                double sweepProgress = Math.Min(1.0, t / 0.42);
                double sweepFreq = 440.0 + (880.0 * (1.0 - Math.Pow(1.0 - sweepProgress, 2.0)));
                sweepPhase += twoPiOverSr * sweepFreq;
                double sweepEnv = Math.Sin(Math.PI * Math.Min(1.0, t / 0.48)) * Math.Exp(-t / 0.36);
                double sweep = 0.16 * sweepEnv * Math.Sin(sweepPhase);

                double combined = (0.45 * n1) + (0.48 * n2) + (0.55 * n3) + sweep;

                // Soft attack (6ms) and smooth release tail
                double env = 1.0;
                if (t < 0.006) env = t / 0.006;
                else if (t > durationSec - 0.10) env = Math.Max(0.0, (durationSec - t) / 0.10);

                double finalSample = Math.Max(-0.92, Math.Min(0.92, combined * env * 0.72));
                short pcm = (short)(finalSample * 32767.0);
                int offset = 44 + (i * 2);
                wav[offset] = (byte)(pcm & 0xFF);
                wav[offset + 1] = (byte)((pcm >> 8) & 0xFF);
            }

            return wav;
        }

        private static void WriteAscii(byte[] buf, int offset, string text)
        {
            for (int i = 0; i < text.Length; i++) buf[offset + i] = (byte)text[i];
        }

        private static void WriteInt32(byte[] buf, int offset, int val)
        {
            buf[offset] = (byte)(val & 0xFF);
            buf[offset + 1] = (byte)((val >> 8) & 0xFF);
            buf[offset + 2] = (byte)((val >> 16) & 0xFF);
            buf[offset + 3] = (byte)((val >> 24) & 0xFF);
        }

        private static void WriteInt16(byte[] buf, int offset, short val)
        {
            buf[offset] = (byte)(val & 0xFF);
            buf[offset + 1] = (byte)((val >> 8) & 0xFF);
        }
    }
}
