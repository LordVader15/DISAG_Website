using System.Net;
using System.Net.Sockets;
using System.Text;

namespace DisagWebsite.UdpCollector;

public sealed class Collector
{
    public static async Task Main(string[] args)
    {
        const int port = 30169;
        var localAddress = IPAddress.Parse("192.168.0.255");

        using var udpClient = new UdpClient(
            new IPEndPoint(IPAddress.Any, port));

        Console.WriteLine(
            $"Listening on {localAddress}:{port}");

        while (true)
        {
            var result = await udpClient.ReceiveAsync();

            var message = Encoding.UTF8.GetString(result.Buffer);

            Console.WriteLine(
                $"{DateTime.Now:HH:mm:ss.fff} " +
                $"{result.RemoteEndPoint.Address}:{result.RemoteEndPoint.Port}");

            Console.WriteLine(message);
        }
    }
}