using System;
using System.Collections.Generic;
using System.ComponentModel;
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

    [Theory]
    [InlineData(Platform.Windows, "notepad++.exe")]
    [InlineData(Platform.Linux, "gedit")]
    [InlineData(Platform.MacOs, "gedit")]
    public void UnconfiguredEditorUsesPlatformDefault(Platform platform, string executable)
    {
        _files.Setup(files => files.CheckIfExists("script.cmd")).Returns(true);

        CreateService(platform).OpenFiles(new[] { "script.cmd" });

        var launch = Assert.Single(_launches);
        Assert.Equal(executable, launch.FileName);
        Assert.False(launch.UseShellExecute);
        Assert.Equal(new[] { Path.GetFullPath("script.cmd") }, launch.ArgumentList.ToArray());
    }

    [Theory]
    [InlineData(Platform.Unknown)]
    public void UnconfiguredUnknownPlatformFailsInsteadOfOpeningAssociation(Platform platform)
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

    [Fact]
    public void MixedSelectionUsesCaseInsensitiveExtensionOverridesThenConfiguredDefault()
    {
        _repository.Setup(repository => repository.GetById("TextEditorSettings"))
            .Returns(new TextEditorSettings
            {
                Executable = "default-editor",
                ExtensionEditors = new() { [".txt"] = "text-editor", [".xml"] = "xml-editor" }
            });
        var paths = new[] { "a file.TXT", "other.XmL", "data.bin", "README" };
        foreach (var path in paths)
        {
            _files.Setup(files => files.CheckIfExists(path)).Returns(true);
        }

        CreateService(Platform.Linux).OpenFiles(paths);

        Assert.Equal(new[] { "text-editor", "xml-editor", "default-editor", "default-editor" },
            _launches.Select(info => info.FileName));
        Assert.Equal(paths.Select(Path.GetFullPath), _launches.Select(info => Assert.Single(info.ArgumentList)));
        Assert.All(_launches, info => Assert.False(info.UseShellExecute));
    }

    [Fact]
    public void ExtensionOverridesWorkWithoutDefaultAndOtherFilesUsePlatformEditor()
    {
        _repository.Setup(repository => repository.GetById("TextEditorSettings"))
            .Returns(new TextEditorSettings { ExtensionEditors = new() { [".txt"] = "custom-editor" } });
        _files.Setup(files => files.CheckIfExists(It.IsAny<string>())).Returns(true);

        CreateService(Platform.Linux).OpenFiles(new[] { "document.txt", "data.xml" });

        Assert.Equal(new[] { "custom-editor", "gedit" }, _launches.Select(info => info.FileName));
    }

    [Fact]
    public void LinuxTriesKateOnlyWhenGeditIsMissing()
    {
        _files.Setup(files => files.CheckIfExists("file.txt")).Returns(true);
        var attempts = new List<string>();
        var service = CreateService(Platform.Linux, info =>
        {
            attempts.Add(info.FileName);
            if (info.FileName == "gedit")
            {
                throw new Win32Exception(2);
            }
            _launches.Add(info);
        });

        service.OpenFiles(new[] { "file.txt" });

        Assert.Equal(new[] { "gedit", "kate" }, attempts);
        Assert.Equal("kate", Assert.Single(_launches).FileName);
    }

    [Fact]
    public void MissingDefaultsFailExplicitlyWithoutOpeningAssociation()
    {
        _files.Setup(files => files.CheckIfExists("file.txt")).Returns(true);
        var attempts = new List<ProcessStartInfo>();
        var service = CreateService(Platform.Linux, info =>
        {
            attempts.Add(info);
            throw new Win32Exception(2);
        });

        var exception = Assert.Throws<InvalidOperationException>(() => service.OpenFiles(new[] { "file.txt" }));

        Assert.Contains("Settings > Editor", exception.Message);
        Assert.IsType<Win32Exception>(exception.InnerException);
        Assert.Equal(new[] { "gedit", "kate" }, attempts.Select(info => info.FileName));
        Assert.All(attempts, info => Assert.False(info.UseShellExecute));
    }

    [Fact]
    public void DefaultEditorAccessDeniedDoesNotTryAnotherApplication()
    {
        _files.Setup(files => files.CheckIfExists("file.txt")).Returns(true);
        var expected = new Win32Exception(5);
        var attempts = 0;
        var service = CreateService(Platform.Linux, _ => { attempts++; throw expected; });

        var actual = Assert.Throws<Win32Exception>(() => service.OpenFiles(new[] { "file.txt" }));

        Assert.Same(expected, actual);
        Assert.Equal(1, attempts);
    }

    [Fact]
    public void MissingConfiguredExtensionEditorDoesNotFallBack()
    {
        _repository.Setup(repository => repository.GetById("TextEditorSettings"))
            .Returns(new TextEditorSettings
            {
                Executable = "default-editor",
                ExtensionEditors = new() { [".txt"] = "missing-editor" }
            });
        _files.Setup(files => files.CheckIfExists("file.TXT")).Returns(true);
        var expected = new Win32Exception(2);
        var attempts = new List<string>();
        var service = CreateService(Platform.Linux, info => { attempts.Add(info.FileName); throw expected; });

        Assert.Same(expected, Assert.Throws<Win32Exception>(() => service.OpenFiles(new[] { "file.TXT" })));
        Assert.Equal(new[] { "missing-editor" }, attempts);
    }

    [Fact]
    public void SavingSettingsNormalizesExtensionsAndChangingDefaultPreservesOverrides()
    {
        TextEditorSettings saved = null;
        _repository.Setup(repository => repository.GetById("TextEditorSettings")).Returns(() => saved);
        _repository.Setup(repository => repository.Upsert("TextEditorSettings", It.IsAny<TextEditorSettings>()))
            .Callback<string, TextEditorSettings>((_, settings) => saved = settings);
        var service = CreateService(Platform.Windows);

        service.SaveSettings(" default-editor ", new Dictionary<string, string>
        {
            [" TXT "] = " text-editor ", ["*.XmL"] = "xml-editor"
        });

        Assert.Equal("default-editor", service.GetExecutable());
        Assert.Equal("text-editor", service.GetExtensionEditors()[".txt"]);
        Assert.Equal("xml-editor", service.GetExtensionEditors()[".xml"]);
        Assert.Equal(2, service.GetExtensionEditors().Count);
        service.SetExecutable(string.Empty);
        Assert.Equal(string.Empty, service.GetExecutable());
        Assert.Equal("xml-editor", service.GetExtensionEditors()[".xml"]);
        service.SaveSettings("editor", new Dictionary<string, string>());
        Assert.Empty(service.GetExtensionEditors());
    }

    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("*.t?t")]
    [InlineData("txt;xml")]
    [InlineData("tar.gz")]
    public void InvalidExtensionsDoNotOverwriteSettings(string extension)
    {
        var service = CreateService(Platform.Windows);

        Assert.Throws<ArgumentException>(() => service.SaveSettings("editor",
            new Dictionary<string, string> { [extension] = "text-editor" }));

        _repository.Verify(repository => repository.Upsert(It.IsAny<string>(), It.IsAny<TextEditorSettings>()), Times.Never);
    }

    [Fact]
    public void DuplicateNormalizedExtensionsAndEmptyEditorsDoNotOverwriteSettings()
    {
        var service = CreateService(Platform.Windows);
        Assert.Throws<ArgumentException>(() => service.SaveSettings("editor",
            new Dictionary<string, string> { [".txt"] = "one", ["TXT"] = "two" }));
        Assert.Throws<ArgumentException>(() => service.SaveSettings("editor",
            new Dictionary<string, string> { [".txt"] = " " }));

        _repository.Verify(repository => repository.Upsert(It.IsAny<string>(), It.IsAny<TextEditorSettings>()), Times.Never);
    }

    [Fact]
    public void DesktopAssociationBypassesEditorSettingsAndIgnoresDirectories()
    {
        var paths = new[] { "a file & command.XML", "-option.txt" };
        foreach (var path in paths)
        {
            _files.Setup(files => files.CheckIfExists(path)).Returns(true);
        }

        CreateService(Platform.Windows).OpenAssociatedFiles(paths.Concat(new[] { "directory", "", null }));

        Assert.Equal(paths.Select(Path.GetFullPath), _launches.Select(info => info.FileName));
        Assert.All(_launches, info =>
        {
            Assert.True(info.UseShellExecute);
            Assert.Empty(info.ArgumentList);
            Assert.Empty(info.Arguments);
            Assert.Equal(Path.GetDirectoryName(info.FileName), info.WorkingDirectory);
        });
        _repository.Verify(repository => repository.GetById(It.IsAny<string>()), Times.Never);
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
