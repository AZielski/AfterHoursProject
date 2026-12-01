# SonarQube analysis with code coverage.
#
# Usage (from the repository root, with Docker running for the database tests):
#   $env:SONAR_TOKEN = "<token from SonarQube: My Account -> Security>"
#   ./sonar.ps1
#
# The scanner must wrap the build AND the tests: begin -> build -> test (coverage) -> end.
# Coverage is read from the coverlet OpenCover reports in TestResults/.

param(
    [string]$ProjectKey = "zaliczenie",
    [string]$HostUrl = "http://localhost:9000",
    [string]$Token = $env:SONAR_TOKEN
)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($Token)) {
    throw "Set the SONAR_TOKEN environment variable or pass -Token."
}

# Old reports would be picked up by the wildcard and skew the result.
Remove-Item -Recurse -Force TestResults -ErrorAction SilentlyContinue

dotnet sonarscanner begin `
    /k:"$ProjectKey" `
    /d:sonar.host.url="$HostUrl" `
    /d:sonar.token="$Token" `
    /d:sonar.cs.opencover.reportsPaths="TestResults/**/coverage.opencover.xml" `
    /d:sonar.exclusions="**/Migrations/**" `
    /d:sonar.coverage.exclusions="**/*.Tests/**,**/Zaliczenie.Tests.Python/**,**/Program.cs"
if ($LASTEXITCODE -ne 0) { throw "sonarscanner begin failed" }

try {
    dotnet build Zaliczenie.slnx --no-incremental
    if ($LASTEXITCODE -ne 0) { throw "build failed" }

    dotnet test Zaliczenie.ApiService.Tests/Zaliczenie.ApiService.Tests.csproj `
        --no-build `
        --settings coverage.runsettings `
        --collect "XPlat Code Coverage" `
        --results-directory TestResults
    # Failing tests should not stop the coverage upload; Sonar still shows what ran.
    if ($LASTEXITCODE -ne 0) { Write-Warning "Some tests failed (exit code $LASTEXITCODE)." }
}
finally {
    dotnet sonarscanner end /d:sonar.token="$Token"
}
