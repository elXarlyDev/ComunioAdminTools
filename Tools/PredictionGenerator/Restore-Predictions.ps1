param(
    [Parameter(Mandatory = $true)][string]$PagesUrl,
    [Parameter(Mandatory = $true)][string]$OutputFile
)

$ErrorActionPreference = 'Stop'
$url = $PagesUrl.TrimEnd('/') + '/data/probabilidades.json'
$temporaryFile = [IO.Path]::GetTempFileName()
Write-Host '::warning::No se han generado predicciones nuevas. Se intentará recuperar el JSON publicado.'

try {
    Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 15 -OutFile $temporaryFile -Headers @{ 'Cache-Control' = 'no-cache' }
    $file = Get-Item -LiteralPath $temporaryFile
    if ($file.Length -gt 512KB) { throw 'El fichero supera 512 KB.' }

    $feed = [IO.File]::ReadAllText($temporaryFile) | ConvertFrom-Json
    $updated = [DateTimeOffset]$feed.updatedAt
    if ($feed.matchday -lt 1 -or !$feed.updatedAt -or $updated -gt [DateTimeOffset]::UtcNow.AddMinutes(5) -or
        $feed.players -isnot [array]) { throw 'La jornada, la fecha o la lista de jugadores no son válidas.' }

    $count = 0
    foreach ($player in $feed.players) {
        if ($player.id -lt 1 -or [string]::IsNullOrWhiteSpace($player.name)) { throw 'Jugador no válido.' }
        if ($null -eq $player.probability) { continue }
        if ($player.probability -isnot [long] -and $player.probability -isnot [int] -or
            $player.probability -lt 0 -or $player.probability -gt 100) { throw 'Porcentaje no válido.' }
        $count++
    }

    if ($count -lt 400) { throw "Solo hay $count porcentajes válidos." }

    $destination = [IO.Path]::GetFullPath($OutputFile)
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination)) | Out-Null
    [IO.File]::Copy($temporaryFile, $destination, $true)
    Write-Host "Recuperada jornada $($feed.matchday), $count porcentajes, fecha original $($updated.ToString('O'))."
    if ($updated -lt [DateTimeOffset]::UtcNow.AddHours(-2)) {
        Write-Host '::warning::Los datos superan dos horas. Los clientes mostrarán guiones hasta la próxima actualización.'
    }
}
catch {
    $status = $_.Exception.Response.StatusCode
    $reason = if ($status) { "HTTP $([int]$status)" } else { $_.Exception.GetType().Name }
    Write-Host "::warning::No se pudo recuperar el JSON anterior ($reason). Se publicará la PWA sin predicciones."
}
finally {
    Remove-Item -LiteralPath $temporaryFile -ErrorAction SilentlyContinue
}
