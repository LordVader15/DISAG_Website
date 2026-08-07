UDP Collector (.NET)
=====================

A minimal cross-platform UDP collector that receives JSON messages and stores them in a local SQLite database.

Build
-----
Requires .NET 8 SDK (or compatible .NET 7+).

Run (debug / interactive)
-------------------------
From repository root:

```bash
dotnet build src/udp-collector-dotnet
dotnet run --project src/udp-collector-dotnet -- 7777
```

The first CLI argument is the UDP port (default: 7777).

Database
--------
The program creates `udp_collector.db` in the working directory and inserts each received UDP payload into the `records` table.

Notes
-----
- For production as a Windows Service, convert to a Worker Service or publish and register the executable with `sc create`.
- You can feed the service using the existing `udp-testdata-generator` from this repo.
