param([Parameter(Mandatory)][string]$Version)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$feed = (Resolve-Path "obj/packages").Path
$package = Join-Path $feed "Maviray.Qr.$Version.nupkg"
if (!(Test-Path -LiteralPath $package)) { throw "Missing $package" }

# Use a fresh cache so a previous build with the same version cannot satisfy restore.
$consumer = New-Item -ItemType Directory -Path "obj/consumer-$([guid]::NewGuid())"
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Maviray.Qr" Version="[$Version]" />
  </ItemGroup>
</Project>
"@ | Set-Content "$consumer/Consumer.csproj"
@'
using Qr;

var code = QrCode.Encode("https://example.com");
if (!code.ToSvg().StartsWith("<svg") || !code[0, 0])
    throw new System.Exception("Unexpected QR output");
System.Console.WriteLine("Maviray.Qr package consumer passed.");
'@ | Set-Content "$consumer/Program.cs"
dotnet restore "$consumer/Consumer.csproj" --source $feed --packages "$consumer/cache"
dotnet run --project "$consumer/Consumer.csproj" -c Release --no-restore
