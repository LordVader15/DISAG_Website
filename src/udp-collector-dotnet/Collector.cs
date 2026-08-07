using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using System.Threading.Tasks;

class Collector
{
    static async Task Main(string[] args)
    {
        int port = 30169;
        if (args.Length > 0 && int.TryParse(args[0], out var p)) port = p;
        Console.WriteLine($"Starting UDP collector on port {port}");

        using var conn = new SqliteConnection("Data Source=udp_collector.db");
        conn.Open();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "CREATE TABLE IF NOT EXISTS records (id INTEGER PRIMARY KEY AUTOINCREMENT, received_at TEXT NOT NULL, payload TEXT NOT NULL)";
            cmd.ExecuteNonQuery();
        }

        using var udp = new UdpClient(port);
        while (true)
        {
            var res = await udp.ReceiveAsync();
            var text = Encoding.UTF8.GetString(res.Buffer);

            try
            {
                using var document = JsonDocument.Parse(text);
                var root = document.RootElement;
                var messageType = root.TryGetProperty("MessageType", out var mt) ? mt.GetString() : null;
                var messageVerb = root.TryGetProperty("MessageVerb", out var mv) ? mv.GetString() : null;
                var uuid = root.TryGetProperty("UUID", out var id) ? id.GetString() : null;
                Console.WriteLine($"[{DateTime.UtcNow:O}] {messageType}/{messageVerb} {uuid}: {text}");
            }
            catch (JsonException)
            {
                Console.WriteLine($"[{DateTime.UtcNow:O}] {text}");
            }

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO records (received_at, payload) VALUES ($t, $p)";
            cmd.Parameters.AddWithValue("$t", DateTime.UtcNow.ToString("O"));
            cmd.Parameters.AddWithValue("$p", text);
            cmd.ExecuteNonQuery();
        }
    }
}
