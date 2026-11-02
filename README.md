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

Shot coordinates
----------------

The web UI interprets DISAG `X` and `Y` values as hundredths of a millimetre. The
20 cm target paper is therefore mapped from `-10000` to `10000` in both axes,
with positive `Y` displayed upwards. Air-rifle disc types (`LG`/`LGA`) use the
30.5 mm bull diameter with a 0.5 mm ten ring. Air-pistol disc types (`LP`,
`LPA`, `LPS`, `LPI`) use a 59.5 mm bull diameter with an 11.5 mm ten ring.
Both target drawings use the raw physical coordinate mapping, and shot markers
represent 4.5 mm bullets with 2.25% of the target width, so they scale with
the displayed target size. The air-rifle rings are 0.5, 5.5, 10.5, 15.5, 20.5,
25.5, 30.5, 35.5, 40.5, and 45.5 mm in diameter. The air-pistol rings are
11.5, 27.5, 43.5, 59.5, 75.5, 91.5, 107.5, 123.5, 139.5, and 155.5 mm.
The target and shot overlay are zoomed together around the centre for a closer
view, while shot values remain visible inside the markers.

Custom targets
--------------

The web UI includes a custom target editor under **Custom targets**. It supports
the built-in tic-tac-toe and deterministic random-number templates, scored
rectangles and circles, JSON import/export, saved target definitions, live shot
overlays, and downloadable PDFs. A saved custom target is also used to show the
custom score for every shot and the lane total.

Custom target coordinates are millimetres from the top-left corner of the
target. DISAG shot coordinates are converted from the target centre:
`x = width / 2 + X / 100` and `y = height / 2 - Y / 100`. Scoring regions are
evaluated in their JSON order, so put more specific overlapping regions first.
Custom targets are displayed at 1:1 within the lane card so the complete target
stays visible; the standard rifle and pistol targets retain their centre zoom.
The PDF uses the target dimensions as physical millimetres; print it at 100%
scale without “fit to page” to preserve the scoring geometry.

The tic-tac-toe template assigns `X` to the first lane and `O` to the second
lane (additional lanes alternate). Each valid cell hit is a turn. Each player
keeps at most four marks; when a fifth shot attempt is made, that player's
oldest mark is removed, even if the new attempt is a miss. A hit in an occupied
cell is a miss and does not replace the occupant. Turns must alternate between
the X and O lanes; an out-of-turn shot is ignored. A three-cell row, column, or
diagonal is reported as a win; there is no draw state because marks are
continuously recycled.

ALso if you are not on the shooting range you can use 

```bash
dotnet run --project src/udp-testdata-dotnet
```

If there are any missing C# libs just downloaded them from the provided link in the console.

Phone access
------------

If you want to open the site on your phone, use the PC's LAN IP address instead of `localhost`, for example `http://10.0.0.167:5080`. The PC and phone must be on the same network, and Windows Firewall must allow inbound TCP traffic on the web port.
