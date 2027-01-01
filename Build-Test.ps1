param([Parameter(Mandatory=$true)][string]$MeitouDir)
$ErrorActionPreference='Stop'
$refs=(Resolve-Path -LiteralPath $MeitouDir).Path
Push-Location -LiteralPath $PSScriptRoot
try {
    foreach ($line in @(
        '8c91fca602d5d5b98bb6002b5092fcd6cd0a64dc5e91f267fec58bc6c9d2ba88  0Harmony.dll'
        '31ef02c590798038c5abaf40294394503fb57bedf44474c496423733876979e0  MeitouClient.dll'
        'f7580060758b3621077fa69675b0f60ea094d0f2b5bc6b4211a6754fdcfd3385  Meitou.Data.dll'
        '35c663b3facaa1466953875cbdc57984546f7359945f2b423a38d2425dab6ee6  Meitou.Core.dll'
        '28018176fdca7e6c962014fdb43f78d056687cd443c76445457c1b0f46050878  Meitou.Simulation.dll'
    )) {
        if (!$line.Trim()) { continue }
        $hash,$file=$line -split '\s+',2
        if ((Get-FileHash -LiteralPath (Join-Path $refs $file)).Hash -ne $hash) { throw "Expected v0.57.0: $file" }
    }
    if (!(Test-Path -LiteralPath (Join-Path $refs 'Silk.NET.Core.dll'))) { throw 'Specify the full Meitou Client win-x64 folder.' }
    function Build-EseProject([string]$project) {
        dotnet build $project -c Release --disable-build-servers "-p:MeitouDir=$refs" "-p:RestoreSources=$refs" -p:NuGetAudit=false -p:UseSharedCompilation=false
        if ($LASTEXITCODE) { throw "Build failed: $project" }
    }
    Build-EseProject 'src/Lolu_ESE_Meitou.csproj'
    Build-EseProject 'tests/Settings/Settings.csproj'
    $config='tests/Settings/obj/'+[guid]::NewGuid().ToString('N')+'/meitou.user.json'
    foreach ($case in 'ja_JP initial','en_GB 01','zh_CN 01','de_DE 01','fr_FR 01','ru_RU 01','pt_BR 01','es_ES 01','ko_KR 01','it_IT 01','ja_JP reset','en_GB 11','en_GB invalid','ja_JP 10') {
        $lang,$mode=$case.Split(' ')
        dotnet tests/Settings/bin/Release/net11.0/Settings.dll $lang $mode $config
        if ($LASTEXITCODE) { throw "Settings failed: $case" }
    }
    foreach ($name in 'Fcs','Activity','Detail','Equipment','Isolation','Item','Smoke','Stealth','Colors') {
        Build-EseProject "tests/$name/$name.csproj"
        $parameters=@()
        if ($name -eq 'Fcs') { $parameters=@('For_Mod_Authors/fcs.def') }
        dotnet "tests/$name/bin/Release/net11.0/$name.dll" @parameters
        if ($LASTEXITCODE) { throw "Test failed: $name" }
    }
    Write-Host 'PASS ESE v0.0.45'
} finally { Pop-Location }
