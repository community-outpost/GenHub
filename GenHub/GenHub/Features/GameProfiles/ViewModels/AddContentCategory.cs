using GenHub.Core.Models.Enums;
using System.Collections.Generic;

namespace GenHub.Features.GameProfiles.ViewModels;

/// <summary>
/// A type of content the Add Content dialog imports, with the subtypes it can be stored as.
/// </summary>
/// <param name="Group">The Content page group, or null for game clients.</param>
/// <param name="ContentTypes">The subtypes, with the default first.</param>
public sealed record AddContentCategory(ProfileContentGroup? Group, IReadOnlyList<ContentType> ContentTypes)
{
    /// <summary>
    /// Gets a value indicating whether this category imports game clients.
    /// </summary>
    public bool IsGameClient => Group == null;

    /// <summary>
    /// Gets a value indicating whether the user can choose between several subtypes.
    /// </summary>
    public bool HasSubtypeChoice => ContentTypes.Count > 1;
}
