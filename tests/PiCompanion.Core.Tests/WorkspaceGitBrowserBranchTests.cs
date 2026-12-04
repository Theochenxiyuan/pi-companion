using System.Text;
using PiCompanion.Application.Files;
using PiCompanion.Core.Tests.Fixtures;

namespace PiCompanion.Core.Tests;

public sealed class WorkspaceGitBrowserBranchTests(GitTestRepositoryFixture fixture)
    : IClassFixture<GitTestRepositoryFixture>
{
    [Fact]
    public void LocalBranchOperations_CreateSwitchAndMergeWithoutRemoteAccess()
    {
        var root = fixture.CreateWorkingCopy();
        try
        {
            var browser = new WorkspaceGitBrowser();
            browser.CreateBranch(root, "feature/local-git");
            File.WriteAllText(Path.Combine(root, "feature.txt"), "feature\n", new UTF8Encoding(false));
            browser.Stage(root, ["feature.txt"]);
            browser.Commit(root, "add local feature");

            browser.SwitchBranch(root, "main");
            Assert.Equal("main", browser.Read(root).Branch);
            browser.UpdateBranch(root, "merge", "feature/local-git");

            Assert.True(File.Exists(Path.Combine(root, "feature.txt")));
            Assert.Contains(
                browser.ReadHistory(root).Entries,
                commit => commit.Subject == "add local feature");
        }
        finally
        {
            WorkspaceGitBrowserTests.DeleteRepository(root);
        }
    }

    [Fact]
    public void ConflictingMerge_ExposesAndAbortsTheNativeGitOperation()
    {
        var root = fixture.CreateWorkingCopy();
        try
        {
            var browser = new WorkspaceGitBrowser();
            browser.CreateBranch(root, "feature/conflict");
            File.WriteAllText(Path.Combine(root, "tracked.txt"), "feature\n", new UTF8Encoding(false));
            browser.Stage(root, ["tracked.txt"]);
            browser.Commit(root, "feature change");

            browser.SwitchBranch(root, "main");
            File.WriteAllText(Path.Combine(root, "tracked.txt"), "main\n", new UTF8Encoding(false));
            browser.Stage(root, ["tracked.txt"]);
            browser.Commit(root, "main change");

            Assert.Throws<InvalidOperationException>(() =>
                browser.UpdateBranch(root, "merge", "feature/conflict"));
            var conflicted = browser.Read(root);
            Assert.Equal("Merge", conflicted.OperationState);
            Assert.Contains(conflicted.Entries, entry => entry.Kind == "Unmerged");

            browser.AbortOperation(root);
            var restored = browser.Read(root);
            Assert.Equal("None", restored.OperationState);
            Assert.Empty(restored.Entries);
            Assert.Equal(
                "main\n",
                File.ReadAllText(Path.Combine(root, "tracked.txt")).Replace("\r\n", "\n", StringComparison.Ordinal));
        }
        finally
        {
            WorkspaceGitBrowserTests.DeleteRepository(root);
        }
    }
}
