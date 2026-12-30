---
name: ble-provision-hygiene-id
description: Provision a hand hygiene device ID using firmware-approved encrypted packets.
---

# Provision a hand hygiene device ID using firmware-approved encrypted packets

Confirm the target MAC and new ID before writing. Obtain the authentication and control ciphertext from the authorized firmware protocol tooling; never reuse example authentication or guess checksum bytes. Run `BleDebuggerCli notify MAC 1604c08f-5b48-4f37-93c7-d743466a5cb7 SECONDS SERVICE AUTH_CHAR AUTH_HEX SERVICE CONTROL_CHAR COMMAND_HEX` with service `c640b6f5-c2b9-419c-9e80-a77d3dccac1a`, auth characteristic `e71e6fbe-6f5c-4747-896a-3be90b7dd14b` and control characteristic `a9fb2191-46a1-43b1-b2f6-60648f8f954d`. The former protocol test expects an exact command ciphertext echo. Missing firmware tooling blocks generating the frames.
