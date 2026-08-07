using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using System.Threading.Tasks;

class Program
{
    static async Task Main(string[] args)
    {
        int port = 7777;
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
            Console.WriteLine($"[{DateTime.UtcNow:O}] {text}");
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO records (received_at, payload) VALUES ($t, $p)";
            cmd.Parameters.AddWithValue("$t", DateTime.UtcNow.ToString("O"));
            cmd.Parameters.AddWithValue("$p", text);
            cmd.ExecuteNonQuery();
        }
    }
}
