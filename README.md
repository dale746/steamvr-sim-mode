<img src="assets/icon.png" width="84" alt="A VR headset with a red slash">

# Sim Mode for SteamVR

Keep the floating **Resume Game** dashboard out of the cockpit when you race without VR controllers. Start the helper when you want it. It watches for supported simulators, checks which game is actually driving the headset, and asks SteamVR to hide a visible dashboard.

**Windows x64 · Preview 0.1.0 · Unofficial community tool**

## Install and use

1. **[Download SteamVR-Sim-Mode-0.1.0-x64.zip](https://github.com/dale746/steamvr-sim-mode/raw/6766f2a42ad177272c1fc16eb6d128e3f459f0f2/SteamVR-Sim-Mode-0.1.0-x64.zip)**. Extract the ZIP and double-click the MSI inside. The green **Code** button downloads the source only.
2. Double-click **Sim Mode for SteamVR** on your desktop. The crossed-out headset in the Windows notification area means the helper is on. Check the hidden icons if needed.
3. Start SteamVR and your sim in VR as usual. You can also start the helper during a session.
4. To use the dashboard in a sim, right-click the tray icon and select **Turn off sim mode**. Alternatively, open the shortcut again and choose **Yes**.

Signing out or restarting Windows switches it off. Closing a game leaves it waiting for your next supported VR session. It makes no changes to SteamVR settings or Windows startup.

This is an unsigned preview. Windows may display a publisher warning. Only install a copy from a source you trust. If you have an earlier helper that does the same job, turn that off first.

The [downloads branch](https://github.com/dale746/steamvr-sim-mode/tree/downloads) contains the Windows ZIP and its SHA-256 checksum.

## What it recognises

| Simulator | Game process |
| --- | --- |
| iRacing | `iRacingSim64DX11.exe` |
| RaceRoom Racing Experience | `RRRE64.exe`, `RRRE.exe` |
| SPLIT FPV Drone Racing | `SPLIT FPV Drone Racing.exe` |
| F1 2016 | `F1_2016.exe` |

These are process filters. The game must own the active SteamVR scene. A launcher or a game running only on a monitor does not qualify. The helper does not add VR support to a game. Other VR applications keep their normal dashboard.

## Requirements and limits

- Windows 10 or 11 on x64 with .NET Framework 4.8 or later. No Python installation is needed.
- SteamVR installed on a local drive, with a working `openvr_api.dll` and `vrcmd.exe` supporting `--hidedashboard`. Use the same Windows session for the sim and SteamVR.
- This works by dismissing the dashboard **after it appears**. It may flash briefly. While the helper is on, it will also dismiss the dashboard if you open it intentionally during a supported sim.
- It does not hide game menus, the desktop Steam overlay, other headset interfaces or a headset's safety boundary.
- Offline checks cover scene selection, visibility and session control. The Windows installer has been tested separately. Live headset performance still needs verification.

## Troubleshooting and removal

If the menu stays open, check the tray icon, confirm the headset is using SteamVR and make sure the sim has finished loading. The helper limits retries for a continuously visible menu. Turn it off and reopen it to retry. Check `%LOCALAPPDATA%\SteamVRSimMode\session.log` for local status messages. The helper has no network client and does not upload logs.

To remove it, exit the helper and uninstall **Sim Mode for SteamVR** under Windows **Settings → Apps**. If desired, delete the remaining local session log. Uninstall an older preview before installing a different build.

## Build from source

Open Command Prompt in the extracted source folder on Windows x64 and run `build.cmd`. The build uses the Windows .NET Framework compiler, Windows PowerShell, MakeCab and the Windows Installer API. It needs no downloaded libraries. If local policy prevents running build scripts, `build.cmd portable` builds just the desktop app using the compiler.

The `out` folder receives the app, the MSI and an SHA-256 checksum. The app supports `--self-test` for offline checks. Read [the testing and release guide](RELEASING.md) before redistributing a build.

This independent project is unaffiliated with Valve or the game publishers. SteamVR and its bundled binaries remain separate and are never distributed in this package.
