using System.Net;
using System.Net.Sockets;
using System.Text;

namespace DisagWebsite.UdpSender;

public sealed class Sender
{
    public static void Main(string[] args)
    {
        var broadcastAddress = "192.168.0.255";
        var port = 30169;

        if (args.Length > 0)
            broadcastAddress = args[0];
        if (args.Length > 1 && int.TryParse(args[1], out var parsedPort))
            port = parsedPort;

        var message = "LRbEV! eu{\"MessageType\":\"Event\",\"MessageVerb\":\"Shot\",\"Sequential\":true,\"Ranges\":4,\"Objects\":[{\"ShotDateTime\":\"2026-08-11 21:10:02.000\",\"TLStatus\":\"green\",\"LastTLChange\":1820927,\"Source\":\"OpticScore\",\"Range\":4,\"Shooter\":null,\"Competition\":null,\"DiscType\":\"LG\",\"DiscTypeRaw\":\"lg\",\"X\":1625,\"Y\":-445,\"Distance\":1684.8,\"Count\":5,\"FullValue\":4,\"DecValue\":4.2,\"Run\":1,\"IsValid\":true,\"IsWarmup\":true,\"IsHot\":false,\"IsDummy\":false,\"IsInnerten\":false,\"IsShootoff\":false,\"MenuItem\":{\"MenuID\":\"100_10\",\"MenuPointName\":\"Luftgewehr\",\"MenuItemName\":\"unbegrenzt\",\"UUID\":\"C46EE4A2-4B28-4C5D-92F1-4451D0BE11FA\",\"ObjectType\":\"MenuItem\"},\"Remark\":\"\",\"UUID\":\"94A6B0F4-31B7-4630-B8F4-6E851EF654CA\",\"ObjectType\":\"Shot\"}],\"UUID\":\"06CFEBF4-0629-48A7-9500-25BA97113955\",\"ObjectType\":\"Message\"}";

        var payload = Encoding.UTF8.GetBytes(message);

        using var udpClient = new UdpClient();
        udpClient.EnableBroadcast = true;
        var endPoint = new IPEndPoint(IPAddress.Parse(broadcastAddress), port);

        Console.WriteLine($"Broadcasting UDP packet to {broadcastAddress}:{port}");
        Console.WriteLine($"Payload length: {payload.Length} bytes");

        udpClient.Send(payload, payload.Length, endPoint);

        Console.WriteLine("Packet broadcast successfully.");
    }
}
