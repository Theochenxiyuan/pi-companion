using PiCompanion.Application.Files;
using PiCompanion.Core.Tests.Fixtures;

namespace PiCompanion.Core.Tests;

public sealed class WorkspaceGitBrowserReadOnlyTests(GitTestRepositoryFixture fixture)
    : IClassFixture<GitTestRepositoryFixture>
{
    [Fact]
    public void ReadHistory_LoadsCommitPagesWithoutOverlap()
    {
        var root = fixture.MultiCommitRepositoryPath;
        var browser = new WorkspaceGitBrowser();

        var first = browser.ReadHistory(root, offset: 0, limit: 2);
        var second = browser.ReadHistory(root, offset: 2, limit: 2);
        var final = browser.ReadHistory(root, offset: 4, limit: 2);

        Assert.Equal(2, first.Entries.Count);
        Assert.True(first.HasMore);
        Assert.Equal(2, second.Entries.Count);
        Assert.True(second.HasMore);
        Assert.Single(final.Entries);
        Assert.False(final.HasMore);
        Assert.Empty(first.Entries.Select(commit => commit.Hash).Intersect(
            second.Entries.Select(commit => commit.Hash)));
        Assert.Empty(second.Entries.Select(commit => commit.Hash).Intersect(
            final.Entries.Select(commit => commit.Hash)));
    }

    [Fact]
    public void ReadCommitDiff_GroupsTextRenameAndBinaryChangesByFile()
    {
        var root = fixture.MultiCommitRepositoryPath;
        var browser = new WorkspaceGitBrowser();
        var commit = Assert.Single(
            browser.ReadHistory(root, offset: 0, limit: 10).Entries,
            entry => entry.Subject == "mixed changes");

        var diff = browser.ReadCommitDiff(root, commit.Hash);

        Assert.Equal(3, diff.Files.Count);
        var modified = Assert.Single(diff.Files, file => file.RelativePath == "tracked.txt");
        Assert.Equal("Modified", modified.Status);
        Assert.Equal(1, modified.AddedLines);
        Assert.Equal(1, modified.DeletedLines);
        Assert.False(modified.IsBinary);
        Assert.Contains("+after", modified.DiffText);

        var renamed = Assert.Single(diff.Files, file => file.RelativePath == "renamed file.txt");
        Assert.Equal("rename-source.txt", renamed.OriginalRelativePath);
        Assert.Equal("Renamed", renamed.Status);
        Assert.Equal(0, renamed.AddedLines);
        Assert.Equal(0, renamed.DeletedLines);

        var binary = Assert.Single(diff.Files, file => file.RelativePath == "asset.bin");
        Assert.Equal("Added", binary.Status);
        Assert.True(binary.IsBinary);
        Assert.Null(binary.AddedLines);
        Assert.Null(binary.DeletedLines);
        Assert.Null(binary.DiffText);
        Assert.False(diff.Truncated);
    }

    [Fact]
    public void ReadCommitDiff_TruncatesEachFileWithoutHidingLaterFiles()
    {
        var root = fixture.MultiCommitRepositoryPath;
        var browser = new WorkspaceGitBrowser();
        var commit = Assert.Single(
            browser.ReadHistory(root, offset: 0, limit: 10).Entries,
            entry => entry.Subject == "large and small files");

        var diff = browser.ReadCommitDiff(root, commit.Hash);

        var large = Assert.Single(diff.Files, file => file.RelativePath == "a-large.txt");
        Assert.True(large.Truncated);
        Assert.Equal(256 * 1024, large.DiffText?.Length);
        var small = Assert.Single(diff.Files, file => file.RelativePath == "z-small.txt");
        Assert.False(small.Truncated);
        Assert.Contains("+small", small.DiffText);
        Assert.True(diff.Truncated);
    }

    [Fact]
    public void ReadCommitDiff_IncludesFilesFromTheRootCommit()
    {
        var root = fixture.BaseRepositoryPath;
        var browser = new WorkspaceGitBrowser();
        var commit = Assert.Single(browser.ReadHistory(root).Entries);

        var diff = browser.ReadCommitDiff(root, commit.Hash);

        var file = Assert.Single(diff.Files);
        Assert.Equal("tracked.txt", file.RelativePath);
        Assert.Equal("Added", file.Status);
        Assert.Contains("+before", file.DiffText);
    }
}
