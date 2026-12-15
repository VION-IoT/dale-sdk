param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [Parameter(Mandatory = $false)]
    [ValidateSet("references")]
    [string]$Scope = "references"
)

# Updates <PackageReference> versions in templates, examples AND libraries/ after
# a new Vion.Dale.* SDK release is published to the feed, plus the own <Version>
# of the one packable project per example and per library. Those three are exactly
# what docs/releasing.md obliges bumping, so the bump is never partly manual.
# SDK project versions themselves are no longer stored in .csproj — they come from
# the git tag at pack time (see .github/workflows/publish.yml and README "Releases").

$ErrorActionPreference = "Stop"

# Template projects that reference Vion.Dale.* packages.
# Note: the template is distributed ONLY as content bundled inside Vion.Dale.Cli.
# The CLI rewrites these PackageReferences to its own version at pack time (see
# Vion.Dale.Cli.csproj), so the values here only matter for the main sln build
# and for local `dale new` invocations against a dev CLI.
$templateProjects = @(
    @{
        Path              = "templates\vion-iot-library\VionIotLibraryTemplate\VionIotLibraryTemplate.csproj"
        PackageReferences = @("Vion.Dale.Sdk", "Vion.Dale.Sdk.DigitalIo")
    },
    @{
        Path              = "templates\vion-iot-library\VionIotLibraryTemplate.DevHost\VionIotLibraryTemplate.DevHost.csproj"
        PackageReferences = @("Vion.Dale.DevHost.Web")
    },
    @{
        Path              = "templates\vion-iot-library\VionIotLibraryTemplate.Test\VionIotLibraryTemplate.Test.csproj"
        PackageReferences = @("Vion.Dale.Sdk.TestKit", "Vion.Dale.Sdk.DigitalIo.TestKit")
    }
)

# Example main projects whose own <Version> tracks the SDK release.
# These are packed by `dale upload` (which reads <Version>) — bumping is
# required for each new release, otherwise the upload step finds the same
# version on Cloud test and silently skips (--skip-duplicate). Only the
# main project per example carries a <Version> (DevHost / Test do not pack).
$exampleMainProjectsWithVersion = @(
    "examples\Vion.Examples.PingPong\Vion.Examples.PingPong\Vion.Examples.PingPong.csproj",
    "examples\Vion.Examples.Energy\Vion.Examples.Energy\Vion.Examples.Energy.csproj",
    "examples\Vion.Examples.ToggleLight\Vion.Examples.ToggleLight\Vion.Examples.ToggleLight.csproj",
    "examples\Vion.Examples.ModbusRtu\Vion.Examples.ModbusRtu\Vion.Examples.ModbusRtu.csproj",
    "examples\Vion.Examples.ModbusTcp\Vion.Examples.ModbusTcp\Vion.Examples.ModbusTcp.csproj",
    "examples\Vion.Examples.Http\Vion.Examples.Http\Vion.Examples.Http.csproj",
    "examples\Vion.Examples.Presentation\Vion.Examples.Presentation\Vion.Examples.Presentation.csproj",
    "examples\Vion.Examples.RichTypes\Vion.Examples.RichTypes\Vion.Examples.RichTypes.csproj",
    "examples\Vion.Examples.Emission\Vion.Examples.Emission\Vion.Examples.Emission.csproj",
    "examples\Vion.Examples.Gating\Vion.Examples.Gating\Vion.Examples.Gating.csproj",
    "examples\Vion.Examples.MBus\Vion.Examples.MBus\Vion.Examples.MBus.csproj",
    "examples\Vion.Examples.Temperature\Vion.Examples.Temperature\Vion.Examples.Temperature.csproj"
)

# Example projects that reference Vion.Dale.* packages.
$exampleProjects = @(
    # PingPong example
    @{
        Path              = "examples\Vion.Examples.PingPong\Vion.Examples.PingPong\Vion.Examples.PingPong.csproj"
        PackageReferences = @("Vion.Dale.Sdk", "Vion.Dale.Sdk.DigitalIo")
    },
    @{
        Path              = "examples\Vion.Examples.PingPong\Vion.Examples.PingPong.DevHost\Vion.Examples.PingPong.DevHost.csproj"
        PackageReferences = @("Vion.Dale.DevHost.Web")
    },
    @{
        Path              = "examples\Vion.Examples.PingPong\Vion.Examples.PingPong.Test\Vion.Examples.PingPong.Test.csproj"
        PackageReferences = @("Vion.Dale.Sdk.TestKit", "Vion.Dale.Sdk.DigitalIo.TestKit")
    },
    @{
        # Headless IDevHostControl integration test — references the core DevHost package directly.
        Path              = "examples\Vion.Examples.PingPong\Vion.Examples.PingPong.IntegrationTest\Vion.Examples.PingPong.IntegrationTest.csproj"
        PackageReferences = @("Vion.Dale.DevHost")
    },
    # Energy example
    @{
        Path              = "examples\Vion.Examples.Energy\Vion.Examples.Energy\Vion.Examples.Energy.csproj"
        PackageReferences = @("Vion.Dale.Sdk", "Vion.Dale.Sdk.Http", "Vion.Dale.Sdk.DigitalIo", "Vion.Dale.Sdk.AnalogIo")
    },
    @{
        Path              = "examples\Vion.Examples.Energy\Vion.Examples.Energy.DevHost\Vion.Examples.Energy.DevHost.csproj"
        PackageReferences = @("Vion.Dale.DevHost.Web")
    },
    @{
        Path              = "examples\Vion.Examples.Energy\Vion.Examples.Energy.Test\Vion.Examples.Energy.Test.csproj"
        PackageReferences = @("Vion.Dale.Sdk.TestKit", "Vion.Dale.Sdk.DigitalIo.TestKit", "Vion.Dale.Sdk.AnalogIo.TestKit", "Vion.Dale.Sdk.Http.TestKit")
    },
    # ToggleLight example
    @{
        Path              = "examples\Vion.Examples.ToggleLight\Vion.Examples.ToggleLight\Vion.Examples.ToggleLight.csproj"
        PackageReferences = @("Vion.Dale.Sdk", "Vion.Dale.Sdk.DigitalIo")
    },
    @{
        Path              = "examples\Vion.Examples.ToggleLight\Vion.Examples.ToggleLight.DevHost\Vion.Examples.ToggleLight.DevHost.csproj"
        PackageReferences = @("Vion.Dale.DevHost.Web")
    },
    @{
        Path              = "examples\Vion.Examples.ToggleLight\Vion.Examples.ToggleLight.Test\Vion.Examples.ToggleLight.Test.csproj"
        PackageReferences = @("Vion.Dale.Sdk.TestKit", "Vion.Dale.Sdk.DigitalIo.TestKit")
    },
    # ModbusRtu example
    @{
        Path              = "examples\Vion.Examples.ModbusRtu\Vion.Examples.ModbusRtu\Vion.Examples.ModbusRtu.csproj"
        PackageReferences = @("Vion.Dale.Sdk", "Vion.Dale.Sdk.Modbus.Rtu")
    },
    @{
        Path              = "examples\Vion.Examples.ModbusRtu\Vion.Examples.ModbusRtu.DevHost\Vion.Examples.ModbusRtu.DevHost.csproj"
        PackageReferences = @("Vion.Dale.DevHost.Web")
    },
    @{
        Path              = "examples\Vion.Examples.ModbusRtu\Vion.Examples.ModbusRtu.Test\Vion.Examples.ModbusRtu.Test.csproj"
        PackageReferences = @("Vion.Dale.Sdk.TestKit", "Vion.Dale.Sdk.Modbus.Rtu.TestKit")
    },
    # ModbusTcp example
    @{
        Path              = "examples\Vion.Examples.ModbusTcp\Vion.Examples.ModbusTcp\Vion.Examples.ModbusTcp.csproj"
        PackageReferences = @("Vion.Dale.Sdk", "Vion.Dale.Sdk.Modbus.Tcp")
    },
    @{
        Path              = "examples\Vion.Examples.ModbusTcp\Vion.Examples.ModbusTcp.DevHost\Vion.Examples.ModbusTcp.DevHost.csproj"
        PackageReferences = @("Vion.Dale.DevHost.Web")
    },
    @{
        Path              = "examples\Vion.Examples.ModbusTcp\Vion.Examples.ModbusTcp.Test\Vion.Examples.ModbusTcp.Test.csproj"
        PackageReferences = @("Vion.Dale.Sdk.TestKit", "Vion.Dale.Sdk.Modbus.Tcp.TestKit")
    },
    @{
        # Headless scenario run over a real Modbus TCP socket pair — references the
        # core DevHost package directly, for its scenario interpreter rather than a web UI.
        Path              = "examples\Vion.Examples.ModbusTcp\Vion.Examples.ModbusTcp.IntegrationTest\Vion.Examples.ModbusTcp.IntegrationTest.csproj"
        PackageReferences = @("Vion.Dale.DevHost")
    },
    # Http example
    @{
        Path              = "examples\Vion.Examples.Http\Vion.Examples.Http\Vion.Examples.Http.csproj"
        PackageReferences = @("Vion.Dale.Sdk", "Vion.Dale.Sdk.Http")
    },
    @{
        Path              = "examples\Vion.Examples.Http\Vion.Examples.Http.DevHost\Vion.Examples.Http.DevHost.csproj"
        PackageReferences = @("Vion.Dale.DevHost.Web")
    },
    @{
        Path              = "examples\Vion.Examples.Http\Vion.Examples.Http.Test\Vion.Examples.Http.Test.csproj"
        PackageReferences = @("Vion.Dale.Sdk.TestKit", "Vion.Dale.Sdk.Http.TestKit")
    },
    @{
        # Headless scenario run over a real HTTP client/server socket pair — references the
        # core DevHost package directly, for its scenario interpreter rather than a web UI.
        Path              = "examples\Vion.Examples.Http\Vion.Examples.Http.IntegrationTest\Vion.Examples.Http.IntegrationTest.csproj"
        PackageReferences = @("Vion.Dale.DevHost")
    },
    # Presentation example (no Test project — pack/upload only; demonstrates declarative-presentation surface)
    @{
        Path              = "examples\Vion.Examples.Presentation\Vion.Examples.Presentation\Vion.Examples.Presentation.csproj"
        PackageReferences = @("Vion.Dale.Sdk")
    },
    @{
        Path              = "examples\Vion.Examples.Presentation\Vion.Examples.Presentation.DevHost\Vion.Examples.Presentation.DevHost.csproj"
        PackageReferences = @("Vion.Dale.DevHost.Web")
    },
    # RichTypes example (no Test project — pack/upload only)
    @{
        Path              = "examples\Vion.Examples.RichTypes\Vion.Examples.RichTypes\Vion.Examples.RichTypes.csproj"
        PackageReferences = @("Vion.Dale.Sdk")
    },
    @{
        Path              = "examples\Vion.Examples.RichTypes\Vion.Examples.RichTypes.DevHost\Vion.Examples.RichTypes.DevHost.csproj"
        PackageReferences = @("Vion.Dale.DevHost.Web")
    },
    # Emission example (showcases throttle/deadband; SDK + TestKit only, no I/O packages)
    @{
        Path              = "examples\Vion.Examples.Emission\Vion.Examples.Emission\Vion.Examples.Emission.csproj"
        PackageReferences = @("Vion.Dale.Sdk")
    },
    @{
        Path              = "examples\Vion.Examples.Emission\Vion.Examples.Emission.DevHost\Vion.Examples.Emission.DevHost.csproj"
        PackageReferences = @("Vion.Dale.DevHost.Web")
    },
    @{
        Path              = "examples\Vion.Examples.Emission\Vion.Examples.Emission.Test\Vion.Examples.Emission.Test.csproj"
        PackageReferences = @("Vion.Dale.Sdk.TestKit")
    },
    # Gating example (showcases config-time structural gating; uses DigitalIo for a gated contract)
    @{
        Path              = "examples\Vion.Examples.Gating\Vion.Examples.Gating\Vion.Examples.Gating.csproj"
        PackageReferences = @("Vion.Dale.Sdk", "Vion.Dale.Sdk.DigitalIo")
    },
    @{
        Path              = "examples\Vion.Examples.Gating\Vion.Examples.Gating.DevHost\Vion.Examples.Gating.DevHost.csproj"
        PackageReferences = @("Vion.Dale.DevHost.Web")
    },
    @{
        Path              = "examples\Vion.Examples.Gating\Vion.Examples.Gating.Test\Vion.Examples.Gating.Test.csproj"
        PackageReferences = @("Vion.Dale.Sdk.TestKit", "Vion.Dale.Sdk.DigitalIo.TestKit")
    },
    # Temperature example (a thermostat reading a temperature input and the fault beside it)
    @{
        Path              = "examples\Vion.Examples.Temperature\Vion.Examples.Temperature\Vion.Examples.Temperature.csproj"
        PackageReferences = @("Vion.Dale.Sdk", "Vion.Dale.Sdk.DigitalIo", "Vion.Dale.Sdk.TemperatureIo")
    },
    @{
        Path              = "examples\Vion.Examples.Temperature\Vion.Examples.Temperature.DevHost\Vion.Examples.Temperature.DevHost.csproj"
        PackageReferences = @("Vion.Dale.DevHost.Web")
    },
    @{
        Path              = "examples\Vion.Examples.Temperature\Vion.Examples.Temperature.Test\Vion.Examples.Temperature.Test.csproj"
        PackageReferences = @("Vion.Dale.Sdk.TestKit", "Vion.Dale.Sdk.DigitalIo.TestKit", "Vion.Dale.Sdk.TemperatureIo.TestKit")
    },
    # MBus example (no DevHost project)
    @{
        Path              = "examples\Vion.Examples.MBus\Vion.Examples.MBus\Vion.Examples.MBus.csproj"
        PackageReferences = @("Vion.Dale.Sdk", "Vion.Dale.Sdk.MBus")
    },
    @{
        Path              = "examples\Vion.Examples.MBus\Vion.Examples.MBus.Test\Vion.Examples.MBus.Test.csproj"
        PackageReferences = @("Vion.Dale.Sdk.TestKit", "Vion.Dale.Sdk.MBus.TestKit")
    }
)

# First-party logic-block libraries under libraries/. Their Vion.Dale.* package references and (for
# the packable main project) their own <Version> both track the SDK release — kept loosely in lockstep
# with the SDK and the examples.
$libraryProjects = @(
    @{
        Path              = "libraries\Vion.Diagnostics\Vion.Diagnostics\Vion.Diagnostics.csproj"
        PackageReferences = @("Vion.Dale.Sdk")
    },
    @{
        Path              = "libraries\Vion.Diagnostics\Vion.Diagnostics.DevHost\Vion.Diagnostics.DevHost.csproj"
        PackageReferences = @("Vion.Dale.DevHost.Web")
    },
    @{
        Path              = "libraries\Vion.Diagnostics\Vion.Diagnostics.Test\Vion.Diagnostics.Test.csproj"
        PackageReferences = @("Vion.Dale.Sdk.TestKit")
    }
)

# Library main projects whose <Version> tracks the SDK release (packed by `dale upload`). Only the
# main project per library carries a <Version>; DevHost / Test do not pack.
$libraryMainProjectsWithVersion = @(
    "libraries\Vion.Diagnostics\Vion.Diagnostics\Vion.Diagnostics.csproj"
)

function Set-ProjectVersion
{
    param(
        [string]$projectPath,
        [string]$version
    )

    $content = Get-Content $projectPath -Raw
    # Update <Version>
    $newContent = $content -replace '<Version>[^<]+</Version>', "<Version>$version</Version>"
    if ($content -eq $newContent)
    {
        Write-Warning "  No <Version> element found in $( Split-Path $projectPath -Leaf )"
        return
    }
    $newContent | Set-Content $projectPath -NoNewline
    Write-Host "  [+] Updated $( Split-Path $projectPath -Leaf ) <Version> to $version" -ForegroundColor Green
}

function Update-PackageReference
{
    param(
        [string]$projectPath,
        [string]$packageId,
        [string]$version
    )

    $content = Get-Content $projectPath -Raw
    $pattern = '(<PackageReference\s+Include="' + [regex]::Escape($packageId) + '"\s+Version=")[^"]+(")'
    $replacement = "`${1}$version`${2}"
    $newContent = $content -replace $pattern, $replacement

    if ($content -eq $newContent)
    {
        Write-Warning "  No PackageReference for $packageId found in $( Split-Path $projectPath -Leaf )"
        return $false
    }

    $newContent | Set-Content $projectPath -NoNewline
    Write-Host "  [+] $packageId -> $version in $( Split-Path $projectPath -Leaf )" -ForegroundColor Green
    return $true
}

function Clear-NuGetPackageCache
{
    param([string]$version)

    $sdkPackageIds = @(
        "Vion.Dale.Sdk",
        "Vion.Dale.Sdk.Http",
        "Vion.Dale.Sdk.Http.TestKit",
        "Vion.Dale.Sdk.DigitalIo",
        "Vion.Dale.Sdk.DigitalIo.TestKit",
        "Vion.Dale.Sdk.AnalogIo",
        "Vion.Dale.Sdk.AnalogIo.TestKit",
        "Vion.Dale.Sdk.TemperatureIo",
        "Vion.Dale.Sdk.TemperatureIo.TestKit",
        "Vion.Dale.Sdk.Modbus.Core",
        "Vion.Dale.Sdk.Modbus.Tcp",
        "Vion.Dale.Sdk.Modbus.Rtu",
        "Vion.Dale.Sdk.Modbus.Rtu.TestKit",
        "Vion.Dale.Sdk.Modbus.Tcp.TestKit",
        "Vion.Dale.Sdk.MBus",
        "Vion.Dale.Sdk.MBus.TestKit",
        "Vion.Dale.Sdk.TestKit",
        "Vion.Dale.DevHost",
        "Vion.Dale.DevHost.Web",
        "Vion.Dale.DevHost.Xunit",
        "Vion.Dale.Plugin",
        "Vion.Dale.ProtoActor",
        "Vion.Dale.Cli"
    )

    Write-Host "`nClearing NuGet cache for version $version..." -ForegroundColor Yellow
    $globalPackagesDir = Join-Path $env:USERPROFILE ".nuget\packages"
    foreach ($packageId in $sdkPackageIds)
    {
        $cacheDir = Join-Path $globalPackagesDir "$( $packageId.ToLower() )\$version"
        if (Test-Path $cacheDir)
        {
            Remove-Item $cacheDir -Recurse -Force
            Write-Host "  [+] Cleared $packageId/$version" -ForegroundColor Green
        }
    }

    Write-Host "  Clearing HTTP cache..." -ForegroundColor Gray
    dotnet nuget locals http-cache --clear | Out-Null
    Write-Host "  [+] HTTP cache cleared" -ForegroundColor Green
}

# Validate version format — allow SemVer pre-release suffixes (e.g. 0.2.0-preview.1)
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')
{
    throw "Version must be SemVer (e.g. 0.2.0 or 0.2.0-preview.1), got: $Version"
}

Write-Host "Setting PackageReference versions to $Version" -ForegroundColor Cyan

Clear-NuGetPackageCache -version $Version

Write-Host "`nUpdating template project package references..." -ForegroundColor Yellow
foreach ($template in $templateProjects)
{
    if (Test-Path $template.Path)
    {
        Write-Host "Processing $( Split-Path $template.Path -Leaf )..." -ForegroundColor Gray
        foreach ($packageId in $template.PackageReferences)
        {
            [void](Update-PackageReference -projectPath $template.Path -packageId $packageId -version $Version)
        }
    }
    else
    {
        Write-Warning "Template project not found: $( $template.Path )"
    }
}

Write-Host "`nUpdating example project package references..." -ForegroundColor Yellow
foreach ($example in $exampleProjects)
{
    if (Test-Path $example.Path)
    {
        Write-Host "Processing $( Split-Path $example.Path -Leaf )..." -ForegroundColor Gray
        foreach ($packageId in $example.PackageReferences)
        {
            [void](Update-PackageReference -projectPath $example.Path -packageId $packageId -version $Version)
        }
    }
    else
    {
        Write-Warning "Example project not found: $( $example.Path )"
    }
}

Write-Host "`nUpdating library project package references (not their <Version>)..." -ForegroundColor Yellow
foreach ($library in $libraryProjects)
{
    if (Test-Path $library.Path)
    {
        Write-Host "Processing $( Split-Path $library.Path -Leaf )..." -ForegroundColor Gray
        foreach ($packageId in $library.PackageReferences)
        {
            [void](Update-PackageReference -projectPath $library.Path -packageId $packageId -version $Version)
        }
    }
    else
    {
        Write-Warning "Library project not found: $( $library.Path )"
    }
}

Write-Host "`nUpdating example main project versions..." -ForegroundColor Yellow
foreach ($projectPath in $exampleMainProjectsWithVersion)
{
    if (Test-Path $projectPath)
    {
        Set-ProjectVersion -projectPath $projectPath -version $Version
    }
    else
    {
        Write-Warning "Example main project not found: $projectPath"
    }
}

Write-Host "`nUpdating library main project versions..." -ForegroundColor Yellow
foreach ($projectPath in $libraryMainProjectsWithVersion)
{
    if (Test-Path $projectPath)
    {
        Set-ProjectVersion -projectPath $projectPath -version $Version
    }
    else
    {
        Write-Warning "Library main project not found: $projectPath"
    }
}

Write-Host "`n[+] Package references + example versions updated to $Version" -ForegroundColor Green
Write-Host "Commit + push. Examples/templates are in Vion.Dale.Sdk.sln and reference the SDK as packages, so a solution build needs $Version restorable from a configured feed." -ForegroundColor Gray
