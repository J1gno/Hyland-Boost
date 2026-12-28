<p align="center">
  <img src="assets/mod-header.png" alt="Hyland Boost — FPS & Smoothness Mod for Schedule I" width="100%" />
</p>

# Hyland Boost

[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](LICENSE)
![Author: J1gno](https://img.shields.io/badge/Author-J1gno-58c4ff)
![Game: Schedule I](https://img.shields.io/badge/Game-Schedule%20I%20(IL2CPP)-2fc4b2)
![Loader: MelonLoader](https://img.shields.io/badge/Loader-MelonLoader%200.7+-79e2b6)

An open-source FPS and smoothness booster for **Schedule I** (named after Hyland Point), created by **J1gno**.

**Hyland Boost** helps Schedule I run faster with fewer stutters on low-end PCs, laptops, and high-end gaming rigs alike — **without breaking other mods**, and **without ever touching your save files**.

---

## What It Does
* **Works on NVIDIA, AMD & Intel Graphics Cards:** Automatically detects your graphics card and applies safe performance settings — including built-in resolution scaling (FSR 1.0) that works on NVIDIA, AMD, and Intel PCs.
* **Smoother Gameplay & Higher FPS:** Reduces wasted work behind the scenes by making the game draw repeated buildings, props, lights, shadows, and distant objects much more efficiently.
* **Cleaner Visuals Out of the Box:** Turns off blurry **Depth of Field** by default and trims heavy invisible/distant effects (like tiny clutter shadows, off-screen NPC animations, and far-away light beams) instead of ruining your textures or lighting.
* **Simple 1-Click Presets:** Pick from **Vanilla**, **Quality+**, **Balanced**, **Max FPS**, or **Potato (Clean)** anytime in-game — no technical knowledge needed!
* **Native Schedule I 0.4.8 Localizations (All 8 Languages):** Automatically follows Schedule I's in-game language in real time across **English**, **Deutsch**, **Español**, **Français**, **Italiano**, **日本語**, **Português (Brasil)**, and **简体中文** — including dynamic CJK OS font rendering for Japanese & Simplified Chinese and an optional manual language override.
* **Built-In Menu + ModManagerPlus Support:** Press **`F9`** in-game for the Hyland Boost settings menu, or edit everything directly inside **ModManagerPlus** (`Insert`) or **Mod Manager - Phone App**. Both are optional: Hyland Boost needs neither.
* **Zero Background Bloat:** No telemetry: Hyland Boost has no network code and never sends anything. Optional troubleshooting logs are **OFF by default** and only run if you turn them on.

---

## Installation
1. Install [MelonLoader](https://melonwiki.xyz/) into your **Schedule I** folder (`C:\Program Files (x86)\Steam\steamapps\common\Schedule I`) and launch the game once.
2. Download `HylandBoost-v1.0.1.zip` and extract the `Mods` folder into your game root directory (next to `Schedule I.exe`).
3. Launch the game — **no S1API or extra mods required!**

## Controls
| Hotkey | Action |
| :--- | :--- |
| **`F9`** | Open / close Hyland Boost settings menu |
| **`F8`** | Show / hide the corner FPS counter |
| **`Shift + F8`** | Show / hide extra details in the FPS counter |
| **`F10`** | Quickly switch between presets (`Vanilla` → `Quality+` → `Balanced` → `Max FPS` → `Potato`) |

All hotkeys can be changed or disabled (`None`) in **ModManagerPlus** or `UserData\MelonPreferences.cfg`.

---

## Safe to Remove Mid-Save & Mod-Friendly
* **100% Safe to Remove Anytime:** Hyland Boost never writes anything to your save files. Delete `HylandBoost.dll` from your `Mods` folder and your save loads back to 100% vanilla.
* **Multiplayer Friendly:** Client-side only — your friends don't need it installed for co-op, and dedicated servers are safely ignored.
* **Plays Nice with Other Mods:** Built to work alongside **ModManagerPlus**, **Mod Manager - Phone App**, **S1API**, **Blue Sky Mod**, **NoMoreTrash**, **RTSSOverlayFix**, and custom content/camera/UI mods. *(Just don't run two mods that change graphics settings at the same time, such as **Schedule Optimizer** or **Bars Graphics**. Schedule Optimizer also uses `F9` and `F10`.)*

---

## Contributing (Your Help Matters!)
I am only **one person** and I cannot possibly test Hyland Boost on every combination of PC hardware, laptops, NVIDIA/AMD/Intel graphics cards, and mod lists by myself.

**Contributions, testing, and feedback on GitHub are highly encouraged!**
* **Found a bug, visual glitch, or stutter on your PC?** Enable **Troubleshooting Debug Log** in `F9 → Profiler` (or ModManagerPlus → `CPU & Debug`), click **Dump Troubleshooting Profile Now**, and open a GitHub Issue with your `UserData\HylandBoost\debug.log` and `MelonLoader\Latest.log`. These files list your PC specs and mods, and may contain folder paths with your Windows user name, so check them before posting.
* **Know C# / Unity?** Pull requests for new optimizations, hardware fixes, or compatibility improvements are always welcome!

---

## Building from Source
Requires **.NET SDK 6.0+** and a local **Schedule I** install with MelonLoader initialized:

```powershell
dotnet build -c Release
