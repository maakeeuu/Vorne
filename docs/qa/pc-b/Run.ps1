param(
    [Parameter(Mandatory=$true)][string]$Out,
    [ValidateRange(9,10000)][int]$Cases=512,
    [string]$Editor=$env:UNITY_EDITOR,
    [string]$Dotnet='dotnet',
    [ValidateRange(0,9991)][int]$First=0,
    [switch]$Water
)
$ErrorActionPreference='Stop'
if($First+$Cases -gt 10000){throw 'Last case must be below 10000.'}
$Out=[IO.Path]::GetFullPath($Out)
if(Test-Path -LiteralPath $Out){throw 'Use a fresh output directory.'}
$project=Join-Path $PSScriptRoot '../../../VORNE'
$assembly="$project/Library/ScriptAssemblies/Vorne.Domain.dll"
if(!(Test-Path -LiteralPath $assembly)){throw 'Run the Unity EditMode suite first on this revision.'}
if(!$Editor -or !(Test-Path -LiteralPath $Editor)){throw 'Specify -Editor or UNITY_EDITOR.'}
$mono=Join-Path (Split-Path -Parent $Editor) 'Data/MonoBleedingEdge'
$lib="$mono/lib/mono/4.5"
$version=(& $Dotnet --version).Trim()
$sdk=& $Dotnet --list-sdks | Where-Object { $_.StartsWith("$version [") } | Select-Object -First 1
if(!$sdk -or !$version.StartsWith('11.')){throw "Expected .NET SDK 11, got $version"}
$csc=$sdk.Substring($version.Length+2).TrimEnd(']')+"/$version/Roslyn/bincore/csc.dll"
New-Item -ItemType Directory -Path $Out | Out-Null
Copy-Item -LiteralPath $assembly -Destination $Out

# Reference the assembly produced by Unity, without introducing test code into Assets.
$refs=@("/r:$lib/mscorlib.dll","/r:$lib/System.dll","/r:$lib/System.Core.dll",
        "/r:$lib/System.Numerics.dll","/r:$lib/Facades/netstandard.dll",
        "/r:$lib/System.Numerics.Vectors.dll","/r:$Out/Vorne.Domain.dll")
& $Dotnet $csc /noconfig /nostdlib+ /nologo /optimize+ /langversion:9 /target:exe "/out:$Out/Routes.exe" @refs "$PSScriptRoot/Routes.cs" "$PSScriptRoot/Waterways.cs"
if($LASTEXITCODE -ne 0){throw 'Mono probe compilation failed.'}
& $Dotnet build "$PSScriptRoot/Routes.csproj" -c Release --nologo
if($LASTEXITCODE -ne 0){throw 'CoreCLR probe compilation failed.'}
$options=@($Cases,$First)
$table='routes.csv'
if($Water){$options+='--water';$table='water.csv'}
& $Dotnet "$PSScriptRoot/bin/Release/net11.0/Routes.dll" "$Out/core" @options
$coreCode=$LASTEXITCODE
& "$mono/bin/mono.exe" "$Out/Routes.exe" "$Out/mono" @options
$monoCode=$LASTEXITCODE

$left=Import-Csv "$Out/core/$table"
$right=Import-Csv "$Out/mono/$table"
if($left.Count -ne $Cases -or $right.Count -ne $Cases){throw 'Incomplete run.'}
$fields=$left[0].PSObject.Properties.Name | Where-Object {$_ -notin 'create_ms','allocated_bytes'}
$delta=@(Compare-Object $left $right -Property $fields -CaseSensitive -SyncWindow 0)
$delta | Export-Csv "$Out/differences.csv" -Encoding UTF8
if($Water){
    $diverged=@($delta | Where-Object SideIndicator -eq '<=')
    foreach($row in $diverged){
        $name='{0:D4}.csv' -f [int]$row.case
        $a="$Out/core/passages/$name"
        $b="$Out/mono/passages/$name"
        if((Test-Path $a) -and (Test-Path $b)){
            Compare-Object (Get-Content $a) (Get-Content $b) -CaseSensitive -SyncWindow 0 |
                Export-Csv "$Out/diff-$name" -Encoding UTF8
        }
    }
}
Write-Host "W02-R $table cases=$Cases first=$First unequal_pairs=$($delta.Count/2) core_exit=$coreCode mono_exit=$monoCode"
if($delta.Count -ne 0 -or $coreCode -ne 0 -or $monoCode -ne 0){
    throw 'Review differences.csv and both issues.csv reports.'
}
