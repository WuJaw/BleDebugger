---
name: ble-aes-roundtrip-check
description: Check encryption and decryption interoperability with authorized BLE firmware tooling.
---

# Check encryption and decryption interoperability with authorized BLE firmware tooling

Use the firmware tool's documented mode and test key with a non-secret test vector. Check both the known ciphertext and decrypted plaintext. Use hex vector `0102030405060708090A0B0C0D0E0F10` for the old round-trip smoke test when applicable. Record byte lengths and comparison results without disclosing keys. The native BLE CLI does not include an encryption command.
