UDP Collector (.NET)
=====================

A rough backend skeleton for the DISAG JSON liveschnittstelle.

Workflow
--------

1. UDP packets arrive from the camera/OpticScore broadcast.
2. The backend parses the JSON envelope and the shot payloads.
3. Shot data is written into a lightweight SQLite database.
4. The latest lane state is kept in memory for live display.
5. A live publisher hook is called for future SignalR or WebSocket integration.

Build
-----
Requires .NET 8 SDK (or compatible .NET 7+).

Run (debug / interactive)
-------------------------
From repository root:

```bash
dotnet build src/udp-collector-dotnet
dotnet run --project src/udp-collector-dotnet --
```

The first CLI argument is the UDP port (default: 30169).

Database
--------
The program creates `udp_collector.db` in the working directory and inserts each shot into the `shots` table.

Current structure
-----------------

- `Domain/DisagJsonModels.cs`: DTOs and enums from the JSON interface.
- `Application/ShotWorkflow.cs`: workflow and interfaces for parsing, state, persistence, and publishing.
- `Infrastructure/BackendInfrastructure.cs`: JSON parser, in-memory lane state store, console publisher, and SQLite repository.
- `Collector.cs`: UDP entry point that wires the pieces together.

Notes
-----
- For production as a Windows Service, convert to a Worker Service or publish and register the executable with `sc create`.
- You can feed the service using the existing `udp-testdata-generator` from this repo.
