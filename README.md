# ValMultiRBX

A dark Windows app for managing Roblox accounts, launches, and windows.

## Install

1. Open [Releases](https://github.com/bonkval/Roblox-MultiHub-TestNew/releases/latest).
2. Download and run **ValMultiRBX-Setup.exe**.
3. Open **ValMultiRBX** from the Start menu. If you already use Roblox MultiHub, you can copy your accounts and presets on first launch.
4. Add accounts, choose a game, then use **Launch Review** to check the queue before starting.

## Features

- **Sessions:** See each account's game, status, uptime, idle time, CPU, and RAM. Press **Ctrl+K** to find an account.
- **Launch queue:** Pause, cancel, or retry. Bulk launches wait when RAM or commit headroom is low. Unfinished launches can be reviewed after a restart.
- **Workspaces:** Save or resume a setup. Preview a preset, apply just its layout, or undo a layout change.
- **Window tools:** Park or restore clients in bulk, locate a window, take a snapshot, or switch to Tiny Tiles.
- **Memory:** Compare Normal, Tiny Tiles, and Parked on a running client. Per-game profiles can set a launch FPS cap, graphics options, and a RAM budget.
- **Game alerts:** Get a desktop alert when a tracked client exits or Roblox presence shows it has left a game. Presence does not report the reason.
- **Appearance:** Choose a dark accent, color your groups, and pin a favorite group.

## Experimental Anti-AFK

1. Start a client and leave it at the window size you plan to use.
2. Right-click its session, choose **Calibrate chat toggle**, and hover over the Roblox chat icon when prompted.
3. Enable **Chat-toggle Anti-AFK** in Settings.

The app waits for 19 minutes without physical input to that client and two minutes of desktop inactivity. It briefly focuses an eligible visible client and attempts two clicks on the calibrated icon. Parked or resized windows are skipped. Roblox may ignore synthetic input. Passive alerts work independently.

## Build from source

Run **Build.bat**, then open **RobloxMultiHub.exe**. Run **Smoke-Test.ps1** with Windows PowerShell to test the app with synthetic accounts.

Forked from [Roblox MultiHub](https://github.com/Roblox-MultiHub/Roblox-MultiHub). Licensed under [GPL-3.0](LICENSE).
