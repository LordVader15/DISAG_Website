using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;

class Generator
{
    static async Task Main(string[] args)
    {
        // Load configuration from appsettings.json at src level
        // Find the project by walking up from CurrentDirectory until we find src/udp-testdata-dotnet in the path
        var currentDir = Directory.GetCurrentDirectory();
        var baseDir = currentDir;
        for (int i = 0; i < 10; i++)
        {
            var testPath = Path.Combine(baseDir, "src", "appsettings.json");
            if (File.Exists(testPath))
            {
                break;
            }
            var parent = Directory.GetParent(baseDir);
            if (parent == null) break;
            baseDir = parent.FullName;
        }
        var srcDirectory = Path.Combine(baseDir, "src");
        var appSettingsPath = Path.Combine(srcDirectory, "appsettings.json");
        
        Console.WriteLine($"Loading config from: {appSettingsPath}");
        Console.WriteLine($"Current directory: {Directory.GetCurrentDirectory()}");
        Console.WriteLine($"Base directory: {baseDir}");
        Console.WriteLine($"Src directory resolved to: {srcDirectory}");
        
        if (!File.Exists(appSettingsPath))
        {
            Console.WriteLine($"ERROR: appsettings.json not found at {appSettingsPath}");
            Console.WriteLine($"Files in src directory: {string.Join(", ", Directory.GetFiles(srcDirectory))}");
            throw new FileNotFoundException($"The configuration file 'appsettings.json' was not found", appSettingsPath);
        }
        
        var config = new ConfigurationBuilder()
            .SetBasePath(srcDirectory)
            .AddJsonFile(appSettingsPath, optional: false, reloadOnChange: false)
            .Build();

        var generatorSettings = config.GetSection("GeneratorSettings");
        
        string host = generatorSettings["Host"] ?? "255.255.255.255";
        int port = int.Parse(generatorSettings["Port"] ?? "30169");
        int intervalMs = int.Parse(generatorSettings["IntervalMs"] ?? "500");
        int count = int.Parse(generatorSettings["Count"] ?? "0");
        bool useDatabase = bool.Parse(generatorSettings["UseDatabase"] ?? "false");
        string? databasePath = generatorSettings["DatabasePath"] ?? config["DatabasePath"] ?? "udp_collector.db";

        // Resolve relative database path relative to src directory
        if (!Path.IsPathRooted(databasePath))
        {
            databasePath = Path.GetFullPath(Path.Combine(srcDirectory, databasePath));
        }

        // Command-line arguments override config file
        if (args.Length > 0) host = args[0];
        if (args.Length > 1) int.TryParse(args[1], out port);
        if (args.Length > 2) int.TryParse(args[2], out intervalMs);
        if (args.Length > 3) int.TryParse(args[3], out count);
        if (args.Length > 4 && args[4].Equals("db", StringComparison.OrdinalIgnoreCase))
        {
            useDatabase = true;
            databasePath = args.Length > 5 ? args[5] : databasePath;
        }

        Console.WriteLine($"Sending JSON Live data to {host}:{port} every {intervalMs}ms");
        if (useDatabase)
        {
            Console.WriteLine($"Reading shots from database: {databasePath}");
        }
        else
        {
            Console.WriteLine("Generating random shots");
        }

        using var udp = new UdpClient();
        udp.EnableBroadcast = true;

        var endpoint = CreateEndpoint(host, port);
        var options = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        if (useDatabase && databasePath != null)
        {
            await SendFromDatabaseAsync(udp, endpoint, options, databasePath, intervalMs, count);
        }
        else
        {
            await SendRandomDataAsync(udp, endpoint, options, intervalMs, count);
        }
    }

    private static async Task SendRandomDataAsync(UdpClient udp, IPEndPoint endpoint, JsonSerializerOptions options, int intervalMs, int count)
    {
        var rnd = Random.Shared;
        var i = 0;

        while (count == 0 || i < count)
        {
            var range = rnd.Next(1, 21);
            var shot = new
            {
                UUID = Guid.NewGuid().ToString().ToUpperInvariant(),
                ShotDateTime = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
                TLStatus = "green",
                LastTLChange = rnd.Next(0, 1000),
                Source = "OpticScore",
                Range = range,
                Shooter = new
                {
                    UUID = Guid.NewGuid().ToString().ToUpperInvariant(),
                    Firstname = "Max",
                    Lastname = "Mustermann",
                    Birthyear = 1980,
                    InternalID = Guid.NewGuid().ToString().ToUpperInvariant(),
                    Identification = "",
                    Team = (object?)null,
                    Club = new
                    {
                        UUID = Guid.NewGuid().ToString().ToUpperInvariant(),
                        Name = "Disag Sportschützen",
                        ShortName = "DSS",
                        ID = "1000"
                    }
                },
                DiscType = "LG",
                X = rnd.Next(-9000, 9001),
                Y = rnd.Next(-9000, 9001),
                Distance = Math.Round(rnd.NextDouble() * 12700, 3),
                Count = i,
                FullValue = rnd.Next(0, 11),
                DecValue = Math.Round(rnd.NextDouble() * 10.9, 1),
                Run = 1,
                IsValid = true,
                IsWarmup = false,
                IsHot = true,
                IsDummy = false,
                IsInnerten = rnd.Next(0, 5) == 0,
                IsShootoff = false,
                MenuItem = new
                {
                    UUID = Guid.NewGuid().ToString().ToUpperInvariant(),
                    MenuID = "100_4",
                    MenuPointName = "Neue Schießzeiten",
                    MenuItemName = "LG 40 Schuss"
                },
                Remark = "sample"
            };

            var message = new
            {
                UUID = Guid.NewGuid().ToString().ToUpperInvariant(),
                MessageType = "Event",
                MessageVerb = "Shot",
                Ranges = range,
                Sequential = false,
                Objects = new[] { shot }
            };

            var json = JsonSerializer.Serialize(message, options);
            var bytes = Encoding.UTF8.GetBytes(json);

            await udp.SendAsync(bytes, bytes.Length, endpoint);
            Console.WriteLine(json);

            i++;
            await Task.Delay(intervalMs);
        }
    }

    private static async Task SendFromDatabaseAsync(UdpClient udp, IPEndPoint endpoint, JsonSerializerOptions options, string databasePath, int intervalMs, int count)
    {
        await using var connection = new SqliteConnection($"Data Source={databasePath}");
        await connection.OpenAsync();

        // Get all shots from database
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT payload_json, range_number FROM shots ORDER BY received_at_utc ASC";

        var shots = new List<(string json, int range)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var json = reader.GetString(0);
            var range = reader.GetInt32(1);
            shots.Add((json, range));
        }

        if (shots.Count == 0)
        {
            Console.WriteLine("No shots found in database.");
            return;
        }

        Console.WriteLine($"Found {shots.Count} shots in database. Starting replay...");

        var i = 0;
        var shotIndex = 0;

        while (count == 0 || i < count)
        {
            var (shotJson, range) = shots[shotIndex];

            var message = new
            {
                UUID = Guid.NewGuid().ToString().ToUpperInvariant(),
                MessageType = "Event",
                MessageVerb = "Shot",
                Ranges = new[] { range },
                Sequential = false,
                Objects = new[] { JsonSerializer.Deserialize<JsonElement>(shotJson) }
            };

            var json = JsonSerializer.Serialize(message, options);
            var bytes = Encoding.UTF8.GetBytes(json);

            await udp.SendAsync(bytes, bytes.Length, endpoint);
            Console.WriteLine($"[Replay {i}] {json}");

            i++;
            shotIndex = (shotIndex + 1) % shots.Count;
            await Task.Delay(intervalMs);
        }
    }

    private static IPEndPoint CreateEndpoint(string host, int port)
    {
        if (string.IsNullOrWhiteSpace(host) || host.Equals("broadcast", StringComparison.OrdinalIgnoreCase) || host == "*")
        {
            return new IPEndPoint(IPAddress.Broadcast, port);
        }

        if (!IPAddress.TryParse(host, out var address))
        {
            var addresses = Dns.GetHostAddresses(host);
            if (addresses.Length == 0)
            {
                throw new ArgumentException($"Could not resolve host '{host}'.", nameof(host));
            }

            address = addresses[0];
        }

        return new IPEndPoint(address, port);
    }
}
