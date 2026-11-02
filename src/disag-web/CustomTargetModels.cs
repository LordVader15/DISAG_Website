using System.Globalization;
using System.Text;
using System.Text.Json;

public sealed class CustomTargetDefinition
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Custom target";
    public double WidthMm { get; set; } = 200;
    public double HeightMm { get; set; } = 200;
    public int? Seed { get; set; }
    public List<TargetElement> Elements { get; set; } = new();
    public List<TargetScoringRegion> ScoringRegions { get; set; } = new();
}

public sealed class TargetElement
{
    public string Type { get; set; } = "rectangle";
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public double X2 { get; set; }
    public double Y2 { get; set; }
    public double CenterX { get; set; }
    public double CenterY { get; set; }
    public double Radius { get; set; }
    public string? Text { get; set; }
    public double FontSizeMm { get; set; } = 6;
    public string? Stroke { get; set; }
    public string? Fill { get; set; }
}

public sealed class TargetScoringRegion
{
    public string Type { get; set; } = "rectangle";
    public string Label { get; set; } = "Region";
    public double Score { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public double CenterX { get; set; }
    public double CenterY { get; set; }
    public double Radius { get; set; }
}

public sealed class CustomTargetCatalog
{
    private readonly string _directory;
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    public CustomTargetCatalog(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(_directory);
    }

    public IReadOnlyList<CustomTargetDefinition> GetAll()
    {
        return Directory.EnumerateFiles(_directory, "*.json")
            .Select(path => Load(path))
            .OrderBy(target => target.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public CustomTargetDefinition? Find(string id)
    {
        var path = GetPath(id);
        return File.Exists(path) ? Load(path) : null;
    }

    public CustomTargetDefinition Save(CustomTargetDefinition target)
    {
        Validate(target);
        if (!Guid.TryParse(target.Id, out _))
        {
            target.Id = Guid.NewGuid().ToString("N");
        }

        File.WriteAllText(GetPath(target.Id), JsonSerializer.Serialize(target, _jsonOptions));
        return target;
    }

    private CustomTargetDefinition Load(string path)
    {
        var target = JsonSerializer.Deserialize<CustomTargetDefinition>(File.ReadAllText(path), _jsonOptions);
        return target ?? throw new InvalidDataException($"Target file '{path}' is empty.");
    }

    private string GetPath(string id)
    {
        if (!Guid.TryParse(id, out _))
        {
            throw new ArgumentException("Target id must be a GUID.", nameof(id));
        }

        return Path.Combine(_directory, $"{id}.json");
    }

    private static void Validate(CustomTargetDefinition target)
    {
        if (string.IsNullOrWhiteSpace(target.Name) || target.Name.Length > 120)
        {
            throw new ArgumentException("Target name must contain 1 to 120 characters.");
        }

        if (target.WidthMm <= 0 || target.HeightMm <= 0 || target.WidthMm > 1000 || target.HeightMm > 1000)
        {
            throw new ArgumentException("Target dimensions must be between 0 and 1000 mm.");
        }

        foreach (var element in target.Elements)
        {
            if (!IsSupportedType(element.Type, "line", "rectangle", "circle", "text"))
            {
                throw new ArgumentException($"Unsupported target element type '{element.Type}'.");
            }
        }

        foreach (var region in target.ScoringRegions)
        {
            if (!IsSupportedType(region.Type, "rectangle", "circle"))
            {
                throw new ArgumentException($"Unsupported scoring region type '{region.Type}'.");
            }
        }
    }

    private static bool IsSupportedType(string actual, params string[] expected)
    {
        return expected.Any(type => string.Equals(type, actual, StringComparison.OrdinalIgnoreCase));
    }
}

public static class CustomTargetTemplates
{
    public static CustomTargetDefinition TicTacToe()
    {
        var target = new CustomTargetDefinition
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = "Tic Tac Toe",
            WidthMm = 200,
            HeightMm = 200
        };

        const double start = 20;
        const double cell = 160 / 3;
        target.Elements.Add(new TargetElement
        {
            Type = "rectangle",
            X = start,
            Y = start,
            Width = 160,
            Height = 160,
            Stroke = "#111111",
            Fill = "#ffffff"
        });

        for (var index = 1; index < 3; index++)
        {
            var position = start + cell * index;
            target.Elements.Add(new TargetElement
            {
                Type = "line",
                X = position,
                Y = start,
                X2 = position,
                Y2 = start + 160,
                Stroke = "#111111"
            });
            target.Elements.Add(new TargetElement
            {
                Type = "line",
                X = start,
                Y = position,
                X2 = start + 160,
                Y2 = position,
                Stroke = "#111111"
            });
        }

        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                target.ScoringRegions.Add(new TargetScoringRegion
                {
                    Type = "rectangle",
                    Label = $"{(char)('A' + row)}{column + 1}",
                    Score = 1,
                    X = start + column * cell,
                    Y = start + row * cell,
                    Width = cell,
                    Height = cell
                });
            }
        }

        return target;
    }

    public static CustomTargetDefinition RandomNumbers(int count = 16, int seed = 12345)
    {
        count = Math.Clamp(count, 1, 100);
        var target = new CustomTargetDefinition
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = "Random Numbers",
            WidthMm = 200,
            HeightMm = 200,
            Seed = seed
        };
        var columns = (int)Math.Ceiling(Math.Sqrt(count));
        var rows = (int)Math.Ceiling(count / (double)columns);
        var margin = 15d;
        var cellWidth = (200 - margin * 2) / columns;
        var cellHeight = (200 - margin * 2) / rows;
        var random = new Random(seed);

        for (var index = 0; index < count; index++)
        {
            var row = index / columns;
            var column = index % columns;
            var x = margin + column * cellWidth;
            var y = margin + row * cellHeight;
            var score = random.Next(1, 100);
            target.Elements.Add(new TargetElement
            {
                Type = "rectangle",
                X = x,
                Y = y,
                Width = cellWidth,
                Height = cellHeight,
                Stroke = "#111111",
                Fill = "#ffffff"
            });
            target.Elements.Add(new TargetElement
            {
                Type = "text",
                X = x + cellWidth / 2,
                Y = y + cellHeight / 2 + 3,
                Text = score.ToString(CultureInfo.InvariantCulture),
                FontSizeMm = Math.Min(12, cellHeight / 3),
                Stroke = "#111111"
            });
            target.ScoringRegions.Add(new TargetScoringRegion
            {
                Type = "rectangle",
                Label = score.ToString(CultureInfo.InvariantCulture),
                Score = score,
                X = x,
                Y = y,
                Width = cellWidth,
                Height = cellHeight
            });
        }

        return target;
    }
}

public static class CustomTargetPdf
{
    public static byte[] Render(CustomTargetDefinition target)
    {
        var margin = 10d;
        var pageWidth = target.WidthMm + margin * 2;
        var pageHeight = target.HeightMm + margin * 2;
        var content = new StringBuilder();
        content.AppendLine("q");
        content.AppendLine("1 1 1 rg");
        content.AppendLine($"0 0 {Mm(pageWidth)} {Mm(pageHeight)} re f");

        foreach (var element in target.Elements)
        {
            DrawElement(content, element, margin, pageHeight);
        }

        content.AppendLine("Q");
        return BuildPdf(Mm(pageWidth), Mm(pageHeight), content.ToString());
    }

    private static void DrawElement(StringBuilder content, TargetElement element, double margin, double pageHeight)
    {
        var stroke = ParseColor(element.Stroke ?? "#111111");
        var fill = ParseOptionalColor(element.Fill ?? "none");
        content.AppendLine($"{stroke.r} {stroke.g} {stroke.b} RG");
        if (fill.HasValue)
        {
            content.AppendLine($"{fill.Value.r} {fill.Value.g} {fill.Value.b} rg");
        }

        var x = Mm(margin + element.X);
        var y = Mm(pageHeight - margin - element.Y);
        switch (element.Type.ToLowerInvariant())
        {
            case "line":
                content.AppendLine($"{x:0.###} {y:0.###} m {Mm(margin + element.X2):0.###} {Mm(pageHeight - margin - element.Y2):0.###} l S");
                break;
            case "rectangle":
                content.AppendLine($"{x:0.###} {Mm(pageHeight - margin - element.Y - element.Height):0.###} {Mm(element.Width):0.###} {Mm(element.Height):0.###} re {(fill.HasValue ? "B" : "S")}");
                break;
            case "circle":
                DrawCircle(content, Mm(margin + element.CenterX), Mm(pageHeight - margin - element.CenterY), Mm(element.Radius), fill.HasValue);
                break;
            case "text":
                var text = EscapeText(element.Text ?? string.Empty);
                content.AppendLine($"BT /F1 {Mm(element.FontSizeMm):0.###} Tf {x:0.###} {y:0.###} Td ({text}) Tj ET");
                break;
        }
    }

    private static void DrawCircle(StringBuilder content, double centerX, double centerY, double radius, bool fill)
    {
        const double kappa = 0.5522847498;
        content.AppendLine($"{centerX + radius:0.###} {centerY:0.###} m");
        content.AppendLine($"{centerX + radius:0.###} {centerY + radius * kappa:0.###} {centerX + radius * kappa:0.###} {centerY + radius:0.###} {centerX:0.###} {centerY + radius:0.###} c");
        content.AppendLine($"{centerX - radius * kappa:0.###} {centerY + radius:0.###} {centerX - radius:0.###} {centerY + radius * kappa:0.###} {centerX - radius:0.###} {centerY:0.###} c");
        content.AppendLine($"{centerX - radius:0.###} {centerY - radius * kappa:0.###} {centerX - radius * kappa:0.###} {centerY - radius:0.###} {centerX:0.###} {centerY - radius:0.###} c");
        content.AppendLine($"{centerX + radius * kappa:0.###} {centerY - radius:0.###} {centerX + radius:0.###} {centerY - radius * kappa:0.###} {centerX + radius:0.###} {centerY:0.###} c");
        content.AppendLine(fill ? "B" : "S");
    }

    private static byte[] BuildPdf(double pageWidth, double pageHeight, string content)
    {
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {pageWidth:0.###} {pageHeight:0.###}] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>",
            $"<< /Length {Encoding.ASCII.GetByteCount(content)} >>\nstream\n{content}endstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"
        };
        using var output = new MemoryStream();
        using var writer = new StreamWriter(output, Encoding.ASCII, leaveOpen: true);
        writer.Write("%PDF-1.4\n");
        writer.Flush();
        var offsets = new List<long> { 0 };
        foreach (var (objectText, index) in objects.Select((value, index) => (value, index)))
        {
            writer.Flush();
            offsets.Add(output.Position);
            writer.Write($"{index + 1} 0 obj\n{objectText}\nendobj\n");
        }

        writer.Flush();
        var xref = output.Position;
        writer.Write($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1))
        {
            writer.Write($"{offset:0000000000} 00000 n \n");
        }

        writer.Write($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        writer.Flush();
        return output.ToArray();
    }

    private static double Mm(double value) => value * 72 / 25.4;

    private static string EscapeText(string text)
    {
        return text.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
    }

    private static (string r, string g, string b) ParseColor(string color)
    {
        if (!color.StartsWith('#') || color.Length != 7)
        {
            return ("0", "0", "0");
        }

        return (
            (Convert.ToInt32(color[1..3], 16) / 255d).ToString("0.###", CultureInfo.InvariantCulture),
            (Convert.ToInt32(color[3..5], 16) / 255d).ToString("0.###", CultureInfo.InvariantCulture),
            (Convert.ToInt32(color[5..7], 16) / 255d).ToString("0.###", CultureInfo.InvariantCulture));
    }

    private static (string r, string g, string b)? ParseOptionalColor(string color)
    {
        return string.Equals(color, "none", StringComparison.OrdinalIgnoreCase)
            ? null
            : ParseColor(color);
    }
}
