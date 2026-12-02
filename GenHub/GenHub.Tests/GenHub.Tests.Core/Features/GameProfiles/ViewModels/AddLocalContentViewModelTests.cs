using GenHub.Core.Constants;
using GenHub.Core.Interfaces.Common;
using GenHub.Core.Interfaces.Content;
using GenHub.Core.Models.Content;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.Manifest;
using GenHub.Core.Models.Results;
using GenHub.Features.GameProfiles.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using ContentType = GenHub.Core.Models.Enums.ContentType;

namespace GenHub.Tests.Core.Features.GameProfiles.ViewModels;

/// <summary>
/// Contains tests for <see cref="AddLocalContentViewModel"/>.
/// </summary>
public class AddLocalContentViewModelTests : IDisposable
{
    private readonly Mock<ILocalContentService> _localContentServiceMock;
    private readonly Mock<IContentStorageService> _contentStorageServiceMock;
    private readonly Mock<IGenLauncherNormalizationService> _normalizationServiceMock;
    private readonly Mock<IDialogService> _dialogServiceMock;
    private readonly List<string> _tempDirectories = [];
    private readonly List<AddLocalContentViewModel> _viewModels = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="AddLocalContentViewModelTests"/> class.
    /// </summary>
    public AddLocalContentViewModelTests()
    {
        _localContentServiceMock = new Mock<ILocalContentService>();
        _contentStorageServiceMock = new Mock<IContentStorageService>();
        _normalizationServiceMock = new Mock<IGenLauncherNormalizationService>();
        _dialogServiceMock = new Mock<IDialogService>();

        _localContentServiceMock
            .Setup(x => x.AllowedContentTypes)
            .Returns(AddLocalContentViewModel.AllowedContentTypes);

        _normalizationServiceMock
            .Setup(x => x.DetectGenLauncherFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GenLauncherDetectionResult());
    }

    /// <summary>
    /// Cleans up temporary test directories and viewmodels.
    /// </summary>
    public void Dispose()
    {
        foreach (var vm in _viewModels)
        {
            vm.Dispose();
        }

        foreach (var dir in _tempDirectories)
        {
            try
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, recursive: true);
                }
            }
            catch
            {
                // Ignore cleanup errors
            }
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Verifies that the ViewModel initializes with proper defaults.
    /// </summary>
    [Fact]
    public void Constructor_InitializesWithDefaultValues()
    {
        var vm = CreateViewModel();

        Assert.NotNull(vm);
        Assert.Equal(ContentType.Mod, vm.SelectedContentType);
        Assert.Equal(GameType.ZeroHour, vm.SelectedGameType);
        Assert.Empty(vm.ContentName);
        Assert.Empty(vm.SourcePath);
        Assert.Empty(vm.FileTree);
        Assert.False(vm.IsEditing);
        Assert.False(vm.CanAdd);
        Assert.False(vm.ShowExecutableSelection);
        Assert.Null(vm.SelectedExecutableItem);
        Assert.Equal(0, vm.ExecutableCount);
        Assert.Equal("Add Local Content", vm.DialogTitle);
        Assert.Equal("Add to Library", vm.ActionButtonText);
        Assert.Contains(ContentType.GameClient, AddLocalContentViewModel.AllowedContentTypes);
        Assert.Contains(ContentType.ModdingTool, AddLocalContentViewModel.AllowedContentTypes);
        Assert.Contains(ContentType.Executable, AddLocalContentViewModel.AllowedContentTypes);
    }

    /// <summary>
    /// Verifies that PreviewIdleText changes based on SelectedContentType.
    /// </summary>
    /// <param name="type">The content type under test.</param>
    /// <param name="expectedText">The expected idle description text.</param>
    [Theory]
    [InlineData(ContentType.Mod, "Import mod content (e.g. .big, .zip)")]
    [InlineData(ContentType.GameClient, "Import GameClient")]
    [InlineData(ContentType.Executable, "Import executable")]
    [InlineData(ContentType.ModdingTool, "Import tool executable")]
    [InlineData(ContentType.Patch, "Import patch")]
    [InlineData(ContentType.Addon, "Import addon content")]
    [InlineData(ContentType.Map, "Import map files")]
    [InlineData(ContentType.MapPack, "Import map pack files")]
    [InlineData(ContentType.Mission, "Import mission content")]
    public void PreviewIdleText_ReturnsExpectedDescriptions(ContentType type, string expectedText)
    {
        var vm = CreateViewModel();
        vm.SelectedContentType = type;

        Assert.Equal(expectedText, vm.PreviewIdleText);
    }

    /// <summary>
    /// Verifies that ShowExecutableSelection is true when ExecutableCount > 0 for GameClient, ModdingTool, and Executable.
    /// </summary>
    /// <param name="contentType">The content type under test.</param>
    /// <param name="executableCount">The number of detected executables.</param>
    /// <param name="expectedShow">The expected boolean indicating whether executable selection is shown.</param>
    [Theory]
    [InlineData(ContentType.GameClient, 1, true)]
    [InlineData(ContentType.GameClient, 2, true)]
    [InlineData(ContentType.ModdingTool, 1, true)]
    [InlineData(ContentType.ModdingTool, 2, true)]
    [InlineData(ContentType.Executable, 1, true)]
    [InlineData(ContentType.Executable, 2, true)]
    [InlineData(ContentType.GameClient, 0, false)]
    [InlineData(ContentType.ModdingTool, 0, false)]
    [InlineData(ContentType.Executable, 0, false)]
    [InlineData(ContentType.Mod, 1, false)]
    [InlineData(ContentType.Mod, 2, false)]
    [InlineData(ContentType.Patch, 1, false)]
    [InlineData(ContentType.Map, 1, false)]
    public void ShowExecutableSelection_EvaluatesCorrectly_BasedOnContentTypeAndExecutableCount(
        ContentType contentType,
        int executableCount,
        bool expectedShow)
    {
        var vm = CreateViewModel();
        vm.SelectedContentType = contentType;
        vm.ExecutableCount = executableCount;

        Assert.Equal(expectedShow, vm.ShowExecutableSelection);
    }

    /// <summary>
    /// Verifies that importing a directory with an executable auto-selects the executable for GameClient.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportContentAsync_WithSingleExecutable_ForGameClient_AutoSelectsExecutable()
    {
        var tempDir = CreateTempDirectory();
        var exePath = Path.Combine(tempDir, "generals.exe");
        var dataPath = Path.Combine(tempDir, "data.ini");
        File.WriteAllText(exePath, "fake-exe-content");
        File.WriteAllText(dataPath, "fake-data");

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.GameClient;

        await vm.ImportContentAsync(tempDir);

        Assert.Equal(1, vm.ExecutableCount);
        Assert.True(vm.ShowExecutableSelection);
        Assert.NotNull(vm.SelectedExecutableItem);
        Assert.Equal("generals.exe", vm.SelectedExecutableItem!.Name);
        Assert.True(vm.SelectedExecutableItem.IsSelectedExecutable);
    }

    /// <summary>
    /// Verifies that importing a directory with an executable auto-selects the executable for ModdingTool.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportContentAsync_WithSingleExecutable_ForModdingTool_AutoSelectsExecutable()
    {
        var tempDir = CreateTempDirectory();
        var exePath = Path.Combine(tempDir, "FinalBIG.exe");
        var dataPath = Path.Combine(tempDir, "readme.txt");
        File.WriteAllText(exePath, "fake-exe-content");
        File.WriteAllText(dataPath, "read me");

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.ModdingTool;

        await vm.ImportContentAsync(tempDir);

        Assert.Equal(1, vm.ExecutableCount);
        Assert.True(vm.ShowExecutableSelection);
        Assert.NotNull(vm.SelectedExecutableItem);
        Assert.Equal("FinalBIG.exe", vm.SelectedExecutableItem!.Name);
        Assert.True(vm.SelectedExecutableItem.IsSelectedExecutable);
    }

    /// <summary>
    /// Verifies that importing a directory with an executable auto-selects the executable for Executable.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportContentAsync_WithSingleExecutable_ForExecutable_AutoSelectsExecutable()
    {
        var tempDir = CreateTempDirectory();
        var exePath = Path.Combine(tempDir, "WorldBuilder.exe");
        File.WriteAllText(exePath, "fake-exe-content");

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.Executable;

        await vm.ImportContentAsync(tempDir);

        Assert.Equal(1, vm.ExecutableCount);
        Assert.True(vm.ShowExecutableSelection);
        Assert.NotNull(vm.SelectedExecutableItem);
        Assert.Equal("WorldBuilder.exe", vm.SelectedExecutableItem!.Name);
        Assert.True(vm.SelectedExecutableItem.IsSelectedExecutable);
    }

    /// <summary>
    /// Verifies that switching to an executable content type triggers auto-selection if an executable is in the tree.
    /// </summary>
    /// <param name="newType">The executable content type to switch to.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData(ContentType.GameClient)]
    [InlineData(ContentType.ModdingTool)]
    [InlineData(ContentType.Executable)]
    public async Task SelectedContentTypeChanged_ToExecutableType_AutoSelectsFirstExecutable(ContentType newType)
    {
        var tempDir = CreateTempDirectory();
        var exePath = Path.Combine(tempDir, "Launcher.exe");
        File.WriteAllText(exePath, "fake-exe-content");

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.Mod;

        await vm.ImportContentAsync(tempDir);

        // When imported as Mod, no auto-selection happened
        Assert.Null(vm.SelectedExecutableItem);
        Assert.False(vm.ShowExecutableSelection);

        // Switch to executable type
        vm.SelectedContentType = newType;

        Assert.NotNull(vm.SelectedExecutableItem);
        Assert.Equal("Launcher.exe", vm.SelectedExecutableItem!.Name);
        Assert.True(vm.SelectedExecutableItem.IsSelectedExecutable);
        Assert.True(vm.ShowExecutableSelection);
    }

    /// <summary>
    /// Verifies manual selection of an executable via SelectExecutableCommand.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task SelectExecutableCommand_SwitchesSelectedExecutable()
    {
        var tempDir = CreateTempDirectory();
        var exe1Path = Path.Combine(tempDir, "Primary.exe");
        var exe2Path = Path.Combine(tempDir, "Secondary.exe");
        File.WriteAllText(exe1Path, "fake-exe-1");
        File.WriteAllText(exe2Path, "fake-exe-2");

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.ModdingTool;

        await vm.ImportContentAsync(tempDir);

        Assert.Equal(2, vm.ExecutableCount);
        Assert.NotNull(vm.SelectedExecutableItem);

        var initialSelected = vm.SelectedExecutableItem!;
        var otherItem = FindInTree(vm.FileTree, f => f != initialSelected && f.IsExecutable);
        Assert.NotNull(otherItem);
        Assert.False(otherItem!.IsSelectedExecutable);

        // Select the other executable
        vm.SelectExecutableCommand.Execute(otherItem);

        Assert.Equal(otherItem.Name, vm.SelectedExecutableItem.Name);
        Assert.True(otherItem.IsSelectedExecutable);
        Assert.False(initialSelected.IsSelectedExecutable);
    }

    /// <summary>
    /// Verifies that SelectExecutableCommand ignores non-executable files.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task SelectExecutableCommand_IgnoresNonExecutableItem()
    {
        var tempDir = CreateTempDirectory();
        var exePath = Path.Combine(tempDir, "Tool.exe");
        var txtPath = Path.Combine(tempDir, "Doc.txt");
        File.WriteAllText(exePath, "fake-exe");
        File.WriteAllText(txtPath, "text");

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.Executable;

        await vm.ImportContentAsync(tempDir);

        Assert.Equal("Tool.exe", vm.SelectedExecutableItem?.Name);

        var txtItem = FindInTree(vm.FileTree, f => f.Name == "Doc.txt");
        Assert.NotNull(txtItem);
        Assert.False(txtItem!.IsExecutable);

        vm.SelectExecutableCommand.Execute(txtItem);

        // Should still be Tool.exe
        Assert.Equal("Tool.exe", vm.SelectedExecutableItem?.Name);
        Assert.False(txtItem.IsSelectedExecutable);
    }

    /// <summary>
    /// Verifies that CanAdd validation requires an executable for GameClient, ModdingTool, and Executable.
    /// </summary>
    /// <param name="type">The executable content type under test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData(ContentType.GameClient)]
    [InlineData(ContentType.ModdingTool)]
    [InlineData(ContentType.Executable)]
    public async Task Validation_CanAdd_RequiresExecutable_ForExecutableTypes(ContentType type)
    {
        var tempDir = CreateTempDirectory();
        var txtPath = Path.Combine(tempDir, "config.ini");
        File.WriteAllText(txtPath, "config");

        var vm = CreateViewModel();
        vm.SelectedContentType = type;
        vm.ContentName = "Test Tool";

        await vm.ImportContentAsync(tempDir);

        // No executable found, so CanAdd should be false
        Assert.Null(vm.SelectedExecutableItem);
        Assert.False(vm.CanAdd);
    }

    /// <summary>
    /// Verifies that CanAdd is true for non-executable types without an executable.
    /// </summary>
    /// <param name="type">The non-executable content type under test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData(ContentType.Mod)]
    [InlineData(ContentType.Patch)]
    [InlineData(ContentType.Addon)]
    [InlineData(ContentType.Map)]
    [InlineData(ContentType.MapPack)]
    [InlineData(ContentType.Mission)]
    public async Task Validation_CanAdd_DoesNotRequireExecutable_ForNonExecutableTypes(ContentType type)
    {
        var tempDir = CreateTempDirectory();
        var txtPath = Path.Combine(tempDir, "mod_data.big");
        File.WriteAllText(txtPath, "big archive data");

        var vm = CreateViewModel();
        vm.SelectedContentType = type;
        vm.ContentName = "Test Mod";

        await vm.ImportContentAsync(tempDir);

        Assert.True(vm.CanAdd);
    }

    /// <summary>
    /// Verifies that CanAdd is true when an executable is present for GameClient, ModdingTool, and Executable.
    /// </summary>
    /// <param name="type">The executable content type under test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData(ContentType.GameClient)]
    [InlineData(ContentType.ModdingTool)]
    [InlineData(ContentType.Executable)]
    public async Task Validation_CanAdd_IsTrue_WhenExecutableIsPresent(ContentType type)
    {
        var tempDir = CreateTempDirectory();
        var exePath = Path.Combine(tempDir, "Main.exe");
        File.WriteAllText(exePath, "exe content");

        var vm = CreateViewModel();
        vm.SelectedContentType = type;
        vm.ContentName = "Test Item";

        await vm.ImportContentAsync(tempDir);

        Assert.NotNull(vm.SelectedExecutableItem);
        Assert.True(vm.CanAdd);
    }

    /// <summary>
    /// Verifies that AddContentCommand forwards the relative entry point to ILocalContentService.CreateLocalContentManifestAsync.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task AddContentCommand_PassesEntryPoint_ToCreateLocalContentManifestAsync()
    {
        var tempDir = CreateTempDirectory();
        var exePath = Path.Combine(tempDir, "Game.exe");
        File.WriteAllText(exePath, "exe");

        string? capturedEntryPoint = null;
        _localContentServiceMock
            .Setup(x => x.CreateLocalContentManifestAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<ContentType>(),
                It.IsAny<GameType>(),
                It.IsAny<LocalContentOptions?>()))
            .Callback<string, string, ContentType, GameType, LocalContentOptions?>(
                (_, _, _, _, options) => capturedEntryPoint = options?.EntryPoint)
            .ReturnsAsync(OperationResult<ContentManifest>.CreateSuccess(new ContentManifest
            {
                Id = ManifestId.Create("1.0.local.gameclient.test"),
                Name = "Test Game Client",
                ContentType = ContentType.GameClient,
                TargetGame = GameType.ZeroHour,
                EntryPoint = "Game.exe",
            }));

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.GameClient;
        vm.ContentName = "Test Game Client";

        // Import individual file so it lands at the root of staging
        await vm.ImportContentAsync(exePath);

        Assert.True(vm.CanAdd);

        await vm.AddContentCommand.ExecuteAsync(null);

        Assert.Equal("Game.exe", capturedEntryPoint);
        Assert.NotNull(vm.CreatedContentItem);
    }

    /// <summary>
    /// Verifies that AddContentCommand with nested executable passes correct relative path as entryPoint.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task AddContentCommand_WithNestedExecutable_PassesRelativePathEntryPoint()
    {
        var tempDir = CreateTempDirectory();
        var subDir = Path.Combine(tempDir, "bin");
        Directory.CreateDirectory(subDir);
        var exePath = Path.Combine(subDir, "tool.exe");
        File.WriteAllText(exePath, "tool exe");

        string? capturedEntryPoint = null;
        _localContentServiceMock
            .Setup(x => x.CreateLocalContentManifestAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<ContentType>(),
                It.IsAny<GameType>(),
                It.IsAny<LocalContentOptions?>()))
            .Callback<string, string, ContentType, GameType, LocalContentOptions?>(
                (_, _, _, _, options) => capturedEntryPoint = options?.EntryPoint)
            .ReturnsAsync(OperationResult<ContentManifest>.CreateSuccess(new ContentManifest
            {
                Id = ManifestId.Create("1.0.local.moddingtool.tool"),
                Name = "My Tool",
                ContentType = ContentType.ModdingTool,
                TargetGame = GameType.ZeroHour,
            }));

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.ModdingTool;
        vm.ContentName = "My Tool";

        await vm.ImportContentAsync(tempDir);

        Assert.NotNull(vm.SelectedExecutableItem);

        await vm.AddContentCommand.ExecuteAsync(null);

        Assert.Equal("bin/tool.exe", capturedEntryPoint);
    }

    /// <summary>
    /// Verifies that LoadFromManifestAsync preserves the manifest EntryPoint when reloading for edit.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task LoadFromManifestAsync_PreservesManifestEntryPoint()
    {
        var manifestId = ManifestId.Create("1.0.local.gameclient.zh");

        var manifest = new ContentManifest
        {
            Id = manifestId,
            Name = "ZH Client",
            ContentType = ContentType.GameClient,
            TargetGame = GameType.ZeroHour,
            EntryPoint = "special.exe",
            Files =
            [
                new ManifestFile { RelativePath = "special.exe", IsExecutable = true },
                new ManifestFile { RelativePath = "bin/decoy.exe", IsExecutable = true },
            ],
        };

        _contentStorageServiceMock
            .Setup(x => x.RetrieveContentAsync(
                It.IsAny<ManifestId>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Callback<ManifestId, string, CancellationToken>((_, targetPath, _) =>
            {
                Directory.CreateDirectory(targetPath);
                File.WriteAllText(Path.Combine(targetPath, "special.exe"), "exe");
                var targetSub = Path.Combine(targetPath, "bin");
                Directory.CreateDirectory(targetSub);
                File.WriteAllText(Path.Combine(targetSub, "decoy.exe"), "decoy");
            })
            .ReturnsAsync((ManifestId _, string targetPath, CancellationToken _) => OperationResult<string>.CreateSuccess(targetPath));

        string? capturedEntryPoint = null;
        _localContentServiceMock
            .Setup(x => x.UpdateLocalContentManifestAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<ContentType>(),
                It.IsAny<GameType>(),
                It.IsAny<LocalContentOptions?>()))
            .Callback<string, string, string, ContentType, GameType, LocalContentOptions?>(
                (_, _, _, _, _, options) => capturedEntryPoint = options?.EntryPoint)
            .ReturnsAsync(OperationResult<ContentManifest>.CreateSuccess(manifest));

        var item = new GenHub.Features.GameProfiles.ViewModels.ContentDisplayItem
        {
            Id = manifestId.Value,
            ManifestId = manifestId,
            DisplayName = "ZH Client",
            ContentType = ContentType.GameClient,
            GameType = GameType.ZeroHour,
            InstallationType = GameInstallationType.Unknown,
            Manifest = manifest,
        };

        var vm = CreateViewModel();
        await vm.LoadFromManifestAsync(item);

        Assert.NotNull(vm.SelectedExecutableItem);
        Assert.Equal("special.exe", vm.SelectedExecutableItem.Name);

        await vm.AddContentCommand.ExecuteAsync(null);
        Assert.Equal("special.exe", capturedEntryPoint);
    }

    /// <summary>
    /// Verifies that deleting an unrelated item preserves the previously selected executable.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task DeleteItemAsync_PreservesSelectedExecutable()
    {
        var tempDir = CreateTempDirectory();
        File.WriteAllText(Path.Combine(tempDir, "first.exe"), "first");
        File.WriteAllText(Path.Combine(tempDir, "second.exe"), "second");
        File.WriteAllText(Path.Combine(tempDir, "readme.txt"), "readme");

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.GameClient;
        vm.ContentName = "Test Client";
        await vm.ImportContentAsync(tempDir);

        var secondExe = FindInTree(vm.FileTree, f => f.Name == "second.exe");
        Assert.NotNull(secondExe);
        vm.SelectExecutableCommand.Execute(secondExe);
        Assert.Equal("second.exe", vm.SelectedExecutableItem?.Name);

        var readme = FindInTree(vm.FileTree, f => f.Name == "readme.txt");
        Assert.NotNull(readme);
        await vm.DeleteItemCommand.ExecuteAsync(readme);

        Assert.NotNull(vm.SelectedExecutableItem);
        Assert.Equal("second.exe", vm.SelectedExecutableItem.Name);
    }

    /// <summary>
    /// Verifies that deleting the currently selected executable falls back to auto-selecting the remaining executable.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task DeleteItemAsync_WhenSelectedExecutableDeleted_FallsBackToRemainingExecutable()
    {
        var tempDir = CreateTempDirectory();
        File.WriteAllText(Path.Combine(tempDir, "first.exe"), "first");
        File.WriteAllText(Path.Combine(tempDir, "second.exe"), "second");
        File.WriteAllText(Path.Combine(tempDir, "readme.txt"), "readme");

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.GameClient;
        vm.ContentName = "Test Client";
        await vm.ImportContentAsync(tempDir);

        var secondExe = FindInTree(vm.FileTree, f => f.Name == "second.exe");
        Assert.NotNull(secondExe);
        vm.SelectExecutableCommand.Execute(secondExe);
        Assert.Equal("second.exe", vm.SelectedExecutableItem?.Name);

        await vm.DeleteItemCommand.ExecuteAsync(secondExe);

        Assert.NotNull(vm.SelectedExecutableItem);
        Assert.Equal("first.exe", vm.SelectedExecutableItem.Name);
    }

    /// <summary>
    /// Verifies that switching content type away from executable and back preserves the selected entry point.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ContentTypeChanged_SwitchAwayAndBack_PreservesSelectedExecutable()
    {
        var tempDir = CreateTempDirectory();
        File.WriteAllText(Path.Combine(tempDir, "first.exe"), "first");
        File.WriteAllText(Path.Combine(tempDir, "second.exe"), "second");

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.GameClient;
        vm.ContentName = "Test Client";
        await vm.ImportContentAsync(tempDir);

        var secondExe = FindInTree(vm.FileTree, f => f.Name == "second.exe");
        Assert.NotNull(secondExe);
        vm.SelectExecutableCommand.Execute(secondExe);
        Assert.Equal("second.exe", vm.SelectedExecutableItem?.Name);

        // Switch to Mod (non-executable type)
        vm.SelectedContentType = ContentType.Mod;
        Assert.Null(vm.SelectedExecutableItem);

        // Switch back to GameClient (executable type)
        vm.SelectedContentType = ContentType.GameClient;
        Assert.NotNull(vm.SelectedExecutableItem);
        Assert.Equal("second.exe", vm.SelectedExecutableItem.Name);
    }

    /// <summary>
    /// Verifies that BuildDirectoryTree prioritizes directories containing executables over non-executable directories.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task BuildDirectoryTree_PrioritizesDirectoriesWithExecutables()
    {
        var tempDir = CreateTempDirectory();

        // Create 25 directories named folder01 to folder25
        for (var i = 1; i <= 25; i++)
        {
            var folder = Path.Combine(tempDir, $"folder{i:D2}");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "data.txt"), "content");
        }

        // Put an executable only in the 25th folder
        var targetFolder = Path.Combine(tempDir, "folder25");
        File.WriteAllText(Path.Combine(targetFolder, "game.exe"), "executable");

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.GameClient;
        vm.ContentName = "Test Client";
        await vm.ImportContentAsync(tempDir);

        var folder25 = FindInTree(vm.FileTree, f => f.Name == "folder25");
        Assert.NotNull(folder25);

        var exe = FindInTree(folder25.Children, f => f.Name == "game.exe");
        Assert.NotNull(exe);
        Assert.True(exe.IsExecutable);
    }

    /// <summary>
    /// Verifies that switching from an executable type to a non-executable type clears the selected executable.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ContentTypeChanged_FromExecutableToNonExecutable_ClearsSelectedExecutable()
    {
        var tempDir = CreateTempDirectory();
        File.WriteAllText(Path.Combine(tempDir, "game.exe"), "game");

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.GameClient;
        vm.ContentName = "Test Client";
        await vm.ImportContentAsync(tempDir);

        Assert.NotNull(vm.SelectedExecutableItem);

        vm.SelectedContentType = ContentType.Mod;

        Assert.Null(vm.SelectedExecutableItem);
    }

    /// <summary>
    /// Verifies that AddContentCommand with non-executable content type passes null as entryPoint.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task AddContentCommand_WhenNonExecutableType_PassesNullEntryPoint()
    {
        var tempDir = CreateTempDirectory();
        File.WriteAllText(Path.Combine(tempDir, "somefile.txt"), "text");

        string? capturedEntryPoint = "INITIAL";
        _localContentServiceMock
            .Setup(x => x.CreateLocalContentManifestAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<ContentType>(),
                It.IsAny<GameType>(),
                It.IsAny<LocalContentOptions?>()))
            .Callback<string, string, ContentType, GameType, LocalContentOptions?>(
                (_, _, _, _, options) => capturedEntryPoint = options?.EntryPoint)
            .ReturnsAsync(OperationResult<ContentManifest>.CreateSuccess(new ContentManifest
            {
                Id = ManifestId.Create("1.0.local.mod.test"),
                Name = "My Mod",
                ContentType = ContentType.Mod,
                TargetGame = GameType.ZeroHour,
            }));

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.Mod;
        vm.ContentName = "My Mod";
        await vm.ImportContentAsync(tempDir);

        await vm.AddContentCommand.ExecuteAsync(null);

        Assert.Null(capturedEntryPoint);
    }

    /// <summary>
    /// Verifies that importing a directory places its files directly at the root of the staging file tree rather than nested in a subfolder.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportContentAsync_WithDirectory_CopiesFilesDirectlyToRoot()
    {
        var tempDir = CreateTempDirectory();
        File.WriteAllText(Path.Combine(tempDir, "INIZH.big"), "big content");
        File.WriteAllText(Path.Combine(tempDir, "generals.exe"), "exe content");
        var subDir = Path.Combine(tempDir, "Data");
        Directory.CreateDirectory(subDir);
        File.WriteAllText(Path.Combine(subDir, "gamedata.ini"), "ini content");

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.Mod;
        vm.ContentName = "Direct Root Mod";

        await vm.ImportContentAsync(tempDir);

        Assert.NotEmpty(vm.FileTree);
        var iniBig = FindInTree(vm.FileTree, f => f.Name == "INIZH.big");
        Assert.NotNull(iniBig);
        Assert.True(iniBig.IsFile);

        var dataFolder = FindInTree(vm.FileTree, f => f.Name == "Data");
        Assert.NotNull(dataFolder);
        Assert.False(dataFolder.IsFile);

        var dirName = Path.GetFileName(tempDir);
        var nestedWrapper = FindInTree(vm.FileTree, f => f.Name == dirName);
        Assert.Null(nestedWrapper);
    }

    /// <summary>
    /// Verifies that ImportContentAsync extracts and normalizes through IArchivePayloadProcessor when provided.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportContentAsync_WithArchivePayloadProcessor_InvokesProcessor()
    {
        var tempDir = CreateTempDirectory();
        File.WriteAllText(Path.Combine(tempDir, "mod.big"), "mod content");

        var archiveProcessorMock = new Mock<IArchivePayloadProcessor>();

        var vm = new AddLocalContentViewModel(
            _localContentServiceMock.Object,
            _contentStorageServiceMock.Object,
            _normalizationServiceMock.Object,
            _dialogServiceMock.Object,
            archiveProcessorMock.Object,
            NullLogger<AddLocalContentViewModel>.Instance);
        _viewModels.Add(vm);

        vm.SelectedContentType = ContentType.Mod;
        vm.ContentName = "Processor Test";

        await vm.ImportContentAsync(tempDir);

        archiveProcessorMock.Verify(
            x => x.ExtractArchivesSafelyAsync(
                It.IsAny<string>(),
                ContentType.Mod,
                null,
                It.IsAny<CancellationToken>()),
            Times.Once);
        archiveProcessorMock.Verify(
            x => x.NormalizeDirectoryStructureAsync(
                It.IsAny<string>(),
                ContentType.Mod,
                GameType.ZeroHour,
                false,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>
    /// Verifies that importing content with .ctr files detects inactive archives, and executing NormalizeArchivesCommand converts them to .big.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Fact]
    public async Task NormalizeArchivesCommand_WithCtrFiles_ConvertsToBigAndUpdatesStateAsync()
    {
        var tempDir = CreateTempDirectory();
        var bigHeader = new byte[] { (byte)'B', (byte)'I', (byte)'G', (byte)'F', 0x00, 0x10, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x20, 0x00, 0x00, 0x00 };
        var mzHeader = new byte[] { (byte)'M', (byte)'Z', 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0xFF, 0xFF, 0x00, 0x00 };
        await File.WriteAllBytesAsync(Path.Combine(tempDir, "!Contra_INI.ctr"), bigHeader);
        await File.WriteAllBytesAsync(Path.Combine(tempDir, "generals.ctr"), mzHeader);
        await File.WriteAllTextAsync(Path.Combine(tempDir, "Contra_Launcher.exe"), "Launcher binary");

        var vm = CreateViewModel();
        vm.SelectedContentType = ContentType.Mod;

        await vm.ImportContentAsync(tempDir);

        Assert.True(vm.HasInactiveArchives);

        await vm.NormalizeArchivesCommand.ExecuteAsync(null);

        Assert.False(vm.HasInactiveArchives);
        Assert.Contains(vm.FileTree, item => item.Name.Equals("!Contra_INI.big", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(vm.FileTree, item => item.Name.Equals("generals.exe", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(vm.FileTree, item => item.Name.Equals("generals.big", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Verifies that when GenLauncher files including .ctr files are detected, the confirmation prompt includes .ctr conversion details, and confirming invokes normalization.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportContentAsync_WhenCtrFilesDetected_PromptsWithCtrDetails_AndNormalizesOnConfirmationAsync()
    {
        var tempDir = CreateTempDirectory();
        var ctrFile = Path.Combine(tempDir, "!Contra009.ctr");
        File.WriteAllText(ctrFile, "dummy");

        var detectionResult = new GenLauncherDetectionResult
        {
            HasGenLauncherFiles = true,
            CtrFiles = [ctrFile],
        };

        _normalizationServiceMock
            .Setup(x => x.DetectGenLauncherFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(detectionResult);

        string? capturedPrompt = null;
        _dialogServiceMock
            .Setup(x => x.ShowConfirmationAsync(
                "GenLauncher Files Detected",
                It.IsAny<string>(),
                "Normalize",
                "Skip",
                GenLauncherConstants.NormalizationDialogSessionKey))
            .Callback<string, string, string, string, string?>((_, prompt, _, _, _) => capturedPrompt = prompt)
            .ReturnsAsync(true);

        _normalizationServiceMock
            .Setup(x => x.NormalizeFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<GenLauncherNormalizationResult>.CreateSuccess(new GenLauncherNormalizationResult
            {
                NormalizedCount = 1,
            }));

        var vm = CreateViewModel();
        await vm.ImportContentAsync(tempDir);

        _dialogServiceMock.Verify(
            x => x.ShowConfirmationAsync(
                "GenLauncher Files Detected",
                It.IsAny<string>(),
                "Normalize",
                "Skip",
                GenLauncherConstants.NormalizationDialogSessionKey),
            Times.Once);

        Assert.NotNull(capturedPrompt);
        Assert.Contains(GenLauncherConstants.CtrExtension, capturedPrompt);
        Assert.Contains(GenLauncherConstants.BigExtension, capturedPrompt);
        Assert.Contains(GenLauncherConstants.ExeExtension, capturedPrompt);

        _normalizationServiceMock.Verify(x => x.NormalizeFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("Normalized 1 file(s)", vm.StatusMessage);
    }

    /// <summary>
    /// Verifies that when the user skips GenLauncher normalization, NormalizeFilesAsync is not called.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportContentAsync_WhenNormalizationSkipped_DoesNotCallNormalizeFilesAsync()
    {
        var tempDir = CreateTempDirectory();
        var ctrFile = Path.Combine(tempDir, "!Contra009.ctr");
        File.WriteAllText(ctrFile, "dummy");

        var detectionResult = new GenLauncherDetectionResult
        {
            HasGenLauncherFiles = true,
            CtrFiles = [ctrFile],
        };

        _normalizationServiceMock
            .Setup(x => x.DetectGenLauncherFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(detectionResult);

        _dialogServiceMock
            .Setup(x => x.ShowConfirmationAsync(
                "GenLauncher Files Detected",
                It.IsAny<string>(),
                "Normalize",
                "Skip",
                GenLauncherConstants.NormalizationDialogSessionKey))
            .ReturnsAsync(false);

        var vm = CreateViewModel();
        await vm.ImportContentAsync(tempDir);

        _normalizationServiceMock.Verify(x => x.NormalizeFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Contains("GenLauncher files not normalized", vm.StatusMessage);
    }

    /// <summary>
    /// Verifies that importing a folder containing Contra .ctr archives and executables with the real normalization service converts them to .big and .exe and auto-selects the resulting executable for GameClient.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportContentAsync_WithRealNormalizationService_NormalizesContraFilesAndAutoSelectsExecutableAsync()
    {
        var tempDir = CreateTempDirectory();

        // Write Contra BIG archive file (.ctr)
        var bigCtrPath = Path.Combine(tempDir, "!Contra009.ctr");
        var bigBytes = new byte[16];
        bigBytes[0] = (byte)'B';
        bigBytes[1] = (byte)'I';
        bigBytes[2] = (byte)'G';
        bigBytes[3] = (byte)'F';
        await File.WriteAllBytesAsync(bigCtrPath, bigBytes);

        // Write Contra executable file (.ctr)
        var exeCtrPath = Path.Combine(tempDir, "generals.ctr");
        var exeBytes = new byte[16];
        exeBytes[0] = 0x4D; // 'M'
        exeBytes[1] = 0x5A; // 'Z'
        exeBytes[2] = 0x90;
        exeBytes[3] = 0x00;
        await File.WriteAllBytesAsync(exeCtrPath, exeBytes);

        _dialogServiceMock
            .Setup(x => x.ShowConfirmationAsync(
                "GenLauncher Files Detected",
                It.IsAny<string>(),
                "Normalize",
                "Skip",
                GenLauncherConstants.NormalizationDialogSessionKey))
            .ReturnsAsync(true);

        var realNormalizationService = new GenHub.Infrastructure.Services.GenLauncherNormalizationService(
            NullLogger<GenHub.Infrastructure.Services.GenLauncherNormalizationService>.Instance);

        var vm = new AddLocalContentViewModel(
            _localContentServiceMock.Object,
            _contentStorageServiceMock.Object,
            realNormalizationService,
            _dialogServiceMock.Object,
            null,
            NullLogger<AddLocalContentViewModel>.Instance);
        _viewModels.Add(vm);

        vm.SelectedContentType = ContentType.GameClient;
        vm.ContentName = "Contra 009";

        await vm.ImportContentAsync(tempDir);

        Assert.Equal(1, vm.ExecutableCount);
        Assert.NotNull(vm.SelectedExecutableItem);
        Assert.Equal("generals.exe", vm.SelectedExecutableItem.Name);
        Assert.True(vm.CanAdd);
        Assert.Contains("Normalized 2 file(s)", vm.StatusMessage);
    }

    /// <summary>
    /// Verifies that when normalization succeeds with skipped files, the status message reports the skipped count.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportContentAsync_WhenNormalizationHasSkippedFiles_ReportsSkippedCountInStatusMessageAsync()
    {
        var tempDir = CreateTempDirectory();
        var ctrFile = Path.Combine(tempDir, "unknown.ctr");
        await File.WriteAllTextAsync(ctrFile, "dummy");

        var detectionResult = new GenLauncherDetectionResult
        {
            HasGenLauncherFiles = true,
            CtrFiles = [ctrFile],
        };

        _normalizationServiceMock
            .Setup(x => x.DetectGenLauncherFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(detectionResult);

        _dialogServiceMock
            .Setup(x => x.ShowConfirmationAsync(
                "GenLauncher Files Detected",
                It.IsAny<string>(),
                "Normalize",
                "Skip",
                GenLauncherConstants.NormalizationDialogSessionKey))
            .ReturnsAsync(true);

        _normalizationServiceMock
            .Setup(x => x.NormalizeFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<GenLauncherNormalizationResult>.CreateSuccess(new GenLauncherNormalizationResult
            {
                NormalizedCount = 0,
                SkippedFiles = [ctrFile],
            }));

        var vm = CreateViewModel();
        await vm.ImportContentAsync(tempDir);

        Assert.Contains("0 file(s); 1 skipped. Import completed.", vm.StatusMessage);
    }

    /// <summary>
    /// Verifies that when normalization produces both skipped and failed files, the status message reports both and ends with 'Import completed.'.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportContentAsync_WhenNormalizationHasFailedAndSkippedFiles_ReportsCombinedStatusMessageAsync()
    {
        var tempDir = CreateTempDirectory();
        var ctrFile = Path.Combine(tempDir, "test.ctr");
        File.WriteAllText(ctrFile, "dummy");

        _normalizationServiceMock
            .Setup(x => x.DetectGenLauncherFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GenLauncherDetectionResult { HasGenLauncherFiles = true, CtrFiles = [ctrFile] });

        _dialogServiceMock
            .Setup(x => x.ShowConfirmationAsync(
                "GenLauncher Files Detected",
                It.IsAny<string>(),
                "Normalize",
                "Skip",
                GenLauncherConstants.NormalizationDialogSessionKey))
            .ReturnsAsync(true);

        _normalizationServiceMock
            .Setup(x => x.NormalizeFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<GenLauncherNormalizationResult>.CreateSuccess(new GenLauncherNormalizationResult
            {
                NormalizedCount = 0,
                SkippedFiles = ["skipped.ctr"],
                FailedFiles = ["failed.ctr"],
            }));

        var vm = CreateViewModel();
        await vm.ImportContentAsync(tempDir);

        Assert.Contains("0 file(s); 1 skipped, 1 failed. Import completed.", vm.StatusMessage);
    }

    /// <summary>
    /// Verifies that when normalization produces failed files only, the status message reports the failed count and ends with 'Import completed.'.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportContentAsync_WhenNormalizationHasFailedFilesOnly_ReportsFailedCountInStatusMessageAsync()
    {
        var tempDir = CreateTempDirectory();
        var ctrFile = Path.Combine(tempDir, "test.ctr");
        File.WriteAllText(ctrFile, "dummy");

        _normalizationServiceMock
            .Setup(x => x.DetectGenLauncherFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GenLauncherDetectionResult { HasGenLauncherFiles = true, CtrFiles = [ctrFile] });

        _dialogServiceMock
            .Setup(x => x.ShowConfirmationAsync(
                "GenLauncher Files Detected",
                It.IsAny<string>(),
                "Normalize",
                "Skip",
                GenLauncherConstants.NormalizationDialogSessionKey))
            .ReturnsAsync(true);

        _normalizationServiceMock
            .Setup(x => x.NormalizeFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<GenLauncherNormalizationResult>.CreateSuccess(new GenLauncherNormalizationResult
            {
                NormalizedCount = 0,
                FailedFiles = ["failed.ctr"],
            }));

        var vm = CreateViewModel();
        await vm.ImportContentAsync(tempDir);

        Assert.Contains("0 file(s); 1 failed. Import completed.", vm.StatusMessage);
    }

    /// <summary>
    /// Verifies that when normalization fails with an operation error, a warning is set and import continues.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportContentAsync_WhenNormalizeFilesFails_ReportsWarningAndContinuesImportAsync()
    {
        var tempDir = CreateTempDirectory();
        var ctrFile = Path.Combine(tempDir, "test.ctr");
        File.WriteAllText(ctrFile, "dummy");

        _normalizationServiceMock
            .Setup(x => x.DetectGenLauncherFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GenLauncherDetectionResult { HasGenLauncherFiles = true, CtrFiles = [ctrFile] });

        _dialogServiceMock
            .Setup(x => x.ShowConfirmationAsync(
                "GenLauncher Files Detected",
                It.IsAny<string>(),
                "Normalize",
                "Skip",
                GenLauncherConstants.NormalizationDialogSessionKey))
            .ReturnsAsync(true);

        _normalizationServiceMock
            .Setup(x => x.NormalizeFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<GenLauncherNormalizationResult>.CreateFailure("Disk I/O error"));

        var vm = CreateViewModel();
        await vm.ImportContentAsync(tempDir);

        Assert.Contains("Normalization warning: Disk I/O error. Import will continue.", vm.StatusMessage);
    }

    /// <summary>
    /// Verifies that cancellation during ImportContentAsync sets the status to cancelled without error.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Fact]
    public async Task ImportContentAsync_WhenCancelled_SetsStatusToImportCancelledWithoutError()
    {
        var tempDir = CreateTempDirectory();
        File.WriteAllText(Path.Combine(tempDir, "file.txt"), "data");

        var archiveProcessorMock = new Mock<IArchivePayloadProcessor>();
        archiveProcessorMock
            .Setup(x => x.ExtractArchivesSafelyAsync(
                It.IsAny<string>(),
                It.IsAny<ContentType?>(),
                It.IsAny<IProgress<ContentAcquisitionProgress>?>(),
                It.IsAny<CancellationToken>()))
            .Throws(new OperationCanceledException());

        var vm = new AddLocalContentViewModel(
            _localContentServiceMock.Object,
            _contentStorageServiceMock.Object,
            _normalizationServiceMock.Object,
            _dialogServiceMock.Object,
            archiveProcessorMock.Object,
            NullLogger<AddLocalContentViewModel>.Instance);
        _viewModels.Add(vm);

        await vm.ImportContentAsync(tempDir);

        Assert.Equal("Import cancelled.", vm.StatusMessage);
        Assert.DoesNotContain("Import Error:", vm.StatusMessage);
    }

    /// <summary>
    /// Verifies that a cancelled caller token propagates out of ImportContentAsync so callers stop processing.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Fact]
    public async Task ImportContentAsync_WhenCallerTokenCancelled_ThrowsToCaller()
    {
        var tempDir = CreateTempDirectory();
        File.WriteAllText(Path.Combine(tempDir, "file.txt"), "data");

        var vm = CreateViewModel();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => vm.ImportContentAsync(tempDir, cts.Token));
    }

    /// <summary>
    /// Verifies that cancelling the dialog during a multi-path import stops the remaining paths.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Fact]
    public async Task ImportContentsAsync_WhenDialogCancelledMidImport_SkipsRemainingPaths()
    {
        var firstDir = CreateTempDirectory();
        var secondDir = CreateTempDirectory();
        File.WriteAllText(Path.Combine(firstDir, "first.txt"), "data");
        File.WriteAllText(Path.Combine(secondDir, "second.txt"), "data");

        var vm = CreateViewModel();
        _normalizationServiceMock
            .Setup(x => x.DetectGenLauncherFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback(() => vm.CancelCommand.Execute(null))
            .ReturnsAsync(new GenLauncherDetectionResult());

        await vm.ImportContentsAsync([firstDir, secondDir]);

        _normalizationServiceMock.Verify(
            x => x.DetectGenLauncherFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>
    /// Verifies that cancelling the dialog while browsed files import stops the remaining files.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Fact]
    public async Task BrowseFileCommand_WhenDialogCancelledMidImport_SkipsRemainingFilesAsync()
    {
        var firstDir = CreateTempDirectory();
        var secondDir = CreateTempDirectory();
        File.WriteAllText(Path.Combine(firstDir, "first.txt"), "data");
        File.WriteAllText(Path.Combine(secondDir, "second.txt"), "data");

        var vm = CreateViewModel();
        vm.BrowseFileAction = () => Task.FromResult<IReadOnlyList<string>?>([firstDir, secondDir]);
        _normalizationServiceMock
            .Setup(x => x.DetectGenLauncherFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback(() => vm.CancelCommand.Execute(null))
            .ReturnsAsync(new GenLauncherDetectionResult());

        await vm.BrowseFileCommand.ExecuteAsync(null);

        _normalizationServiceMock.Verify(
            x => x.DetectGenLauncherFilesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>
    /// Verifies that when directory collision is detected and user declines overwrite, files are not replaced.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Fact]
    public async Task ImportContentAsync_WhenDirectoryCollisionDetected_AndUserSkips_DoesNotOverwrite()
    {
        var tempDir1 = CreateTempDirectory();
        var tempDir2 = CreateTempDirectory();
        File.WriteAllText(Path.Combine(tempDir1, "Readme.txt"), "Original content");
        File.WriteAllText(Path.Combine(tempDir2, "Readme.txt"), "Conflicting new content");

        var vm = CreateViewModel();
        await vm.ImportContentAsync(tempDir1);

        _dialogServiceMock
            .Setup(d => d.ShowConfirmationAsync(
                It.Is<string>(s => s.Contains("Collision")),
                It.IsAny<string>(),
                It.Is<string>(s => s == "Overwrite"),
                It.Is<string>(s => s == "Skip"),
                It.IsAny<string?>()))
            .ReturnsAsync(false);

        await vm.ImportContentAsync(tempDir2);

        Assert.Equal("Import skipped due to file collisions.", vm.StatusMessage);
        var stagingFile = Path.Combine(vm.StagingPath, "Readme.txt");
        Assert.Equal("Original content", await File.ReadAllTextAsync(stagingFile));
    }

    /// <summary>
    /// Verifies that when directory collision is detected and user confirms overwrite, files are replaced.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Fact]
    public async Task ImportContentAsync_WhenDirectoryCollisionDetected_AndUserConfirms_Overwrites()
    {
        var tempDir1 = CreateTempDirectory();
        var tempDir2 = CreateTempDirectory();
        File.WriteAllText(Path.Combine(tempDir1, "Readme.txt"), "Original content");
        File.WriteAllText(Path.Combine(tempDir2, "Readme.txt"), "Overwritten content");

        var vm = CreateViewModel();
        await vm.ImportContentAsync(tempDir1);

        _dialogServiceMock
            .Setup(d => d.ShowConfirmationAsync(
                It.Is<string>(s => s.Contains("Collision")),
                It.IsAny<string>(),
                It.Is<string>(s => s == "Overwrite"),
                It.Is<string>(s => s == "Skip"),
                It.IsAny<string?>()))
            .ReturnsAsync(true);

        await vm.ImportContentAsync(tempDir2);

        var stagingFile = Path.Combine(vm.StagingPath, "Readme.txt");
        Assert.Equal("Overwritten content", await File.ReadAllTextAsync(stagingFile));
    }

    /// <summary>
    /// Verifies that when single file collision is detected and user declines overwrite, the file is not replaced.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Fact]
    public async Task ImportContentAsync_WhenSingleFileCollisionDetected_AndUserSkips_DoesNotOverwrite()
    {
        var tempDir1 = CreateTempDirectory();
        var tempDir2 = CreateTempDirectory();
        var file1 = Path.Combine(tempDir1, "mod.big");
        var file2 = Path.Combine(tempDir2, "mod.big");
        File.WriteAllText(file1, "First version");
        File.WriteAllText(file2, "Second version");

        var vm = CreateViewModel();
        await vm.ImportContentAsync(file1);

        _dialogServiceMock
            .Setup(d => d.ShowConfirmationAsync(
                It.Is<string>(s => s.Contains("Collision")),
                It.IsAny<string>(),
                It.Is<string>(s => s == "Overwrite"),
                It.Is<string>(s => s == "Skip"),
                It.IsAny<string?>()))
            .ReturnsAsync(false);

        await vm.ImportContentAsync(file2);

        Assert.Equal("Import skipped due to file collisions.", vm.StatusMessage);
        var stagingFile = Path.Combine(vm.StagingPath, "mod.big");
        Assert.Equal("First version", await File.ReadAllTextAsync(stagingFile));
    }

    /// <summary>
    /// Verifies that when colliding files have identical content, no prompt is triggered and import succeeds.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Fact]
    public async Task ImportContentAsync_WhenFilesHaveIdenticalContent_DoesNotTriggerCollisionPrompt()
    {
        var tempDir1 = CreateTempDirectory();
        var tempDir2 = CreateTempDirectory();
        File.WriteAllText(Path.Combine(tempDir1, "Readme.txt"), "Same exact content");
        File.WriteAllText(Path.Combine(tempDir2, "Readme.txt"), "Same exact content");

        var vm = CreateViewModel();
        await vm.ImportContentAsync(tempDir1);

        await vm.ImportContentAsync(tempDir2);

        _dialogServiceMock.Verify(
            d => d.ShowConfirmationAsync(
                It.Is<string>(s => s.Contains("Collision")),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string?>()),
            Times.Never);
        Assert.Equal("Import successful.", vm.StatusMessage);
    }

    /// <summary>
    /// Verifies that providing a custom localization service resolves user-facing status messages.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Fact]
    public async Task ImportContentAsync_WithLocalizationService_UsesLocalizedStrings()
    {
        var tempDir = CreateTempDirectory();
        File.WriteAllText(Path.Combine(tempDir, "file.txt"), "data");

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.GetString("Profiles.AddLocalContent.StatusImportingFile", It.IsAny<object[]>()))
            .Returns("Importation en cours...");
        locMock.Setup(l => l["Profiles.AddLocalContent.StatusImportSuccessful"])
            .Returns("Importation reussie.");

        var vm = CreateViewModel(locMock.Object);
        await vm.ImportContentAsync(tempDir);

        Assert.Equal("Importation reussie.", vm.StatusMessage);
    }

    private static FileTreeItem? FindInTree(IEnumerable<FileTreeItem> items, Func<FileTreeItem, bool> predicate)
    {
        foreach (var item in items)
        {
            if (predicate(item)) return item;
            var child = FindInTree(item.Children, predicate);
            if (child != null) return child;
        }

        return null;
    }

    private string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "AddLocalContentVmTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        _tempDirectories.Add(path);
        return path;
    }

    private AddLocalContentViewModel CreateViewModel(ILocalizationService? localizationService = null, bool nullDialogService = false)
    {
        var vm = new AddLocalContentViewModel(
            _localContentServiceMock.Object,
            _contentStorageServiceMock.Object,
            _normalizationServiceMock.Object,
            nullDialogService ? null : _dialogServiceMock.Object,
            null,
            NullLogger<AddLocalContentViewModel>.Instance,
            localizationService);
        _viewModels.Add(vm);
        return vm;
    }
}
