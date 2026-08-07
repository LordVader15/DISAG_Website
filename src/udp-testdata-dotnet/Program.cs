using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

class Program
{
    static async Task Main(string[] args)
    {
        string host = "127.0.0.1";
        int port = 7777;
        int intervalMs = 500;
        int count = 0; // 0 = infinite
        if (args.Length > 0) host = args[0];
        if (args.Length > 1) int.TryParse(args[1], out port);
        if (args.Length > 2) int.TryParse(args[2], out intervalMs);
        if (args.Length > 3) int.TryParse(args[3], out count);

        Console.WriteLine($"Sending UDP test data to {host}:{port} every {intervalMs}ms");

        using var udp = new UdpClient();
        var endpoint = new IPEndPoint(IPAddress.Parse(host), port);
        var rnd = new Random();
        int i = 0;
        while (count == 0 || i < count)
        {
            var obj = new {
                id = i,
                timestamp = DateTime.UtcNow.ToString("O"),
                metric = Math.Round(rnd.NextDouble() * 100, 3),
                text = "sample",
                source = "udp-testdata-generator"
            };
            var json = JsonSerializer.Serialize(obj);
            var bytes = Encoding.UTF8.GetBytes(json);
            await udp.SendAsync(bytes, bytes.Length, endpoint);
            Console.WriteLine(json);
            i++;
            await Task.Delay(intervalMs);
        }
    }
}
