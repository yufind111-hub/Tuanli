param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force -Path build,dist | Out-Null
    $csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    function Invoke-TuanliCompiler {
        & $csc /nologo /optimize+ /warnaserror+ /codepage:65001 /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:System.Net.Http.dll /reference:System.Security.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll @args
        if ($LASTEXITCODE -ne 0){throw 'Compilation failed'}
    }
    $app=@('/win32manifest:src\app.manifest','/win32icon:package\Tuanli.ico','src\*.cs')
    foreach($name in 'Tuanli.ico','portrait.png','bob.png','cheer.png','whale.png','desk-atlas.png','plate.png','sea-turn.dat','ModelGuide.html','PoseGuide.html'){
        $app+="/resource:package\$name,$name"
    }
    Invoke-TuanliCompiler /target:winexe /out:dist\Tuanli.exe @app
    Invoke-TuanliCompiler /target:winexe /out:dist\Tuanli-Setup-v6.0.0.exe /win32icon:package\Tuanli.ico /win32manifest:installer\setup.manifest '/resource:dist\Tuanli.exe,Tuanli.exe' installer\Setup.cs
    if($Test){
        Invoke-TuanliCompiler /out:build\WhaleTests.exe /main:WhaleTests @app tests\WhaleTests.cs
        & .\build\WhaleTests.exe
        if($LASTEXITCODE -ne 0){throw 'Whale tests failed'}
        foreach($suite in 'GaitTests','DiaryTests','VoiceTests','VolcTests'){
            $file="tests\$suite.cs"
            if($suite -eq 'GaitTests'){
                (Get-Content $file -Raw -Encoding UTF8).Replace('package/stage/','package/') | Set-Content build\GaitTests.cs -Encoding UTF8
                $file='build\GaitTests.cs'
            }
            Invoke-TuanliCompiler "/out:build\$suite.exe" "/main:$suite" @app $file
            & ".\build\$suite.exe"
            if($LASTEXITCODE -ne 0){throw "Failed: $suite"}
        }
        $check=Start-Process -FilePath .\dist\Tuanli-Setup-v6.0.0.exe -ArgumentList '/verify' -PassThru -WindowStyle Hidden -Wait
        if($check.ExitCode -ne 0){throw 'Installer check failed'}
    }
    Get-FileHash dist\*.exe | ForEach-Object {$_.Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($_.Path)} | Set-Content dist\SHA256.txt -Encoding ascii
}finally{Pop-Location}


