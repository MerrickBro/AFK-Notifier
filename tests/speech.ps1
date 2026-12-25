param([string]$Worker)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Speech
[Console]::InputEncoding = New-Object Text.UTF8Encoding $false
$exe = (Resolve-Path $Worker).Path

# --== PHRASES ==--
$cases = @(
    @('Yeah', 'yeah', $true), @('Yeah', 'yeah I think so', $true), @('Yeah', 'hey are you there? yeah', $true),
    @('Yeah', 'yes', $false), @('Yeah', 'no', $false), @('Yeah', 'here we go again', $false),
    @('Yeah', 'okay okay let me check', $false), @('Yeah', 'I think we should go to the store', $false),
    @('AFK', 'A F K', $true), @('AFK', "I'm A F K", $true), @('AFK', 'going A F K for a minute', $true),
    @('AFK', 'I ate a cake for breakfast today', $false), @('AFK', 'hey are you there', $false),
    @("I'm here", "I'm here", $true), @("I'm here", 'here we go again', $false)
)

# --== HELPERS ==--
# -= Spoken phrase as 16 kHz mono samples, with silence around it =-
function Speak($text, $voice, $rate) {
    $s = New-Object System.Speech.Synthesis.SpeechSynthesizer
    $s.SelectVoice($voice); $s.Rate = $rate
    $m = New-Object IO.MemoryStream
    $s.SetOutputToAudioStream($m, (New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo 16000, Sixteen, Mono))
    $s.Speak($text); $s.Dispose()
    return , ([byte[]]::new(16000) + $m.ToArray() + [byte[]]::new(64000))
}

# -= What the worker answers to some audio =-
function Hear($trigger, [byte[]]$audio) {
    $i = New-Object Diagnostics.ProcessStartInfo $exe, "`"$trigger`""
    $i.UseShellExecute = $false; $i.RedirectStandardInput = $true; $i.RedirectStandardOutput = $true
    $p = [Diagnostics.Process]::Start($i)
    $out = $p.StandardOutput.ReadToEndAsync()
    try { $p.StandardInput.BaseStream.Write($audio, 0, $audio.Length); $p.StandardInput.Close() } catch { }
    $p.WaitForExit()
    return $out.Result
}

# --== RUN ==--
$bad = Hear 'merrickbro' ([byte[]]::new(3200))
if ($bad -notmatch 'does not know') { throw "An unknown trigger word was accepted: $bad" }
Write-Host 'ok   an unknown trigger word is refused'

$voices = (New-Object System.Speech.Synthesis.SpeechSynthesizer).GetInstalledVoices() | ForEach-Object { $_.VoiceInfo.Name }
$wrong = 0
foreach ($voice in $voices) {
    foreach ($rate in 0, 3) {
        foreach ($c in $cases) {
            $said = Hear $c[0] (Speak $c[1] $voice $rate)
            if ($said -notmatch '"ready"') { throw "The worker did not start: $said" }
            $hit = $said -match '"type":"trigger"'
            $ok = $hit -eq $c[2]
            if (-not $ok) { $wrong++ }
            Write-Host ("{0} [{1}] in '{2}' ({3}, {4}): {5}" -f $(if ($ok) { 'ok  ' } else { 'FAIL' }), $c[0], $c[1], $voice, $rate, $(if ($hit) { 'heard' } else { 'not heard' }))
            if (-not $ok) { Write-Host $said }
        }
    }
}
if ($wrong) { throw "$wrong phrases went wrong" }
