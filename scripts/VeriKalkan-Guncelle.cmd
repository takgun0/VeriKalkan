@echo off
rem VeriKalkan'i en yeni surume gecirir. VeriKalkan.exe ile ayni klasorde dursun, cift tikla.
setlocal
title VeriKalkan
set "VK_DOSYA=%~f0"
set "VK_ADIM=%~1"
powershell -NoProfile -ExecutionPolicy Bypass -Command ". ([scriptblock]::Create(([IO.File]::ReadAllText($env:VK_DOSYA) -split '(?m)^:PS\r?$', 2)[1]))"
if %errorlevel%==10 exit /b 0
echo.
pause
exit /b

:PS
# Buradan sonrası PowerShell'dir. Sırası:
#   1. GitHub'daki son sürüme bakar; yeni sürüm yoksa hiçbir şey yapmaz.
#   2. Yönetici izni ister, yeni sürümü indirir ve SHA-256 özetini GitHub'daki ile karşılaştırır.
#   3. Uygulamayı kapatır, dosyayı değiştirir, yeniden açar. Açılmazsa eski sürümü geri koyar.
# Çıkış kodu 10: iş yönetici penceresinde sürüyor, bu pencere beklemeden kapansın.
$ErrorActionPreference = 'Stop'
$adres = 'https://api.github.com/repos/takgun0/VeriKalkan/releases/latest'
$klasor = Split-Path $env:VK_DOSYA
$exe = Join-Path $klasor 'VeriKalkan.exe'
$yeni = "$exe.indirilen"
$eski = "$exe.eski"
$yoneticiAdimi = $env:VK_ADIM -like 'kur*'
$modBeklendi = $env:VK_ADIM -eq 'kur-mod'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

function Surum($metin) { $v = [version]$metin; New-Object version $v.Major, $v.Minor, ([Math]::Max($v.Build, 0)) }

# Tasarruf Modu açıkken giden trafik engellidir ve indirme yapılamaz.
function InternetEngelli {
    $fw = New-Object -ComObject HNetCfg.FwPolicy2
    foreach ($kod in 1, 2, 4) { if (($fw.CurrentProfileTypes -band $kod) -and $fw.DefaultOutboundAction($kod) -eq 0) { return $true } }
    return $false
}

function SonSurum {
    while ($true) {
        try { return Invoke-RestMethod $adres -UseBasicParsing -TimeoutSec 20 -Headers @{ 'User-Agent' = 'VeriKalkan-Guncelle' } }
        catch {
            if ($_.Exception.Response) { throw 'GitHub şu an yanıt vermiyor. Biraz sonra yeniden dene.' }
            if (-not (InternetEngelli)) { throw 'İnternete ulaşılamadı. Bağlantını kontrol edip yeniden dene.' }
        }
        Write-Host 'Tasarruf Modu açık olduğu için güncelleme indirilemiyor.' -ForegroundColor Yellow
        Write-Host "VeriKalkan'da Tasarruf Modu'nu kapat; güncelleme kendiliğinden devam edecek."
        $script:modBeklendi = $true
        while (InternetEngelli) { Start-Sleep 2 }
        Start-Sleep 2
    }
}

function OlculuMu {
    try {
        $profil = [Windows.Networking.Connectivity.NetworkInformation, Windows.Networking.Connectivity, ContentType = WindowsRuntime]::GetInternetConnectionProfile()
        return "$($profil.GetConnectionCost().NetworkCostType)" -in 'Fixed', 'Variable'
    } catch { return $false }
}

function Indir($url, $hedef, $boyut) {
    $istek = [Net.WebRequest]::CreateHttp($url)
    $istek.UserAgent = 'VeriKalkan-Guncelle'
    $istek.ReadWriteTimeout = 60000
    $yanit = $istek.GetResponse()
    try {
        $gelen = $yanit.GetResponseStream()
        $dosya = [IO.File]::Create($hedef)
        try {
            $parca = New-Object byte[] 1048576
            $toplam = 0L; $son = -1
            while (($n = $gelen.Read($parca, 0, $parca.Length)) -gt 0) {
                $dosya.Write($parca, 0, $n)
                $toplam += $n
                $yuzde = [int][Math]::Floor($toplam * 100 / $boyut)
                if ($yuzde -ne $son) { Write-Host -NoNewline "`rİndiriliyor: %$yuzde "; $son = $yuzde }
            }
        } finally { $dosya.Dispose() }
    } finally { $yanit.Dispose(); Write-Host '' }
}

# Yalnızca bu klasördeki VeriKalkan; aynı adlı başka bir programa dokunulmaz.
function AcikOlanlar { @(Get-Process VeriKalkan -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }) }

try {
    if (-not (Test-Path -LiteralPath $exe)) { throw "VeriKalkan.exe bulunamadı. Bu dosyayı VeriKalkan.exe ile aynı klasöre koyup yeniden çift tıkla." }

    Write-Host 'Yeni sürüm var mı bakılıyor...'
    $son = SonSurum
    $kurulu = Surum (Get-Item -LiteralPath $exe).VersionInfo.FileVersion
    $sonSurum = Surum ($son.tag_name -replace '^v')
    if ($sonSurum -le $kurulu) { Write-Host "VeriKalkan güncel ($kurulu)." -ForegroundColor Green; exit 0 }

    $dosya = $son.assets | Where-Object name -eq 'VeriKalkan.exe' | Select-Object -First 1
    if (-not $dosya -or $dosya.digest -notlike 'sha256:*') { throw 'Yeni sürümün dosyası henüz hazır değil. Biraz sonra yeniden dene.' }
    $mb = [Math]::Round($dosya.size / 1000000)

    if (-not $yoneticiAdimi) {
        Write-Host "Yeni sürüm var: $kurulu -> $sonSurum ($mb MB)" -ForegroundColor Cyan
        if (OlculuMu) {
            $cevap = Read-Host "Hotspot'a ya da ölçülü bir ağa bağlısın. $mb MB indirilsin mi? (E/H)"
            if ($cevap -notmatch '^\s*[eE]') { Write-Host 'Güncelleme yapılmadı.'; exit 0 }
        }
        Write-Host 'Yönetici izni isteniyor...'
        try { Start-Process $env:VK_DOSYA -ArgumentList $(if ($modBeklendi) { 'kur-mod' } else { 'kur' }) -Verb RunAs }
        catch { throw 'Yönetici izni verilmedi, güncelleme yapılmadı.' }
        exit 10
    }

    try { Indir $dosya.browser_download_url $yeni $dosya.size }
    catch { throw 'İndirme tamamlanamadı, güncelleme yapılmadı. Bağlantını kontrol edip yeniden dene.' }
    if ("sha256:$((Get-FileHash -LiteralPath $yeni -Algorithm SHA256).Hash)" -ne $dosya.digest) { throw 'İndirilen dosya bozuk çıktı, güncelleme yapılmadı. Yeniden dene.' }

    Write-Host 'Uygulama değiştiriliyor...'
    AcikOlanlar | Stop-Process -Force
    for ($i = 0; $i -lt 20 -and (AcikOlanlar).Count; $i++) { Start-Sleep -Milliseconds 500 }

    Move-Item -LiteralPath $exe $eski -Force
    try {
        Move-Item -LiteralPath $yeni $exe
        $surec = Start-Process $exe -WorkingDirectory $klasor -PassThru
        if ($surec.WaitForExit(8000) -and $surec.ExitCode -ne 0) { throw 'Yeni sürüm açılamadı.' }
    } catch {
        AcikOlanlar | Stop-Process -Force
        Start-Sleep 1
        Move-Item -LiteralPath $eski $exe -Force
        Start-Process $exe -WorkingDirectory $klasor
        throw "Yeni sürüm açılamadı, eski sürüm ($kurulu) geri kondu."
    }
    Remove-Item -LiteralPath $eski -Force -ErrorAction SilentlyContinue

    Write-Host "Tamam. VeriKalkan $sonSurum sürümüne geçti." -ForegroundColor Green
    if ($modBeklendi) { Write-Host "Tasarruf Modu'nu yeniden açmayı unutma." -ForegroundColor Yellow }
    exit 0
} catch {
    Remove-Item -LiteralPath $yeni -Force -ErrorAction SilentlyContinue
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}
