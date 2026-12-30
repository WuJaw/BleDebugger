---
name: ble-tcp-bridge-check
description: Validate BLE notification and write paths before troubleshooting a BLE to TCP bridge.
---

# Validate BLE notification and write paths before troubleshooting a BLE to TCP bridge

Use the GATT discovery skill to confirm UUIDs. Validate a known request and its notification with the BLE write and check notify skill. The native CLI does not implement a live socket bridge, so use any existing approved bridge for end-to-end TCP verification and report if none is configured.
