UDP Test Data Generator (.NET)
=============================

Simple cross-platform UDP broadcaster to feed Disag-JSON-Live payloads.

Build
-----
Requires .NET 8 SDK (or compatible .NET 7+).

Run
---
From repository root:

```bash
dotnet build src/udp-testdata-dotnet
dotnet run --project src/udp-testdata-dotnet --
```

Arguments:
- `host` (default `255.255.255.255`) - target IP, hostname, or `broadcast`
- `port` (default `30169`) - target UDP port
- `intervalMs` (default `500`) - milliseconds between messages
- `count` (default `0`) - number of messages, `0` = infinite

Example: send 100 messages to localhost every 200ms:

```bash
dotnet run --project src/udp-testdata-dotnet -- 127.0.0.1 30169 200 100
```

Notes
-----
- The generator sends UTF-8 JSON payloads compatible with the collector.
- To broadcast on a network, use the broadcast address (e.g., `192.168.1.255`) and ensure your OS firewall allows UDP traffic.
