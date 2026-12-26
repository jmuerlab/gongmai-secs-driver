#Requires -Version 5.1
<#
.SYNOPSIS
    Turnkey Windows acceptance & optional Authenticode signing script for Gongmai SECS/GEM Driver.

.DESCRIPTION
    Runs end-to-end commercial acceptance checks on a real Windows 10/11 or Windows Server host (x64 & x86):
      1. Verifies Windows delivery artifacts (.dll, .def, .lib, secs_driver.h, secsctl.exe).
      2. Optional: Signs binaries with Authenticode (signtool.exe) using a PFX or Certificate Store thumbprint,
         and verifies Get-AuthenticodeSignature status == Valid for fab EDR / AppLocker compliance.
      3. Verifies 0-CGO hardware fingerprint v4 via `secsctl.exe fingerprint` (asserts 64-char hex).
      4. Verifies declarative equipment model validation via `secsctl.exe validate`.
      5. Verifies production secsdriver_x64.dll / secsdriver_x86.dll via Python 3 ctypes against the bundled
         Schema v2 trial license (`trial/license.lcl2`, MDLN=GONGMAI-TRIAL) + live 14-item
         SEMI GEM compliance check (`secsctl.exe host-check -json`).
      6. Verifies C# / .NET SDK (`dotnet build` & `dotnet test` against the production Windows DLL + trial license).

.PARAMETER Arch
    Target architecture to verify: auto (default, detects OS bitness), x64, x86, or both.

.PARAMETER DistDir
    Path containing `windows-amd64` / `windows-386` release folders (defaults to `<RepoRoot>\native`).

.PARAMETER LicensePath
    Path to the offline Schema v2 license file (defaults to `<RepoRoot>\trial\license.lcl2`).

.PARAMETER ModelPath
    Path to the declarative equipment model YAML (defaults to `<RepoRoot>\examples\equipment_model.yaml`).

.PARAMETER ExpectedMdln
    Expected authoritative MDLN parsed from the verified license (defaults to `GONGMAI-TRIAL`).

.PARAMETER PythonExe
    Optional explicit Python 3 executable matching the target DLL architecture (e.g. 32-bit python.exe for x86).

.PARAMETER SignCertPfx
    Optional path to a .pfx/.p12 code signing certificate. When specified, signs Windows binaries with signtool.exe.

.PARAMETER SignCertPassword
    Optional password for -SignCertPfx. Prefer setting $env:SECS_SIGN_PFX_PASSWORD to avoid shell history leakage.

.PARAMETER SignCertThumbprint
    Optional SHA-1 thumbprint of a code signing certificate in the Windows Certificate Store (e.g. EV USB token / HSM).

.PARAMETER TimestampUrl
    RFC 3161 timestamp server URL for signtool.exe (/tr). Set to empty string "" for air-gapped fab signing without timestamp.

.PARAMETER VerifySignature
    Run Get-AuthenticodeSignature verification even when not signing during this run.

.PARAMETER SkipPython
    Skip Python 3 ctypes + 14-item host-check verification.

.PARAMETER SkipDotnet
    Skip `dotnet build` / `dotnet test` verification.

.PARAMETER RequireAll
    Fail if Python 3 (matching bitness) or dotnet SDK is unavailable instead of skipping cleanly.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts\verify_windows.ps1 -Arch x64

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts\verify_windows.ps1 -Arch both -SignCertPfx C:\certs\oem.pfx -TimestampUrl http://timestamp.digicert.com

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts\verify_windows.ps1 -Arch x64 -VerifySignature -RequireAll
#>
[CmdletBinding()]
param(
    [string]$RepoRoot = "",
    [string]$DistDir = "",
    [ValidateSet("auto", "x64", "x86", "both")]
    [string]$Arch = "auto",
    [string]$LicensePath = "",
    [string]$ModelPath = "",
    [string]$ExpectedMdln = "GONGMAI-TRIAL",
    [string]$PythonExe = "",
    [string]$SignCertPfx = "",
    [string]$SignCertPassword = "",
    [string]$SignCertThumbprint = "",
    [string]$TimestampUrl = "http://timestamp.digicert.com",
    [switch]$VerifySignature,
    [switch]$SkipPython,
    [switch]$SkipDotnet,
    [switch]$RequireAll
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
} else {
    $RepoRoot = (Resolve-Path $RepoRoot).Path
}
if ([string]::IsNullOrWhiteSpace($DistDir)) {
    $DistDir = Join-Path $RepoRoot "native"
} elseif (Test-Path $DistDir) {
    $DistDir = (Resolve-Path $DistDir).Path
} elseif (-not [System.IO.Path]::IsPathRooted($DistDir)) {
    $DistDir = Join-Path $RepoRoot $DistDir
}
if ([string]::IsNullOrWhiteSpace($LicensePath)) {
    $LicensePath = Join-Path $RepoRoot "trial\license.lcl2"
} elseif (Test-Path $LicensePath) {
    $LicensePath = (Resolve-Path $LicensePath).Path
}
if ([string]::IsNullOrWhiteSpace($ModelPath)) {
    $ModelPath = Join-Path $RepoRoot "examples\equipment_model.yaml"
} elseif (Test-Path $ModelPath) {
    $ModelPath = (Resolve-Path $ModelPath).Path
}

$script:Results = New-Object System.Collections.Generic.List[object]
$script:FailedCount = 0

function Add-CheckResult {
    param(
        [string]$Check,
        [ValidateSet("PASS", "FAIL", "SKIP")]
        [string]$Status,
        [string]$Detail
    )
    $script:Results.Add([pscustomobject]@{
        Check  = $Check
        Status = $Status
        Detail = $Detail
    })
    $color = switch ($Status) {
        "PASS" { "Green" }
        "FAIL" { "Red" }
        "SKIP" { "Yellow" }
    }
    Write-Host ("[{0}] {1}: {2}" -f $Status, $Check, $Detail) -ForegroundColor $color
    if ($Status -eq "FAIL") {
        $script:FailedCount++
    }
}

function Find-SignTool {
    $cmd = Get-Command "signtool.exe" -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    $sdkRoots = @(
        "C:\Program Files (x86)\Windows Kits\10\bin",
        "C:\Program Files\Windows Kits\10\bin"
    )
    foreach ($root in $sdkRoots) {
        if (-not (Test-Path $root)) { continue }
        $found = Get-ChildItem -Path $root -Filter "signtool.exe" -Recurse -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match "\\x64\\" } |
            Sort-Object FullName -Descending |
            Select-Object -First 1
        if ($found) { return $found.FullName }
    }
    return $null
}

function Invoke-AuthenticodeSign {
    param(
        [string]$SignToolPath,
        [string[]]$Files
    )
    foreach ($file in $Files) {
        if (-not (Test-Path $file)) { continue }
        $argsList = New-Object System.Collections.Generic.List[string]
        $argsList.Add("sign")
        $argsList.Add("/fd")
        $argsList.Add("SHA256")
        $argsList.Add("/v")

        if (-not [string]::IsNullOrWhiteSpace($SignCertPfx)) {
            $argsList.Add("/f")
            $argsList.Add($SignCertPfx)
            $pfxPwd = if (-not [string]::IsNullOrWhiteSpace($SignCertPassword)) {
                $SignCertPassword
            } else {
                $env:SECS_SIGN_PFX_PASSWORD
            }
            if (-not [string]::IsNullOrWhiteSpace($pfxPwd)) {
                $argsList.Add("/p")
                $argsList.Add($pfxPwd)
            }
        } elseif (-not [string]::IsNullOrWhiteSpace($SignCertThumbprint)) {
            $argsList.Add("/sha1")
            $argsList.Add($SignCertThumbprint)
            $argsList.Add("/sm")
        }

        if (-not [string]::IsNullOrWhiteSpace($TimestampUrl)) {
            $argsList.Add("/tr")
            $argsList.Add($TimestampUrl)
            $argsList.Add("/td")
            $argsList.Add("SHA256")
        }

        $argsList.Add($file)
        Write-Host ("Signing {0} ..." -f $file) -ForegroundColor Cyan
        & $SignToolPath @argsList
        if ($LASTEXITCODE -ne 0) {
            throw ("signtool.exe failed for {0} with exit code {1}" -f $file, $LASTEXITCODE)
        }
    }
}

function Test-AuthenticodeSignatures {
    param([string[]]$Files)
    foreach ($file in $Files) {
        if (-not (Test-Path $file)) { continue }
        $sig = Get-AuthenticodeSignature -FilePath $file
        $name = Split-Path -Leaf $file
        if ($sig.Status -eq "Valid") {
            $subj = if ($sig.SignerCertificate) { $sig.SignerCertificate.Subject } else { "unknown" }
            $ts = if ($sig.TimeStamperCertificate) { "timestamped" } else { "no-timestamp" }
            Add-CheckResult -Check ("Authenticode[{0}]" -f $name) -Status "PASS" -Detail ("Valid ({0}; {1})" -f $subj, $ts)
        } else {
            Add-CheckResult -Check ("Authenticode[{0}]" -f $name) -Status "FAIL" -Detail ("Status={0} Message={1}" -f $sig.Status, $sig.StatusMessage)
        }
    }
}

function Resolve-PythonForBitness {
    param([int]$RequiredBits)
    $candidates = New-Object System.Collections.Generic.List[object]
    if (-not [string]::IsNullOrWhiteSpace($PythonExe)) {
        $candidates.Add(@{ Exe = $PythonExe; Args = @() })
    } else {
        if ($RequiredBits -eq 32) {
            $candidates.Add(@{ Exe = "py"; Args = @("-3-32") })
        } else {
            $candidates.Add(@{ Exe = "py"; Args = @("-3-64") })
        }
        $candidates.Add(@{ Exe = "py"; Args = @("-3") })
        $candidates.Add(@{ Exe = "python"; Args = @() })
        $candidates.Add(@{ Exe = "python3"; Args = @() })
    }

    foreach ($cand in $candidates) {
        $cmd = Get-Command $cand.Exe -ErrorAction SilentlyContinue
        if (-not $cmd) { continue }
        try {
            $probeArgs = @($cand.Args) + @("-c", "import struct,sys; print(struct.calcsize(chr(80))*8, sys.executable, sys.version.split()[0], sep=chr(124))")
            $out = & $cmd.Source @probeArgs 2>$null
            if ($LASTEXITCODE -eq 0 -and $out) {
                $parts = ($out | Select-Object -First 1).Trim().Split("|")
                if ($parts.Length -ge 3 -and [int]$parts[0] -eq $RequiredBits) {
                    return [pscustomobject]@{
                        Exe     = $parts[1]
                        Bits    = [int]$parts[0]
                        Version = $parts[2]
                    }
                }
            }
        } catch {
            continue
        }
    }
    return $null
}

function Resolve-ArchBundle {
    param([string]$TargetArch)
    if ($TargetArch -eq "x64") {
        $subDir = Join-Path $DistDir "windows-amd64"
        $dllName = "secsdriver_x64.dll"
        $defName = "secsdriver_x64.def"
        $libName = "secsdriver_x64.lib"
        $bits = 64
    } else {
        $subDir = Join-Path $DistDir "windows-386"
        $dllName = "secsdriver_x86.dll"
        $defName = "secsdriver_x86.def"
        $libName = "secsdriver_x86.lib"
        $bits = 32
    }
    $dir = if (Test-Path (Join-Path $subDir $dllName)) { $subDir } else { $DistDir }
    $secsctl = Join-Path $dir "secsctl.exe"
    if (-not (Test-Path $secsctl)) {
        $fallbackCtl = Join-Path $DistDir "secsctl.exe"
        if (Test-Path $fallbackCtl) { $secsctl = $fallbackCtl }
    }
    return [pscustomobject]@{
        Arch       = $TargetArch
        Bits       = $bits
        Dir        = $dir
        DllPath    = Join-Path $dir $dllName
        DefPath    = Join-Path $dir $defName
        LibPath    = Join-Path $dir $libName
        HeaderPath = Join-Path $dir "secs_driver.h"
        SecsctlExe = $secsctl
    }
}

Write-Host "=================================================================" -ForegroundColor Cyan
Write-Host " Gongmai SECS/GEM Driver - Windows Turnkey Acceptance Verification" -ForegroundColor Cyan
Write-Host "=================================================================" -ForegroundColor Cyan
Write-Host ("RepoRoot    : {0}" -f $RepoRoot)
Write-Host ("DistDir     : {0}" -f $DistDir)
Write-Host ("LicensePath : {0}" -f $LicensePath)
Write-Host ("ModelPath   : {0}" -f $ModelPath)
Write-Host ("OS          : {0} (64-bit OS: {1})" -f [System.Environment]::OSVersion.VersionString, [System.Environment]::Is64BitOperatingSystem)
Write-Host ""

if (-not (Test-Path $LicensePath)) {
    throw ("License file not found: {0}" -f $LicensePath)
}
if (-not (Test-Path $ModelPath)) {
    throw ("Model YAML file not found: {0}" -f $ModelPath)
}

$targetArches = switch ($Arch) {
    "auto" { if ([System.Environment]::Is64BitOperatingSystem) { @("x64") } else { @("x86") } }
    "x64"  { @("x64") }
    "x86"  { @("x86") }
    "both" { @("x64", "x86") }
}

$bundles = @()
foreach ($a in $targetArches) {
    $b = Resolve-ArchBundle -TargetArch $a
    $bundles += $b

    $missing = @()
    foreach ($p in @($b.DllPath, $b.DefPath, $b.LibPath, $b.HeaderPath, $b.SecsctlExe)) {
        if (-not (Test-Path $p) -or (Get-Item $p).Length -eq 0) {
            $missing += (Split-Path -Leaf $p)
        }
    }
    if ($missing.Count -eq 0) {
        $dllMb = [Math]::Round((Get-Item $b.DllPath).Length / 1MB, 2)
        $libKb = [Math]::Round((Get-Item $b.LibPath).Length / 1KB, 1)
        Add-CheckResult -Check ("Artifacts[{0}]" -f $a) -Status "PASS" -Detail ("DLL={0}MB, LIB={1}KB, DEF+H+secsctl.exe present" -f $dllMb, $libKb)
    } else {
        Add-CheckResult -Check ("Artifacts[{0}]" -f $a) -Status "FAIL" -Detail ("Missing/empty in {0}: {1}" -f $b.Dir, ($missing -join ", "))
    }
}

# Optional Step 1: Authenticode signing & verification
$doSign = (-not [string]::IsNullOrWhiteSpace($SignCertPfx)) -or (-not [string]::IsNullOrWhiteSpace($SignCertThumbprint))
if ($doSign) {
    $signTool = Find-SignTool
    if (-not $signTool) {
        Add-CheckResult -Check "AuthenticodeSign" -Status "FAIL" -Detail "signtool.exe not found on PATH or Windows 10/11 SDK"
    } else {
        $filesToSign = @()
        foreach ($b in $bundles) {
            $filesToSign += $b.DllPath
            $filesToSign += $b.SecsctlExe
        }
        $filesToSign = $filesToSign | Select-Object -Unique
        try {
            Invoke-AuthenticodeSign -SignToolPath $signTool -Files $filesToSign
            Add-CheckResult -Check "AuthenticodeSign" -Status "PASS" -Detail ("Signed {0} binary file(s) via {1}" -f $filesToSign.Count, $signTool)
        } catch {
            Add-CheckResult -Check "AuthenticodeSign" -Status "FAIL" -Detail $_.Exception.Message
        }
    }
}
if ($doSign -or $VerifySignature) {
    $filesToVerify = @()
    foreach ($b in $bundles) {
        $filesToVerify += $b.DllPath
        $filesToVerify += $b.SecsctlExe
    }
    Test-AuthenticodeSignatures -Files ($filesToVerify | Select-Object -Unique)
}

# Step 2 & 3: secsctl.exe fingerprint + validate per bundle
foreach ($b in $bundles) {
    if (-not (Test-Path $b.SecsctlExe)) {
        Add-CheckResult -Check ("secsctl-fingerprint[{0}]" -f $b.Arch) -Status "FAIL" -Detail "secsctl.exe missing"
        Add-CheckResult -Check ("secsctl-validate[{0}]" -f $b.Arch) -Status "FAIL" -Detail "secsctl.exe missing"
        continue
    }

    # 2. 0-CGO hardware fingerprint v4
    try {
        $fpRaw = (& $b.SecsctlExe fingerprint 2>&1 | Out-String).Trim()
        if ($LASTEXITCODE -eq 0 -and $fpRaw -match "^[0-9a-fA-F]{64}$") {
            Add-CheckResult -Check ("secsctl-fingerprint[{0}]" -f $b.Arch) -Status "PASS" -Detail ("v4 64-hex = {0}...{1}" -f $fpRaw.Substring(0, 12), $fpRaw.Substring(56, 8))
        } else {
            Add-CheckResult -Check ("secsctl-fingerprint[{0}]" -f $b.Arch) -Status "FAIL" -Detail ("rc={0} output='{1}'" -f $LASTEXITCODE, $fpRaw)
        }
    } catch {
        Add-CheckResult -Check ("secsctl-fingerprint[{0}]" -f $b.Arch) -Status "FAIL" -Detail $_.Exception.Message
    }

    # 3. Declarative equipment model validation
    try {
        $valRaw = (& $b.SecsctlExe validate -file $ModelPath 2>&1 | Out-String).Trim()
        if ($LASTEXITCODE -eq 0 -and $valRaw -match "VALID:") {
            Add-CheckResult -Check ("secsctl-validate[{0}]" -f $b.Arch) -Status "PASS" -Detail $valRaw
        } else {
            Add-CheckResult -Check ("secsctl-validate[{0}]" -f $b.Arch) -Status "FAIL" -Detail ("rc={0} output='{1}'" -f $LASTEXITCODE, $valRaw)
        }
    } catch {
        Add-CheckResult -Check ("secsctl-validate[{0}]" -f $b.Arch) -Status "FAIL" -Detail $_.Exception.Message
    }

    # 4. Python 3 ctypes production DLL + official trial license + 14-item host-check
    if ($SkipPython) {
        Add-CheckResult -Check ("Python-14ItemGEM[{0}]" -f $b.Arch) -Status "SKIP" -Detail "Skipped by -SkipPython"
    } elseif (-not (Test-Path $b.DllPath)) {
        Add-CheckResult -Check ("Python-14ItemGEM[{0}]" -f $b.Arch) -Status "FAIL" -Detail ("DLL missing: {0}" -f $b.DllPath)
    } else {
        $py = Resolve-PythonForBitness -RequiredBits $b.Bits
        if (-not $py) {
            $status = if ($RequireAll) { "FAIL" } else { "SKIP" }
            Add-CheckResult -Check ("Python-14ItemGEM[{0}]" -f $b.Arch) -Status $status -Detail ("No {0}-bit Python 3 found (pass -PythonExe to specify)" -f $b.Bits)
        } else {
            $pyScript = @"
import json, os, subprocess, sys, tempfile
sys.path.insert(0, os.path.join(os.environ['SECS_REPO_ROOT'], 'python'))
from secsdriver import SecsDriver

model_path = os.environ['SECS_MODEL_PATH']
lic_path = os.environ['SECS_LICENSE_PATH']
secsctl = os.environ['SECS_CTL_EXE']
expect_mdln = os.environ['SECS_EXPECT_MDLN']

with tempfile.TemporaryDirectory(prefix='gongmai_win_verify_') as tmp:
    yaml_txt = open(model_path, encoding='utf-8').read().replace('0.0.0.0:5000', '127.0.0.1:0')
    with SecsDriver(
        model_config_inline=yaml_txt,
        license_file_path=lic_path,
        state_db_path=os.path.join(tmp, 'state.db'),
        recipe_dir=os.path.join(tmp, 'recipes'),
        sml_log_dir=os.path.join(tmp, 'logs'),
    ) as drv:
        lic = drv.license_info()
        assert lic.get('mdln') == expect_mdln, f"MDLN mismatch: got {lic.get('mdln')!r}, want {expect_mdln!r}"
        drv.set_callbacks(
            on_remote_command=lambda rcmd, obj, pjson, pitem: 0,
            on_ecid_validate=lambda ecid, cur, new: 0,
            on_recipe_action=lambda act, ppid, body: 0,
            on_terminal_display=lambda tid, lines: 0,
        )
        drv.start()
        addr = drv.bound_addr()
        res = subprocess.run(
            [secsctl, 'host-check', '-addr', addr, '-device-id', '0', '-svid', '1001', '-ecid', '2001', '-rcmd', 'START', '-json'],
            capture_output=True, text=True, check=True, timeout=30,
        )
        report = json.loads(res.stdout)
        passed = int(report.get('passed', 0))
        failed = int(report.get('failed', 1))
        total = int(report.get('total', 0))
        assert passed == 14 and failed == 0 and total == 14, f"host-check unexpected report: {report}"
        metrics = drv.get_metrics()
        assert metrics.get('mdln') == expect_mdln, f"metrics mdln mismatch: {metrics}"
        spool = drv.get_spool_status()
        assert 'actual_count' in spool, f"unexpected spool payload: {spool}"
        drv.stop()
        print(f"OK mdln={lic['mdln']} passed={passed}/{total} addr={addr}")
"@
            $prevDriverLib = $env:SECS_DRIVER_LIB
            $tmpPy = Join-Path ([System.IO.Path]::GetTempPath()) ("gongmai_win_probe_" + [System.Guid]::NewGuid().ToString("N") + ".py")
            try {
                [System.IO.File]::WriteAllText($tmpPy, $pyScript, (New-Object System.Text.UTF8Encoding($false)))
                $env:SECS_DRIVER_LIB = $b.DllPath
                $env:SECS_REPO_ROOT = $RepoRoot
                $env:SECS_MODEL_PATH = $ModelPath
                $env:SECS_LICENSE_PATH = $LicensePath
                $env:SECS_CTL_EXE = $b.SecsctlExe
                $env:SECS_EXPECT_MDLN = $ExpectedMdln

                $pyOut = (& $py.Exe $tmpPy 2>&1 | Out-String).Trim()
                if ($LASTEXITCODE -eq 0 -and $pyOut -match "OK mdln=") {
                    Add-CheckResult -Check ("Python-14ItemGEM[{0}]" -f $b.Arch) -Status "PASS" -Detail ("Python {0} ({1}-bit): {2}" -f $py.Version, $py.Bits, $pyOut)
                } else {
                    Add-CheckResult -Check ("Python-14ItemGEM[{0}]" -f $b.Arch) -Status "FAIL" -Detail ("rc={0} output={1}" -f $LASTEXITCODE, $pyOut)
                }
            } catch {
                Add-CheckResult -Check ("Python-14ItemGEM[{0}]" -f $b.Arch) -Status "FAIL" -Detail $_.Exception.Message
            } finally {
                $env:SECS_DRIVER_LIB = $prevDriverLib
                Remove-Item -LiteralPath $tmpPy -Force -ErrorAction SilentlyContinue
            }
        }
    }
}

# Step 5: C# / .NET SDK verification (uses matching architecture DLL for current dotnet host)
if ($SkipDotnet) {
    Add-CheckResult -Check "Dotnet-SDK-Test" -Status "SKIP" -Detail "Skipped by -SkipDotnet"
} else {
    $dotnetCmd = Get-Command "dotnet" -ErrorAction SilentlyContinue
    if (-not $dotnetCmd) {
        $status = if ($RequireAll) { "FAIL" } else { "SKIP" }
        Add-CheckResult -Check "Dotnet-SDK-Test" -Status $status -Detail "dotnet CLI not found on PATH"
    } else {
        $dotnetArch = if ([System.Environment]::Is64BitOperatingSystem) { "x64" } else { "x86" }
        $dotnetBundle = $bundles | Where-Object { $_.Arch -eq $dotnetArch } | Select-Object -First 1
        if (-not $dotnetBundle) {
            $dotnetBundle = Resolve-ArchBundle -TargetArch $dotnetArch
        }
        if (-not (Test-Path $dotnetBundle.DllPath)) {
            $status = if ($RequireAll) { "FAIL" } else { "SKIP" }
            Add-CheckResult -Check "Dotnet-SDK-Test" -Status $status -Detail ("Matching {0} DLL not found at {1}" -f $dotnetArch, $dotnetBundle.DllPath)
        } else {
            $prevDriverLib = $env:SECS_DRIVER_LIB
            $prevTrial = $env:SECS_TRIAL_LCL2
            try {
                $env:SECS_DRIVER_LIB = $dotnetBundle.DllPath
                $env:SECS_TRIAL_LCL2 = $LicensePath
                $sdkProj = Join-Path $RepoRoot "csharp\src\Gongmai.SecsDriver\Gongmai.SecsDriver.csproj"
                $testProj = Join-Path $RepoRoot "csharp\tests\Gongmai.SecsDriver.Tests\Gongmai.SecsDriver.Tests.csproj"

                & $dotnetCmd.Source build $sdkProj -c Release --nologo | Out-Host
                if ($LASTEXITCODE -ne 0) { throw "dotnet build failed (rc=$LASTEXITCODE)" }

                & $dotnetCmd.Source test $testProj -c Release --nologo --verbosity normal | Out-Host
                if ($LASTEXITCODE -ne 0) { throw "dotnet test failed (rc=$LASTEXITCODE)" }

                Add-CheckResult -Check ("Dotnet-SDK-Test[{0}]" -f $dotnetArch) -Status "PASS" -Detail ("dotnet build + dotnet test passed with {0}" -f (Split-Path -Leaf $dotnetBundle.DllPath))
            } catch {
                Add-CheckResult -Check ("Dotnet-SDK-Test[{0}]" -f $dotnetArch) -Status "FAIL" -Detail $_.Exception.Message
            } finally {
                $env:SECS_DRIVER_LIB = $prevDriverLib
                $env:SECS_TRIAL_LCL2 = $prevTrial
            }
        }
    }
}

Write-Host ""
Write-Host "========================= SUMMARY =========================" -ForegroundColor Cyan
$script:Results | Format-Table -AutoSize
if ($script:FailedCount -gt 0) {
    Write-Host ("WINDOWS ACCEPTANCE FAILED ({0} failure(s))." -f $script:FailedCount) -ForegroundColor Red
    exit 1
}
Write-Host "WINDOWS ACCEPTANCE PASSED." -ForegroundColor Green
exit 0
