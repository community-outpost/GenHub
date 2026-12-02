using GenHub.Core.Constants;
using GenHub.Core.Helpers;
using GenHub.Core.Interfaces.Common;
using GenHub.Core.Interfaces.GameInstallations;
using GenHub.Core.Interfaces.GameProfiles;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.GameClients;
using GenHub.Core.Models.GameInstallations;
using GenHub.Core.Models.GameProfile;
using GenHub.Core.Models.Manifest;
using GenHub.Core.Models.Results;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GenHub.Features.GameProfiles.Services;

/// <summary>
/// Service for creating game profiles for game clients.
/// Centralizes profile creation logic for both scan-for-games and content downloads.
/// </summary>
public class GameClientProfileService(
    IGameProfileManager profileManager,
    IGameInstallationService installationService,
    IConfigurationProviderService configService,
    Core.Interfaces.Manifest.IContentManifestPool manifestPool,
    ILogger<GameClientProfileService> logger) : IGameClientProfileService
{
    /// <inheritdoc />
    public async Task<ProfileOperationResult<GameProfile>> CreateProfileForGameClientAsync(
        GameInstallation installation,
        GameClient gameClient,
        string? iconPath = null,
        string? coverPath = null,
        string? themeColor = null,
        CancellationToken cancellationToken = default)
    {
        if (installation == null)
        {
            return ProfileOperationResult<GameProfile>.CreateFailure("Installation cannot be null");
        }

        if (gameClient == null)
        {
            logger.LogWarning("GameClient is null for installation {InstallationId}", installation.Id);
            return ProfileOperationResult<GameProfile>.CreateFailure("GameClient cannot be null");
        }

        try
        {
            var profileName = gameClient.Name;

            if (await ProfileExistsAsync(profileName, installation.Id, gameClient.Id, cancellationToken))
            {
                logger.LogDebug(
                    "Profile already exists for {InstallationType} {GameClientName}",
                    installation.InstallationType,
                    gameClient.Name);
                return ProfileOperationResult<GameProfile>.CreateFailure("Profile already exists", ProfileConstants.ProfileAlreadyExistsErrorCode);
            }

            var preferredStrategy = configService.GetDefaultWorkspaceStrategy();

            // Resolve dependencies from the GameClient's manifest
            // We pass null for acquiredManifest because we assume the client is already resolved and in the pool
            var enabledContentIds = await ResolveEnabledContentAsync(
                gameClient,
                installation,
                null,
                cancellationToken);

            logger.LogInformation(
                "Resolved {Count} enabled content IDs for {GameClientName}: [{ContentIds}]",
                enabledContentIds.Count,
                gameClient.Name,
                string.Join(", ", enabledContentIds));

            var createRequest = new CreateProfileRequest
            {
                Name = profileName,
                GameInstallationId = installation.Id,
                GameClientId = gameClient.Id,
                GameClient = gameClient,
                Description = $"Auto-created profile for {installation.InstallationType} {gameClient.Name}",
                WorkspaceStrategy = preferredStrategy,
                EnabledContentIds = enabledContentIds,
                ThemeColor = themeColor ?? GetThemeColorForGameType(gameClient.GameType, gameClient),
                IconPath = !string.IsNullOrEmpty(iconPath) ? iconPath : GetIconPathForGame(gameClient.GameType),
                CoverPath = !string.IsNullOrEmpty(coverPath) ? coverPath : GetCoverPathForGame(gameClient.GameType, gameClient),
                UseSteamLaunch = ReplayCrcMatchingHelper.IsSteamLaunchEligible(installation.InstallationType, gameClient),
            };

            var profileResult = await profileManager.CreateProfileAsync(createRequest, cancellationToken);

            if (profileResult.Success && profileResult.Data != null)
            {
                logger.LogInformation(
                    "Successfully created profile '{ProfileName}' for {InstallationType} {GameClientName}",
                    profileResult.Data.Name,
                    installation.InstallationType,
                    gameClient.Name);
            }
            else
            {
                var errors = string.Join(", ", profileResult.Errors);
                logger.LogWarning(
                    "Failed to create profile for {InstallationType} {GameClientName}: {Errors}",
                    installation.InstallationType,
                    gameClient.Name,
                    errors);
            }

            return profileResult;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Error creating profile for {InstallationType} {GameClientName}",
                installation.InstallationType,
                gameClient.Name);
            return ProfileOperationResult<GameProfile>.CreateFailure($"Error creating profile: {ex.Message}");
        }
    }

    /// <inheritdoc />
    public async Task<List<ProfileOperationResult<GameProfile>>> CreateProfilesForGameClientAsync(
        GameInstallation installation,
        GameClient gameClient,
        string? iconPath = null,
        string? coverPath = null,
        string? themeColor = null,
        CancellationToken cancellationToken = default)
    {
        var results = new List<ProfileOperationResult<GameProfile>>();

        if (installation == null)
        {
            results.Add(ProfileOperationResult<GameProfile>.CreateFailure("Installation cannot be null"));
            return results;
        }

        if (gameClient == null)
        {
            logger.LogWarning("GameClient is null for installation {InstallationId}", installation.Id);
            results.Add(ProfileOperationResult<GameProfile>.CreateFailure("GameClient cannot be null"));
            return results;
        }

        try
        {
            // With the new detection pipeline, GameClients are already resolved to valid variants.
            // We no longer need to handle "placeholders" that expand into multiple profiles.
            // Each content variant (e.g., 60Hz) is detected as a separate GameClient.
            var singleResult = await CreateProfileForGameClientAsync(
                installation,
                gameClient,
                iconPath,
                coverPath,
                themeColor,
                cancellationToken);
            results.Add(singleResult);
            return results;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Error creating profiles for {InstallationType} {GameClientName}",
                installation.InstallationType,
                gameClient.Name);
            results.Add(ProfileOperationResult<GameProfile>.CreateFailure($"Error creating profiles: {ex.Message}"));
            return results;
        }
    }

    /// <inheritdoc />
    public async Task<ProfileOperationResult<GameProfile>> CreateProfileFromManifestAsync(
        ContentManifest manifest,
        CancellationToken cancellationToken = default)
    {
        if (manifest == null)
        {
            return ProfileOperationResult<GameProfile>.CreateFailure("Manifest cannot be null");
        }

        if (manifest.ContentType != ContentType.GameClient)
        {
            logger.LogDebug("Skipping auto-profile creation for non-GameClient content: {ContentType}", manifest.ContentType);
            return ProfileOperationResult<GameProfile>.CreateFailure("Not a GameClient manifest");
        }

        try
        {
            if (await ProfileExistsForGameClientAsync(manifest.Id.Value, cancellationToken))
            {
                logger.LogDebug("Profile already exists for manifest {ManifestId}", manifest.Id);
                return ProfileOperationResult<GameProfile>.CreateFailure("Profile already exists for this manifest", ProfileConstants.ProfileAlreadyExistsErrorCode);
            }

            var installationsResult = await installationService.GetAllInstallationsAsync(cancellationToken);
            if (!installationsResult.Success || installationsResult.Data == null)
            {
                logger.LogWarning("Failed to get installations for manifest profile creation");
                return ProfileOperationResult<GameProfile>.CreateFailure("Could not retrieve game installations");
            }

            var matchingInstallation = installationsResult.Data.FirstOrDefault(i =>
                (manifest.TargetGame == GameType.Generals && i.HasGenerals) ||
                (manifest.TargetGame == GameType.ZeroHour && i.HasZeroHour));

            if (matchingInstallation == null)
            {
                logger.LogWarning(
                    "No matching installation found for manifest {ManifestId} targeting {TargetGame}",
                    manifest.Id,
                    manifest.TargetGame);
                return ProfileOperationResult<GameProfile>.CreateFailure(
                    $"No installation found for {manifest.TargetGame}");
            }

            // Create a GameClient object from the manifest
            // Extract executable path from manifest files
            var executableFile = SelectClientExecutable(manifest, OperatingSystem.IsWindows(), out var entryPointError);

            if (executableFile == null)
            {
                logger.LogWarning("Manifest {ManifestId} has no usable executable file: {Reason}", manifest.Id, entryPointError);
                return ProfileOperationResult<GameProfile>.CreateFailure(
                    entryPointError ?? "Manifest does not contain an executable file");
            }

            // Derive installation path from matching installation based on target game
            var installationPath = manifest.TargetGame == GameType.ZeroHour
                ? matchingInstallation.ZeroHourPath
                : matchingInstallation.GeneralsPath;

            if (string.IsNullOrEmpty(installationPath))
            {
                logger.LogWarning(
                    "Installation path not found for manifest {ManifestId} targeting {TargetGame} in installation {InstallationId}",
                    manifest.Id,
                    manifest.TargetGame,
                    matchingInstallation.Id);
                return ProfileOperationResult<GameProfile>.CreateFailure(
                    $"Installation path not found for {manifest.TargetGame}");
            }

            var resolvedPath = ContentPathPolicy.ResolveContainedFile(installationPath, executableFile.RelativePath);
            if (!resolvedPath.Success || resolvedPath.Data == null)
            {
                logger.LogWarning(
                    "Executable path {RelativePath} of manifest {ManifestId} does not resolve inside installation path {InstallationPath}: {Errors}",
                    executableFile.RelativePath,
                    manifest.Id,
                    installationPath,
                    string.Join("; ", resolvedPath.Errors));
                return ProfileOperationResult<GameProfile>.CreateFailure(string.Join("; ", resolvedPath.Errors));
            }

            var gameClient = new GameClient
            {
                Id = manifest.Id.Value,
                Name = manifest.Name,
                Version = manifest.Version,
                GameType = manifest.TargetGame,
                SourceType = ContentType.GameClient,
                PublisherType = manifest.Publisher?.PublisherType,
                ExecutablePath = resolvedPath.Data,
                WorkingDirectory = installationPath,
                InstallationId = matchingInstallation.Id,
            };

            return await CreateProfileForGameClientAsync(
                matchingInstallation,
                gameClient,
                manifest.Metadata.IconUrl,
                manifest.Metadata.CoverUrl,
                manifest.Metadata.ThemeColor,
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error creating profile from manifest {ManifestId}", manifest.Id);
            return ProfileOperationResult<GameProfile>.CreateFailure($"Error creating profile: {ex.Message}");
        }
    }

    /// <inheritdoc />
    public async Task<bool> ProfileExistsForGameClientAsync(
        string gameClientId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(gameClientId))
        {
            return false;
        }

        try
        {
            var profilesResult = await profileManager.GetAllProfilesAsync(cancellationToken);
            if (!profilesResult.Success || profilesResult.Data == null)
            {
                return false;
            }

            return profilesResult.Data.Any(p =>
                p.GameClient != null &&
                p.GameClient.Id.Equals(gameClientId, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Error checking if profile exists for game client {GameClientId}", gameClientId);
            return false;
        }
    }

    /// <summary>
    /// Selects the client executable of a manifest. A declared entry point wins, resolved
    /// through <see cref="ManifestVariantResolver"/> so the host's variant applies. Without
    /// one, a single known game executable in the host's form is used: the extensionless
    /// native binary on macOS and Linux, the <c>.exe</c> on Windows. On Windows that shortcut
    /// is skipped when the manifest also carries another known launch target such as
    /// <c>game.dat</c> or <c>generals.ctr</c>, so the resolver keeps deciding those layouts.
    /// Otherwise the resolver decides, and an ambiguous manifest fails instead of taking the
    /// first match.
    /// </summary>
    /// <param name="manifest">The GameClient manifest.</param>
    /// <param name="isWindowsHost">Whether the host runs Windows executables natively.</param>
    /// <param name="error">Why no executable could be selected, if none could.</param>
    /// <returns>The executable file, or <see langword="null"/> when none can be selected.</returns>
    internal static ManifestFile? SelectClientExecutable(ContentManifest manifest, bool isWindowsHost, out string? error)
    {
        error = null;
        var files = ManifestVariantResolver.ResolveFiles(manifest);
        var declared = manifest.Variants.Count == 0
            ? manifest.EntryPoint
            : ManifestVariantResolver.ResolveVariant(manifest)?.EntryPoint;

        if (string.IsNullOrWhiteSpace(declared) &&
            !(isWindowsHost && files.Any(f => IsOtherKnownLaunchTarget(f.RelativePath))))
        {
            var hostGameExecutables = files
                .Where(f => IsHostFormGameExecutable(f.RelativePath, isWindowsHost))
                .ToList();
            if (hostGameExecutables.Count == 1)
            {
                return hostGameExecutables[0];
            }
        }

        var resolution = ManifestVariantResolver.ResolveEntryPoint(manifest);
        if (!resolution.Success)
        {
            error = resolution.Reason;
            return null;
        }

        var resolved = files.FirstOrDefault(f => ManifestVariantResolver.PathsMatch(f.RelativePath, resolution.RelativePath!));
        if (resolved == null)
        {
            error = $"Resolved entry point '{resolution.RelativePath}' is not among the manifest's files.";
        }

        return resolved;
    }

    /// <summary>
    /// Determines whether a manifest path names a known game executable in the host's form:
    /// with the <c>.exe</c> extension on Windows, extensionless on macOS and Linux.
    /// </summary>
    private static bool IsHostFormGameExecutable(string? relativePath, bool isWindowsHost)
    {
        if (string.IsNullOrEmpty(relativePath))
        {
            return false;
        }

        var fileName = Path.GetFileName(relativePath.Replace('\\', '/'));
        var isWindowsForm = fileName.EndsWith(GameClientConstants.ExeExtension, StringComparison.OrdinalIgnoreCase);
        if (isWindowsForm != isWindowsHost || (!isWindowsForm && Path.HasExtension(fileName)))
        {
            return false;
        }

        var stem = Path.GetFileNameWithoutExtension(fileName);
        return GameClientConstants.ValidGameExecutableNames
            .Any(name => string.Equals(Path.GetFileNameWithoutExtension(name), stem, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Determines whether a manifest path names a known launch target that is not an <c>.exe</c>,
    /// such as the Steam <c>game.dat</c> or a Contra <c>generals.ctr</c>.
    /// </summary>
    private static bool IsOtherKnownLaunchTarget(string? relativePath)
    {
        if (string.IsNullOrEmpty(relativePath))
        {
            return false;
        }

        var fileName = Path.GetFileName(relativePath.Replace('\\', '/'));
        return Path.HasExtension(fileName) &&
               !fileName.EndsWith(GameClientConstants.ExeExtension, StringComparison.OrdinalIgnoreCase) &&
               GameClientConstants.ValidGameExecutableNames.Contains(fileName, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Gets a fallback installation ID when manifest resolution fails.
    /// </summary>
    private static string? GetFallbackInstallationId(GameInstallation installation, GameType gameType)
    {
        // Simple fallback: find any standard game client for the type
        var baseGameClient = installation.AvailableGameClients
            .FirstOrDefault(c => c.GameType == gameType && IsStandardGameClient(c));

        if (baseGameClient != null)
        {
            var version = GameVersionHelper.ResolveInstallationManifestVersion(baseGameClient.Version, baseGameClient.GameType);
            return ManifestIdGenerator.GenerateGameInstallationId(installation, gameType, version);
        }

        return null;
    }

    private static bool IsStandardGameClient(GameClient client)
    {
        // A standard game client is one that isn't from a special provider
        // Check for known publisher markers in ID
        return !client.Id.Contains(PublisherTypeConstants.GeneralsOnline, StringComparison.OrdinalIgnoreCase) &&
               !client.Id.Contains(SuperHackersConstants.PublisherId, StringComparison.OrdinalIgnoreCase);
    }

    private static string? GetThemeColorForGameType(GameType gameType, GameClient? gameClient = null)
    {
        if (gameClient != null)
        {
            // TheSuperHackers gets special colors
            if (gameClient.PublisherType == PublisherTypeConstants.TheSuperHackers)
            {
                return gameType == GameType.ZeroHour ? SuperHackersConstants.ZeroHourThemeColor : SuperHackersConstants.GeneralsThemeColor;
            }

            // GeneralsOnline gets dark blue
            if (gameClient.PublisherType == PublisherTypeConstants.GeneralsOnline)
            {
                return GeneralsOnlineConstants.ThemeColor;
            }

            // CommunityOutpost gets green
            if (gameClient.PublisherType == CommunityOutpostConstants.PublisherType)
            {
                return CommunityOutpostConstants.ThemeColor;
            }
        }

        // For auto-detected profiles without publisher type, return null to use manifest color
        // Manifest factories will set their own colors (CommunityOutpost=green, GeneralsOnline=dark blue)
        return null;
    }

    private static string GetIconPathForGame(GameType gameType)
    {
        var gameIcon = gameType == GameType.Generals
            ? UriConstants.GeneralsProfileIconFilename
            : UriConstants.ZeroHourProfileIconFilename;

        return $"{UriConstants.AvarUriScheme}GenHub{UriConstants.IconsBasePath}/{gameIcon}";
    }

    private static string GetCoverPathForGame(GameType gameType, GameClient? gameClient = null)
    {
        if (gameClient != null)
        {
            if (gameClient.PublisherType == PublisherTypeConstants.TheSuperHackers)
            {
                return $"{UriConstants.AvarUriScheme}GenHub{UriConstants.CoversBasePath}/{UriConstants.ChinaCoverFilename}";
            }

            if (gameClient.PublisherType == CommunityOutpostConstants.PublisherType)
            {
                return $"{UriConstants.AvarUriScheme}GenHub{UriConstants.CoversBasePath}/{UriConstants.GlaCoverFilename}";
            }

            if (gameClient.PublisherType == PublisherTypeConstants.GeneralsOnline)
            {
                return $"{UriConstants.AvarUriScheme}GenHub{UriConstants.CoversBasePath}/{UriConstants.UsaCoverFilename}";
            }
        }

        var gameCover = gameType == GameType.Generals
            ? UriConstants.GeneralsProfileCoverFilename
            : UriConstants.ZeroHourProfileCoverFilename;

        return $"{UriConstants.AvarUriScheme}GenHub{UriConstants.CoversBasePath}/{gameCover}";
    }

    /// <summary>
    /// Resolves the enabled content IDs for a game client based on its manifest dependencies.
    /// </summary>
    private async Task<List<string>> ResolveEnabledContentAsync(
        GameClient gameClient,
        GameInstallation installation,
        ContentManifest? providedManifest,
        CancellationToken cancellationToken)
    {
        var enabledContentIds = new List<string> { gameClient.Id };

        // Use provided manifest if available, otherwise try to get from pool
        ContentManifest? manifest = providedManifest;
        if (manifest == null && manifestPool != null)
        {
            var manifestResult = await manifestPool.GetManifestAsync(
                ManifestId.Create(gameClient.Id), cancellationToken);
            manifest = manifestResult.Data;
        }

        // If no manifest available, use fallback dependencies
        if (manifest == null)
        {
            logger.LogWarning(
                "Could not retrieve manifest for {GameClientId}, falling back to default dependencies",
                gameClient.Id);

            // Fallback: Add game installation dependency based on game type
            var fallbackInstallId = GetFallbackInstallationId(installation, gameClient.GameType);
            if (!string.IsNullOrEmpty(fallbackInstallId))
            {
                enabledContentIds.Add(fallbackInstallId);
            }

            return enabledContentIds;
        }

        // Process each dependency from the manifest
        if (manifest.Dependencies is { Count: > 0 })
        {
            foreach (var dependency in manifest.Dependencies)
            {
                var resolvedId = await ResolveDependencyToContentIdAsync(dependency, installation, gameClient.GameType, cancellationToken);
                if (!string.IsNullOrEmpty(resolvedId) && !enabledContentIds.Contains(resolvedId))
                {
                    enabledContentIds.Add(resolvedId);
                    logger.LogDebug(
                        "Resolved dependency '{DependencyName}' to content ID: {ContentId}",
                        dependency.Name,
                        resolvedId);
                }
            }
        }
        else
        {
            logger.LogDebug(
                "Manifest {ManifestId} has no dependencies defined",
                manifest.Id.Value);

            // Fallback: Add game installation dependency based on game type
            var fallbackInstallId = GetFallbackInstallationId(installation, gameClient.GameType);
            if (!string.IsNullOrEmpty(fallbackInstallId))
            {
                enabledContentIds.Add(fallbackInstallId);
            }
        }

        return enabledContentIds;
    }

    /// <summary>
    /// Resolves a content dependency to an actual content ID by querying the manifest pool.
    /// </summary>
    private async Task<string?> ResolveDependencyToContentIdAsync(
        ContentDependency dependency,
        GameInstallation installation,
        GameType gameType,
        CancellationToken cancellationToken)
    {
        if (dependency.DependencyType == ContentType.GameInstallation)
        {
            return await ResolveGameInstallationDependencyAsync(dependency, installation, gameType, cancellationToken);
        }

        return await ResolveCatalogDependencyAsync(dependency, cancellationToken);
    }

    private async Task<string?> ResolveGameInstallationDependencyAsync(
        ContentDependency dependency,
        GameInstallation installation,
        GameType gameType,
        CancellationToken cancellationToken)
    {
        // For game installation dependencies, query the manifest pool for the actual manifest
        var targetGameType = dependency.CompatibleGameTypes?.FirstOrDefault() ?? gameType;

        // Find the base game client for the target game type to calculate version
        var baseGameClient = installation.AvailableGameClients
            .FirstOrDefault(c => c.GameType == targetGameType && IsStandardGameClient(c));

        if (baseGameClient == null)
        {
            logger.LogWarning(
                "Could not find base game client for {GameType} to resolve dependency {DependencyName}",
                targetGameType,
                dependency.Name);
            return null;
        }

        // Generate the expected GameInstallation manifest ID
        var version = GameVersionHelper.ResolveInstallationManifestVersion(baseGameClient.Version, baseGameClient.GameType);
        var expectedInstallId = ManifestIdGenerator.GenerateGameInstallationId(
            installation, targetGameType, version);

        // Verify this manifest actually exists in the pool
        var manifestResult = await manifestPool.GetManifestAsync(
            ManifestId.Create(expectedInstallId), cancellationToken);

        if (manifestResult.Success && manifestResult.Data != null)
        {
            logger.LogDebug(
                "Resolved GameInstallation dependency '{DependencyName}' to manifest ID: {ManifestId}",
                dependency.Name,
                expectedInstallId);
            return expectedInstallId;
        }

        logger.LogWarning(
            "GameInstallation manifest {ManifestId} for {GameType} not found in pool for dependency {DependencyName}",
            expectedInstallId,
            targetGameType,
            dependency.Name);
        return null;
    }

    private async Task<string?> ResolveCatalogDependencyAsync(
        ContentDependency dependency,
        CancellationToken cancellationToken)
    {
        // For non-installation dependencies (MapPack, Patches, etc.), verify against the manifest pool
        var exactResult = await manifestPool.GetManifestAsync(dependency.Id, cancellationToken);
        if (exactResult.Success && exactResult.Data != null)
        {
            return exactResult.Data.Id.Value;
        }

        // Fallback: search pool for a catalog-compatible manifest
        var allResult = await manifestPool.GetAllManifestsAsync(cancellationToken);
        if (allResult.Success && allResult.Data != null)
        {
            var compatible = allResult.Data.FirstOrDefault(m =>
                DependencyResolver.HasCompatibleCatalogIdentity(dependency.Id.Value, m.Id.Value));

            if (compatible != null)
            {
                logger.LogInformation(
                    "Resolved dependency '{DependencyName}' (ID: {DeclaredId}) to compatible pooled manifest {ResolvedId}",
                    dependency.Name,
                    dependency.Id.Value,
                    compatible.Id.Value);
                return compatible.Id.Value;
            }
        }

        // If not found in pool, return the declared ID directly as fallback
        return dependency.Id.Value;
    }

    private async Task<bool> ProfileExistsAsync(
        string profileName,
        string installationId,
        string gameClientId,
        CancellationToken cancellationToken)
    {
        var profilesResult = await profileManager.GetAllProfilesAsync(cancellationToken);
        if (!profilesResult.Success || profilesResult.Data == null)
        {
            return false;
        }

        var profileExists = profilesResult.Data.Any(p =>
            p.Name.Equals(profileName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(p.GameInstallationId, installationId, StringComparison.OrdinalIgnoreCase));

        if (profileExists)
        {
            return true;
        }

        return profilesResult.Data.Any(p =>
            p.Name.Equals(profileName, StringComparison.OrdinalIgnoreCase) &&
            p.GameClient != null &&
            string.Equals(p.GameClient.Id, gameClientId, StringComparison.OrdinalIgnoreCase));
    }
}
