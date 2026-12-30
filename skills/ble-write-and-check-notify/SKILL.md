---
name: ble-write-and-check-notify
description: Write a confirmed BLE request and observe its reply in the same connection.
---

# Write a confirmed BLE request and observe its reply in the same connection

Run `BleDebuggerCli notify MAC NOTIFY_CHAR SECONDS SERVICE WRITE_CHAR HEX`. This subscribes before writing. Confirm UUIDs and exact request bytes. Compare replies with the device protocol and report write failure, no reply, or unexpected reply separately.
