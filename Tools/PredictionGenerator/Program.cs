using ComunioAdminTools.PredictionGenerator;

if (args.Length is < 1 or > 2)
{
    throw new ArgumentException("Expected output.json [market.html]");
}

using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

var html = args.Length == 2
    ? await File.ReadAllTextAsync(args[1])
    : await client.GetStringAsync("https://www.futbolfantasy.com/analytics/comunio/mercado");

// Refuse a partial page or a small subset after a markup change.
var json = MarketParser.Generate(html, minimumPlayers: 400);
var output = Path.GetFullPath(args[0]);
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
await File.WriteAllTextAsync(output + ".tmp", json);
File.Move(output + ".tmp", output, overwrite: true);
