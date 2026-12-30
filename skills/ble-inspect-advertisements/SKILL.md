---
name: ble-inspect-advertisements
description: Capture advertisement data sections for a specified BLE MAC.
---

# Capture advertisement data sections for a specified BLE MAC

Run `BleDebuggerCli scan --timeout 12 --filter MAC --raw --json`. Use the full confirmed MAC. `raw_data` is a list of WinRT data sections formatted as type and hex, with RSSI and advertisement type in separate JSON fields. Keep repeated frames for packet analysis or deduplicate identical output for summaries. The former script's 38-byte limit was tied to its synthetic envelope, so only apply that limit to a format whose length has been defined.
