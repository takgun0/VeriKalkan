<#
.SYNOPSIS
    VeriKalkan açılmıyorsa internet ayarlarını elle eski haline döndürür.

.DESCRIPTION
    1. VeriKalkan'ın Tasarruf Modu açılırken geçici olarak kapattığı Windows kurallarını yeniden açar
       (%AppData%\VeriKalkan\protection.json içindeki listeye göre).
    2. Giden trafik ayarını VeriKalkan'dan önceki haline döndürür (kayıt yoksa: serbest).
    3. VeriKalkan grubundaki tüm kuralları siler ("her zaman engelli" kuralları da dahil).
    4. protection.json dosyasını yedek adıyla kenara koyar.
    5. Chrome ve Edge'e yazılan tasarruf ayarlarını eski haline döndürür (browser-policy.json).

    Yönetici PowerShell'de çalıştır. Önce -SadeceGoster ile ne yapacağını görebilirsin.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\Acil-Durum.ps1 -SadeceGoster
    powershell -ExecutionPolicy Bypass -File .\Acil-Durum.ps1
#>
param([switch]$SadeceGoster)

$ErrorActionPreference = 'Stop'
$grup = 'VeriKalkan'
$profiller = @{ Domain = 1; Private = 2; Public = 4 }
$durumDosyasi = Join-Path $env:APPDATA 'VeriKalkan\protection.json'
$tarayiciDosyasi = Join-Path $env:APPDATA 'VeriKalkan\browser-policy.json'

if (-not $SadeceGoster) {
    $yonetici = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    if (-not $yonetici) { throw 'Bu betiği yönetici olarak açılmış PowerShell penceresinde çalıştır.' }
}

$fw = New-Object -ComObject HNetCfg.FwPolicy2

# VeriKalkan'daki RuleFingerprint.Of ile birebir aynı parmak izi.
function Duzle($s) { if ($null -eq $s) { '' } else { ([string]$s).Trim().ToLowerInvariant() } }
function Oku($kural, $alan) { try { $kural.$alan } catch { $null } }
function ParmakIzi($k) {
    @(
        (Duzle (Oku $k 'Name')), (Duzle (Oku $k 'ApplicationName')), (Duzle (Oku $k 'ServiceName')),
        (Duzle (Oku $k 'LocalAppPackageId')), (Duzle (Oku $k 'Grouping')), (Oku $k 'Protocol'),
        (Duzle (Oku $k 'LocalPorts')), (Duzle (Oku $k 'RemotePorts')), (Duzle (Oku $k 'RemoteAddresses')),
        (Oku $k 'Profiles'), (Oku $k 'Direction'), (Oku $k 'Action')
    ) -join '|'
}

$durum = $null
if (Test-Path $durumDosyasi) {
    $durum = Get-Content $durumDosyasi -Raw -Encoding UTF8 | ConvertFrom-Json
    Write-Host "Kayıtlı durum bulundu: $($durum.phase)"
} else {
    Write-Host 'Kayıtlı durum yok (protection.json bulunamadı).'
}

# 1. Kapatılan kuralları geri aç
$acilacak = @{}
if ($durum -and $durum.disabledRules) {
    foreach ($p in $durum.disabledRules.PSObject.Properties) { $acilacak[$p.Name] = [int]$p.Value }
}
$acilan = 0
if ($acilacak.Count -gt 0) {
    foreach ($k in @($fw.Rules)) {
        if ($k.Enabled) { continue }
        $iz = ParmakIzi $k
        if ($acilacak.ContainsKey($iz) -and $acilacak[$iz] -gt 0) {
            if (-not $SadeceGoster) { $k.Enabled = $true }
            $acilacak[$iz]--
            $acilan++
        }
    }
}
Write-Host "Yeniden açılacak Windows kuralı: $acilan"

# 2. Giden trafik ayarını geri yükle
foreach ($ad in $profiller.Keys) {
    $kod = $profiller[$ad]
    $kayit = if ($durum) { $durum.profiles | Where-Object { $_.profile -eq $ad } } else { $null }
    $engelli = if ($kayit) { [bool]$kayit.outboundBlocked } else { $false }
    $simdi = $fw.DefaultOutboundAction($kod)
    $hedef = if ($engelli) { 0 } else { 1 }
    Write-Host ("{0}: giden trafik şu an {1}, olacak: {2}" -f $ad, $(if ($simdi -eq 0) { 'engelli' } else { 'serbest' }), $(if ($hedef -eq 0) { 'engelli' } else { 'serbest' }))
    if (-not $SadeceGoster -and $simdi -ne $hedef) {
        [void]$fw.GetType().InvokeMember('DefaultOutboundAction', [Reflection.BindingFlags]::SetProperty, $null, $fw, @($kod, $hedef))
    }
    if ($kayit -and -not $SadeceGoster) {
        [void]$fw.GetType().InvokeMember('FirewallEnabled', [Reflection.BindingFlags]::SetProperty, $null, $fw, @($kod, [bool]$kayit.firewallEnabled))
    }
}

# 3. VeriKalkan kurallarını sil
Write-Host "Silinecek VeriKalkan kuralı: $(@($fw.Rules | Where-Object { $_.Grouping -eq $grup }).Count)"
if (-not $SadeceGoster) {
    for ($i = 0; $i -lt 1000; $i++) {
        $kalan = @($fw.Rules | Where-Object { $_.Grouping -eq $grup } | Select-Object -First 1)
        if ($kalan.Count -eq 0) { break }
        $fw.Rules.Remove($kalan[0].Name)
    }
}

# 4. Durum dosyasını kenara koy
if ($durum -and -not $SadeceGoster) {
    Move-Item $durumDosyasi "$durumDosyasi.acil-durum-yedegi" -Force
}

# 5. Chrome ve Edge tasarruf ayarlarını geri al
if (Test-Path $tarayiciDosyasi) {
    $tarayici = Get-Content $tarayiciDosyasi -Raw -Encoding UTF8 | ConvertFrom-Json
    Write-Host "Geri alınacak tarayıcı ayarı: $(@($tarayici.values).Count)"
    if (-not $SadeceGoster) {
        $hklm = [Microsoft.Win32.RegistryKey]::OpenBaseKey('LocalMachine', 'Registry64')
        foreach ($v in @($tarayici.values)) {
            $anahtar = $hklm.OpenSubKey($v.key, $true)
            if ($null -eq $anahtar) { continue }
            if ($null -ne $v.previous) { $anahtar.SetValue($v.name, [int]$v.previous, 'DWord') }
            else { $anahtar.DeleteValue($v.name, $false) }
            $anahtar.Close()
        }
        foreach ($yol in @($tarayici.createdKeys | Sort-Object { $_.Length } -Descending)) {
            $anahtar = $hklm.OpenSubKey($yol)
            if ($null -eq $anahtar) { continue }
            $bos = $anahtar.ValueCount -eq 0 -and $anahtar.SubKeyCount -eq 0
            $anahtar.Close()
            if ($bos) { $hklm.DeleteSubKey($yol, $false) }
        }
        $hklm.Close()
        Move-Item $tarayiciDosyasi "$tarayiciDosyasi.acil-durum-yedegi" -Force
    }
} else {
    Write-Host 'Geri alınacak tarayıcı ayarı: 0'
}

if ($SadeceGoster) {
    Write-Host 'Hiçbir şey değiştirilmedi (-SadeceGoster).'
} else {
    Write-Host 'Tamam. İnternet ayarların VeriKalkan öncesi haline döndü.'
}
