#if NET8_0_OR_GREATER // The target does not depend on the framework of the specs, so running it once is enough
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CliWrap;
using CliWrap.Buffered;
using Pathy;
using Xunit;

namespace FluentAssertions.Specs;

/// <summary>
/// Runs the MSBuild target that ships in the NuGet package against a project in a temporary directory.
/// </summary>
public sealed class SkillInstallationSpecs : IDisposable
{
    private const string InstalledSkill = ".agents/skills/fluentassertions/SKILL.md";

    private readonly ChainablePath root = ChainablePath.Temp / $"FluentAssertionsSkill-{Guid.NewGuid():N}";

    [Fact]
    public async Task Importing_the_target_without_a_direct_package_reference_does_not_install_the_skill()
    {
        // Arrange
        ChainablePath project = CreateProject("solution/project", gitRoots: [], directReference: false);

        // Act
        string output = await InstallSkill(project, solutionDirectory: $"{root / "solution"}/");

        // Assert
        output.Should().Contain("Build succeeded");
        (root / "solution" / InstalledSkill).FileExists.Should().BeFalse();
    }

    [Fact]
    public async Task Without_a_git_root_the_skill_is_installed_in_the_solution_directory()
    {
        // Arrange
        ChainablePath project = CreateProject("solution/project", gitRoots: []);

        // Act
        string output = await InstallSkill(project, solutionDirectory: $"{root / "solution"}/");

        // Assert
        output.Should().Contain("Build succeeded");
        (root / "solution" / InstalledSkill).FileExists.Should().BeTrue();
    }

    [Fact]
    public async Task Without_a_git_root_and_a_solution_the_skill_is_installed_next_to_the_nearest_agents_file()
    {
        // Arrange
        ChainablePath project = CreateProject("workspace/project", gitRoots: []);
        (root / "workspace" / "AGENTS.md").TouchFile();

        // Act
        string output = await InstallSkill(project);

        // Assert
        output.Should().Contain("Build succeeded");
        (root / "workspace" / InstalledSkill).FileExists.Should().BeTrue();
    }

    [Fact]
    public async Task Without_any_known_base_directory_the_skill_is_not_installed()
    {
        // Arrange
        ChainablePath project = CreateProject("project", gitRoots: []);

        // Act
        string output = await InstallSkill(project);

        // Assert
        output.Should().Contain("Build succeeded");
        root.ToDirectoryInfo().GetDirectories(".agents", SearchOption.AllDirectories).Should().BeEmpty();
    }

    [Theory]
    [InlineData("repository", "repository/nested")]
    [InlineData("repository/nested", "repository")]
    public async Task In_a_nested_repository_the_skill_is_installed_in_the_innermost_git_root(string firstRoot, string secondRoot)
    {
        // Arrange
        ChainablePath project = CreateProject("repository/nested/project", gitRoots: [firstRoot, secondRoot]);

        // Act
        string output = await InstallSkill(project, solutionDirectory: $"{root / "repository"}/");

        // Assert
        output.Should().Contain("Build succeeded");
        (root / "repository/nested" / InstalledSkill).FileExists.Should().BeTrue();
        (root / "repository" / InstalledSkill).FileExists.Should().BeFalse();
    }

    public void Dispose() => root.DeleteFileOrDirectory();

    /// <summary>
    /// Creates a project that imports the target from a folder with the layout of the NuGet package. The Git roots that
    /// SourceLink normally finds are passed in, so the result does not depend on where the temporary directory is.
    /// </summary>
    private ChainablePath CreateProject(string directory, string[] gitRoots, bool directReference = true)
    {
        ChainablePath repository = AppContext.BaseDirectory.ToPath().FindParentWithFileMatching("*.slnx");
        ChainablePath package = root / "package" / "1.0.0";
        ChainablePath targets = (package / "build").EnsureDirectoryExists() / "FluentAssertions.Skills.targets";
        ChainablePath skill = (package / "skills" / "fluentassertions").EnsureDirectoryExists();

        File.Copy(repository / "Src" / "FluentAssertions.Skills" / "FluentAssertions.Skills.targets", targets);
        File.Copy(repository / "Src" / "FluentAssertions.Skills" / "skill.gitignore", skill / ".gitignore");
        File.Copy(repository / "SKILL.md", skill / "SKILL.md");

        var sourceRoots = gitRoots.Select(gitRoot =>
            $"""<SourceRoot Include="{root / gitRoot}{Path.DirectorySeparatorChar}" SourceControl="git" />""");

        ChainablePath project = (root / directory).EnsureDirectoryExists() / "Project.proj";

        project.WriteAllText(
            $"""
            <Project>
              <ItemGroup>
                <PackageReference Include="FluentAssertions.Skills" Condition="'{directReference}' == 'True'" />
                {string.Concat(sourceRoots)}
              </ItemGroup>
              <Target Name="InitializeSourceControlInformation" />
              <Import Project="{targets}" />
            </Project>
            """);

        return project;
    }

    private static async Task<string> InstallSkill(ChainablePath project, string solutionDirectory = "")
    {
        BufferedCommandResult result = await Cli.Wrap(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
            .WithWorkingDirectory(project.Directory)
            .WithEnvironmentVariables(variables => variables.Set("DOTNET_CLI_UI_LANGUAGE", "en-US"))
            .WithArguments(
            [
                "msbuild", project, "-nologo", "-nodeReuse:false", "-verbosity:normal", "-target:CopyFluentAssertionsSkill",
                $"-property:SolutionDir={solutionDirectory}",

                // The skill is not installed on a build server by default
                "-property:FluentAssertionsSkill=true"
            ])

            // The specs assert on the output, which explains why a build failed
            .WithValidation(CommandResultValidation.None)
            .ExecuteBufferedAsync();

        return result.StandardOutput;
    }
}
#endif
