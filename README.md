# Hyland Boost

[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](LICENSE)
![Game: Schedule I](https://img.shields.io/badge/Game-Schedule%20I%20(IL2CPP)-2fc4b2)
![Loader: MelonLoader](https://img.shields.io/badge/Loader-MelonLoader%200.7+-79e2b6)

An open-source GPU, URP, spatial culling, and CPU/GC performance optimization mod for **Schedule I** (Unity 2022.3 URP / IL2CPP + MelonLoader), named after Hyland Point.

Designed to boost FPS and reduce frame-time spikes without ruining the game's visuals, without clobbering other mods, and with **zero save-file footprint** (100% safe to add or remove mid-save).

---

## Features
* **URP & GPU Pipeline Optimizer:** Enforces URP SRP Batcher, dynamic batching, fast sRGB & discard store actions, render scale + **AMD FSR 1.0** upscaling with sharpness control, MSAA/FXAA/SMAA, HDR/depth/opaque buffer control, LOD bias, mipmap streaming, skin weights, and individual toggles for **SSAO, God Rays, Beautify, Bloom, Depth of Field, Chromatic Aberration, and Vignette**.
* **GPU Instancing & Small-Prop Shadow Stripping:** Time-sliced (zero-hitch) scanner that enables `enableInstancing` on allowlisted Unity/URP shaders and disables shadow casting on tiny clutter below a configurable bounding radius.
* **Schedule I-Native Smart Culling:** Hooks `PlayerCamera.ApplyLayerCullDistances()` (enabling spherical layer culling + scalable Trash/NPC/StoredItem/Tile/Glass cull distances & far clip plane), scales `OptimizedLight` distances, optimizes the built-in Burst `ShadowCasterCuller`, scales `ShadowLODController` & `LightShadowCullingDistanceSetter`, culls/disables heavy **Volumetric Light Beams (`VLB`) & dust particles**, tunes `Avatar` culling & off-screen `Animator` culling, and time-slices distant `ParticleSystem` and world-space `Canvas` culling.
* **CPU & Stutter Reduction:** Tunes Unity's Incremental Garbage Collector slice (`GarbageCollector.incrementalTimeSliceNanoseconds`), async texture upload slices/buffers, optional physics tuning, and Harmony postfixes (`Priority.Last`) so vanilla menus never overwrite your settings.
* **In-Game Settings UI, Presets & Live Profiler:** Clean dark tabbed overlay (**`F9`**) with 5 presets (**Vanilla, Quality+, Balanced, Max FPS, Potato**), a live `Unity.Profiling.ProfilerRecorder` HUD (**`F8`**) reporting FPS, 1% Low FPS, Main/Render thread ms, Draw Calls, SetPass Calls, Triangles, Memory, and CPU vs. GPU bottleneck diagnosis, plus detailed profile dumps to `UserData/HylandBoost/debug.log`.
* **Lossless Vanilla Restore:** Snapshots original URP, light, shadow, avatar, and camera states so switching to **Vanilla** restores exact defaults.

---

## Installation
1. Install [MelonLoader](https://melonwiki.xyz/) into your **Schedule I** directory (`C:\Program Files (x86)\Steam\steamapps\common\Schedule I`) and launch the game once so `Il2CppAssemblies` are generated.
2. Download or build `HylandBoost.dll` and place it into `Schedule I\Mods\`.
3. Launch the game — no S1API or extra dependencies required.

## Controls
| Hotkey | Action |
| :--- | :--- |
| **`F9`** | Open / close HylandBoost Video Settings UI |
| **`F8`** | Toggle Live Performance HUD |
| **`Shift + F8`** | Toggle Detailed Telemetry HUD |
| **`F10`** | Quick-cycle Presets (`Vanilla` → `Quality+` → `Balanced` → `Max FPS` → `Potato`) |

All settings persist in `UserData/MelonPreferences.cfg` under `[HylandBoost_*]` categories and sync live when edited in **ModManagerPlus**. Hotkeys (`MenuHotkey`, `HudHotkey`, `CyclePresetHotkey`) can be rebound or set to `"None"`.

---

## Mod Compatibility & Mid-Save Removal Safety
* **100% Safe to Remove Mid-Save:** Zero save-file writes, zero `ISaveable`/`SaveManager` hooks, zero `PlayerPrefs`/`Settings.json` disk writes, zero `AddComponent` calls, and zero `Destroy()` calls. Deleting `HylandBoost.dll` returns the game to pure vanilla on next launch.
* **Coexists Cleanly with Other Mods:**
  * Skips `RenderTexture` cameras (S1API mugshots, minimaps, CCTV) and URP `Overlay` cameras.
  * Preserves active gameplay/mod post-FX overrides (e.g., BlueSkyMod / drug visual effects).
  * Defaults VSync & FPS limit to `Game/RTSS Default (-1)` so RTSSOverlayFix and vanilla display limits work seamlessly.
  * Uses a strict Unity/URP shader allowlist for GPU instancing so custom modded shaders stay intact.
  * Mod authors can opt out any GameObject by including `HylandBoostIgnore` in its name or calling `HylandBoost.Core.ModCompat.RegisterExcludedObject(obj)` / `SetPausedByOtherMod(modId, paused)`.

---

## Building from Source
Requires **.NET SDK 6.0+** (tested on .NET 10 SDK targeting `net6.0`) and a local **Schedule I** install with MelonLoader initialized.

```powershell
dotnet build -c Release
```

If your game is installed in a custom location, pass `ScheduleIGameDir`:

```powershell
dotnet build -c Release -p:ScheduleIGameDir="D:\SteamLibrary\steamapps\common\Schedule I"
```

---

## License
This project is licensed under the **GNU General Public License v3.0 (GPL-3.0)** — see the [LICENSE](LICENSE) file for full details.
