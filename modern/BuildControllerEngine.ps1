param(
    [Parameter(Mandatory=$true)][string]$OriginalEngine,
    [Parameter(Mandatory=$true)][string]$OutputEngine
)
$ErrorActionPreference = 'Stop'
# This distribution includes the original controller as a compiled .NET Framework engine.
# Build a companion copy for the dashboard, preserving the original for other launchers.
$original = (Resolve-Path -LiteralPath $OriginalEngine).Path
$output = [IO.Path]::GetFullPath($OutputEngine)
if ($original -eq $output) { throw 'Build the companion engine to a separate path.' }
if ((Get-FileHash -LiteralPath $original).Hash -ne '1959BB9073203B804857AFBCF644FA6986E03E42D58FF9F944C70CE5551A7999') {
    throw 'Review the shutdown routine before building with a different engine version.'
}
$bytes = [IO.File]::ReadAllBytes($original)
$assembly = [Reflection.Assembly]::Load($bytes)
$program = $assembly.GetType('RazerPadFan.Program', $true)
$main = $assembly.EntryPoint.GetMethodBody().GetILAsByteArray()
# Match the complete stack-balanced statement WriteChroma(devH, 2, ChromaOff).
$flags = [Reflection.BindingFlags]'Public, NonPublic, Static'
$statement = [byte[]](@(0x7e) + [BitConverter]::GetBytes($program.GetField('devH',$flags).MetadataToken) +
    @(0x18,0x7e) + [BitConverter]::GetBytes($program.GetField('ChromaOff',$flags).MetadataToken) +
    @(0x28) + [BitConverter]::GetBytes($program.GetMethod('WriteChroma',$flags).MetadataToken) + @(0x26))
$encoding = [Text.Encoding]::GetEncoding(28591)
function Find-UniqueBytes([byte[]]$buffer, [byte[]]$sequence) {
    $body = $encoding.GetString($buffer)
    $pattern = $encoding.GetString($sequence)
    $offset = $body.IndexOf($pattern, [StringComparison]::Ordinal)
    if ($offset -lt 0 -or $offset -ne $body.LastIndexOf($pattern, [StringComparison]::Ordinal)) {
        throw 'Could not uniquely identify the expected shutdown instructions.'
    }
    return $offset
}
$methodOffset = Find-UniqueBytes $bytes $main
$shutdownOffset = Find-UniqueBytes $main $statement
# NOP just the lights-off write. Fan shutdown, locks, exception regions and handle release retain their offsets.
[Array]::Clear($bytes, $methodOffset + $shutdownOffset, $statement.Length)
[IO.File]::WriteAllBytes($output, $bytes)