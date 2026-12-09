# Afina

**A Windows gaming optimizer that only applies tweaks with real evidence — and measures FPS before and after to prove it.**

[Leia em português](README.pt-BR.md)

![Home](docs/home.png)

| Tweaks | What we don't do |
|---|---|
| ![Tweaks](docs/tweaks.png) | ![What we don't do](docs/myths.png) |

Most "FPS boosters" sell placebo, and some disable security features that anti-cheats like Vanguard and FACEIT rely on. Afina takes the opposite approach: a short list of tweaks, each labeled with how much you can actually expect from it, every change reversible, and a built-in benchmark so you can check the result yourself.

## Features

- **Home** — PC summary, read-only check of Vanguard and FACEIT, and a diagnosis of what usually costs FPS (Resizable BAR, monitor refresh rate, RAM, driver, storage).
- **Tweaks** — 12 power, graphics, input and system tweaks. Each one carries an **evidence label** (proven, situational, small effect, comfort) and restores its original value when turned off.
- **Game Mode** — closes chosen apps and holds the Windows timer at 0.5 ms only while active. Turning it off reopens the apps.
- **Startup** — enables/disables startup apps the same way Task Manager does. Vanguard and Windows Security are locked.
- **Measure** — records average FPS, 1% low, 0.1% low and frame time with Intel **PresentMon**, and tells you whether you are GPU- or CPU-bound.
- **What we don't do** — a page explaining popular "optimizations" (RAM cleaners, registry cleaners, disabling VBS/Defender/Spectre mitigations, network "tweaks", HPET tricks…) and why Afina refuses to apply them.

## Safety

- A Windows **restore point** is created before the first optimization.
- Every tweak stores its original value in `%LOCALAPPDATA%\Afina\backup.json` before changing anything. "Undo all" reverts only what Afina changed.
- Afina **never** disables VBS/HVCI, Secure Boot, TPM, Defender, Windows Update or CPU vulnerability mitigations, never "cleans" RAM or the registry, and never touches the BIOS.
- It asks for administrator rights (UAC) on launch; if you decline, it runs in read-only mode (`--no-elevate` forces this).

## Engineering notes

- **Architecture:** `Afina.Core` holds all logic (tweak engine, backup store, diagnostics, PresentMon wrapper, power APIs) behind interfaces (`IRegistry`, `IPowerApi`, `ISystemParams`), so it is tested with fakes instead of touching the real system. `Afina.App` is a WPF + MVVM front end.
- **Tests:** xUnit suites for tweaks (apply / revert / partial states), diagnostics and frame-time statistics.

## Tech stack

C# · .NET 10 · WPF · MVVM (CommunityToolkit.Mvvm) · Win32 power & registry APIs · WMI · Intel PresentMon · xUnit

## Download

Grab the latest `afina-win-x64.zip` from [Releases](https://github.com/edusalman/afina/releases), unzip it and run `Afina.exe` (Windows 10/11, no .NET install needed). Decline the administrator prompt to explore it in read-only mode.

## Run from source

```powershell
powershell -ExecutionPolicy Bypass -File scripts\get-presentmon.ps1
dotnet build Afina.slnx
src\Afina.App\bin\Debug\net10.0-windows\Afina.exe
```

## Tests

```powershell
dotnet test Afina.slnx
```
