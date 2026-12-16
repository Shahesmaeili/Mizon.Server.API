[CmdletBinding()]
param(
    [Parameter(Mandatory)] [guid] $MusicId,
    [Parameter(Mandatory)] [guid] $ModelVersionId,
    [Parameter(Mandatory)] [guid] $MusicFileId,
    [Parameter(Mandatory)] [string] $Vocals,
    [Parameter(Mandatory)] [string] $Instrumental,
    [Parameter(Mandatory)] [string] $Model,
    [string] $Index,
    [Parameter(Mandatory)] [string] $Applio,
    [Parameter(Mandatory)] [string] $Python,
    [Parameter(Mandatory)] [string] $CatalogTool,
    [Parameter(Mandatory)] [string] $OutputDirectory
)

$ErrorActionPreference = 'Stop'
foreach ($name in 'Vocals', 'Instrumental', 'Model', 'Applio', 'Python', 'CatalogTool') {
    Set-Variable -Name $name -Value (Resolve-Path -LiteralPath (Get-Variable -Name $name -ValueOnly)).Path
}
if ($Index) { $Index = (Resolve-Path -LiteralPath $Index).Path }
$claim = & dotnet $CatalogTool --local-development claim $MusicId $ModelVersionId $MusicFileId
if ($LASTEXITCODE -ne 0) { throw 'Could not acquire the database conversion job.' }
$state, $publicId = $claim.Trim().Split(' ', 2)
if ($state -eq 'Ready' -or $state -eq 'Processing') { $claim; return }
if ($state -ne 'Claimed') { throw 'Unexpected conversion claim state.' }

$published = $false
try {
    $directory = New-Item -ItemType Directory -Force (Join-Path $OutputDirectory $publicId)
    $mix = Join-Path $directory.FullName 'mix.flac'
    $converted = Join-Path $directory.FullName 'vocals.flac'
    $raw = Join-Path $directory.FullName 'conversion.wav'

    Push-Location $Applio
    try {
        $parameters = @('core.py', 'infer', '--f0-method', 'rmvpe', '--input-path', $Vocals,
            '--output-path', $raw, '--pth-path', $Model, '--export-format', 'WAV')
        if ($Index) { $parameters += @('--index-path', $Index) }
        & $Python @parameters
        if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $raw -PathType Leaf)) {
            throw 'The verified RVC runner did not produce a vocal file.'
        }
    }
    finally { Pop-Location }

    $duration = & ffprobe -v error -show_entries format=duration -of default=nw=1:nk=1 $Instrumental
    if ($LASTEXITCODE -ne 0) { throw 'The reference instrumental could not be decoded.' }
    $target = [double]::Parse($duration, [Globalization.CultureInfo]::InvariantCulture)
    $rawDuration = & ffprobe -v error -show_entries format=duration -of default=nw=1:nk=1 $raw
    if ($LASTEXITCODE -ne 0 -or [Math]::Abs([double]::Parse($rawDuration, [Globalization.CultureInfo]::InvariantCulture) - $target) -gt 0.1) {
        throw 'The inferred vocal has drifted from the source timeline.'
    }
    & ffmpeg -v error -y -i $raw -af "aresample=44100,apad,atrim=duration=$duration" -ac 2 -c:a flac $converted
    if ($LASTEXITCODE -ne 0) { throw 'Could not encode the aligned vocal.' }
    & ffmpeg -v error -y -i $Instrumental -i $converted -filter_complex 'amix=inputs=2:duration=first:normalize=0,alimiter=limit=0.95:level=0:latency=1' -c:a flac $mix
    if ($LASTEXITCODE -ne 0) { throw 'Could not encode the shared mix.' }
    $mixDuration = & ffprobe -v error -show_entries format=duration -of default=nw=1:nk=1 $mix
    if ($LASTEXITCODE -ne 0 -or [Math]::Abs([double]::Parse($mixDuration, [Globalization.CultureInfo]::InvariantCulture) - $target) -gt 0.02) {
        throw 'The final mix duration does not match the source.'
    }
    & dotnet $CatalogTool --local-development variant $MusicId $ModelVersionId $MusicFileId $mix $converted $mixDuration
    if ($LASTEXITCODE -ne 0) { throw 'Could not publish the verified mix.' }
    $published = $true
    Remove-Item -LiteralPath $raw -ErrorAction SilentlyContinue
}
finally {
    if (!$published) { & dotnet $CatalogTool --local-development fail $publicId worker_failed }
}
