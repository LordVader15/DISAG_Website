using System.Net;
using System.Net.Sockets;
using System.Text;
using DisagWebsite.UdpCollector.Application;
using DisagWebsite.UdpCollector.Infrastructure;

namespace DisagWebsite.UdpCollector;

public sealed class Collector
{
    public static async Task Main(string[] args)
    {
        var port = 30169;
        if (args.Length > 0 && int.TryParse(args[0], out var parsedPort))
        {
            port = parsedPort;
        }

        Console.WriteLine($"Starting UDP collector on port {port}");
        Console.WriteLine("Workflow: UDP -> parse JSON -> update in-memory state -> persist SQLite -> publish update");

        await using var repository = new SqliteShotRepository("udp_collector.db");
        await repository.InitializeAsync(CancellationToken.None);

        var laneStateStore = new InMemoryLaneStateStore();
        ILiveUpdatePublisher liveUpdatePublisher = new ConsoleLiveUpdatePublisher();
        var parser = new JsonLiveMessageParser();
        var workflow = new ShotWorkflow(parser, laneStateStore, repository, liveUpdatePublisher);

        using var udp = new UdpClient(port);

        while (true)
        {
            var received = await udp.ReceiveAsync();
            var rawMessage = Encoding.UTF8.GetString(received.Buffer);

            try
            {
                await workflow.HandleAsync(rawMessage, received.RemoteEndPoint, CancellationToken.None);
            }
            catch (Exception exception)
            {
                Console.WriteLine($"[{DateTime.UtcNow:O}] Failed to process UDP packet: {exception.Message}");
            }
        }
    }
}
