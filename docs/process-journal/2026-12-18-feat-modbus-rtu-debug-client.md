2026-12-18 · review · ModbusRtuDebugClient · The RTU debug block ported from the TCP client trusted the response length, so a short raw read showed an index-out-of-range error and a long one hid registers; asked to report a length mismatch as a read error.

2026-12-18 · review · ModbusRtuDebugClient · FC15/FC16 writes running past address 65535 were sent, although the read side refuses such a range; asked for the same check on writes.
