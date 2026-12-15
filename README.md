# Codes by Copilot however it was designed by Tatertodd

I designed HerculesBuildManager, but Copilot did the coding. The idea came from my struggles trying to compile the Hercules Hyperion source using Visual Studio 2026 Professional. It seemed reasonable to let Copilot help me as a tool. My goal was simple: a down-and-dirty solution that produced a successful build. No fuss. No all-nighters. And guess what? It works.

# HerculesBuildManager 1.0.4

A .NET 10 Windows x64 console utility that reproduces the known-good Hercules Hyperion build procedure recorded on the HP desktop. The interface uses a clean, scrolling classic-terminal style with color for headings, status, warnings, and errors.

## Important first release note

This package contains complete source code and a `Build-HerculesBuildManager.cmd` publisher. Open `HerculesBuildManager.sln` in Visual Studio 2026, or run the CMD file on a Windows computer with the .NET 10 SDK. The publisher creates a self-contained Windows x64 executable under `Published`.

HerculesBuildManager was designed for Windows and developed with assistance from Microsoft Copilot. The application is intended to run on a Windows computer with the required development tools installed.

Before attempting a Hercules Hyperion build, open the HerculesBuildManager solution in Visual Studio 2026 Professional and compile it. Once the application launches, run F2 CHECK ONLY to verify the required build prerequisites.

Proceed with the build only after the prerequisite checks pass.

## Main keys

- F1 Help; press F1 again for technical help
- F2 Check Only
- F5 Build / Rebuild Hercules
- F6 Backups
- F7 Logs
- F8 Folder settings
- F3 End
- F12 Exit

## Safety boundaries

- Check Only is read-only except for creating its report log.
- Visual Studio is detected with `vswhere.exe` and must be version 18.x, which is Visual Studio 2026.
- Community, Professional, and Enterprise are accepted.
- Missing Visual Studio components open the official Visual Studio Installer after permission. Version-specific component installation is intentionally left visible in the Installer because component IDs can change.
- Git updates use `git pull --ff-only`.
- Unknown local repository changes stop the workflow.
- `vstools.cmd` is modified only when the exact expected original line is present and only after a timestamped backup.
- MSVC must report compiler 19.44.x before the build starts.
- The build uses `Release|x64`.
- Deployment first stages and verifies the new output. The current installation is backed up and size-verified before replacement. A deployment exception triggers rollback.
- Backup deletion requires typing `DELETE` exactly.

## Default folders

- Source: `C:\Hercules\Source\hyperion`
- Build output: `C:\Hercules\Source\hyperion\msvc.AMD64.bin`
- Installation: `C:\Hercules\Hyperion`
- Logs: `C:\Hercules\Logs`
- Backups: `C:\Hercules\Backups`

## Portable files

`settings.json` and `checkpoint.json` are created beside the executable. They contain paths and process state only, never passwords. `Resources\help.json` is editable without recompiling.

## First test

1. Extract the ZIP to a normal writable folder, not Program Files.
2. Run `Build-HerculesBuildManager.cmd`.
3. Run `Published\HerculesBuildManager.exe`.
4. Press F2 for Check Only.
5. Review the results and log before attempting F5.

## Version 1.0.2

- I got cute and tried to make it look and feel like an ISPF application but later found it unprofessional looking
- Added a functional `OPTION ===>` field on the main panel.
- Accepts options 1-5, X, HELP, END, RETURN, F-keys, and main-menu jump forms such as `=3`.
- Git inspection now distinguishes recognized `vstools.cmd`, recognized backups, untracked files, and unknown tracked changes.
- Untracked files are displayed with size and left unchanged; the user decides whether to continue.

## Version 1.0.3

- Added a two-column inner margin to all HBM panel output.
- Added typed OPTION aliases: CHECK, BUILD, REBUILD, BACKUP, BACKUPS, LOG, LOGS, SETTING, and SETTINGS.
- Every Y/N prompt now explains exactly what Y does and what N does before asking.

## Version 1.0.4 terminal interface
- Replaced the ISPF-inspired presentation with a simple classic terminal interface.
- The console no longer clears between menus or operations.
- Added the startup banner, MAIN MENU, and descriptive operation headings.
- Retained color for headings, PASS/WARNING/FAIL states, confirmations, and errors.
- Renamed option 5 to Change folder locations and added caution text explaining that changes affect future HBM operations but do not move existing files or folders.
