using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Moq;
using RikerCommander.DataAccess.Models;
using RikerCommander.DataAccess.Repositories;
using RikerCommander.DataAccess.UnitOfWork;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Environment.Enums;
using RikerCommander.Services.Environment.Interfaces;
using Xunit;

namespace RikerCommander.Services.Tests;

public class TextEditorServiceTests
{
    private readonly Mock<IRepository<TextEditorSettings>> _repository = new();
    private readonly Mock<IFileService> _files = new();
    private readonly List<ProcessStartInfo> _launches = new();

    [Theory]
    [InlineData(Platform.Windows)]
    [InlineData(Platform.Linux)]
    [InlineData(Platform.MacOs)]
    public void ConfiguredEditorReceivesEachFileAsOneAbsoluteArgumentWithoutShell(Platform platform)
    {
        var executable = Path.Combine("editor folder", "editor.exe");
        _repository.Setup(repository => repository.GetById("TextEditorSettings"))
            .Returns(new TextEditorSettings { Executable = executable });
        var paths = new[] { "a file & command.txt", "-option.txt", "unicode-é.txt" };
        foreach (var path in paths)
        {
            _files.Setup(files => files.CheckIfExists(path)).Returns(true);
        }

        CreateService(platform).OpenFiles(paths.Concat(new[] { "directory" }));

        Assert.Equal(paths.Length, _launches.Count);
        for (var index = 0; index < paths.Length; index++)
        {
            var launch = _launches[index];
            Assert.Equal(executable, launch.FileName);
            Assert.False(launch.UseShellExecute);
            Assert.Empty(launch.Arguments);
            Assert.Equal(new[] { Path.GetFullPath(paths[index]) }, launch.ArgumentList.ToArray());
            Assert.Equal(Path.GetDirectoryName(Path.GetFullPath(paths[index])), launch.WorkingDirectory);
        }
    }

    [Fact]
    public void WindowsUsesNotepadOnlyWhenUnconfigured()
    {
        _files.Setup(files => files.CheckIfExists("script.cmd")).Returns(true);

        CreateService(Platform.Windows).OpenFiles(new[] { "script.cmd" });

        var launch = Assert.Single(_launches);
        Assert.Equal("notepad.exe", launch.FileName);
        Assert.False(launch.UseShellExecute);
        Assert.Equal(new[] { Path.GetFullPath("script.cmd") }, launch.ArgumentList.ToArray());
    }

    [Theory]
    [InlineData(Platform.Linux)]
    [InlineData(Platform.MacOs)]
    [InlineData(Platform.Unknown)]
    public void UnconfiguredNonWindowsEditorFailsInsteadOfOpeningAssociation(Platform platform)
    {
        _files.Setup(files => files.CheckIfExists("file.txt")).Returns(true);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            CreateService(platform).OpenFiles(new[] { "file.txt" }));

        Assert.Contains("Settings > Editor", exception.Message);
        Assert.Empty(_launches);
    }

    [Fact]
    public void EmptySelectionAndDirectoriesDoNotLaunchOrRequireEditor()
    {
        var service = CreateService(Platform.Linux);

        service.OpenFiles(Array.Empty<string>());
        service.OpenFiles(new[] { "directory", "missing-file", "", null });

        Assert.Empty(_launches);
        _repository.Verify(repository => repository.GetById(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void EditorSettingPersistsAndCanBeCleared()
    {
        TextEditorSettings saved = null;
        _repository.Setup(repository => repository.GetById("TextEditorSettings"))
            .Returns(() => saved);
        _repository.Setup(repository => repository.Upsert("TextEditorSettings", It.IsAny<TextEditorSettings>()))
            .Callback<string, TextEditorSettings>((_, settings) => saved = settings);
        var service = CreateService(Platform.Windows);

        Assert.Equal(string.Empty, service.GetExecutable());
        service.SetExecutable("  custom editor.exe  ");
        Assert.Equal("custom editor.exe", service.GetExecutable());
        service.SetExecutable(null);
        Assert.Equal(string.Empty, service.GetExecutable());
        _repository.Verify(repository => repository.Upsert("TextEditorSettings", It.IsAny<TextEditorSettings>()), Times.Exactly(2));
    }

    [Fact]
    public void ConfiguredEditorFailureNeverFallsBackToAssociationOrNotepad()
    {
        _repository.Setup(repository => repository.GetById("TextEditorSettings"))
            .Returns(new TextEditorSettings { Executable = "missing-editor" });
        _files.Setup(files => files.CheckIfExists("file.txt")).Returns(true);
        var expected = new InvalidOperationException("Editor unavailable");
        var attempts = 0;
        var service = CreateService(Platform.Windows, _ => { attempts++; throw expected; });

        var actual = Assert.Throws<InvalidOperationException>(() => service.OpenFiles(new[] { "file.txt" }));

        Assert.Same(expected, actual);
        Assert.Equal(1, attempts);
    }

    private TextEditorService CreateService(Platform platform, Action<ProcessStartInfo> startProcess = null)
    {
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(work => work.GetRepository<TextEditorSettings>()).Returns(_repository.Object);
        var factory = new Mock<IUnitOfWorkFactory>();
        factory.Setup(value => value.Create()).Returns(uow.Object);
        var platforms = new Mock<IPlatformService>();
        platforms.Setup(value => value.GetPlatform()).Returns(platform);
        return new TextEditorService(factory.Object, platforms.Object, _files.Object, startProcess ?? _launches.Add);
    }
}
