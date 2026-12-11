using System.Diagnostics;

namespace Esox.SharpAndRusty.Analyzers.Tests;

public class AnalyzerIntegrationTests
{
    [Fact]
    public async Task AnalyzerDemoProject_IsWiredForAnalyzerIntegration()
    {
        var solutionRoot = GetSolutionRoot();
        var demoProjectPath = Path.Combine(solutionRoot, "AnalyzerDemo", "AnalyzerDemo.csproj");
        var warningDemoPath = Path.Combine(solutionRoot, "AnalyzerDemo", "AnalyzerWarningsDemo.cs");

        Assert.True(File.Exists(demoProjectPath), $"Expected AnalyzerDemo project at '{demoProjectPath}'.");
        Assert.True(File.Exists(warningDemoPath), $"Expected warning demo file at '{warningDemoPath}'.");

        var csprojText = File.ReadAllText(demoProjectPath);
        Assert.Contains("Esox.SharpAndRusty.Analyzers\\Esox.SharpAndRusty.Analyzers.csproj", csprojText);
        Assert.Contains("OutputItemType=\"Analyzer\"", csprojText);
        Assert.Contains("ReferenceOutputAssembly=\"false\"", csprojText);

        var demoSource = File.ReadAllText(warningDemoPath);
        Assert.Contains("GetValue();", demoSource);
        Assert.Contains("GetName();", demoSource);

        var output = await RunDotnetBuild(demoProjectPath);
        Assert.Contains("Build succeeded", output);
        Assert.Contains("ESOX1001", output);
        Assert.Contains("ESOX1002", output);
    }

    [Fact]
    public async Task AnalyzerPackage_ReportsDiagnosticsInConsumer()
    {
        var root = Path.Combine(Path.GetTempPath(), "EsoxAnalyzerPackageTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var packageDirectory = Path.Combine(root, "packages");
            var packageCache = Path.Combine(root, "cache");
            var consumerDirectory = Path.Combine(root, "consumer");
            Directory.CreateDirectory(packageDirectory);
            Directory.CreateDirectory(consumerDirectory);

            var analyzerProject = Path.Combine(GetSolutionRoot(), "Esox.SharpAndRusty.Analyzers", "Esox.SharpAndRusty.Analyzers.csproj");
            var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
            const string version = "2.0.0-package-test";
            await RunDotnet($"pack \"{analyzerProject}\" --configuration {configuration} --no-build --no-restore -p:PackageVersion={version} --output \"{packageDirectory}\"");

            var configPath = Path.Combine(root, "NuGet.Config");
            File.WriteAllText(configPath, $"<configuration><packageSources><clear /><add key=\"local\" value=\"{System.Security.SecurityElement.Escape(packageDirectory)}\" /></packageSources></configuration>");
            var coreAssembly = typeof(Esox.SharpAndRusty.Types.Result<,>).Assembly.Location;
            var consumerProject = Path.Combine(consumerDirectory, "Consumer.csproj");
            File.WriteAllText(consumerProject, $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net8.0</TargetFramework>
                    <RestoreConfigFile>{System.Security.SecurityElement.Escape(configPath)}</RestoreConfigFile>
                    <RestorePackagesPath>{System.Security.SecurityElement.Escape(packageCache)}</RestorePackagesPath>
                  </PropertyGroup>
                  <ItemGroup>
                    <PackageReference Include="Esox.SharpAndRusty.Analyzers" Version="{version}" />
                    <Reference Include="Esox.SharpAndRusty"><HintPath>{System.Security.SecurityElement.Escape(coreAssembly)}</HintPath></Reference>
                  </ItemGroup>
                </Project>
                """);
            File.WriteAllText(Path.Combine(consumerDirectory, "Consumer.cs"), """
                using Esox.SharpAndRusty.Types;
                class Consumer
                {
                    static Result<int, string> GetValue() => Result<int, string>.Ok(1);
                    static Option<string> GetName() => new Option<string>.Some("name");
                    static void Run() { GetValue(); GetName(); }
                }
                """);

            var output = await RunDotnet($"build \"{consumerProject}\" -nologo -maxcpucount:1 -nodeReuse:false");
            Assert.Contains("ESOX1001", output);
            Assert.Contains("ESOX1002", output);
            Assert.DoesNotContain("AD0001", output);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string GetSolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);

        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Esox.SharpAndRusty.slnx"))) return dir.FullName;

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate solution root containing Esox.SharpAndRusty.slnx.");
    }

    private static Task<string> RunDotnetBuild(string projectPath) =>
        RunDotnet($"build \"{projectPath}\" -t:Rebuild -nologo -maxcpucount:1 -nodeReuse:false");

    private static async Task<string> RunDotnet(string arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.Environment["MSBUILDDISABLENODEREUSE"] = "1";

        using var process =
            Process.Start(psi) ?? throw new InvalidOperationException("Failed to start dotnet process.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var standardOutput = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var standardError = process.StandardError.ReadToEndAsync(timeout.Token);

        try
        {
            await Task.WhenAll(process.WaitForExitAsync(timeout.Token), standardOutput, standardError);
        }
        catch (OperationCanceledException ex) when (timeout.IsCancellationRequested)
        {
            if (!process.HasExited)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException) when (process.HasExited)
                {
                }
            }

            throw new TimeoutException($"dotnet {arguments} did not finish and close its output streams within 3 minutes.", ex);
        }

        var combinedOutput = await standardOutput + Environment.NewLine + await standardError;
        Assert.True(process.ExitCode == 0,
            $"dotnet {arguments} failed with exit code {process.ExitCode}.{Environment.NewLine}{combinedOutput}");

        return combinedOutput;
    }
}