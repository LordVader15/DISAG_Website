using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

class Generator
{
    static async Task Main(string[] args)
    {
        string host = "255.255.255.255";
        int port = 30169;
        int intervalMs = 500;
        int count = 0; // 0 = infinite

        if (args.Length > 0) host = args[0];
        if (args.Length > 1) int.TryParse(args[1], out port);
        if (args.Length > 2) int.TryParse(args[2], out intervalMs);
        if (args.Length > 3) int.TryParse(args[3], out count);

        Console.WriteLine($"Sending JSON Live data to {host}:{port} every {intervalMs}ms");

        using var udp = new UdpClient();
        udp.EnableBroadcast = true;

        var endpoint = CreateEndpoint(host, port);
        var options = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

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
                Ranges = new[] { range },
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
