using GenHub.Core.Interfaces.Content;
using GenHub.Features.GameProfiles.ViewModels;
using Moq;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using ContentType = GenHub.Core.Models.Enums.ContentType;
using GameType = GenHub.Core.Models.Enums.GameType;

namespace GenHub.Tests.Core.Features.GameProfiles.ViewModels;

/// <summary>
/// Tests how the Add Content dialog infers the exact content type from imported files.
/// </summary>
public sealed class AddContentTypeInferenceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "GenHub_InferenceTests_" + Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Initializes a new instance of the <see cref="AddContentTypeInferenceTests"/> class.
    /// </summary>
    public AddContentTypeInferenceTests()
    {
        Directory.CreateDirectory(_root);
    }

    /// <summary>
    /// Verifies the dialog offers the Content page groups plus game clients, built from the shared group mapping.
    /// </summary>
    [Fact]
    public void ContentCategories_MatchContentPageGroupsPlusGameClient()
    {
        var categories = AddLocalContentViewModel.ContentCategories;

        Assert.Equal(
            [ProfileContentGroup.Mods, ProfileContentGroup.Maps, ProfileContentGroup.Addons, ProfileContentGroup.Tools, null],
            categories.Select(category => category.Group));
        foreach (var category in categories.Where(category => !category.IsGameClient))
        {
            var groupTypes = GameProfileSettingsViewModel.ProfileContentGroupTypes[category.Group!.Value];
            Assert.All(category.ContentTypes, type => Assert.Contains(type, groupTypes));
            Assert.All(category.ContentTypes, type => Assert.Contains(type, AddLocalContentViewModel.AllowedContentTypes));
        }

        Assert.Equal([ContentType.GameClient], categories[^1].ContentTypes);
    }

    /// <summary>
    /// Verifies a single map file is a map.
    /// </summary>
    [Fact]
    public void Infer_OneMap_IsMap()
    {
        WriteFile("Tournament Desert/Tournament Desert.map");

        Assert.Equal(ContentType.Map, Infer(ProfileContentGroup.Maps, sourcePath: "Tournament Desert"));
    }

    /// <summary>
    /// Verifies several map files are a map pack.
    /// </summary>
    [Fact]
    public void Infer_SeveralMaps_IsMapPack()
    {
        WriteFile("Maps/Alpine Assault/Alpine Assault.map");
        WriteFile("Maps/Twilight Flame/Twilight Flame.map");

        Assert.Equal(ContentType.MapPack, Infer(ProfileContentGroup.Maps, sourcePath: "Favourite Maps.zip"));
    }

    /// <summary>
    /// Verifies maps named as missions are missions.
    /// </summary>
    /// <param name="mapPath">The staged map file.</param>
    /// <param name="sourcePath">The imported path.</param>
    [Theory]
    [InlineData("Maps/Operation Firestorm/Operation Firestorm.map", "Operation Firestorm.zip")]
    [InlineData("Maps/Rescue/Rescue.map", "USA Campaign Missions")]
    public void Infer_MissionFiles_IsMission(string mapPath, string sourcePath)
    {
        WriteFile(mapPath);

        Assert.Equal(ContentType.Mission, Infer(ProfileContentGroup.Maps, sourcePath));
    }

    /// <summary>
    /// Verifies a mission keyword in a map file name alone makes the import a mission.
    /// </summary>
    [Fact]
    public void Infer_MissionKeywordOnlyInMapName_IsMission()
    {
        WriteFile("Maps/Operation Alpha/Operation Alpha.map");

        Assert.Equal(ContentType.Mission, Infer(ProfileContentGroup.Maps, sourcePath: "Downloads"));
    }

    /// <summary>
    /// Verifies mission keywords match whole words, so names that merely contain one stay maps.
    /// </summary>
    /// <param name="mapName">The staged map name.</param>
    [Theory]
    [InlineData("Emission Zone")]
    [InlineData("Cooperation Valley")]
    public void Infer_KeywordInsideAWord_IsMap(string mapName)
    {
        WriteFile($"Maps/{mapName}/{mapName}.map");

        Assert.Equal(ContentType.Map, Infer(ProfileContentGroup.Maps, sourcePath: mapName + ".zip"));
    }

    /// <summary>
    /// Verifies a dotted version in a folder name does not hide the words after it.
    /// </summary>
    [Fact]
    public void Infer_FolderNameWithDottedVersion_KeepsWholeName()
    {
        var folder = Path.Combine(_root, "GenTool 1.2 Patch");
        Directory.CreateDirectory(folder);

        Assert.Equal(ContentType.Patch, Infer(ProfileContentGroup.Addons, folder));
    }

    /// <summary>
    /// Verifies add-ons default to Addon and a patch-named import is a patch.
    /// </summary>
    /// <param name="sourcePath">The imported path.</param>
    /// <param name="expected">The expected type.</param>
    [Theory]
    [InlineData("HD Textures.zip", ContentType.Addon)]
    [InlineData("Balance_Patch_v2.zip", ContentType.Patch)]
    [InlineData("Dispatcher Voices", ContentType.Addon)]
    public void Infer_Addons_DetectsPatches(string sourcePath, ContentType expected)
    {
        WriteFile("Data/INI/Weapon.ini");

        Assert.Equal(expected, Infer(ProfileContentGroup.Addons, sourcePath));
    }

    /// <summary>
    /// Verifies a game executable replacement is an executable and any other tool is a modding tool.
    /// </summary>
    /// <param name="exeName">The staged executable name.</param>
    /// <param name="expected">The expected type.</param>
    [Theory]
    [InlineData("WorldBuilder.exe", ContentType.ModdingTool)]
    [InlineData("GenHotkeys.exe", ContentType.ModdingTool)]
    [InlineData("generals.exe", ContentType.Executable)]
    [InlineData("GeneralsZH.exe", ContentType.Executable)]
    public void Infer_Tools_SeparatesGameExecutablesFromTools(string exeName, ContentType expected)
    {
        WriteFile(exeName);

        Assert.Equal(expected, Infer(ProfileContentGroup.Tools, exeName));
    }

    /// <summary>
    /// Verifies mods are always mods and game clients are always game clients.
    /// </summary>
    [Fact]
    public void Infer_ModsAndGameClients_KeepTheirSingleType()
    {
        WriteFile("Maps/Only/Only.map");

        Assert.Equal(ContentType.Mod, Infer(ProfileContentGroup.Mods, "Rise of the Reds"));
        var gameClient = AddLocalContentViewModel.ContentCategories.Single(category => category.IsGameClient);
        Assert.Equal(ContentType.GameClient, AddContentTypeInference.Infer(gameClient, _root, "Client"));
    }

    /// <summary>
    /// Verifies the dialog re-infers the subtype after an import until the user picks one.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportContentAsync_InfersSubtypeUntilUserOverridesAsync()
    {
        var source = Path.Combine(_root, "Source");
        Directory.CreateDirectory(Path.Combine(source, "One"));
        Directory.CreateDirectory(Path.Combine(source, "Two"));
        File.WriteAllText(Path.Combine(source, "One", "One.map"), "map");
        File.WriteAllText(Path.Combine(source, "Two", "Two.map"), "map");

        using var vm = new AddLocalContentViewModel(Mock.Of<ILocalContentService>(), null, null, null)
        {
            SelectedCategory = AddLocalContentViewModel.ContentCategories.Single(category => category.Group == ProfileContentGroup.Maps),
        };
        Assert.Equal(ContentType.Map, vm.SelectedContentType);

        await vm.ImportContentAsync(source);
        Assert.Equal(ContentType.MapPack, vm.SelectedContentType);

        vm.SelectedContentType = ContentType.Mission;
        await vm.ImportContentAsync(source);
        Assert.Equal(ContentType.Mission, vm.SelectedContentType);

        vm.SelectedCategory = AddLocalContentViewModel.ContentCategories.Single(category => category.Group == ProfileContentGroup.Mods);
        vm.SelectedCategory = AddLocalContentViewModel.ContentCategories.Single(category => category.Group == ProfileContentGroup.Maps);
        Assert.Equal(ContentType.MapPack, vm.SelectedContentType);
    }

    /// <summary>
    /// Verifies the subtype reads as detected only after files are imported and until the user picks one.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task IsContentTypeDetected_OnlyAfterImportAndUntilOverriddenAsync()
    {
        var source = Path.Combine(_root, "Source");
        Directory.CreateDirectory(Path.Combine(source, "One"));
        File.WriteAllText(Path.Combine(source, "One", "One.map"), "map");

        using var vm = new AddLocalContentViewModel(Mock.Of<ILocalContentService>(), null, null, null)
        {
            SelectedCategory = AddLocalContentViewModel.ContentCategories.Single(category => category.Group == ProfileContentGroup.Maps),
        };
        Assert.False(vm.IsContentTypeDetected);

        await vm.ImportContentAsync(source);
        Assert.True(vm.IsContentTypeDetected);

        vm.SelectedContentType = ContentType.MapPack;
        Assert.False(vm.IsContentTypeDetected);
    }

    /// <summary>
    /// Verifies the subtype is inferred before the payload is normalized, so normalization uses the final type.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task ImportContentAsync_NormalizesWithInferredSubtypeAsync()
    {
        var source = Path.Combine(_root, "Campaign Missions");
        Directory.CreateDirectory(Path.Combine(source, "Maps", "Rescue"));
        File.WriteAllText(Path.Combine(source, "Maps", "Rescue", "Rescue.map"), "map");
        var processor = new Mock<IArchivePayloadProcessor>();

        using var vm = new AddLocalContentViewModel(Mock.Of<ILocalContentService>(), null, null, null, processor.Object)
        {
            SelectedCategory = AddLocalContentViewModel.ContentCategories.Single(category => category.Group == ProfileContentGroup.Maps),
        };

        await vm.ImportContentAsync(source);

        processor.Verify(
            x => x.NormalizeDirectoryStructureAsync(It.IsAny<string>(), ContentType.Mission, It.IsAny<GameType>(), false, It.IsAny<CancellationToken>()),
            Times.Once);
        processor.Verify(
            x => x.NormalizeDirectoryStructureAsync(It.IsAny<string>(), ContentType.Map, It.IsAny<GameType>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>
    /// Verifies setting an exact type selects the category that holds it.
    /// </summary>
    [Fact]
    public void SelectedContentType_SelectsOwningCategory()
    {
        using var vm = new AddLocalContentViewModel(Mock.Of<ILocalContentService>(), null, null, null)
        {
            SelectedContentType = ContentType.Patch,
        };

        Assert.Equal(ProfileContentGroup.Addons, vm.SelectedCategory.Group);
        Assert.Equal(ContentType.Patch, vm.SelectedContentType);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    private ContentType Infer(ProfileContentGroup group, string sourcePath) =>
        AddContentTypeInference.Infer(
            AddLocalContentViewModel.ContentCategories.Single(category => category.Group == group),
            _root,
            sourcePath);

    private void WriteFile(string relativePath)
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "content");
    }
}
