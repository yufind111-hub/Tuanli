param([string[]]$Tests=@())
Push-Location $PSScriptRoot
try{
$ErrorActionPreference='Stop'
$compiler = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if(-not (Test-Path -LiteralPath $compiler)){throw 'Requires Windows x64 and .NET Framework 4.8.'}
New-Item -ItemType Directory -Force -Path build,dist | Out-Null
$app=@('/win32manifest:src\app.manifest','/resource:art\Tuanli.ico,Tuanli.ico','/resource:package\stage\portrait.png,portrait.png','/resource:package\stage\bob.png,bob.png','/resource:package\stage\cheer.png,cheer.png','/resource:package\ModelGuide.html,ModelGuide.html','/resource:package\PoseGuide.html,PoseGuide.html','src\*.cs')
. .\package\DeskResources.ps1
# The desk artwork is embedded from art\sea-desk, so a checkout that is missing
# it has to fail here instead of shipping an app with blank pictures.
Get-SeaDeskArtwork | Out-Null
$app+=Get-SeaWhaleResourceArgs
function Invoke-DeskCompiler {
  & $compiler /nologo /optimize+ /warnaserror+ /codepage:65001 /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:System.Net.Http.dll /reference:System.Security.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll @args
  if($LASTEXITCODE){throw 'compilation failed'}
}
# A suite may live in a namespace or use a class name that differs from the file
# name, so the entry point is read from the source instead of guessed from the
# file name. Only the test file is parsed, so the application entry point is
# never picked up as a candidate.
function Get-BraceEnd {
  param([string]$Source,[int]$Brace)
  $depth=0
  for($i=$Brace;$i -lt $Source.Length;$i++){
    if($Source[$i] -eq '{'){$depth++}
    elseif($Source[$i] -eq '}'){$depth--;if($depth -eq 0){return $i}}
  }
  return $Source.Length
}
function Get-SuiteEntry {
  param([string]$Path)
  $source=Get-Content -LiteralPath $Path -Raw
  $namespace='';$scopeEnd=-1
  $open=[regex]::Match($source,'namespace\s+(\w+)\s*\{')
  if($open.Success){
    $namespace=$open.Groups[1].Value
    $scopeEnd=Get-BraceEnd $source ($open.Index+$open.Length-1)
  }
  foreach($type in [regex]::Matches($source,'class\s+(\w+)')){
    $name=$type.Groups[1].Value
    $brace=$source.IndexOf('{',$type.Index+$type.Length)
    if($brace -lt 0){continue}
    # Match the braces of this class only, so a nested class cannot claim the
    # Main of the class that contains it.
    $end=Get-BraceEnd $source $brace
    if($source.Substring($type.Index,$end-$type.Index) -match '\bstatic\s+(?:int|void)\s+Main\s*\('){
      if($namespace -and $type.Index -lt $scopeEnd){return "$namespace.$name"}
      return $name
    }
  }
  return $null
}
function Test-SuiteCompile {
  param([string]$Entry,[string]$File,[string]$Output)
  $saved=$ErrorActionPreference
  $ErrorActionPreference='Continue'
  $report=& $compiler /nologo /optimize+ /warnaserror+ /codepage:65001 /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:System.Net.Http.dll /reference:System.Security.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /platform:x64 /target:exe "/out:$Output" "/main:$Entry" @app $File 2>&1
  $code=$LASTEXITCODE
  $ErrorActionPreference=$saved
  if($code -eq 0){return $true}
  Write-Host ('  entry ' + $Entry + ' failed:' + [Environment]::NewLine + ($report|Out-String))
  return $false
}
Invoke-DeskCompiler /platform:x64 /target:exe /out:build\TuanliVoice650.exe /reference:voice\sherpa-onnx.dll voice\TuanliVoice.cs
$app+='/resource:build\TuanliVoice650.exe,TuanliVoice650.exe'
Invoke-DeskCompiler /target:winexe /out:build\Tuanli.exe /win32icon:art\Tuanli.ico @app
Invoke-DeskCompiler /target:winexe /out:build\Tuanli-Setup.exe /win32icon:art\Tuanli.ico /win32manifest:installer\setup.manifest '/resource:build\Tuanli.exe,Tuanli.exe' installer\Setup.cs
# The updater downloads SHA256.txt and Tuanli-Setup.exe from the release tag, so
# the published file names must not change and the checksum has to ship with them.
$version=[System.Reflection.AssemblyName]::GetAssemblyName((Resolve-Path 'build\Tuanli.exe').Path).Version
$release="v$($version.Major).$($version.Minor).$($version.Build)"
foreach($manifest in @('src\app.manifest','installer\setup.manifest')){
  $identity=[regex]::Match((Get-Content -LiteralPath $manifest -Raw),'assemblyIdentity[^>]*version="(?<v>\d+\.\d+\.\d+\.\d+)"')
  if(-not $identity.Success){throw "Cannot read the identity in $manifest"}
  if($identity.Groups['v'].Value -ne $version.ToString()){
    throw "$manifest says $($identity.Groups['v'].Value) but the assembly is $version"
  }
}
$check=Start-Process -FilePath (Resolve-Path 'build\Tuanli-Setup.exe').Path -ArgumentList '/verify' -WindowStyle Hidden -PassThru -Wait
if($check.ExitCode -ne 0){throw 'Setup payload verification failed'}
Copy-Item -LiteralPath build\Tuanli.exe -Destination dist\Tuanli.exe -Force
Copy-Item -LiteralPath build\Tuanli-Setup.exe -Destination dist\Tuanli-Setup.exe -Force
Copy-Item -LiteralPath build\Tuanli-Setup.exe -Destination "dist\Tuanli-Setup-$release.exe" -Force
Get-FileHash -Algorithm SHA256 -LiteralPath dist\Tuanli.exe,dist\Tuanli-Setup.exe |
  ForEach-Object { $_.Hash.ToLowerInvariant() + '  ' + [IO.Path]::GetFileName($_.Path) } |
  Set-Content -LiteralPath 'dist\SHA256.txt' -Encoding Ascii
foreach($suite in $Tests){
 if($suite -notmatch '^[A-Za-z0-9]+$'){throw 'Bad suite'}
 $file="tests\$suite.cs"
 if(-not (Test-Path -LiteralPath $file)){throw "No test file for $suite"}
 $entry=Get-SuiteEntry $file
 $candidates=@()
 if($entry){$candidates+=$entry}
 $candidates+=@($suite,"Tuanli.$suite",'Test')
 $built=$false
 foreach($candidate in ($candidates|Select-Object -Unique)){
  if(Test-SuiteCompile $candidate $file "build\Run$suite.exe"){$built=$true;break}
 }
 if(-not $built){throw "No entry point found for $suite"}
 & ".\build\Run$suite.exe"
 if($LASTEXITCODE){throw "FAILED $suite"}
}
}finally{Pop-Location}