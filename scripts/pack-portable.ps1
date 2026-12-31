#requires -Version 7.0
param(
    [switch]$Verify,
    [switch]$VerifyOnly,
    [string]$Version = '2022.3.22f1',
    [string]$EditorRoot = 'C:\Program Files\Unity\Hub\Editor'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/..").Path
$source = "$root/unity/com.kibalab.web-inspector"
$manifest = Get-Content -LiteralPath "$source/package.json" -Raw | ConvertFrom-Json
$archive = "$root/artifacts/$($manifest.name)-$($manifest.version).tgz"
if (!$VerifyOnly) {
    [void][IO.Directory]::CreateDirectory("$root/artifacts")
    Push-Location $root
    try {
        npm run release -- --pack-destination artifacts
        if ($LASTEXITCODE) { throw 'Package build failed' }
    } finally { Pop-Location }
}
if (!$Verify -and !$VerifyOnly) { return }
if (!(Test-Path -LiteralPath $archive)) { throw "Missing $archive" }
$unity = Join-Path $EditorRoot "$Version/Editor/Unity.exe"
if (!(Test-Path -LiteralPath $unity)) { throw "Missing $unity" }

$project = "$root/.validation/install-$Version-$([guid]::NewGuid().ToString('N').Substring(0,8))"
foreach ($path in 'Assets/Editor','Packages','ProjectSettings') {
    [void][IO.Directory]::CreateDirectory("$project/$path")
}
$dependency = 'com.unity.nuget.newtonsoft-json'
$cached = "$env:LOCALAPPDATA/Unity/cache/packages/packages.unity.com/$dependency@$($manifest.dependencies.$dependency)"
if (Test-Path -LiteralPath "$cached/package.json") {
    Copy-Item -LiteralPath $cached -Destination "$project/Packages/$dependency" -Recurse
}
$packages = @{ dependencies = @{ $manifest.name = 'file:' + $archive.Replace('\','/') } }
$packages | ConvertTo-Json | Set-Content -LiteralPath "$project/Packages/manifest.json"
"m_EditorVersion: $Version" | Set-Content -LiteralPath "$project/ProjectSettings/ProjectVersion.txt"
Copy-Item -LiteralPath "$root/test/Unity/InspectorProject.cs","$root/test/Unity/SurfaceProfile.cs" -Destination "$project/Assets"
Copy-Item -LiteralPath "$root/test/Unity/PackageProbe.cs" -Destination "$project/Assets/Editor"
tar -xzf $archive -C "$project/Assets" --strip-components 2 'package/Samples~/SpeedLimiter'
if ($LASTEXITCODE) { throw 'Cannot extract the packaged sample' }
$log = "$project/verify.log"
$arguments = @('-batchmode','-silent-crashes','-projectPath',"`"$project`"",'-logFile',"`"$log`"",'-executeMethod','PackageProbe.Run')
Write-Output "Checking Unity $Version in $project"
$process = Start-Process -FilePath $unity -ArgumentList $arguments -WindowStyle Hidden -PassThru
if (!$process.WaitForExit(420000) -or $process.ExitCode -ne 0) { throw "Unity verification failed. See $log" }
node "$root/test/check-export.mjs" $project $Version
if ($LASTEXITCODE) { throw "Invalid export. See $log" }
