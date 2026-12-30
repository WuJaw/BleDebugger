---
name: ble-capture-notifications
description: Capture BLE notifications from a specified characteristic.
---

# Capture BLE notifications from a specified characteristic

Run `BleDebuggerCli notify MAC CHAR SECONDS` with a confirmed notify characteristic. Each stdout line is one hex notification. Report zero notifications explicitly and keep diagnostics from stderr.
