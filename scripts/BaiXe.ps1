param([ValidateSet('start', 'stop', 'restart')][string]$Action)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$web = Join-Path $root 'QuanLyBaiXe.Web'
$exe = Join-Path $web 'bin\Debug\net8.0\QuanLyBaiXe.Web.exe'
$log = Join-Path $web 'obj\BaiXe.log'
$errorLog = Join-Path $web 'obj\BaiXe.err.log'

function Get-WebProcess {
    Get-Process -Name 'QuanLyBaiXe.Web' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -eq $exe }
}

function Stop-BaiXe {
    foreach ($process in Get-WebProcess) {
        # Python is a child of the web host. Stop the whole tree as one operation.
        taskkill.exe /T /F /PID $process.Id
        if ($LASTEXITCODE -ne 0 -and !$process.HasExited) {
            throw "Khong dong duoc web (PID $($process.Id))."
        }
        $process.WaitForExit()
    }
    Write-Host 'Da dong cac tien trinh do BaiXe quan ly.'
}

function Start-BaiXe {
    $process = Get-WebProcess | Select-Object -First 1
    if (!$process) {
        $ports = [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port
        foreach ($port in 5079, 8000) {
            if ($port -in $ports) {
                throw "Cong $port dang duoc dung. Hay dong phien cu trong terminal da mo no (Ctrl+C), sau do chon 1."
            }
        }
        $buildArgs = @('build', (Join-Path $web 'QuanLyBaiXe.Web.csproj'))
        if (Test-Path (Join-Path $web 'obj\project.assets.json')) { $buildArgs += '--no-restore' }
        & dotnet @buildArgs
        if ($LASTEXITCODE -ne 0) { throw 'Build web that bai.' }
        $env:ASPNETCORE_ENVIRONMENT = 'Development'
        $env:ASPNETCORE_URLS = 'http://localhost:5079'
        $env:AIService__AutoStart = 'true'
        $env:AIService__BaseUrl = 'http://127.0.0.1:8000'
        $process = Start-Process -FilePath $exe -WorkingDirectory $web -WindowStyle Hidden -PassThru -RedirectStandardOutput $log -RedirectStandardError $errorLog
    }
    Write-Host 'Dang cho web va Python AI...'
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while (!$process.HasExited -and $timer.Elapsed.TotalSeconds -lt 90) {
        try {
            $health = Invoke-RestMethod 'http://127.0.0.1:8000/api/ai/health' -TimeoutSec 2
            if ($health.status -eq 'UP') {
                $null = Invoke-WebRequest 'http://localhost:5079' -UseBasicParsing -TimeoutSec 3
                Write-Host 'Web va Python AI da san sang. Mo http://localhost:5079'
                return
            }
        } catch [System.Net.WebException] { }
        Start-Sleep -Milliseconds 500
    }
    throw "Dich vu chua san sang. Xem $log va $errorLog"
}

try {
    if ($Action -in 'stop', 'restart') { Stop-BaiXe }
    if ($Action -in 'start', 'restart') { Start-BaiXe }
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}
