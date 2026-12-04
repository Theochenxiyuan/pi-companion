using System.Text;
using PiCompanion.Application.Files;
using PiCompanion.Core.Tests.Fixtures;

namespace PiCompanion.Core.Tests;

public sealed class WorkspaceGitBrowserTests(GitTestRepositoryFixture fixture)
    : IClassFixture<GitTestRepositoryFixture>
{
    [Fact]
    public void Read_ReportsTrackedAndUntrackedChangesWithLineStatistics()
    {
        var root = fixture.CreateWorkingCopy();
        try
        {
            File.WriteAllText(Path.Combine(root, "tracked.txt"), "before\nchanged\n", new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(root, "new.txt"), "first\nsecond\n", new UTF8Encoding(false));
            var browser = new WorkspaceGitBrowser();

            var snapshot = browser.Read(root);

            Assert.True(snapshot.IsRepository);
            Assert.Equal("main", snapshot.Branch);
            var tracked = Assert.Single(snapshot.Entries, entry => entry.RelativePath == "tracked.txt");
            Assert.Equal("Modified", tracked.Kind);
            Assert.True(tracked.IsUnstaged);
            Assert.Equal(1, tracked.AddedLines);
            Assert.Equal(0, tracked.DeletedLines);
            var untracked = Assert.Single(snapshot.Entries, entry => entry.RelativePath == "new.txt");
            Assert.True(untracked.IsUntracked);
            Assert.Equal(2, untracked.AddedLines);
        }
        finally
        {
            DeleteRepository(root);
        }
    }

    [Fact]
    public void ReadDiff_ReturnsTrackedAndUntrackedUnifiedDiffsAndRejectsTraversal()
    {
        var root = fixture.CreateWorkingCopy();
        try
        {
            File.WriteAllText(Path.Combine(root, "tracked.txt"), "after\n", new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(root, "new.txt"), "new\n", new UTF8Encoding(false));
            var browser = new WorkspaceGitBrowser();

            var tracked = browser.ReadDiff(root, "tracked.txt");
            var untracked = browser.ReadDiff(root, "new.txt");

            Assert.Contains("-before", tracked.DiffText);
            Assert.Contains("+after", tracked.DiffText);
            Assert.Contains("+++ b/new.txt", untracked.DiffText);
            Assert.Contains("+new", untracked.DiffText);
            Assert.Throws<InvalidOperationException>(() => browser.ReadDiff(root, "../outside.txt"));
        }
        finally
        {
            DeleteRepository(root);
        }
    }

    [Fact]
    public void StageUnstageCommitAndHistory_CompleteTheLocalCommitFlow()
    {
        var root = fixture.CreateWorkingCopy();
        try
        {
            var browser = new WorkspaceGitBrowser();
            File.WriteAllText(Path.Combine(root, "tracked.txt"), "after\n", new UTF8Encoding(false));

            browser.Stage(root, ["tracked.txt"]);
            var staged = Assert.Single(browser.Read(root).Entries);
            Assert.True(staged.IsStaged);
            Assert.False(staged.IsUnstaged);

            browser.Unstage(root, ["tracked.txt"]);
            var unstaged = Assert.Single(browser.Read(root).Entries);
            Assert.False(unstaged.IsStaged);
            Assert.True(unstaged.IsUnstaged);

            browser.Stage(root, ["tracked.txt"]);
            var commitHash = browser.Commit(root, "update tracked file");
            var history = browser.ReadHistory(root);
            var commit = Assert.Single(history.Entries, entry => entry.Hash == commitHash);
            Assert.Equal("update tracked file", commit.Subject);
            Assert.Empty(browser.Read(root).Entries);

            var diff = browser.ReadCommitDiff(root, commitHash);
            Assert.Equal("update tracked file", diff.Subject);
            var file = Assert.Single(diff.Files);
            Assert.Equal("tracked.txt", file.RelativePath);
            Assert.Equal("Modified", file.Status);
            Assert.Equal(1, file.AddedLines);
            Assert.Equal(1, file.DeletedLines);
            Assert.Contains("-before", file.DiffText);
            Assert.Contains("+after", file.DiffText);
        }
        finally
        {
            DeleteRepository(root);
        }
    }

    [Fact]
    public void ReadCommitMessageContext_UsesOnlyStagedChangesAndTracksIndexFingerprint()
    {
        var root = fixture.CreateWorkingCopy();
        try
        {
            var browser = new WorkspaceGitBrowser();
            File.WriteAllText(Path.Combine(root, "tracked.txt"), "staged\n", new UTF8Encoding(false));
            browser.Stage(root, ["tracked.txt"]);
            File.WriteAllText(Path.Combine(root, "tracked.txt"), "unstaged after staging\n", new UTF8Encoding(false));

            var before = browser.Read(root);
            var context = browser.ReadCommitMessageContext(root);

            Assert.Equal(before.StagedFingerprint, context.StagedFingerprint);
            Assert.Equal("main", context.Branch);
            Assert.Contains("tracked.txt", context.RelativePaths);
            Assert.Contains("+staged", context.DiffText);
            Assert.DoesNotContain("unstaged after staging", context.DiffText);
            Assert.Contains("initial", context.RecentSubjects);

            File.WriteAllText(Path.Combine(root, "tracked.txt"), "second staged state\n", new UTF8Encoding(false));
            browser.Stage(root, ["tracked.txt"]);
            Assert.NotEqual(context.StagedFingerprint, browser.Read(root).StagedFingerprint);
        }
        finally
        {
            DeleteRepository(root);
        }
    }

    [Fact]
    public void Commit_RejectsStagedChangesOutsideTheSelectedWorkspace()
    {
        var root = fixture.CreateWorkingCopy();
        try
        {
            var workspace = Path.Combine(root, "src");
            Directory.CreateDirectory(workspace);
            File.WriteAllText(Path.Combine(workspace, "inside.txt"), "inside\n", new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(root, "outside.txt"), "outside\n", new UTF8Encoding(false));
            GitTestRepositoryFixture.RunGit(root, "add", "outside.txt");

            var browser = new WorkspaceGitBrowser();
            browser.Stage(workspace, ["inside.txt"]);

            var exception = Assert.Throws<InvalidOperationException>(() =>
                browser.Commit(workspace, "scoped commit"));
            Assert.Contains("工作目录外", exception.Message);
            Assert.False(browser.Read(workspace).CanManageBranches);
        }
        finally
        {
            DeleteRepository(root);
        }
    }

    internal static void DeleteRepository(string path)
    {
        var testRoot = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "PiCompanionGitBrowserTests"));
        var target = Path.GetFullPath(path);
        var relative = Path.GetRelativePath(testRoot, target);
        if (Path.IsPathFullyQualified(relative) || relative == ".." ||
            relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Refusing to clean a directory outside the Git browser test root: {target}");
        }

        GitTestRepositoryFixture.DeleteDirectory(target);
    }
}
