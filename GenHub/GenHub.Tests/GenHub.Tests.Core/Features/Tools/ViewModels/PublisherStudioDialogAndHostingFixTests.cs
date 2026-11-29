using GenHub.Core.Models.Enums;
using GenHub.Core.Models.Providers;
using GenHub.Core.Models.Publishers;
using GenHub.Features.Tools.ViewModels.Dialogs;
using Xunit;

namespace GenHub.Tests.Core.Features.Tools.ViewModels;

/// <summary>
/// Unit tests verifying dialog metadata resetting and catalog filename support.
/// </summary>
public class PublisherStudioDialogAndHostingFixTests
{
    /// <summary>
    /// Verifies that AddArtifactDialogViewModel clears stale local file size and SHA256 when toggled to URL mode.
    /// </summary>
    [Fact]
    public void AddArtifactDialogViewModel_WhenToggledToUrlMode_ClearsStaleFileMetadata()
    {
        var vm = new AddArtifactDialogViewModel(artifact => { }) // skipcq: CS-R1048
        {
            UseLocalFile = true,
            LocalFilePath = "/path/to/artifact.zip",
            FileSize = 2048,
            FileSizeDisplay = "2 KB",
            Sha256Hash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
        };

        // Toggle to URL mode
        vm.UseLocalFile = false;

        Assert.Null(vm.LocalFilePath);
        Assert.Equal(0, vm.FileSize);
        Assert.Empty(vm.FileSizeDisplay);
        Assert.Empty(vm.Sha256Hash);
    }

    /// <summary>
    /// Verifies that AddContentDialogViewModel clears stale local file size and SHA256 when toggled to direct URL mode.
    /// </summary>
    [Fact]
    public void AddContentDialogViewModel_WhenToggledToDirectUrl_ClearsStaleFileMetadata()
    {
        var vm = new AddContentDialogViewModel(_ => { }) // skipcq: CS-R1048
        {
            UseDirectUrl = false,
            LocalFilePath = "/path/to/content.zip",
            FileSize = 4096,
            FileSizeDisplay = "4 KB",
            Sha256Hash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
        };

        // Switch to Direct URL mode
        vm.UseDirectUrl = true;

        Assert.Null(vm.LocalFilePath);
        Assert.Equal(0, vm.FileSize);
        Assert.Empty(vm.FileSizeDisplay);
        Assert.Null(vm.Sha256Hash);
    }

    /// <summary>
    /// Verifies that PublisherProfileViewModel.ValidateUrl accepts http, https, and avares schemes.
    /// </summary>
    /// <param name="url">The URL string under test.</param>
    /// <param name="expectedValid">Whether the URL is expected to be considered valid.</param>
    [Theory]
    [InlineData("https://example.com/logo.png", true)]
    [InlineData("http://example.com/logo.png", true)]
    [InlineData("avares://GenHub/Assets/Logos/tsh-logo.png", true)]
    [InlineData("", true)]
    [InlineData(null, true)]
    [InlineData("ftp://example.com/logo.png", false)]
    [InlineData("not-a-valid-url", false)]
    public void PublisherProfileViewModel_ValidateUrl_HandlesAvaresAndHttpSchemes(string? url, bool expectedValid)
    {
        var result = GenHub.Features.Tools.ViewModels.PublisherProfileViewModel.ValidateUrl(url, new System.ComponentModel.DataAnnotations.ValidationContext(new object()));
        if (expectedValid)
        {
            Assert.Equal(System.ComponentModel.DataAnnotations.ValidationResult.Success, result);
        }
        else
        {
            Assert.NotEqual(System.ComponentModel.DataAnnotations.ValidationResult.Success, result);
        }
    }
}
