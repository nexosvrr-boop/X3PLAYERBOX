# Executar apenas na máquina do responsável pelas versões.
[CmdletBinding(DefaultParameterSetName='Assinar')]
param(
  [Parameter(Mandatory, ParameterSetName='Criar')][switch]$CriarChave,
  [Parameter(Mandatory, ParameterSetName='Assinar')][string]$Zip,
  [Parameter(Mandatory, ParameterSetName='Assinar')][Uri]$Url,
  [Parameter(Mandatory, ParameterSetName='Assinar')][string]$Novidades,
  [Parameter(ParameterSetName='Assinar')][string]$Saida='manifesto.txt'
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Security
Add-Type -AssemblyName System.IO.Compression.FileSystem
$local=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'X3PLAYERBOX'
$file=Join-Path $local 'autor.key'
$csp=[Security.Cryptography.CspParameters]::new(24)
$csp.Flags=[Security.Cryptography.CspProviderFlags]::CreateEphemeralKey
$rsa=[Security.Cryptography.RSACryptoServiceProvider]::new(3072,$csp)
$rsa.PersistKeyInCsp=$false
try {
    if ($CriarChave) {
        $null=New-Item -ItemType Directory -Path $local -Force
        $bytes=[Security.Cryptography.ProtectedData]::Protect($rsa.ExportCspBlob($true),$null,'CurrentUser')
        $stream=[IO.File]::Open($file,[IO.FileMode]::CreateNew)
        try { $stream.Write($bytes,0,$bytes.Length) } finally { $stream.Dispose() }
    } else {
        if (!$Url.IsAbsoluteUri -or $Url.Scheme -ne 'https' -or !$Url.IsDefaultPort -or $Url.UserInfo -or $Url.Fragment -or $Url.IsLoopback) { throw 'Use a URL HTTPS direta do ZIP.' }
        $rsa.ImportCspBlob([Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($file),$null,'CurrentUser'))
        $source=(Resolve-Path -LiteralPath $Zip).Path
        $package=[IO.Compression.ZipFile]::OpenRead($source)
        try {
            $exe=$package.GetEntry('X3PLAYERBOX.exe')
            if (!$exe -or $package.Entries.FullName -match '^Instaladores[/\\]') { throw 'Selecione apenas o ZIP normal da distribuição.' }
            $temp=[IO.Path]::GetTempFileName()
            $stream=$exe.Open()
            try {
                $target=[IO.File]::OpenWrite($temp)
                try { $stream.CopyTo($target) } finally { $target.Dispose() }
                $version=[Reflection.AssemblyName]::GetAssemblyName($temp).Version.ToString(4)
            } finally { $stream.Dispose(); [IO.File]::Delete($temp) }
        } finally { $package.Dispose() }
        $sha=(Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
        $utf=[Text.UTF8Encoding]::new($false)
        if($utf.GetByteCount($Novidades) -gt 32000) { throw 'Reduza o texto de novidades.' }
        $body=@('X3PLAYERBOX/1',$version,$Url.AbsoluteUri,$sha,[Convert]::ToBase64String($utf.GetBytes($Novidades))) -join [Environment]::NewLine
        $body=$body.Replace([Environment]::NewLine,[string][char]10)
        $signature=[Convert]::ToBase64String($rsa.SignData($utf.GetBytes($body),'SHA256'))
        $dest=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Saida)
        if ($dest -eq $file -or $dest -eq $source) { throw 'Escolha um arquivo novo para o manifesto.' }
        [IO.File]::WriteAllText($dest,$body+[char]10+$signature,$utf)
        Write-Output "Manifesto gerado em $dest"
    }
    Write-Output 'Chave pública para distribuir por um canal confiável'
    Write-Output ([Convert]::ToBase64String($rsa.ExportParameters($false).Modulus))
} finally { $rsa.Dispose() }
