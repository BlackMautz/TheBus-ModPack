$ErrorActionPreference = "Stop"
$menuDir = Join-Path $PSScriptRoot "Menu"
$piperDir = Join-Path $menuDir "piper"
$voicesDir = Join-Path $menuDir "voices"
$whisperDir = Join-Path $menuDir "whisper"
$llmDir = Join-Path $menuDir "llm"
$tmpDir = Join-Path $menuDir "_tmp_setup"

New-Item -ItemType Directory -Path $piperDir, $voicesDir, $whisperDir, $llmDir, $tmpDir -Force | Out-Null

function Download-File($url, $dst, $label) {
    if (Test-Path $dst) {
        Write-Host "[OK] Bereits vorhanden: $label" -ForegroundColor Green
        return
    }
    Write-Host "[DL] Lade $label ..." -ForegroundColor Cyan
    curl.exe -L --fail --retry 3 -o $dst $url
}

# 1. Piper TTS (Windows x64)
if (-not (Test-Path (Join-Path $piperDir "piper.exe"))) {
    $piperZip = Join-Path $tmpDir "piper.zip"
    Download-File "https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip" $piperZip "Piper TTS Engine"
    Expand-Archive -Path $piperZip -DestinationPath $tmpDir -Force
    Copy-Item -Path (Join-Path $tmpDir "piper\*") -Destination $piperDir -Recurse -Force
}

# 2. Deutsche Piper-Stimmen (inkl. 236 MLS-Fahrerstimmen)
$voices = @(
    @{ Name="de_DE-thorsten-high"; Path="de/de_DE/thorsten/high/de_DE-thorsten-high" },
    @{ Name="de_DE-thorsten_emotional-medium"; Path="de/de_DE/thorsten_emotional/medium/de_DE-thorsten_emotional-medium" },
    @{ Name="de_DE-mls-medium"; Path="de/de_DE/mls/medium/de_DE-mls-medium" },
    @{ Name="de_DE-pavoque-low"; Path="de/de_DE/pavoque/low/de_DE-pavoque-low" },
    @{ Name="de_DE-karlsson-low"; Path="de/de_DE/karlsson/low/de_DE-karlsson-low" },
    @{ Name="de_DE-kerstin-low"; Path="de/de_DE/kerstin/low/de_DE-kerstin-low" },
    @{ Name="de_DE-ramona-low"; Path="de/de_DE/ramona/low/de_DE-ramona-low" }
)
$hfVoiceBase = "https://huggingface.co/rhasspy/piper-voices/resolve/main"
foreach ($v in $voices) {
    Download-File "$hfVoiceBase/$($v.Path).onnx" (Join-Path $voicesDir "$($v.Name).onnx") "$($v.Name).onnx"
    Download-File "$hfVoiceBase/$($v.Path).onnx.json" (Join-Path $voicesDir "$($v.Name).onnx.json") "$($v.Name).onnx.json"
}

# 3. Whisper Offline STT (Mikrofon)
if (-not (Test-Path (Join-Path $whisperDir "whisper-cli.exe"))) {
    $wZip = Join-Path $tmpDir "whisper.zip"
    Download-File "https://github.com/ggml-org/whisper.cpp/releases/download/v1.7.5/whisper-bin-x64.zip" $wZip "Whisper CLI (x64)"
    Expand-Archive -Path $wZip -DestinationPath $tmpDir\whisper_ext -Force
    Get-ChildItem "$tmpDir\whisper_ext" -Recurse -File | Copy-Item -Destination $whisperDir -Force
}
Download-File "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.bin" (Join-Path $whisperDir "ggml-base.bin") "Whisper ggml-base.bin (141 MB)"

# 4. Lokale Live-KI (llama-server + Gemma-3-4B-IT Q4_K_M)
if (-not (Test-Path (Join-Path $llmDir "llama-server.exe"))) {
    Write-Host "[DL] Ermittle aktuelles llama.cpp Windows CPU Release..." -ForegroundColor Cyan
    $rel = Invoke-RestMethod -Uri "https://api.github.com/repos/ggml-org/llama.cpp/releases/latest" -Headers @{ "User-Agent"="TheBusFunk-Setup" }
    $asset = $rel.assets | Where-Object { $_.name -match "bin-win-cpu-x64\.zip$" } | Select-Object -First 1
    if ($asset) {
        $lZip = Join-Path $tmpDir "llama.zip"
        Download-File $asset.browser_download_url $lZip $asset.name
        Expand-Archive -Path $lZip -DestinationPath $llmDir -Force
    }
}
Download-File "https://huggingface.co/bartowski/google_gemma-3-4b-it-GGUF/resolve/main/google_gemma-3-4b-it-Q4_K_M.gguf" (Join-Path $llmDir "gemma-3-4b-it-Q4_K_M.gguf") "Gemma-3-4B-IT Q4_K_M (2.37 GB)"

Remove-Item $tmpDir -Recurse -Force -ErrorAction SilentlyContinue
Write-Host ""
Write-Host "FERTIG! Alle Offline-KI-Modelle sind installiert. Du kannst The Bus jetzt starten!" -ForegroundColor Green
