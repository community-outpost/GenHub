namespace GenHub.Tests.Core.Features.GameProfiles.ViewModels;

/// <summary>
/// Serializes tests that replace the global <see cref="GenHub.AppLocator"/> service provider.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class ProfileLiveAccentCollection
{
    /// <summary>
    /// The xUnit collection name.
    /// </summary>
    public const string Name = "Profile live accent";
}
