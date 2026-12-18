2026-12-18 · review · ModbusRtuDebugClient · The RTU debug block ported from the TCP client trusted the response length, so a short raw read showed an index-out-of-range error and a long one hid registers; asked to report a length mismatch as a read error.

2026-12-18 · review · ModbusRtuDebugClient · FC15/FC16 writes running past address 65535 were sent, although the read side refuses such a range; asked for the same check on writes.

2026-12-18 · review · ModbusRtuDebugClient · Read now / Write now queued a further request on the shared RTU handler queue while one was pending; asked for a pending guard that clears on every completing path and never sticks on a disabled binding.

2026-12-18 · review · ModbusRtuDebugClient · Comments and the README claimed one serial line where the contract promises one handler queue and one pending-request limit, and the README said every error leads with an outcome; asked to word both as the contract and the code are.

2026-12-18 · review · ModbusRtuDebugClientWriteShould · A test asserted an empty write error without flushing, so a refusal delivered through the dispatcher could not fail it; asked to flush first.
