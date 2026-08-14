using System.Net;
using System.Net.Sockets;
using System.Text;

namespace DisagWebsite.UdpCollector;

public sealed class Collector
{
    public static void Main(string[] args)
    {
        var port = 30169;
        if (args.Length > 0 && int.TryParse(args[0], out var parsedPort))
            port = parsedPort;

        Console.WriteLine($"Starting UDP listener on port {port}");

        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        socket.ExclusiveAddressUse = false;
        socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        socket.EnableBroadcast = true;
        socket.Bind(new IPEndPoint(IPAddress.Any, port));

        Console.WriteLine("Listening for UDP packets...");

        var buffer = new byte[4096];

        while (true)
        {
            EndPoint remoteEndPoint = new IPEndPoint(IPAddress.Any, 0);
            var receivedLength = socket.ReceiveFrom(buffer, ref remoteEndPoint);

            var rawMessage = Encoding.UTF8.GetString(buffer, 0, receivedLength);
            var remoteAddress = ((IPEndPoint)remoteEndPoint).Address;

            Console.WriteLine($"{DateTime.Now:HH:mm:ss} {remoteAddress}: {rawMessage}");
        }
    }
}