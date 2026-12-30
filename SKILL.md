---
name: ble-debugger-engineering
description: Maintain the BleDebugger C# WinForms and native BLE CLI projects, including device lifecycle and release packaging.
---

# BleDebugger engineering

- The GUI and CLI projects live in `src/BleDebugger` and `src/BleDebuggerCli`. Use `release.bat --build-only` to package both EXEs into the repository root. The publishing script and manual live under `tools`.
- Keep BLE callbacks and background work off the WinForms UI thread. Marshal UI updates with `BeginInvoke` and dispose scanners, GATT objects, timers, and cancellation tokens on shutdown.
- Use the native CLI for device workflows. Run its help to inspect scan, GATT discovery, read, write, and notify commands.
- Keep CLI and GUI behavior aligned when changing the BLE backend.
- Build the `.csproj` and CLI projects before release. Verify packaged files and avoid committing `bin`, `obj`, logs, or temporary build directories.
- Add regression coverage for connect/disconnect, scan cancellation, malformed advertisements, and callback-after-disposal cases.
