# AspireSense — Project Memory & Architecture Reference

> Authoritative engineering, hardware, UI, and build-system reference for **AspireSense** (`netfreakkk/AspireSense`).

---

## 1. Project Overview

**AspireSense** (`AspireSense 2026` / `v1.1.0`) is a lightweight, zero-dependency C# / WPF hardware telemetry, thermal management, acoustic fan control, sleep/wake protection, and gaming utility suite for Windows x64 laptops.

- **Primary Hardware Target:** Acer Aspire series (via `InsydeDCHU.dll` / WMI / ACPI EC), with extensible multi-vendor bridges for ASUS, Lenovo, HP, Dell, and Universal ACPI fallback (`HardwareVendor`).
- **Design Philosophy:** Native-speed telemetry (`1s` main tick), direct EC control without manufacturer bloatware, anti-hallucination thermal filtering so transient CPU spikes do not spin fans aggressively, and a borderless dark-glass cockpit UI.
- **Zero External Packages:** Compiles directly with the built-in .NET Framework 4.0 C# compiler (`csc.exe`) with zero NuGet packages or external audio/image runtime dependencies beyond `InsydeDCHU.dll`, `logo.png`, and `app.ico`.

---

## 2. Build Toolchain & Compiler Constraints (Critical)

### Compiler & C# Version
- **Compiler Path:** `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (Microsoft Visual C# Compiler `14.8.10001.0`)
- **Language Limit:** **Strictly C# 5 only.**
  - Do **not** use C# 6+ features: no `$""` string interpolation (use `string.Format`), no `?.` null-conditional operators, no `nameof()`, no `out var`, no expression-bodied methods/properties (`=>` only inside lambdas), no pattern matching.

### Build Commands & Scripts
- **Application Response File:** [build_app.rsp](build_app.rsp)
  - Targets `winexe`, `/platform:x64`, `/win32manifest:app.manifest`, `/win32icon:app.ico`, outputs `AspireSense.exe`, recurses `src\*.cs`.
  - Quick compile check: `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe "@build_app.rsp"`
- **Installer Response File:** [build_installer.rsp](build_installer.rsp)
  - Compiles [Installer.cs](Installer.cs) into `AspireSense-Setup.exe`, embedding `AspireSense.exe`, `InsydeDCHU.dll`, `logo.png`, `app.ico`, `README.md`, and `LICENSE`.
- **Full Release Script:** [build.bat](build.bat)
  - `cmd /c build.bat auto` skips the final `pause` on success and produces:
    1. `AspireSense.exe` (tracked main executable)
    2. `AspireSense-Setup.exe` (standalone installer, `.gitignore`d)
    3. `AspireSense-Portable-v1.1.0.zip` (portable archive, `.gitignore`d)
  - *Note:* On compile failure, `build.bat` executes `pause` even in `auto` mode. Always test compilation or ensure the target `.exe` is unlocked before invoking `build.bat auto`.

### Windows Operational Gotchas
- **Running EXE Lock:** If an elevated `AspireSense.exe` instance is running, `csc.exe` fails with `CS0016` when overwriting it. NTFS allows renaming the running binary aside to a timestamped `AspireSense_old_<yyyyMMdd_HHmmss>.exe` (ignored by `.gitignore` via `AspireSense_old*.exe` and `*_old*.exe`) before compiling.
- **Smart App Control (Windows 11):** Locally compiled unsigned binaries trigger Windows 11 Smart App Control if SAC is in Enforcement mode; SAC must be Off (or the binaries signed) to launch custom builds locally.

---

## 3. Repository Layout

| Path | Responsibility |
| --- | --- |
| `src/Program.cs` | Single-instance `Mutex` (`Local\AspireSense_SingleInstance_App`), `--minimized` / `--tray` CLI parsing, and `MSG_SHOW_INSTANCE` window-restore IPC broadcast. |
| `src/Common/Enums.cs` | Shared enums: `HardwareVendor`, `OverlayPosition`, `OverlayStyle`. |
| `src/Hardware/HardwareBridge.cs` | Unified hardware abstraction, `SensorData` aggregator (temps, RPMs, duties, watts, VRAM, RAM, AC/battery, wear, drives, top processes), `SleepWakeShield`, and fan/curve dispatch. |
| `src/Hardware/AcerInsydeBridge.cs` | Direct Acer Insyde DCHU / WMI fan mode (`0=Auto`, `1=Max`, `3=Quiet`, `6=Custom`), split curves, and EC sensor reads. |
| `src/Hardware/AsusAcpiBridge.cs` | ASUS Direct ACPI fan/telemetry integration. |
| `src/Hardware/LenovoWmiBridge.cs` | Lenovo Vantage WMI fan/profile integration. |
| `src/Hardware/HpWmiBridge.cs` | HP Omen / Victus BIOS WMI integration. |
| `src/Hardware/DellWmiBridge.cs` | Dell / Alienware WMAX integration. |
| `src/Engine/EcAntiHallucinationEngine.cs` | **EC Guard / Arbiter**: filters phantom die spikes via thermal EMA vs heatsink saturation, hysteresis, acoustic clamp, gaming auto-unclamp, failsafe override, and decision log. |
| `src/Engine/GameTelemetryEngine.cs` | Real-time foreground process/FPS/1% low/frametime estimator for the Gaming Hub & Overlay. |
| `src/Engine/GameLibraryEngine.cs` | Tracks played time (`TotalSeconds`), lifetime/last-session FPS, atomic TSV persistence, and per-game auto-profiles (fan mode, Win-Key lock, HUD overlay). |
| `src/Engine/SystemTweaksEngine.cs` | Low-level Win-Key hook, silent auto-start scheduled task, display refresh-rate switcher & Auto-Hz on battery, standby memory purge, `PERFBOOSTMODE`, low-latency network tweak, and in-memory WAV sound synthesizer. |
| `src/UI/DesignTokens.cs` | Centralized dark-slate surfaces (`#0B0F19`, `#111827`), text contrast tokens, and semantic accent brushes (`Cyan`, `Blue`, `Green`, `Amber`, `Red`, `Purple`). |
| `src/UI/Controls/SpeedometerGauge.cs` | Custom 270° responsive automotive tachometer (`Viewbox` over `360x360` canvas), 40 ticks, redline zone, glowing pointer needle, shockwave ring, and `SetTurboTheme(bool)` overdrive restyler. |
| `src/UI/Controls/SegmentedMeter.cs` | Hardware-styled segmented horizontal meter bar for Cooling, Health, Gaming, and Arbiter views. |
| `src/UI/Overlay/MetricsOverlayWindow.cs` | Borderless click-through HUD (`TopLeft`, `TopRight`, `CenterTop`, `BottomLeft`, `BottomRight`) in `HorizontalBar` or `CompactMatrix` layout (`Ctrl+Shift+O`). |
| `src/UI/MainWindow.cs` | Core window shell (`1180x720`, `MinWidth 1040`, `MinHeight 670`), header/nav pill, tab switching, tray icon (`NotifyIcon`), `WM_POWERBROADCAST` S3 resume recovery, main 1s `DispatcherTimer` tick, thermal watchdog, and per-game profile runtime. |
| `src/UI/Views/MainWindow.Dashboard.cs` | **Tab 0 (Dashboard)**: Symmetric floating cockpit with CPU & GPU `SpeedometerGauge` wings, floating EC Guard capsule, `QUIET`/`AUTO`/`MAX` tiles, custom duty slider + 15-tick ruler, telemetry chips, Quick Tools hub, and **MAX Overdrive** redline animation/theme transition. |
| `src/UI/Views/MainWindow.Cooling.cs` | **Tab 1 (Cooling Control)**: Live dual-fan RPM meters, 60s Turbo Heat Flush, custom fixed duty override, and 3-stage CPU/GPU split fan curve editor. |
| `src/UI/Views/MainWindow.Gaming.cs` | **Tab 2 (Gaming Hub)**: Overlay configurator, FPS/frametime/utilization meters, per-game tracked library with played hours + avg FPS + auto-profile rules, and system gaming tweaks (Hz, Best Performance, Net Latency, Standby RAM purge). |
| `src/UI/Views/MainWindow.Health.cs` | **Tab 3 (System Health)**: Battery design vs full capacity wear report, GPU core/memory/throttle/headroom diagnostics, NVMe & drive summary, and top memory-consuming processes. |
| `src/UI/Views/MainWindow.Arbiter.cs` | **Tab 4 (EC Arbiter)**: Raw die vs filtered EMA visualizer, heatsink saturation meter, intercepted spike counter, clamp/hysteresis/failsafe/boost-tamer configuration, Sleep Shield toggle, and decision log stream. |
| `Installer.cs` | Standalone WPF installer extracting payload + `InsydeDCHU.dll` and creating shortcuts. |
| `fix-sleep-wake.bat` | Standalone helper script to inspect/disarm wake-armed devices via `powercfg`. |

---

## 4. Core Engines & Technical Mechanics

### 4.1 EC Anti-Hallucination Arbiter (`EcAntiHallucinationEngine`)
- **Problem Solved:** Modern laptop CPUs hit instantaneous single-core boost temperatures (`80–95°C`) for 1–2 seconds during browser loads, causing stock firmware to aggressively rev fans despite a cold heatsink.
- **Signals:**
  - Compares `RawCpuTemp` against a smoothed thermal EMA (`FilteredThermalEma`) and `HeatsinkSaturationPct`.
  - Counts phantom bursts caught in `InterceptedSpikeCount`.
  - Applies `AcousticClampDuty` (or native Acer OEM Quiet mode when `UseCustomClampDuty == false`) while load stays transient below `SustainedThresholdSeconds` (default `4s`).
  - Automatically releases clamp under `AutoUnclampGaming` when sustained workload/GPU wattage rises, or above `FailsafeTemp` (default `86°C`).
  - Tracks `CurrentAppliedMode` cleanly to avoid redundant EC mode writes and state-oscillation loops.
  - **Boost Tamer:** `TogglePowerBoostTamer()` & `CheckCurrentPowerPlanState()` regulate Windows processor boost behavior (`PERFBOOSTMODE`) for quieter idle/light tasks.

### 4.2 Game Library & Per-Game Auto-Profiles (`GameLibraryEngine`)
- **Tracking:** On each tick when `AutoTrackGamesInBackground` is enabled, identifies active 3D/game processes via `OpenProcess` / `QueryFullProcessImageName` + `GameTelemetryEngine` metrics, accumulating `TotalSeconds`, `FpsSum`, `FpsSampleCount`, `LastSessionAvgFps`, and `LastPlayedUtcTicks`.
- **Auto-Profiles:** Each `GameSessionRecord` stores optional launch rules:
  - `AutoFanMode` (`-1` keep current, `0` Auto, `1` Max Turbo, `3` Quiet)
  - `AutoLockWinKey` (`bool`)
  - `AutoShowHud` (`bool`)
- When a profiled game becomes active, `MainWindow` snapshots `preGameFanMode`, `preGameWinKey`, and `preGameHud` into runtime state and cleanly restores them when exiting back to desktop.

### 4.3 System Tweaks & In-Memory Audio (`SystemTweaksEngine`)
- **Win-Key Lock:** Uses native `SetWindowsHookEx(WH_KEYBOARD_LL)` to intercept `VK_LWIN` (`0x5B`) / `VK_RWIN` (`0x5C`) on keydown.
- **Display Refresh Rate:** Uses `EnumDisplaySettings` + `ChangeDisplaySettingsEx` to enumerate valid panel modes (`GetAvailableRefreshRatesForCurrentRes`), switch interactively (`ToggleRefreshRate`), or drop to 60 Hz automatically on battery (`EvaluateAutoHz(isAcPlugged)`).
- **Standby RAM Purge:** Calls `NtSetSystemInformation` to clear standby list cache without harming active processes.
- **Silent Auto-Start:** Manages Task Scheduler task `AspireSenseAutoStart` (running elevated with `--minimized` to bypass UAC prompts at logon).
- **MAX Mode Boost Chime (`BuildMaxTurboWav`):** Synthesizes a `44100 Hz`, 16-bit mono PCM WAV in memory (`0.72s`, ascending clean `A4 → E5 → A5 + C#6` synth arpeggio with subtle high sine lift) and plays asynchronously via `SoundPlayer` with zero external `.wav` files.

### 4.4 Hardware Control & Sleep Shield (`HardwareBridge`)
- **Fan Modes:** `0` = Auto (Balanced/Adaptive), `1` = Max (100% Turbo), `3` = Quiet (Silent), `6` = Custom Duty / Split Curve.
- **Sleep Shield (`SleepWakeShieldEnabled`):** Disarms rogue `powercfg` wake-armed USB/network peripherals on startup and toggle, paired with `WM_POWERBROADCAST` (`PBT_APMSUSPEND`, `PBT_APMRESUMESUSPEND`, `PBT_APMRESUMEAUTOMATIC`) handling in `MainWindow.cs` to prevent ghost wakeups and re-apply cooling state on S3 resume.
- **Active Thermal Watchdog:** If sustained `CpuTemp >= 92` or `GpuTemp >= 86` persists for `>= 4s` while in Quiet (`3`) or low Custom (`< 80%`) mode, forces `1` (Max Turbo) and auto-restores once `CpuTemp <= 75 && GpuTemp <= 70` for `5s`.

---

## 5. Cockpit UI & MAX Overdrive Theme

### Symmetric Floating Cockpit (`MainWindow.Dashboard.cs` + `SpeedometerGauge.cs`)
- **Wings:** Two full-scale `360x360` dial `SpeedometerGauge` instances wrapped in responsive `Viewbox` (`MaxWidth="440"`, `MaxHeight="440"`) with radial wing halo ellipses behind CPU (left) and GPU (right).
- **Center Column (`1.12*`, `MinWidth 380`, `MaxWidth 420`):** Borderless floating vertical stack:
  1. `CONTROL CENTER` header + live `lblDashPackagePower` wattage readout
  2. Floating EC Guard capsule (`btnDashboardEcGuard` + `Arbiter ❯` link; concise labels prevent pill clipping)
  3. Three oversized floating drive-mode tiles (`116x92`, `CornerRadius 15`): `🌙 QUIET`, `⚡ AUTO`, `🔥 MAX`
  4. Manual Fan Override capsule with `#06B6D4` custom slider + 15-tick precision ruler + `Apply` button
  5. Two rows of floating micro telemetry chips (`AC Power`, `Bat %`, `Heatsink °C` | clickable `Hz` toggle, `Game/Idle` status, `Uptime`)

### MAX Mode Animation & Crimson Redline Theme
1. Clicking **MAX** (or activating `ApplyMode(1, ...)` / Watchdog turbo trigger) runs `TriggerMaxTurboEffects()`:
   - Plays `SystemTweaksEngine.PlayMaxTurboSound()`.
   - Fires `SpeedometerGauge.TriggerTurboAnimation()` (crimson shockwave `turboPulseRing` expand/fade + fast `360ms` cubic needle sweep to full redline) and punches `btnMax` scale/glow.
2. Right as the `360ms` sweep finishes (`maxThemeDelayTimer`), `ApplyCockpitMaxTheme(true)` transitions the cockpit into **Crimson Redline Overdrive**:
   - Window border (`#EF4444`), ambient radial root gradient (`crimson` over warm obsidian), top nav pill & active tab fill/border, both wing halos, `SpeedometerGauge.SetTurboTheme(true)` (halo, inner glow, crimson-orange-redline arc, needle glow, headers), `🔥 MAX OVERDRIVE` header, Arbiter outline, manual slider & pill (`#EF4444`), RAM fill bar, and footer status text.
3. Selecting **AUTO**, **QUIET**, clicking **Apply** on Manual Override / Split Curve in Dashboard or Cooling tabs, or Thermal Watchdog recovery calls `CancelPendingMaxThemeAndReset()` / `ApplyCockpitMaxTheme(false)` to cleanly restore normal cyan/emerald/purple colors.

---

## 6. Persistence Locations

| Store | Key / Path | Stored State |
| --- | --- | --- |
| Registry | `HKCU\Software\AspireSense` | `EcGuardEnabled`, `AcousticClampDuty`, `SustainedThresholdSeconds`, `FailsafeTemp`, `AutoUnclampGaming`, `UseCustomClampDuty`, `SleepWakeShieldEnabled`, `AutoHzOnPower`, `AutoTrackGamesInBackground`, overlay preferences. |
| AppData File | `%LocalAppData%\AspireSense\game_library.tsv` | Persistent per-game playtime (`TotalSeconds`), FPS averages, last played timestamps, ignore flags, and per-game auto-profile settings. |
| Task Scheduler | `AspireSenseAutoStart` | Elevated logon startup trigger launching `AspireSense.exe --minimized`. |
