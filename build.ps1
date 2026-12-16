[CmdletBinding()]
param([switch]$Test, [switch]$Preview)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (!(Test-Path -LiteralPath $compiler)) { throw 'Requires Windows x64 and .NET Framework 4.8.' }
    New-Item -ItemType Directory -Path build,dist -Force | Out-Null
    function Invoke-TuanliCompiler {
        & $compiler /nologo /optimize+ /warnaserror+ /codepage:65001 /reference:System.Drawing.dll /reference:System.Windows.Forms.dll @args
        if ($LASTEXITCODE -ne 0) {throw 'Compilation failed'}
    }
    function Invoke-TuanliCheck($path) {
        & $path @args
        if ($LASTEXITCODE -ne 0) {throw "Check failed: $path"}
    }
    $core = @('src\Brain.cs','src\Motion.cs','src\Sounds.cs')
    $art = $core + @('src\Paint.cs','src\Face.cs','src\Desk.cs','src\Scene.cs','src\Details.cs','src\Friends.cs','src\World.cs')
    Invoke-TuanliCompiler /out:build\IconBuilder.exe @art tests\Icon.cs
    Invoke-TuanliCheck '.\build\IconBuilder.exe' 'build\Tuanli.ico'
    $app = @('/win32manifest:src\app.manifest','/win32icon:build\Tuanli.ico','/resource:build\Tuanli.ico,Tuanli.ico','src\*.cs')
    Invoke-TuanliCompiler /target:winexe /out:dist\Tuanli.exe @app
    Invoke-TuanliCompiler /target:winexe /out:dist\Tuanli-Setup.exe /win32icon:build\Tuanli.ico /win32manifest:installer\setup.manifest '/resource:dist\Tuanli.exe,Tuanli.exe' installer\Setup.cs
    $check = Start-Process -FilePath (Resolve-Path 'dist\Tuanli-Setup.exe').Path -ArgumentList '/verify' -WindowStyle Hidden -PassThru -Wait
    if ($check.ExitCode -ne 0) {throw 'Setup payload verification failed'}
    if ($Test) {
        Invoke-TuanliCompiler /out:build\BrainTests.exe @core tests\BrainTests.cs
        Invoke-TuanliCheck '.\build\BrainTests.exe'
        Invoke-TuanliCompiler /out:build\PanelTests.exe @art src\Panel.cs src\Native.cs tests\PanelTests.cs
        Invoke-TuanliCheck '.\build\PanelTests.exe'
        Invoke-TuanliCompiler /out:build\WindowTests.exe /main:WindowTests @app tests\WindowTests.cs
        Invoke-TuanliCheck '.\build\WindowTests.exe'
        Invoke-TuanliCompiler /out:build\ProductTests.exe /main:ProductTests @app tests\ProductTests.cs
        Invoke-TuanliCheck '.\build\ProductTests.exe'
        Invoke-TuanliCompiler /out:build\Frames.exe @art tests\Frames.cs
        Invoke-TuanliCheck '.\build\Frames.exe'
    }
    if ($Preview) {
        Invoke-TuanliCompiler /out:build\Preview.exe @art tests\Preview.cs
        Invoke-TuanliCheck '.\build\Preview.exe'
        node tests\preview.cjs
        if ($LASTEXITCODE -ne 0) {throw 'Preview encoding failed. Requires Node.js with sharp.'}
    }
    Get-FileHash -Algorithm SHA256 -LiteralPath dist\Tuanli.exe,dist\Tuanli-Setup.exe |
        ForEach-Object { $_.Hash.ToLowerInvariant() + '  ' + [IO.Path]::GetFileName($_.Path) } |
        Set-Content -LiteralPath 'dist\SHA256.txt' -Encoding Ascii
    Get-Content 'dist\SHA256.txt'
} finally { Pop-Location }
