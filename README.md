# Maviray.Qr

A fully managed .NET library for generating QR codes from C# code. Give it text or bytes and save the result as an SVG, or read the grid of dark and light squares to draw the code yourself.

> **Status: early development.** The library targets .NET 10. [Getting started](#getting-started) shows how to reference the project from source and generate your first QR code.

## Why fully managed

The encoder, Reed–Solomon error correction, mask selection and SVG writer are all written in C#. The library uses only the .NET base class library. It has no NuGet package dependencies and needs no native graphics library.

The same encoder serves both output paths. You can save an SVG for a web page or draw the same grid directly onto a label, a canvas or a PDF page.

## What the library covers

- QR Code Model 2, from version 1 (21 × 21 squares) to version 40 (177 × 177).
- Numeric and alphanumeric text, UTF-8 text and arbitrary binary data.
- All four error correction levels and automatic selection among the eight mask patterns.
- Scalable SVG output and read-only access to individual squares, called *modules*.

The library generates codes. It does not scan images, decode existing codes or write raster formats such as PNG. It uses one encoding mode per input, so mixed text can require a larger grid than an encoder that splits the input into segments.

## Getting started

Use the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) to build this repository. [global.json](global.json) selects the latest installed stable .NET 10 SDK. Applications using this package must target .NET 10 or later.

### Install from GitHub Packages

Install `Maviray.Qr` from the same [Maviray NuGet feed](https://nuget.pkg.github.com/Maviray/index.json) as `Maviray.Pdf`. If your project already uses that feed, run this command in the application's directory.

```sh
dotnet add package Maviray.Qr
```

For a new consumer, add the source once and provide credentials through the matching NuGet environment variable. This PowerShell example assumes your GitHub username and a classic token with `read:packages` are already available in the environment. Keep the token out of source control.

```powershell
dotnet nuget add source https://nuget.pkg.github.com/Maviray/index.json --name maviray
$env:NuGetPackageSourceCredentials_maviray = "Username=$env:GITHUB_USER;Password=$env:GITHUB_PACKAGES_TOKEN"
dotnet add package Maviray.Qr
```

Supply those credentials for subsequent restores too. If the project uses package source mapping, map `Maviray.Qr` to `maviray`. The C# namespace is `Qr`.

### Reference the source

Alternatively, from the repository root, add a reference to [Qr.csproj](Qr/Qr.csproj). Replace the application path with your own.

```sh
dotnet add ../MyApp/MyApp.csproj reference Qr/Qr.csproj
```

### A first QR code

In a console application, put the following in `Program.cs` and run the application. It writes `code.svg` to the working directory. Open the file in a browser to view it.

```csharp
using System.IO;
using Qr;

var code = QrCode.Encode("https://example.com");
File.WriteAllText("code.svg", code.ToSvg());
```

By default, the encoder chooses the smallest version that fits at error correction level M. It scores all eight masks and chooses the one with the lowest penalty. You can inspect the result through `code.Version`, `code.Size` and `code.Mask`.

### Size and error correction

For a printed label, you can increase the error correction level and choose the SVG dimensions. This example also shows Unicode text.

```csharp
var label = QrCode.Encode("München · Halle 3", ErrorCorrection.Q);
File.WriteAllText("label.svg", label.ToSvg(scale: 10, border: 4));
```

The levels are `L`, `M`, `Q` and `H`, in order of increasing protection against damage. Stronger correction leaves less room for data at a given version, so the same text may need a larger grid.

`scale` sets the number of pixels per module and defaults to 8. The white border, or *quiet zone*, defaults to four modules on each side. A version 1 code at the default settings is 232 pixels wide and high, including the border.

### Text and binary data

`Encode` chooses numeric mode for ASCII digits and alphanumeric mode for uppercase Latin letters, digits, spaces and the punctuation `$%*+-./:`. Other text uses UTF-8 bytes. For non-ASCII text the encoder includes an ECI indicator that identifies UTF-8 to the reader.

Use `EncodeBytes` when the bytes themselves are the payload. It accepts a `ReadOnlySpan<byte>` and preserves the bytes without converting them to text.

```csharp
byte[] payload = { 0x00, 0x01, 0x80, 0xFF };
var binary = QrCode.EncodeBytes(payload);
File.WriteAllText("binary.svg", binary.ToSvg());
```

Both methods accept optional `version` (1–40) and `mask` (0–7) arguments. For example, `QrCode.Encode("HELLO", version: 1, mask: 0)` fixes both for a reproducible test case. If the payload exceeds the available capacity, the encoder throws `ArgumentException`.

### Display a QR code in Blazor

[Install Maviray.Qr](#install-from-github-packages) in the project that renders the component. Create `QrCodeView.razor` alongside the page that uses it. The component renders SVG directly, without JavaScript or an image file.

```razor
@using Qr

@if (_svg is not null)
{
    <div class="qr-code" style="width: @(Size)px" role="img" aria-label="@Alt">
        @((MarkupString)_svg)
    </div>
}

@code {
    [Parameter, EditorRequired] public string Value { get; set; } = "";
    [Parameter] public int Size { get; set; } = 200;
    [Parameter] public ErrorCorrection Level { get; set; } = ErrorCorrection.M;
    [Parameter] public int Border { get; set; } = 4;
    [Parameter] public string Alt { get; set; } = "QR code";

    private string? _svg;

    protected override void OnParametersSet()
    {
        _svg = string.IsNullOrEmpty(Value)
            ? null
            : QrCode.Encode(Value, Level).ToSvg(border: Border);
    }
}
```

In `QrCodeView.razor.css`, use `::deep` to size the SVG inside the component. `Size` sets the width in pixels, including the quiet zone.

```css
.qr-code ::deep svg {
    display: block;
    width: 100%;
    height: auto;
}
```

Use the component on a page with a fixed URL or bind it to a value that changes. The input example requires an interactive page.

```razor
@using Qr

<QrCodeView Value="https://maviray.com" Alt="Visit Maviray" />

<label>Text to encode <input @bind="_text" @bind:event="oninput" maxlength="250" /></label>
<QrCodeView Value="@_text" Size="256" Level="ErrorCorrection.Q" Alt="QR code for the entered text" />

@code {
    private string _text = "Hello, Blazor!";
}
```

Clearing the input hides the second code. Keep the `MarkupString` cast limited to the SVG returned by `ToSvg()`. Blazor treats that string as raw markup, so never cast the input text itself.

### Drawing the grid yourself

The indexer takes `x` first and `y` second. Coordinates start at zero in the upper left. A value of `true` means the module is dark. This example prints the first code using two characters per module to approximate a square in a terminal.

```csharp
for (int y = 0; y < code.Size; y++)
{
    for (int x = 0; x < code.Size; x++)
        System.Console.Write(code[x, y] ? "██" : "  ");

    System.Console.WriteLine();
}
```

The grid excludes the quiet zone. When drawing for a scanner, keep the modules square and leave at least four light modules clear on every side.

## Architecture

The library builds into one assembly, `Qr.dll`. The public types live in the `Qr` namespace.

| Type | Responsibility |
| --- | --- |
| [QrCode](Qr/QrCode.cs) | Selects the encoding mode and version, packs the data, exposes the finished grid and writes SVG |
| [ErrorCorrection](Qr/ErrorCorrection.cs) | Defines the four correction levels |
| [Layout](Qr/Layout.cs) | Calculates capacity, generates Reed–Solomon parity and interleaves the blocks |
| [MatrixBuilder](Qr/MatrixBuilder.cs) | Draws the fixed patterns, places the data and evaluates masks |

## Build and test

Run these commands from the repository root with the .NET 10 runtime installed.

```sh
dotnet build Qr.sln -c Release
dotnet run --project Tests -c Release
```

The tests run as a console application and require no test framework. They compare 163 matrices with independent reference values and check capacity limits, invalid inputs and the SVG border.

[The reference vectors](Tests/vectors.txt) cover every version and error correction level for the byte payload `hello`. Each row records the version, numeric format level, mask and SHA-256 digest of the grid, read row by row with one byte per module (0 for light, 1 for dark).

ReportLab generated the reference values. For version 15-H, its block table was corrected to include seven additional blocks of 13 data bytes and 24 parity bytes each, following the [QR error correction table](https://www.thonky.com/qr-code-tutorial/error-correction-table). Running the tests requires neither Python nor ReportLab.

## Versions and releases

Pull requests into `develop` and `main` build and test the solution, pack the library and run a separate .NET 10 application against that package with an empty package cache. These checks do not publish anything.

Each push to `main` runs the [publishing workflow](.github/workflows/publish-nuget.yml). It builds, tests and checks the versioned package before pushing it to GitHub Packages. It then tags the commit as `vX.Y.Z` and attaches the package to a GitHub release.

[GitVersion.yml](GitVersion.yml) follows the Maviray.Pdf GitFlow rules with an independent release sequence starting at `0.1.0`. Use a `release/vX.Y.Z` branch to select a release. GitVersion reads the full history and tags. Feature builds use `alpha.<branch>`, develop uses `beta`, release and hotfix branches use `rc`, and main uses stable versions. The assembly version tracks the major version. Local builds default to `0.0.0-dev`.

## Repository layout

| Path | Contents |
| --- | --- |
| [Qr.sln](Qr.sln) | Solution for the library and tests |
| [Qr/](Qr/) | Library project and source code |
| [Tests/](Tests/) | Console test runner and reference vectors |
| [LICENSE](LICENSE) | MIT licence |

## Contributing

For an encoding issue, include a small synthetic input, the error correction level and any fixed version or mask. For a code change, add a test that demonstrates the behaviour and run the build and test commands above.

## Licence

Maviray.Qr is available under the [MIT License](LICENSE).
