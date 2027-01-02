param(
    [ValidateSet('Validate','Art','Client','Server','EditMode','PlayMode','All')]
    [string]$Task='Validate',
    [string]$Editor,
    [string]$Out,
    [switch]$QA
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$project=Join-Path $root 'VORNE'
if(!$Out){$Out=Join-Path $root 'Build'}
if(!(Test-Path "$project/Assets/Vorne/Art/Models/POI_Freighter.vmesh")){
    throw 'Prepare the artwork before opening this checkout. See Tools/PrepareArt.ps1 and docs/ART.md.'
}
$Out=[IO.Path]::GetFullPath($Out)
$version=((Get-Content "$project/ProjectSettings/ProjectVersion.txt" -First 1) -split ': ')[1]
if(!$Editor) {
    $Editor=$env:UNITY_EDITOR
    if(!$Editor -and (Get-Command unity -ErrorAction SilentlyContinue)) {
        $Editor=((unity editors --installed --format json | ConvertFrom-Json).data.items | Where-Object version -eq $version | Select-Object -First 1).location
    }
}
if(!$Editor -or !(Test-Path -LiteralPath $Editor -PathType Leaf)){throw "Set UNITY_EDITOR to Unity.exe $version"}
$editorVersion=(Get-Item -LiteralPath $Editor).VersionInfo.ProductVersion
if(!$editorVersion.StartsWith($version)){throw "Expected $version, found $editorVersion"}
$env:UV_THREADPOOL_SIZE='20'
$env:VORNE_BUILD_ROOT=$Out
$env:VORNE_QA=if($QA){'1'}else{'0'}
New-Item -ItemType Directory -Force -Path "$Out/Reports" |Out-Null
if($Task -eq 'All'){$tasks=@('Validate','EditMode','PlayMode','Server','Client')}else{$tasks=@($Task)}
foreach($step in $tasks) {
    $log=Join-Path "$Out/Reports" "$step.log"
    $params=@('-batchmode','-projectPath',('"{0}"' -f $project),'-logFile',('"{0}"' -f $log),'-job-worker-count','5')
    if($step -in 'EditMode','PlayMode') {
        $params+=@('-standaloneBuildSubtarget','Player')
        $result=Join-Path "$Out/Reports" "$step.xml"
        $params+=@('-runTests','-testPlatform',$step,'-testResults',('"{0}"' -f $result))
        if($step -eq 'EditMode'){$params+='-nographics'}
    } else {
        $method=if($step -eq 'Art'){'Vorne.EditorTools.Art.Build'}else{"Vorne.EditorTools.Project.$step"}
        $params+=@('-quit','-executeMethod',$method)
        if($step -ne 'Client'){$params+='-nographics'}
        if($step -eq 'Server'){$params+=@('-standaloneBuildSubtarget','Server')}
        if($step -in 'Client','Art'){$params+=@('-standaloneBuildSubtarget','Player')}
    }
    $process=Start-Process -FilePath $Editor -ArgumentList $params -WindowStyle Hidden -PassThru -Wait
    if($process.ExitCode -ne 0){throw "$step failed. Read $log"}
    if($step -in 'EditMode','PlayMode') {
        $run=([xml](Get-Content -Raw -LiteralPath $result)).'test-run'
        if([int]$run.passed -lt 1 -or $run.result -ne 'Passed'){throw "Check results in $result"}
        Write-Output "$step passed $($run.passed), skipped $($run.skipped)"
    }
}
