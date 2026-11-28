<#
.SYNOPSIS
  Runs the test suite as CI does and, when tests fail, names each failed test (and the first line of why) as a
  GitHub Actions error annotation - annotations can be read without signing in, the job's log cannot.
.EXAMPLE
  pwsh tools/run-tests.ps1   # after dotnet build PdfPro.slnx -c Release
#>
$TestArguments = @('--configuration', 'Release', '--no-build')

$ErrorActionPreference = 'Continue'
$log = Join-Path ([IO.Path]::GetTempPath()) "pdfpro-tests-$([Guid]::NewGuid().ToString('N')).log"
try {
    & dotnet test --solution PdfPro.slnx @TestArguments 2>&1 | Tee-Object -FilePath $log
    $code = $LASTEXITCODE
    if ($code -ne 0 -and (Test-Path $log)) {
        $lines = Get-Content $log
        $reported = 0
        for ($i = 0; $i -lt $lines.Count -and $reported -lt 20; $i++) {
            if ($lines[$i] -match '^\s*failed (\S+)') {
                $test = $Matches[1]
                # The reason follows within a few lines (the exception, then Shouldly's "should be ... but was ...").
                $why = ($lines[($i + 1)..([Math]::Min($i + 6, $lines.Count - 1))] |
                    Where-Object { $_ -notmatch '^\s*(from |at )' -and $_.Trim() } |
                    Select-Object -First 3) -join ' | '
                $why = ($why -replace '\s+', ' ').Trim()
                if ($why.Length -gt 400) { $why = $why.Substring(0, 400) + '...' }
                Write-Output "::error title=Test failed::$test - $why"
                $reported++
            }
        }

        if ($reported -eq 0) {
            $tail = ($lines | Select-Object -Last 15) -join ' | '
            Write-Output "::error title=Tests did not pass::$($tail -replace '\s+', ' ')"
        }
    }

    exit $code
}
finally {
    Remove-Item $log -ErrorAction SilentlyContinue
}
