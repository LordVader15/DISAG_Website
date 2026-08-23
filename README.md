# DISAG_Website

Projects
--------

- `src/udp-testdata-dotnet`: UDP broadcaster that generates sample DISAG JSON packets.
- `src/udp-collector-dotnet`: console collector/backend skeleton with parsing, SQLite persistence, and lane state.
- `src/disag-web`: small ASP.NET Core website that runs the UDP backend in-process and shows live lane results.

Run the website
---------------

```bash
dotnet run --project src/disag-web
```

Open the local URL that ASP.NET Core prints in the terminal. The page listens for UDP packets on port `30169` and shows the current lane state live.

ALso if you are not on the shooting range you can use 

```bash
dotnet run --project src/udp-testdata-dotnet
```

If there are any missing C# libs just downloaded them from the provided link in the console.

Phone access
------------

If you want to open the site on your phone, use the PC's LAN IP address instead of `localhost`, for example `http://10.0.0.167:5080`. The PC and phone must be on the same network, and Windows Firewall must allow inbound TCP traffic on the web port.

