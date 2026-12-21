using System;
using System.IO;
using RikerCommander.ViewModels.Implementations.Dialogs;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public class LocalSharesDialogViewModelTests
{
    [Fact]
    public void ParseSharesReadsShareNamesPathsAndComments()
    {
        const string output = @"
Share name   Resource                        Remark
-------------------------------------------------------------------------------
ADMIN$       C:\Windows                       Remote Admin
Public       C:\Users\Public
Team         D:\Shared Files                  Team files
The command completed successfully.";

        var shares = LocalSharesDialogViewModel.ParseShares(output);

        Assert.Collection(shares,
            share =>
            {
                Assert.Equal("ADMIN$", share.Name);
                Assert.Equal("C:\\Windows", share.Path);
                Assert.Equal("Remote Admin", share.Comment);
                Assert.False(share.CanRemove);
            },
            share =>
            {
                Assert.Equal("Public", share.Name);
                Assert.Equal("C:\\Users\\Public", share.Path);
                Assert.True(share.CanRemove);
            },
            share =>
            {
                Assert.Equal("Team", share.Name);
                Assert.Equal("D:\\Shared Files", share.Path);
                Assert.Equal("Team files", share.Comment);
            });
    }

    [Fact]
    public void CreateShareArgumentsPassPathAndGrantAsIsolatedArguments()
    {
        var directory = Directory.CreateTempSubdirectory("riker share ");
        try
        {
            var arguments = LocalSharesDialogViewModel.CreateShareArguments(
                "Team Files", directory.FullName, "CONTOSO\\file team", "change");

            Assert.Equal(new[]
            {
                "share",
                $"Team Files={directory.FullName}",
                "/grant:CONTOSO\\file team,CHANGE"
            }, arguments);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void CreateShareArgumentsPassesMultiplePrincipalsAsSeparateGrants()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var arguments = LocalSharesDialogViewModel.CreateShareArguments(
                "Team", directory.FullName, "Everyone; CONTOSO\\File Team", "read");

            Assert.Equal(new[]
            {
                "share",
                $"Team={directory.FullName}",
                "/grant:Everyone,READ",
                "/grant:CONTOSO\\File Team,READ"
            }, arguments);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void UpdateSharePermissionArgumentsPassesMultiplePrincipalsAsSeparateGrants()
    {
        var arguments = LocalSharesDialogViewModel.UpdateSharePermissionArguments(
            new LocalShareInfo("Team Files", @"C:\\Shared", string.Empty),
            "CONTOSO\\file team;Everyone", "change");

        Assert.Equal(new[]
        {
            "share", "Team Files", "/grant:CONTOSO\\file team,CHANGE", "/grant:Everyone,CHANGE"
        }, arguments);
    }

    [Fact]
    public void UpdateSharePermissionArgumentsPassesValidatedGrantAsIsolatedArguments()
    {
        var arguments = LocalSharesDialogViewModel.UpdateSharePermissionArguments(
            new LocalShareInfo("Team Files", @"C:\\Shared", string.Empty), "CONTOSO\\file team", "change");

        Assert.Equal(new[] { "share", "Team Files", "/grant:CONTOSO\\file team,CHANGE" }, arguments);
    }

    [Fact]
    public void UpdateSharePermissionArgumentsProtectsAdministrativeShares()
    {
        Assert.Throws<InvalidOperationException>(() =>
            LocalSharesDialogViewModel.UpdateSharePermissionArguments(
                new LocalShareInfo("ADMIN$", @"C:\\Windows", string.Empty), "Everyone", "READ"));
    }

    [Theory]
    [InlineData("bad/name", "Everyone", "READ")]
    [InlineData("hidden$", "Everyone", "READ")]
    [InlineData("Team", "Everyone,Administrators", "READ")]
    [InlineData("Team", "Everyone;", "READ")]
    [InlineData("Team", "Everyone", "EXECUTE")]
    public void CreateShareArgumentsRejectInvalidNamesPrincipalsAndPermissions(
        string name, string principal, string permission)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            Assert.Throws<InvalidDataException>(() =>
                LocalSharesDialogViewModel.CreateShareArguments(name, directory.FullName, principal, permission));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("ADMIN$")]
    [InlineData("C$")]
    [InlineData("IPC$")]
    public void RemoveShareArgumentsProtectAdministrativeShares(string name)
    {
        var share = new LocalShareInfo(name, string.Empty, string.Empty);

        Assert.Throws<InvalidOperationException>(() => LocalSharesDialogViewModel.RemoveShareArguments(share));
    }

    [Fact]
    public void RemoveShareArgumentsCreatesIsolatedDeleteArguments()
    {
        var arguments = LocalSharesDialogViewModel.RemoveShareArguments(
            new LocalShareInfo("Team Files", @"C:\Shared", string.Empty));

        Assert.Equal(new[] { "share", "Team Files", "/delete", "/y" }, arguments);
    }
}
