# Geurts Audio authoring runner 1.0.0. Caller data is never evaluated as script.
#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][ValidateSet('Inspect','Validate','Apply','Build','Import','Verify')][string]$Operation,
    [Parameter(Mandatory=$true)][string]$ProjectRoot,
    [Parameter(Mandatory=$true)][string]$RecipePath,
    [Parameter(Mandatory=$true)][string]$ReportPath,
    [string]$StudioExecutable,
    [string]$ExpectedPlanHash,
    [string]$CancellationPath,
    [ValidateRange(1,600)][int]$TimeoutSeconds=180
)
$ErrorActionPreference = 'Stop'
$jobId = [Guid]::NewGuid().ToString('N')
$report = [ordered]@{schemaVersion=1; toolVersion='1.0.0'; jobId=$jobId; operation=$Operation; outcome='Failed'; phases=@(); errors=@(); warnings=@(); unexecutedChecks=@('Listening quality','Desktop visual checks')}
$lock = $null
$reportWritable = $false
function Fail([string]$code,[string]$message) { throw ($code + ': ' + $message) }
function Contained([string]$relative,[string]$prefix) {
    if ([IO.Path]::IsPathRooted($relative) -or $relative.Contains('\') -or $relative.Contains(':')) { Fail 'INVALID_RECIPE' 'Only forward-slash project-relative paths are accepted.' }
    $path = [IO.Path]::GetFullPath((Join-Path $ProjectRoot $relative))
    $allowed = [IO.Path]::GetFullPath((Join-Path $ProjectRoot $prefix)).TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
    if (!$path.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase)) { Fail 'INVALID_RECIPE' 'A path escapes its declared content root.' }
    for ($item = [IO.FileInfo]::new($path); $null -ne $item; $item = $(if ($item -is [IO.FileInfo]) {$item.Directory} else {$item.Parent})) {
        if ($item.Exists -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { Fail 'INVALID_RECIPE' 'Reparse points are not accepted in authoring paths.' }
    }
    return $path
}
function Fields($value,[string[]]$allowed) { foreach ($property in $value.PSObject.Properties.Name) { if ($allowed -cnotcontains $property) { Fail 'INVALID_RECIPE' ('Unknown field: ' + $property) } } }
function Number($value) { return ($value -is [int] -or $value -is [long] -or $value -is [double] -or $value -is [float] -or $value -is [decimal]) }
function ValidateReportPath {
    $script:ReportPath=[IO.Path]::GetFullPath($ReportPath)
    if([IO.Path]::GetExtension($ReportPath) -cne '.json') { Fail 'INVALID_REPORT_PATH' 'Select a JSON report destination.' }
    for($item=[IO.FileInfo]::new($ReportPath);$null -ne $item;$item=$(if($item -is [IO.FileInfo]) {$item.Directory} else {$item.Parent})) {
        if($item.Exists -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { Fail 'INVALID_REPORT_PATH' 'Report paths cannot contain reparse points.' }
    }
    if([IO.File]::Exists($ReportPath)) {
        try { $previous=Get-Content -LiteralPath $ReportPath -Raw | ConvertFrom-Json }
        catch { Fail 'INVALID_REPORT_PATH' 'An existing non-report file occupies the destination.' }
        if($previous.schemaVersion -ne 1 -or $previous.toolVersion -cne '1.0.0' -or !$previous.jobId -or !$previous.operation) { Fail 'INVALID_REPORT_PATH' 'Only an existing Audio authoring report may be replaced.' }
    }
}
function InvokeStudio([string[]]$NativeArguments,[string]$LogPath) {
    if($CancellationPath -and [IO.File]::Exists($CancellationPath)) { Fail 'CANCELLED' 'Cancelled before the next native phase.' }
    $start=[Diagnostics.ProcessStartInfo]::new($StudioExecutable)
    $start.UseShellExecute=$false; $start.CreateNoWindow=$true; $start.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $start.RedirectStandardOutput=$true; $start.RedirectStandardError=$true
    foreach($argument in $NativeArguments) { $start.ArgumentList.Add($argument) }
    $process=[Diagnostics.Process]::Start($start)
    try {
        $stdout=$process.StandardOutput.ReadToEndAsync(); $stderr=$process.StandardError.ReadToEndAsync()
        $elapsed=[Diagnostics.Stopwatch]::StartNew(); $interrupted=$null
        while(!$process.WaitForExit(250)) {
            if($CancellationPath -and [IO.File]::Exists($CancellationPath)) { $interrupted='CANCELLED'; break }
            if($elapsed.Elapsed.TotalSeconds -ge $TimeoutSeconds) { $interrupted='AUTHORING_TIMEOUT'; break }
        }
        if($interrupted) { $process.Kill($true); $process.WaitForExit() }
        [IO.File]::WriteAllText($LogPath,$stdout.GetAwaiter().GetResult()+$stderr.GetAwaiter().GetResult())
        if($interrupted) { Fail $interrupted 'Only the process started by this job was stopped. Native save/build may have left partial work; inspect the report and rebuild before use.' }
        return $process.ExitCode
    } finally { $process.Dispose() }
}
function HashText([string]$text) { $sha=[Security.Cryptography.SHA256]::Create(); try { return ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($text)))).Replace('-','').ToLowerInvariant() } finally {$sha.Dispose()} }
function Canonical($value) {
    if ($null -eq $value) { return $null }
    if ($value -is [System.Management.Automation.PSCustomObject]) { $sorted=[ordered]@{}; foreach($key in ($value.PSObject.Properties.Name | Sort-Object -CaseSensitive)) { $sorted[$key]=Canonical $value.$key }; return $sorted }
    if ($value -is [array]) { return ,@($value | ForEach-Object { Canonical $_ }) }
    return $value
}
try {
    ValidateReportPath
    $reportWritable=$true
    $ProjectRoot=[IO.Path]::GetFullPath($ProjectRoot)
    if (!(Test-Path -LiteralPath (Join-Path $ProjectRoot 'ProjectSettings/ProjectVersion.txt'))) { Fail 'INVALID_RECIPE' 'Select a Unity project root.' }
    if($CancellationPath) { $CancellationPath=Contained ([IO.Path]::GetRelativePath($ProjectRoot,[IO.Path]::GetFullPath($CancellationPath)).Replace('\','/')) 'Library/GeurtsAudioAuthoring'; if([IO.File]::Exists($CancellationPath)) { Fail 'CANCELLED' 'Cancelled before authoring started.' } }
    $recipe=Get-Content -LiteralPath $RecipePath -Raw | ConvertFrom-Json
    if ($recipe -isnot [System.Management.Automation.PSCustomObject]) { Fail 'INVALID_RECIPE' 'Recipe must be a JSON object.' }
    Fields $recipe @('schemaVersion','recipeId','template','templateVersion','studioProject','sourceFiles','soundId','displayName','category','eventPath','bankName','spatial','playback','soundDefinitionPath','libraryPath','mutationPolicy','buildPlatform')
    foreach($required in @('schemaVersion','recipeId','template','templateVersion','studioProject','sourceFiles','soundId','displayName','category','eventPath','bankName','playback','soundDefinitionPath','libraryPath','mutationPolicy','buildPlatform')) { if($recipe.PSObject.Properties.Name -cnotcontains $required) { Fail 'INVALID_RECIPE' ('Required field missing: '+$required) } }
    if (!(Number $recipe.schemaVersion) -or $recipe.displayName -isnot [string]) { Fail 'INVALID_RECIPE' 'Schema version and display name have invalid types.' }
    if ($recipe.schemaVersion -ne 1 -or $recipe.templateVersion -cne '1.0.0' -or $recipe.mutationPolicy -cne 'CreateOrUpdateOwnedFields' -or $recipe.buildPlatform -cne 'Desktop') { Fail 'INVALID_RECIPE' 'Unsupported schema, template version, mutation policy or platform.' }
    $templates=@('InterfaceOneShot','PositionalOneShot','AttachedLoop','AmbienceBed','MusicCue','DialogueLine')
    if ($templates -cnotcontains $recipe.template) { Fail 'INVALID_RECIPE' 'Unsupported template. Randomised no-repeat authoring is not available in this version.' }
    foreach($id in @($recipe.recipeId,$recipe.soundId)) { if ($id -cnotmatch '^[A-Za-z][A-Za-z0-9_.-]{0,127}$') { Fail 'INVALID_RECIPE' 'Invalid stable identifier.' } }
    if ($recipe.eventPath -cnotmatch '^event:/Geurts(/[A-Za-z0-9_.-]+)+$' -or $recipe.bankName -cnotmatch '^Geurts[A-Za-z0-9_-]+$') { Fail 'INVALID_RECIPE' 'Use owned event:/Geurts paths and Geurts-prefixed content banks.' }
    if (@('Music','SoundEffects','Ambience','Interface','Dialogue') -cnotcontains $recipe.category) { Fail 'INVALID_RECIPE' 'Unknown content category.' }
    Fields $recipe.playback @('loop','gain','stopOnOwnerDisable')
    if ($recipe.playback -isnot [System.Management.Automation.PSCustomObject] -or $recipe.sourceFiles -isnot [array]) { Fail 'INVALID_RECIPE' 'Playback must be an object and sourceFiles must be an array.' }
    $loop=@('AttachedLoop','AmbienceBed','MusicCue') -ccontains $recipe.template
    if ($recipe.playback.loop -isnot [bool] -or $recipe.playback.loop -ne $loop -or $recipe.playback.stopOnOwnerDisable -ne $true) { Fail 'INVALID_RECIPE' 'Playback options contradict the template or owner lifetime.' }
    if (!(Number $recipe.playback.gain) -or [double]::IsNaN([double]$recipe.playback.gain) -or [double]::IsInfinity([double]$recipe.playback.gain) -or $recipe.playback.gain -lt 0 -or $recipe.playback.gain -gt 2) { Fail 'INVALID_RECIPE' 'Gain must be finite and between 0 and 2.' }
    $spatial=@('AttachedLoop','PositionalOneShot') -ccontains $recipe.template
    if ($spatial) {
        Fields $recipe.spatial @('minimumDistanceMetres','maximumDistanceMetres')
        if (!(Number $recipe.spatial.minimumDistanceMetres) -or !(Number $recipe.spatial.maximumDistanceMetres)) { Fail 'INVALID_RECIPE' 'Distances must be numeric JSON values.' }
        $min=[double]$recipe.spatial.minimumDistanceMetres; $max=[double]$recipe.spatial.maximumDistanceMetres
        if ($min -le 0 -or $max -le $min -or [double]::IsNaN($min) -or [double]::IsNaN($max) -or [double]::IsInfinity($min) -or [double]::IsInfinity($max)) { Fail 'INVALID_RECIPE' 'Spatial distances must be finite, positive and increasing.' }
    } elseif ($null -ne $recipe.spatial) { Fail 'INVALID_RECIPE' 'Two-dimensional templates cannot declare spatial settings.' }
    $studioProject=Contained $recipe.studioProject 'External/Audio'
    if (![IO.File]::Exists($studioProject) -or [IO.Path]::GetExtension($studioProject) -cne '.fspro') { Fail 'SOURCE_FILE_MISSING' 'Save a native blank Studio project at the selected path.' }
    $null=Contained $recipe.soundDefinitionPath 'Assets/_Project/Data/Audio'
    $null=Contained $recipe.libraryPath 'Assets/_Project/Data/Audio'
    if (@($recipe.sourceFiles).Count -ne 1) { Fail 'INVALID_RECIPE' 'This template requires exactly one supplied recording.' }
    $sourcePaths=@(); $sourceHashes=@()
    foreach($source in $recipe.sourceFiles) {
        $path=Contained $source 'External/Audio'
        if (![IO.File]::Exists($path)) { Fail 'SOURCE_FILE_MISSING' 'The supplied recording does not exist.' }
        if (@('.wav','.aif','.aiff','.ogg','.flac','.mp3') -notcontains [IO.Path]::GetExtension($path).ToLowerInvariant()) { Fail 'INVALID_RECIPE' 'Unsupported source recording extension.' }
        $sourcePaths+=$path; $sourceHashes+=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    $planHash=HashText ((Canonical $recipe | ConvertTo-Json -Depth 30 -Compress) + ($sourceHashes -join ''))
    $report.planHash=$planHash; $report.recipeId=$recipe.recipeId
    if ($ExpectedPlanHash -and $ExpectedPlanHash -cne $planHash) { Fail 'AUTHORING_CONFLICT' 'The recipe or source changed since validation.' }
    $studioRoot=[IO.Path]::GetDirectoryName($studioProject)
    $indexPath=Join-Path $studioRoot 'geurts-audio-ownership.json'
    $index=if([IO.File]::Exists($indexPath)) { Get-Content -LiteralPath $indexPath -Raw | ConvertFrom-Json } else { [pscustomobject]@{schemaVersion=1;recipes=[pscustomobject]@{};banks=[pscustomobject]@{};vcas=[pscustomobject]@{}} }
    if ($index.schemaVersion -ne 1) { Fail 'AUTHORING_CONFLICT' 'Unsupported ownership index.' }
    if ($Operation -eq 'Import') {
        $queue=Join-Path $ProjectRoot 'Library/GeurtsAudioAuthoring/ImportQueue'
        New-Item -ItemType Directory -Path $queue -Force | Out-Null
        @{schemaVersion=1;jobId=$jobId;projectRoot=$ProjectRoot;recipePath=[IO.Path]::GetFullPath($RecipePath)} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $queue ($jobId+'.request.json')) -Encoding UTF8
        $report.outcome='Queued'; $report.unexecutedChecks+=@('Unity import awaits the existing Editor compiling this package and returning to Edit Mode','Runtime playback')
        $parent=[IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($ReportPath)); New-Item -ItemType Directory -Path $parent -Force | Out-Null
        $report | ConvertTo-Json -Depth 50 | Set-Content -LiteralPath $ReportPath -Encoding UTF8
        return
    }
    if (!$StudioExecutable -or ![IO.File]::Exists($StudioExecutable)) { Fail 'STUDIO_UNAVAILABLE' 'Provide the installed fmodstudiocl executable.' }
    $version=[Diagnostics.FileVersionInfo]::GetVersionInfo($StudioExecutable).FileVersion
    $report.studioVersion=$version
    if ($version -notmatch '^2\.3\.14(?:\.|\s|$)') { Fail 'UNSUPPORTED_TOOL_VERSION' 'This authoring implementation is validated for FMOD Studio 2.03.14.' }
    if ($Operation -in @('Apply','Build')) {
        $running=@(Get-Process -Name 'FMOD Studio' -ErrorAction SilentlyContinue)
        if ($running.Count -gt 0) { Fail 'PROJECT_BUSY' 'Close native Studio before authoring or building through the runner; no process will be closed automatically.' }
    }
    $lockRoot=Join-Path $ProjectRoot 'Library/GeurtsAudioAuthoring/Locks'
    New-Item -ItemType Directory -Path $lockRoot -Force | Out-Null
    $lock=[IO.File]::Open((Join-Path $lockRoot ((HashText $studioProject)+'.lock')),[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
    $jobDir=Join-Path $ProjectRoot ('Library/GeurtsAudioAuthoring/' + $jobId)
    New-Item -ItemType Directory -Path $jobDir -Force | Out-Null
    $job=[ordered]@{jobId=$jobId;operation=$Operation;recipe=$recipe;index=$index;planHash=$planHash;sourcePaths=$sourcePaths;sourceHashes=$sourceHashes}
    $job | ConvertTo-Json -Depth 50 | Set-Content -LiteralPath (Join-Path $jobDir 'geurts-audio-job.json') -Encoding UTF8
    $nativeExit=InvokeStudio @('-working-dir',$jobDir,'-script',(Join-Path $PSScriptRoot 'StudioAuthoring.js'),$studioProject) (Join-Path $jobDir 'studio.log')
    $nativePath=Join-Path $jobDir 'geurts-audio-result.json'
    if (![IO.File]::Exists($nativePath)) { Fail 'AUTHORING_FAILED' ('Studio did not return a job result. See Library/GeurtsAudioAuthoring/' + $jobId) }
    $native=Get-Content -LiteralPath $nativePath -Raw | ConvertFrom-Json
    if ($nativeExit -ne 0 -or $native.outcome -eq 'Failed' -or $native.jobId -cne $jobId) { Fail 'AUTHORING_FAILED' ($native.errors -join '; ') }
    $report.phases+=@('Validated'); $report.outcome=$native.outcome; $report.event=$native.event
    if ($Operation -eq 'Apply') {
        $native.index | ConvertTo-Json -Depth 50 | Set-Content -LiteralPath $indexPath -Encoding UTF8
        if ($native.outcome -eq 'Applied') { $report.phases+=@('AuthoringApplied') }
    }
    if ($Operation -eq 'Build') {
        if ($native.customBuildDirectory) { Fail 'BUILD_FAILED' 'This runner requires the selected template default Build/Desktop output directory.' }
        $owned=$index.recipes.PSObject.Properties[$recipe.recipeId]
        if (!$owned -or $owned.Value.planHash -cne $planHash) { Fail 'CONTENT_OUT_OF_DATE' 'Apply and verify this exact recipe before building.' }
        foreach ($entry in $index.recipes.PSObject.Properties) {
            if (!$entry.Value.recipe) { Fail 'CONTENT_OUT_OF_DATE' 'Re-apply older recipes to record complete authoring provenance.' }
            $sources=@($entry.Value.recipe.sourceFiles)
            for($i=0;$i -lt $sources.Count;$i++) { $actual=(Get-FileHash -LiteralPath (Contained $sources[$i] 'External/Audio') -Algorithm SHA256).Hash.ToLowerInvariant(); if($actual -cne $entry.Value.sourceHashes[$i]) { Fail 'CONTENT_OUT_OF_DATE' ('Another recipe has changed source content: '+$entry.Name) } }
        }
        $manifestPath=Join-Path $studioRoot 'AudioContentManifest.json'
        @{schemaVersion=1;usable=$false;jobId=$jobId;reason='Build in progress'} | ConvertTo-Json | Set-Content -LiteralPath $manifestPath -Encoding UTF8
        $buildExit=InvokeStudio @('-build','-platforms','Desktop',$studioProject) (Join-Path $jobDir 'build.log')
        if ($buildExit -ne 0) { Fail 'BUILD_FAILED' 'Native Studio build failed; the bundle remains unusable.' }
        $bankDir=Join-Path $studioRoot 'Build/Desktop'
        $banks=@(Get-ChildItem -LiteralPath $bankDir -Filter '*.bank' | ForEach-Object { [pscustomobject]@{name=$_.Name;sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant();bytes=$_.Length} })
        foreach($required in @('Master.bank','Master.strings.bank',($recipe.bankName+'.bank'))) { if (!($banks | Where-Object {$_.name -ceq $required -and $_.bytes -gt 0})) { Fail 'BUILD_FAILED' ('Required output is missing: ' + $required) } }
        $expectedBanks=@($native.bankNames | ForEach-Object {$_+'.bank'}) + @('Master.strings.bank')
        if (@(Compare-Object ($banks.name | Sort-Object) ($expectedBanks | Sort-Object)).Count -ne 0) { Fail 'BUILD_FAILED' 'Output contains missing or stale banks compared with the native project inventory.' }
        $manifest=[ordered]@{schemaVersion=1;usable=$true;buildId=$jobId;studioVersion=$version;platform='Desktop';planHash=$planHash;sourceHashes=$sourceHashes;banks=$banks;mixSnapshot=$index.mixSnapshot;events=@($index.recipes.PSObject.Properties | ForEach-Object {$_.Value})}
        $manifest | ConvertTo-Json -Depth 50 | Set-Content -LiteralPath $manifestPath -Encoding UTF8
        $report.phases+=@('BanksBuilt'); $report.banks=$banks; $report.outcome='Built'
    }
    if ($Operation -eq 'Verify') {
        $manifest=Get-Content -LiteralPath (Join-Path $studioRoot 'AudioContentManifest.json') -Raw | ConvertFrom-Json
        if (!$manifest.usable -or !($manifest.events | Where-Object {$_.planHash -ceq $planHash})) { Fail 'CONTENT_OUT_OF_DATE' 'The selected build is not current for this recipe.' }
        foreach($bank in $manifest.banks) { $path=Join-Path (Join-Path $studioRoot 'Build/Desktop') $bank.name; if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant() -cne $bank.sha256) { Fail 'CONTENT_OUT_OF_DATE' 'Bank content changed since the build.' } }
        $report.outcome='Verified'; $report.unexecutedChecks+=@('Unity import','Runtime playback')
    }
}
catch { $report.outcome=if($_.Exception.Message.StartsWith('CANCELLED:')) {'Cancelled'} else {'Failed'}; $report.phases+=@($report.outcome); $report.errors+=@($_.Exception.Message) }
finally {
    if ($lock) { $lock.Dispose() }
    if($reportWritable) {
        $parent=[IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($ReportPath)); New-Item -ItemType Directory -Path $parent -Force | Out-Null
        $report | ConvertTo-Json -Depth 50 | Set-Content -LiteralPath $ReportPath -Encoding UTF8
    }
}
if ($report.outcome -in @('Failed','Cancelled')) { Write-Error ($report.errors -join '; '); exit 1 }
$report | ConvertTo-Json -Depth 50
