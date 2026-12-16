param(
    [switch]$Offline,
    [switch]$Teste,
    [switch]$TesteXInput,
    [switch]$TesteDualShock4,
    [switch]$Pendrive,
    [switch]$TesteXboxModerno
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$framework = Join-Path ([Environment]::GetFolderPath('Windows')) 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler) -or -not (Test-Path -LiteralPath (Join-Path $framework 'netstandard.dll'))) {
    throw 'A compilação requer Windows x64 com .NET Framework 4.8 ou 4.8.1.'
}

$intermediate = Join-Path $PSScriptRoot 'build'
$dependencies = Join-Path $intermediate 'deps'
$distribution = Join-Path $PSScriptRoot 'dist'
$release = 'X3PLAYERBOX-0.6.5'
$package = Join-Path $distribution $release
foreach ($directory in @($dependencies, $package, (Join-Path $package 'licencas'))) {
    $null = New-Item -ItemType Directory -Path $directory -Force
}

function Get-Archive($Name, $Uri, $Sha256) {
    $path = Join-Path $dependencies $Name
    if (-not (Test-Path -LiteralPath $path)) {
        if ($Offline) { throw "Dependência ausente em build/deps: $Name" }
        Write-Host "Baixando $Name"
        Invoke-WebRequest -UseBasicParsing -Uri $Uri -OutFile $path
    }
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $Sha256) {
        throw "SHA-256 inválido para $Name. Substitua a cópia em build/deps pela distribuição oficial."
    }
    return $path
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
function Copy-Entry($Archive, $Entry, $Destination) {
    $zip = [IO.Compression.ZipFile]::OpenRead($Archive)
    try {
        $item = $zip.GetEntry($Entry)
        if ($null -eq $item) { throw "Arquivo ausente no pacote: $Entry" }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($item, $Destination, $true)
    }
    finally { $zip.Dispose() }
}

$sdl = Get-Archive 'SDL3-3.4.22-win32-x64.zip' 'https://github.com/libsdl-org/SDL/releases/download/release-3.4.22/SDL3-3.4.22-win32-x64.zip' '274a51d063f1e66dc4a529af80e52e5f9de382be3f045b84f0560d76b277f417'
$vigem = Get-Archive 'nefarius.vigem.client.1.21.256.nupkg' 'https://api.nuget.org/v3-flatcontainer/nefarius.vigem.client/1.21.256/nefarius.vigem.client.1.21.256.nupkg' 'ff460031b33e0882cd1166fe2d072d0fe97578480c61ed85dccfa6c930fdb55e'
$managed = Join-Path $package 'Nefarius.ViGEm.Client.dll'
$qr = Get-Archive 'qrcoder.1.7.0.nupkg' 'https://api.nuget.org/v3-flatcontainer/qrcoder/1.7.0/qrcoder.1.7.0.nupkg' 'b2cb124014c77f571458d418144109f0f44bb38f3a7220ec5edaf02fea336485'
$qrLibrary = Join-Path $package 'QRCoder.dll'
Copy-Entry $qr 'lib/net40/QRCoder.dll' $qrLibrary
$viiper = Get-Archive 'viiper-0.7.3-windows-amd64.zip' 'https://github.com/JuanJSAR93/VIIPER/releases/download/0.7.3/viiper-windows-amd64.zip' '3d0815c63ee9d8d8ee4c93185e511e62aea3121920926e027a9d2e6c28e10b3d'
$viiperSource = Get-Archive 'VIIPER-0.7.3-source.zip' 'https://codeload.github.com/JuanJSAR93/VIIPER/zip/refs/tags/0.7.3' 'a78128096b2282c0d6699d76e1eb75867a0bc79ddcb5e26f4b2d826236c2ce90'
$engine = Join-Path $package 'VIIPER'
$null = New-Item -ItemType Directory -Force -Path $engine
$engineFiles = foreach ($name in @('viiper.exe','LICENSE.txt','licenses.txt','VIIPER-SYSTRAY-NOTICE.md','VIIPER-SYSTRAY-LICENSE.txt','VIIPER-WDL-NOTICE.txt','BUILD-INFO.json')) {
    Copy-Entry $viiper $name (Join-Path $engine $name)
    $name
}
Copy-Item -LiteralPath $viiperSource -Destination $engine
$engineFiles += 'VIIPER-0.7.3-source.zip'
Copy-Entry $sdl 'SDL3.dll' (Join-Path $package 'SDL3.dll')
Copy-Entry $sdl 'LICENSE.txt' (Join-Path $package 'licencas\SDL3.txt')
Copy-Entry $vigem 'lib/netstandard2.0/Nefarius.ViGEm.Client.dll' $managed

$sources = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File |
    Sort-Object Name | ForEach-Object FullName
$controllerPhoto = Join-Path $PSScriptRoot 'assets\xbox360.png'
$applicationIcon = Join-Path $PSScriptRoot 'assets\playparaxbox.ico'
$runnaFolder = Join-Path $PSScriptRoot 'assets\runna'
$runnaFiles = @('roteiro.tsv', 'quadros.png', 'gestos.png', 'novas.png')
$runnaFiles += Get-Content -LiteralPath (Join-Path $runnaFolder 'roteiro.tsv') -Encoding UTF8 | ForEach-Object {
    (($_ -split "\t", 2)[0] + '.wav')
}
$runnaResources = Join-Path $intermediate 'runna.resources'
$writer = [System.Resources.ResourceWriter]::new($runnaResources)
try {
    foreach ($name in $runnaFiles) {
        $path = Join-Path $runnaFolder $name
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Recurso da Runna ausente: $name" }
        $writer.AddResource($name, [IO.File]::ReadAllBytes($path))
    }
} finally { $writer.Dispose() }
$compilerOptions = @('/nologo', '/warnaserror+', '/platform:x64', '/optimize+', '/codepage:65001',
    ('/reference:' + (Join-Path $framework 'System.Web.Extensions.dll')), ("/reference:$qrLibrary"), ('/reference:' + (Join-Path $framework 'System.Security.dll')),
    ('/resource:' + (Join-Path $PSScriptRoot 'assets\phone\index.html') + ',PlayParaXbox.phone.html'),
    ('/resource:' + (Join-Path $PSScriptRoot 'assets\phone\pad.js') + ',PlayParaXbox.pad.js'),
    ('/resource:' + (Join-Path $PSScriptRoot 'assets\phone\pad.css') + ',PlayParaXbox.pad.css'),
    ("/resource:$controllerPhoto,PlayParaXbox.Xbox360.png"),
    ("/resource:$runnaResources,PlayParaXbox.Runna.resources"),
    ('/reference:' + (Join-Path $framework 'netstandard.dll')),
    ('/reference:' + (Join-Path $framework 'System.IO.Compression.dll')), ("/reference:$managed"))
$app = Join-Path $package 'X3PLAYERBOX.exe'
& $compiler @compilerOptions '/target:winexe' ("/win32icon:$applicationIcon") ("/out:$app") @sources
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o aplicativo.' }

if ($Teste -or $TesteXInput -or $TesteDualShock4 -or $TesteXboxModerno) {
    $testFolder = Join-Path $intermediate 'tests'
    $null = New-Item -ItemType Directory -Path $testFolder -Force
    Copy-Item -LiteralPath $managed, $qrLibrary, (Join-Path $package 'SDL3.dll') -Destination $testFolder
    $testApp = Join-Path $testFolder 'Verificar.exe'
    $testSource = Join-Path $PSScriptRoot 'tests\Verification.cs'
    & $compiler @compilerOptions '/target:exe' '/main:PlayParaXbox.Verification' ("/out:$testApp") @sources $testSource (Join-Path $PSScriptRoot 'tests\PhoneTests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar as verificações.' }
    $testOptions = @()
    if ($TesteXInput) { $testOptions += '--xinput' }
    if ($TesteDualShock4) { $testOptions += '--dualshock4' }
    if ($TesteXboxModerno) {
        $testOptions += '--modern'
        $testEngine = Join-Path $testFolder 'VIIPER'
        $null = New-Item -ItemType Directory -Path $testEngine -Force
        Copy-Item -LiteralPath (Join-Path $engine 'viiper.exe') -Destination $testEngine -Force
    }
    & $testApp @testOptions
    if ($LASTEXITCODE -ne 0) { throw 'As verificações falharam.' }
}

Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSE') -Destination (Join-Path $package 'LICENSE.txt')
# Preserve o aviso original extraído da versão do SDL usada nesta compilação.
Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'licenses') -File |
    Where-Object { $_.Name -ne 'SDL3.txt' } |
    Copy-Item -Destination (Join-Path $package 'licencas')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'GUIA.md') -Destination (Join-Path $package 'LEIA-ME.txt')
$contents = @('X3PLAYERBOX.exe', 'Nefarius.ViGEm.Client.dll', 'QRCoder.dll', 'SDL3.dll', 'LEIA-ME.txt', 'LICENSE.txt', 'licencas') |
    ForEach-Object { Join-Path $package $_ }
$archive = Join-Path $distribution "$release-win-x64.zip"
Compress-Archive -LiteralPath $contents -DestinationPath $archive -Force
$zip = [IO.Compression.ZipFile]::Open($archive, [IO.Compression.ZipArchiveMode]::Update)
try {
    foreach ($name in $engineFiles) {
        $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $engine $name), "VIIPER/$name")
    }
} finally { $zip.Dispose() }
Write-Host "Pacote: $archive"

# A cópia para pendrive parte do ZIP limpo, sem preferências e perfis pessoais.
if ($Pendrive) {
    $installers = @(
        Get-Archive 'ViGEmBus_1.22.0_x64_x86_arm64.exe' 'https://github.com/nefarius/ViGEmBus/releases/download/v1.22.0/ViGEmBus_1.22.0_x64_x86_arm64.exe' '89220a7865076b342892f98865f3499fb7c4cfd673159e89d352c360fd014c6a'
        Get-Archive 'HidHide_1.5.230_x64.exe' 'https://github.com/nefarius/HidHide/releases/download/v1.5.230.0/HidHide_1.5.230_x64.exe' 'f4bbbcb82e6258641b887c74bc81c4c5f66e4aa811808dfc304347687b7605f6'
    )
    foreach ($file in $installers) {
        if ((Get-AuthenticodeSignature -LiteralPath $file).Status -ne 'Valid') {
            throw "O Windows não validou a assinatura de $file."
        }
    }
    $portable = Join-Path $distribution "$release-pendrive-win-x64.zip"
    Copy-Item -LiteralPath $archive -Destination $portable -Force
    $zip = [IO.Compression.ZipFile]::Open($portable, [IO.Compression.ZipArchiveMode]::Update)
    try {
        foreach ($file in $installers) {
            $name = [IO.Path]::GetFileName($file)
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file, "Instaladores/$name")
        }
    } finally { $zip.Dispose() }
    Write-Host "Pendrive: $portable"
}

$sourceContents = @('src', 'tests', 'licenses', 'assets', 'docs', '.github', 'README.md', 'GUIA.md', 'CHANGELOG.md', 'CONTRIBUTING.md', 'SECURITY.md', 'LICENSE', 'build.ps1', 'Publicar.ps1', '.gitignore') |
    ForEach-Object { Join-Path $PSScriptRoot $_ }
$sourceArchive = Join-Path $distribution "$release-codigo-fonte.zip"
Compress-Archive -LiteralPath $sourceContents -DestinationPath $sourceArchive -Force
Write-Host "Código-fonte: $sourceArchive"

# A lista de integridade acompanha os ZIPs. A assinatura do manifesto é feita separadamente.
$files = @($archive, $sourceArchive)
if ($Pendrive) { $files += $portable }
$checksums = foreach ($file in $files) {
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    "$hash  $([IO.Path]::GetFileName($file))"
}
[IO.File]::WriteAllLines((Join-Path $distribution "$release-SHA256.txt"), [string[]]$checksums, [Text.Encoding]::ASCII)
