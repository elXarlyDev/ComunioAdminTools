using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

using HtmlAgilityPack;

namespace ComunioAdminTools.PredictionGenerator;

public sealed class MarketDownload(HttpClient client, TextWriter log, Func<TimeSpan, Task>? wait = null)
{
    private const string Market = "https://www.futbolfantasy.com/analytics/comunio/mercado";
    private const int Attempts = 3;

    private static readonly string[] DiagnosticHeaders =
    [
        "Server", "Date", "Via", "Retry-After", "CF-Ray", "CF-Mitigated", "X-Request-Id",
        "X-Cache", "X-RateLimit-Limit", "X-RateLimit-Remaining", "X-RateLimit-Current", "X-RateLimit-Window"
    ];

    public async Task<string?> Fetch()
    {
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            var delay = TimeSpan.FromSeconds(5 * attempt);
            var timer = Stopwatch.StartNew();
            log.WriteLine($"[{DateTimeOffset.UtcNow:O}] GET {Market} (intento {attempt}/{Attempts})");

            try
            {
                using var response = await client.GetAsync(Market);
                var uri = response.RequestMessage?.RequestUri;
                var content = response.Content.Headers;

                log.WriteLine($"HTTP/{response.Version} {(int)response.StatusCode} {Clean(response.ReasonPhrase)} " +
                    $"en {timer.ElapsedMilliseconds} ms, destino {Clean(uri?.GetLeftPart(UriPartial.Path))}, " +
                    $"tipo {Clean(content.ContentType?.ToString())}, bytes {content.ContentLength?.ToString() ?? "desconocidos"}");

                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadAsStringAsync();
                }

                foreach (var header in DiagnosticHeaders)
                {
                    if (response.Headers.TryGetValues(header, out var values))
                    {
                        log.WriteLine($"  {header}: {Clean(string.Join(", ", values))}");
                    }
                }

                var body = await response.Content.ReadAsStringAsync();
                log.WriteLine($"  Respuesta: {Describe(body)}");

                if ((int)response.StatusCode < 500 && response.StatusCode is not (HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests))
                {
                    return null;
                }

                var retry = response.Headers.RetryAfter;
                var requested = retry?.Delta ?? retry?.Date - DateTimeOffset.UtcNow;

                if (requested > TimeSpan.FromMinutes(1))
                {
                    log.WriteLine("Retry-After supera un minuto. Se aplaza hasta la próxima ejecución.");
                    return null;
                }

                if (requested > delay)
                {
                    delay = requested.Value;
                }
            }
            catch (OperationCanceledException)
            {
                log.WriteLine($"Tiempo de espera agotado tras {timer.ElapsedMilliseconds} ms (límite {client.Timeout}).");
            }
            catch (HttpRequestException error)
            {
                var cause = error.GetBaseException();
                var socket = (cause as SocketException)?.SocketErrorCode;
                log.WriteLine($"Error tras {timer.ElapsedMilliseconds} ms: {error.HttpRequestError}, {cause.GetType().Name} {socket} {Clean(cause.Message)}");
            }

            if (attempt < Attempts)
            {
                log.WriteLine($"Nuevo intento en {delay.TotalSeconds:F1} s.");
                await (wait ?? Task.Delay)(delay);
            }
        }

        return null;
    }

    private static string Describe(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return "(vacía)";
        }

        var fragment = body[..Math.Min(body.Length, 8192)];

        if (!fragment.TrimStart().StartsWith('<'))
        {
            return Clean(fragment);
        }

        var document = new HtmlDocument();
        document.LoadHtml(fragment);

        var text = document.DocumentNode.SelectNodes("//title|//h1|//h2|//p")?
            .Take(4).Select(node => WebUtility.HtmlDecode(node.InnerText));

        return text is null ? "HTML sin título ni mensaje visible" : Clean(string.Join(" | ", text));
    }

    private static string Clean(string? value)
    {
        var line = Regex.Replace(value ?? "", @"[\s\p{Cc}]+", " ").Trim().Replace("##[", "# [");
        line = Regex.Replace(line, @"(?i)(authorization|cookie|token|password|secret|api[_-]?key|bearer|session|credential).*", "[oculto]");
        line = Regex.Replace(line, @"\?\S+|[\w-]{40,}", "[oculto]");
        return line[..Math.Min(line.Length, 350)];
    }
}
