using System.Net;
using System.Net.Sockets;
using System.Text;

namespace DisagWebsite.UdpCollector;

public sealed class Collector
{
    public static async Task Main(string[] args)
    {
        var port = 30169;

        if (args.Length > 0 &&
            int.TryParse(args[0], out var parsedPort))
        {
            port = parsedPort;
        }

        using var udpClient = new UdpClient(
            new IPEndPoint(IPAddress.Any, port));

        Console.WriteLine($"Listening on UDP port {port}");
        Console.WriteLine("Press Ctrl+C to stop.");

        while (true)
        {
            var result = await udpClient.ReceiveAsync();

            var rawMessage = Encoding.UTF8.GetString(result.Buffer);
            var remoteAddress = result.RemoteEndPoint.Address;

            Console.WriteLine(
                $"{DateTime.Now:HH:mm:ss.fff} " +
                $"{remoteAddress}:{result.RemoteEndPoint.Port} " +
                $"({result.Buffer.Length} bytes):");

            Console.WriteLine(rawMessage);
            Console.WriteLine();
        }
    }
}