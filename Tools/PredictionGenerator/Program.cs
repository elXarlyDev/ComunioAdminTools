using ComunioAdminTools.PredictionGenerator;

if (args.Length is < 1 or > 2)
{
    throw new ArgumentException("Expected output.json [market.html]");
}

using var client = new HttpClient(new HttpClientHandler { UseCookies = false })
{
    Timeout = TimeSpan.FromSeconds(30),
    MaxResponseContentBufferSize = 10 * 1024 * 1024
};

try
{
    var html = args.Length == 2
        ? await File.ReadAllTextAsync(args[1])
        : await new MarketDownload(client, Console.Error).Fetch();

    if (html is null)
    {
        Console.Error.WriteLine("No se pudo descargar el mercado. No se ha generado un JSON nuevo.");
        return 1;
    }

    var json = MarketParser.Generate(html, minimumPlayers: 400);
    var output = Path.GetFullPath(args[0]);
    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
    await File.WriteAllTextAsync(output + ".tmp", json);
    File.Move(output + ".tmp", output, overwrite: true);
    Console.WriteLine($"JSON generado: {new FileInfo(output).Length} bytes.");
    return 0;
}
catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"Error de generación ({error.GetType().Name}): {error.Message}");
    return 1;
}
