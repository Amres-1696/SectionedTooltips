# Run from the repository root. Redirect only external dependencies in temporary source copies.
$ErrorActionPreference = 'Stop'
$t = (New-Item -ItemType Directory (Join-Path $env:TEMP ("st-lifecycle-" + [guid]::NewGuid()))).FullName
$managed = (Resolve-Path '..\..\Probably Stolen_Data\Managed').Path
$refs = [regex]::Matches((Get-Content build.bat -Raw), '-r:"%MANAGED%\\([^"]+)"') | ForEach-Object {
    $file = Join-Path $managed $_.Groups[1].Value
    if ($_.Groups[1].Value -match '^(Unity|Assembly-CSharp|0Harmony|netstandard)') { Copy-Item -LiteralPath $file -Destination $t }
    '-r:' + $file
}
$aliases = @{ Stats='Canvas','Time'; TicketLog='Canvas','Time'; ModEntry='ModConfig','ModLog'
              Relocalize='ModuleEffectHelper','LocHelper','LocalizationSettings' }
$files = Get-ChildItem src\*.cs | ForEach-Object {
    if ($aliases.ContainsKey($_.BaseName)) {
        $using = ($aliases[$_.BaseName] | ForEach-Object { "using $_ = global::LifecycleTests;" }) -join " "
        $source = Get-Content $_.FullName -Encoding UTF8 -Raw
        $copy = Join-Path $t $_.Name
        ($source -replace 'namespace SectionedTooltips\s*\{', "namespace SectionedTooltips { $using") | Set-Content $copy -Encoding UTF8
        $copy
    } else { $_.FullName }
}
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" -nologo -nostdlib+ -noconfig -langversion:5 -nowarn:1701,1702 @refs "-out:$t\life.exe" @files tests\LifecycleTests.cs
if ($LASTEXITCODE) { exit $LASTEXITCODE }
'{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}' | Set-Content "$t\life.runtimeconfig.json" -Encoding ascii
dotnet "$t\life.exe"
exit $LASTEXITCODE
