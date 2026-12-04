using System.Diagnostics;
using System.Text;

namespace PiCompanion.Core.Tests.Fixtures;

public sealed class GitTestRepositoryFixture : IDisposable
{
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private readonly string _fixtureRoot;
    private readonly Lazy<string> _baseRepositoryPath;
    private readonly Lazy<string> _multiCommitRepositoryPath;

    public GitTestRepositoryFixture()
    {
        _fixtureRoot = Path.Combine(
            Path.GetTempPath(),
            "PiCompanionGitFixtures",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_fixtureRoot);

        _baseRepositoryPath = new Lazy<string>(CreateBaseRepository, LazyThreadSafetyMode.ExecutionAndPublication);
        _multiCommitRepositoryPath = new Lazy<string>(CreateMultiCommitRepository, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public string BaseRepositoryPath => _baseRepositoryPath.Value;

    public string MultiCommitRepositoryPath => _multiCommitRepositoryPath.Value;

    public string CreateWorkingCopy(string? destinationPath = null)
    {
        var target = destinationPath ?? Path.Combine(
            Path.GetTempPath(),
            "PiCompanionGitBrowserTests",
            Guid.NewGuid().ToString("N"));
        CopyDirectory(BaseRepositoryPath, target);
        return target;
    }

    public static void RunGit(string workingDirectory, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);
        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start git.");
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"git {string.Join(' ', arguments)} failed: {stdout}{stderr}");
    }

    public static void DeleteDirectory(string path)
    {
        if (!Directory.Exists(path)) return;
        foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }
        foreach (var directory in Directory.EnumerateDirectories(path, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(directory, File.GetAttributes(directory) & ~FileAttributes.ReadOnly);
        }
        Directory.Delete(path, recursive: true);
    }

    public void Dispose()
    {
        var fixtureRootFull = Path.GetFullPath(_fixtureRoot);
        if (Directory.Exists(fixtureRootFull))
        {
            DeleteDirectory(fixtureRootFull);
        }
    }

    private string CreateBaseRepository()
    {
        var root = Path.Combine(_fixtureRoot, "base");
        Directory.CreateDirectory(root);
        RunGit(root, "init", "--initial-branch=main");
        RunGit(root, "config", "user.name", "Pi Companion Tests");
        RunGit(root, "config", "user.email", "tests@pi-companion.local");
        File.WriteAllText(Path.Combine(root, "tracked.txt"), "before\n", Utf8NoBom);
        RunGit(root, "add", "tracked.txt");
        RunGit(root, "commit", "-m", "initial");
        return root;
    }

    private string CreateMultiCommitRepository()
    {
        var root = Path.Combine(_fixtureRoot, "multi");
        CopyDirectory(BaseRepositoryPath, root);

        File.WriteAllText(Path.Combine(root, "rename-source.txt"), "move me\n", Utf8NoBom);
        RunGit(root, "add", "rename-source.txt");
        RunGit(root, "commit", "-m", "add rename source");

        File.WriteAllText(Path.Combine(root, "tracked.txt"), "after\n", Utf8NoBom);
        File.Move(
            Path.Combine(root, "rename-source.txt"),
            Path.Combine(root, "renamed file.txt"));
        File.WriteAllBytes(Path.Combine(root, "asset.bin"), [0, 1, 2, 3, 0, 255]);
        RunGit(root, "add", "-A");
        RunGit(root, "commit", "-m", "mixed changes");

        File.WriteAllText(
            Path.Combine(root, "a-large.txt"),
            new string('x', 300 * 1024),
            Utf8NoBom);
        File.WriteAllText(Path.Combine(root, "z-small.txt"), "small\n", Utf8NoBom);
        RunGit(root, "add", "a-large.txt", "z-small.txt");
        RunGit(root, "commit", "-m", "large and small files");

        File.WriteAllText(Path.Combine(root, "tracked.txt"), "latest\n", Utf8NoBom);
        RunGit(root, "add", "tracked.txt");
        RunGit(root, "commit", "-m", "latest change");

        return root;
    }

    private static void CopyDirectory(string sourceDirectory, string destinationDirectory)
    {
        Directory.CreateDirectory(destinationDirectory);
        foreach (var directory in Directory.EnumerateDirectories(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sourceDirectory, directory);
            Directory.CreateDirectory(Path.Combine(destinationDirectory, relative));
        }
        foreach (var file in Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sourceDirectory, file);
            var target = Path.Combine(destinationDirectory, relative);
            File.Copy(file, target, overwrite: true);
        }
    }
}
