using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GenHub.Common.ViewModels;
using GenHub.Core.Constants;
using GenHub.Core.Extensions;
using GenHub.Core.Helpers;
using GenHub.Core.Interfaces.Common;
using GenHub.Core.Interfaces.GameProfiles;
using GenHub.Core.Interfaces.Notifications;
using GenHub.Core.Models.Content;
using GenHub.Core.Models.GameClients;
using GenHub.Core.Models.GameProfile;
using GenHub.Features.GameProfiles.Helpers;
using GenHub.Features.GameProfiles.Services;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GenHub.Features.GameProfiles.ViewModels;

/// <summary>
/// ViewModel for the rich pre-import profile inspection dialog window.
/// </summary>
[SuppressMessage("Minor Code Smell", "S2325:Methods and properties that don't access instance data should be static", Justification = "Mutates and accesses CommunityToolkit generated observable properties.")]
public sealed partial class ImportProfileInspectionViewModel(
    SharedProfileInspectionResult inspectionResult,
    IProfileSharingService profileSharingService,
    INotificationService? notificationService,
    ILogger<ImportProfileInspectionViewModel> logger,
    ILocalizationService? localizationService = null) : ObservableObject, IDisposable, IRequestCloseViewModel
{
    private readonly bool _guardsChecked = ValidateArguments(inspectionResult, profileSharingService, logger);
    private CancellationTokenSource? _importCts;
    private Task? _importTask;
    private bool _disposed;

    [ObservableProperty]
    private bool _hasExecutableWarnings = CalculateTotalExecutables(inspectionResult) > 0;

    [ObservableProperty]
    private int _totalExecutableFilesCount = CalculateTotalExecutables(inspectionResult);

    [ObservableProperty]
    private string _profileName = inspectionResult?.SuggestedProfileName ?? string.Empty;

    [ObservableProperty]
    private string _gameVersion = $"{inspectionResult?.ProfileMetadata.GameType} {inspectionResult?.ProfileMetadata.GameVersion}".Trim();

    [ObservableProperty]
    private string _publisher = ProfileSharingConstants.DefaultCommunityPublisherName;

    [ObservableProperty]
    private string _themeColor = inspectionResult != null
        ? ProfileThemeColorResolver.Resolve(CreatePreviewProfile(inspectionResult), ProfileAccentColor.Current)
        : ProfileSharingConstants.DefaultShareAccentColor;

    [ObservableProperty]
    private string? _coverPath = SanitizeArtworkPath(inspectionResult?.ProfileMetadata.CoverPath);

    [ObservableProperty]
    private string? _iconPath = SanitizeArtworkPath(inspectionResult?.ProfileMetadata.IconPath);

    [ObservableProperty]
    private string _commandLineArguments = inspectionResult?.ProfileMetadata.CommandLineArguments ?? string.Empty;

    [ObservableProperty]
    private bool _hasNameConflict = inspectionResult?.HasNameConflict == true;

    [ObservableProperty]
    private bool _hasValidGameInstallation = inspectionResult?.HasValidGameInstallation == true;

    [ObservableProperty]
    private SharedInstallationOption? _selectedInstallation = inspectionResult != null ? CreateSelectedInstallation(inspectionResult) : null;

    [ObservableProperty]
    private bool _includeGameSettings = true;

    [ObservableProperty]
    private bool _isImporting;

    [ObservableProperty]
    private int _importProgressPercentage;

    [ObservableProperty]
    private string _currentOperationName = string.Empty;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private ObservableCollection<SharedManifestItemViewModel> _manifests = new(
        inspectionResult?.Manifests.Select(m => new SharedManifestItemViewModel(m, localizationService, notificationService)) ?? []);

    [ObservableProperty]
    private ObservableCollection<SharedInstallationOption> _compatibleInstallations = inspectionResult != null ? CreateInstallationOptions(inspectionResult) : [];

    [ObservableProperty]
    private ObservableCollection<string> _securityWarnings = inspectionResult != null ? BuildSecurityWarnings(inspectionResult, CalculateTotalExecutables(inspectionResult), localizationService) : [];

    [ObservableProperty]
    private bool _hasSecurityWarnings = (inspectionResult?.SecurityWarnings.Count > 0) ||
                                        (inspectionResult?.SecurityWarningCodes.Count > 0) ||
                                        (inspectionResult != null && CalculateTotalExecutables(inspectionResult) > 0) ||
                                        ((inspectionResult?.MissingManifestCount ?? 0) > 0 && (inspectionResult?.TotalDownloadBytesRequired ?? 0) == 0);

    [ObservableProperty]
    private long _totalDownloadBytesRequired = inspectionResult?.TotalDownloadBytesRequired ?? 0;

    [ObservableProperty]
    private string _formattedTotalDownloadSize = ByteFormatHelper.FormatBytes(inspectionResult?.TotalDownloadBytesRequired ?? 0);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMissingDownloads))]
    private int _missingManifestCount = inspectionResult?.MissingManifestCount ?? 0;

    [ObservableProperty]
    private int _cachedManifestCount = inspectionResult?.CachedManifestCount ?? 0;

    [ObservableProperty]
    private string _actionButtonText = DetermineInitialActionButtonText(inspectionResult, localizationService);

    /// <summary>
    /// Gets a value indicating whether there are dependencies that need to be downloaded.
    /// </summary>
    public bool HasMissingDownloads => MissingManifestCount > 0;

    /// <summary>
    /// Event triggered when the dialog requests to close.
    /// </summary>
    public event EventHandler? RequestClose;

    /// <summary>
    /// Releases unmanaged and managed resources used by the view model.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        var cts = _importCts;
        _importCts = null;
        if (cts != null)
        {
            try
            {
                cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // CancellationTokenSource was already disposed during cancellation.
            }

            _ = Task.Run(
                async () =>
                {
                    try
                    {
                        if (_importTask != null)
                        {
                            await _importTask.ConfigureAwait(false);
                        }
                    }
                    catch (Exception ex)
                    {
                        logger.LogDebug(ex, "Suppressed exception while awaiting cancelled import task during disposal.");
                    }
                    finally
                    {
                        cts.Dispose();
                    }
                },
                CancellationToken.None);
        }

        GC.SuppressFinalize(this);
    }

    private static string DetermineInitialActionButtonText(SharedProfileInspectionResult? result, ILocalizationService? locService = null)
    {
        if ((result?.TotalDownloadBytesRequired ?? 0) > 0)
        {
            var formattedBytes = ByteFormatHelper.FormatBytes(result!.TotalDownloadBytesRequired);
            var format = locService?.GetString("GameProfiles.ImportInspection.Button.ImportAndDownloadSize") ?? "Import & Download ({0})";
            return string.Format(System.Globalization.CultureInfo.CurrentCulture, format, formattedBytes);
        }

        if (result?.Manifests.Any(m => !m.IsCachedLocally && !ProfileSharingService.CannotBeAcquired(m)) == true)
        {
            return locService?.GetString("GameProfiles.ImportInspection.Button.ImportAndDownload") ?? "Import & Download";
        }

        return locService?.GetString("GameProfiles.ImportInspection.Button.ImportProfile") ?? "Import Profile";
    }

    private static bool ValidateArguments(
        SharedProfileInspectionResult inspectionResult,
        IProfileSharingService profileSharingService,
        ILogger<ImportProfileInspectionViewModel> logger)
    {
        ArgumentNullException.ThrowIfNull(inspectionResult);
        ArgumentNullException.ThrowIfNull(profileSharingService);
        ArgumentNullException.ThrowIfNull(logger);
        return true;
    }

    private static string? SanitizeArtworkPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        string trimmed = path.Trim();

        // Built-in assets and Avalonia resources are safe and portable across all GenHub installations
        if (trimmed.StartsWith("avares://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("/Assets/", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        if (Path.IsPathRooted(trimmed) || trimmed.StartsWith(@"\", StringComparison.Ordinal) ||
            trimmed.Contains("://", StringComparison.Ordinal) || trimmed.Contains("..", StringComparison.Ordinal))
        {
            return null;
        }

        return trimmed;
    }

    private static GameProfile CreatePreviewProfile(SharedProfileInspectionResult result)
    {
        var metadata = result.ProfileMetadata;
        var clientManifest = result.Manifests.FirstOrDefault(m =>
            string.Equals(m.ManifestId, metadata.GameClientManifestId, StringComparison.OrdinalIgnoreCase));

        return new GameProfile
        {
            Name = metadata.Name,
            ThemeColor = metadata.ThemeColor,
            GameClient = string.IsNullOrEmpty(metadata.GameClientManifestId)
                ? null
                : new GameClient
                {
                    Id = metadata.GameClientManifestId,
                    Name = clientManifest?.DisplayName ?? string.Empty,
                    PublisherType = clientManifest?.PublisherType,
                    GameType = metadata.GameType,
                },
            EnabledContentIds = [.. result.Manifests.Select(m => m.ManifestId)],
        };
    }

    private static int CalculateTotalExecutables(SharedProfileInspectionResult result) =>
        result.Manifests.Sum(m => m.Files?.Count(ManifestHelper.IsExecutableFile) ?? 0);

    private static ObservableCollection<SharedInstallationOption> CreateInstallationOptions(SharedProfileInspectionResult inspection) =>
        new(inspection.CompatibleInstallations.Select(i => new SharedInstallationOption
        {
            Id = i.Id,
            DisplayName = $"{i.InstallationType} ({i.InstallationPath})",
            InstallationPath = i.InstallationPath,
        }));

    private static SharedInstallationOption? CreateSelectedInstallation(SharedProfileInspectionResult inspection)
    {
        var matched = inspection.CompatibleInstallations.FirstOrDefault(i => i.Id == inspection.MatchedGameInstallationId)
            ?? inspection.CompatibleInstallations.FirstOrDefault();

        return matched == null
            ? null
            : new SharedInstallationOption
            {
                Id = matched.Id,
                DisplayName = $"{matched.InstallationType} ({matched.InstallationPath})",
                InstallationPath = matched.InstallationPath,
            };
    }

    private static ObservableCollection<string> BuildSecurityWarnings(
        SharedProfileInspectionResult result,
        int totalExecutables,
        ILocalizationService? localizationService)
    {
        var warnings = new List<string>();

        if (result.SecurityWarningCodes is { Count: > 0 } codes)
        {
            AddWarningsFromCodes(warnings, codes, result, localizationService);
        }
        else
        {
            AddWarningsFromRawStrings(warnings, result.SecurityWarnings, localizationService);
        }

        AddExecutableWarnings(warnings, totalExecutables, localizationService);
        AddMissingSizeWarnings(warnings, result, localizationService);

        return new ObservableCollection<string>(warnings);
    }

    private static void AddWarningsFromCodes(
        List<string> warnings,
        IReadOnlyList<ProfileSecurityWarningCode> codes,
        SharedProfileInspectionResult result,
        ILocalizationService? localizationService)
    {
        var addedMissingDownloadSources = false;
        var addedOtherPlatformWarnings = false;
        var addedPlatformResolutionWarnings = false;
        foreach (var code in codes)
        {
            if (code == ProfileSecurityWarningCode.MissingDownloadSource)
            {
                if (!addedMissingDownloadSources)
                {
                    addedMissingDownloadSources = true;
                    AddMissingDownloadSourceWarnings(warnings, result, localizationService);
                }

                continue;
            }

            if (code == ProfileSecurityWarningCode.RequiresPlatformResolution)
            {
                if (!addedPlatformResolutionWarnings)
                {
                    addedPlatformResolutionWarnings = true;
                    AddManifestWarningsOrGeneric(
                        warnings,
                        result.Manifests
                            .Where(ProfileSharingService.RequiresPlatformResolution)
                            .Select(manifest => ProfileSharingService.FormatPlatformResolution(manifest, localizationService)),
                        localizationService.GetLocalizedString(ProfileSharingConstants.PlatformResolutionGenericWarningKey, ProfileSharingConstants.PlatformResolutionGenericWarning));
                }

                continue;
            }

            if (code == ProfileSecurityWarningCode.BuiltForOtherPlatform)
            {
                if (!addedOtherPlatformWarnings)
                {
                    addedOtherPlatformWarnings = true;
                    AddManifestWarningsOrGeneric(
                        warnings,
                        result.Manifests
                            .Where(ProfileSharingService.IsLocalBuiltForOtherPlatform)
                            .Select(manifest => ProfileSharingService.FormatBuiltForOtherPlatform(manifest, localizationService)),
                        localizationService.GetLocalizedString(ProfileSharingConstants.BuiltForOtherPlatformGenericWarningKey, ProfileSharingConstants.BuiltForOtherPlatformGenericWarning));
                }

                continue;
            }

            var localized = ResolveWarningCodeText(code, localizationService);
            if (!string.IsNullOrWhiteSpace(localized))
            {
                warnings.Add(localized);
            }
        }
    }

    private static void AddManifestWarningsOrGeneric(List<string> warnings, IEnumerable<string> manifestWarnings, string genericWarning)
    {
        var count = warnings.Count;
        warnings.AddRange(manifestWarnings);
        if (warnings.Count == count)
        {
            warnings.Add(genericWarning);
        }
    }

    private static void AddMissingDownloadSourceWarnings(
        List<string> warnings,
        SharedProfileInspectionResult result,
        ILocalizationService? localizationService)
    {
        var uncachedSourceless = result.Manifests
            .Where(ProfileSharingService.HasNoDownloadSource)
            .ToList();

        if (uncachedSourceless.Count > 0)
        {
            var format = localizationService?.GetString("GameProfiles.ImportInspection.Warning.MissingDownloadSource")
                ?? "Component '{0}' is not cached locally and has no download source. It cannot be acquired.";
            var unknownComponent = localizationService?.GetString("GameProfiles.ImportInspection.UnknownComponent") ?? "Unknown";

            warnings.AddRange(uncachedSourceless.Select(manifest =>
                string.Format(
                    System.Globalization.CultureInfo.CurrentCulture,
                    format,
                    !string.IsNullOrWhiteSpace(manifest.DisplayName) ? manifest.DisplayName : unknownComponent)));
        }
        else
        {
            var genericWarning = localizationService?.GetString("GameProfiles.ImportInspection.Warning.MissingDownloadSourceGeneric")
                ?? "One or more required components are not cached locally and have no download source. They cannot be acquired.";
            warnings.Add(genericWarning);
        }
    }

    private static string? ResolveWarningCodeText(
        ProfileSecurityWarningCode code,
        ILocalizationService? localizationService)
    {
        return code switch
        {
            ProfileSecurityWarningCode.SanitizedShellCharacters =>
                localizationService?.GetString("GameProfiles.ImportInspection.Warning.SanitizedShellCharacters")
                ?? ProfileSharingCompressionHelper.ShellCharactersWarning,
            ProfileSecurityWarningCode.SanitizedQuotesOrPercent =>
                localizationService?.GetString("GameProfiles.ImportInspection.Warning.SanitizedQuotesOrPercent")
                ?? ProfileSharingCompressionHelper.QuotesOrPercentWarning,
            ProfileSecurityWarningCode.SanitizedControlCharacters =>
                localizationService?.GetString("GameProfiles.ImportInspection.Warning.SanitizedControlCharacters")
                ?? ProfileSharingCompressionHelper.ControlCharactersWarning,
            _ => null,
        };
    }

    private static void AddWarningsFromRawStrings(
        List<string> warnings,
        IReadOnlyList<string> rawWarnings,
        ILocalizationService? localizationService)
    {
        foreach (var warning in rawWarnings)
        {
            if (warning.StartsWith("Disallowed special command characters", StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add(localizationService?.GetString("GameProfiles.ImportInspection.Warning.SanitizedShellCharacters") ?? warning);
            }
            else if (warning.StartsWith("Quote and percent characters were removed", StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add(localizationService?.GetString("GameProfiles.ImportInspection.Warning.SanitizedQuotesOrPercent") ?? warning);
            }
            else if (warning.StartsWith("Control characters were removed", StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add(localizationService?.GetString("GameProfiles.ImportInspection.Warning.SanitizedControlCharacters") ?? warning);
            }
            else
            {
                warnings.Add(warning);
            }
        }
    }

    private static void AddExecutableWarnings(
        List<string> warnings,
        int totalExecutables,
        ILocalizationService? localizationService)
    {
        if (totalExecutables <= 0)
        {
            return;
        }

        var extList = string.Join(", ", ProfileSharingConstants.ExecutableFileExtensions);
        var format = localizationService?.GetString("GameProfiles.ImportInspection.Warning.ExecutablesDetected")
            ?? "Executable binaries detected ({0} file(s) ending in {1}). Ensure you trust the author before running.";
        warnings.Insert(0, string.Format(System.Globalization.CultureInfo.CurrentCulture, format, totalExecutables, extList));
    }

    private static void AddMissingSizeWarnings(
        List<string> warnings,
        SharedProfileInspectionResult result,
        ILocalizationService? localizationService)
    {
        if (result.TotalDownloadBytesRequired == 0 && result.Manifests.Any(m => !m.IsCachedLocally && !ProfileSharingService.CannotBeAcquired(m)))
        {
            var msg = localizationService?.GetString("GameProfiles.ImportInspection.Warning.MissingSizes")
                ?? "Some required dependencies do not report an exact download size. Additional downloads will occur during import.";
            warnings.Add(msg);
        }
    }

    [RelayCommand]
    private async Task ConfirmImportAsync()
    {
        if (_disposed || IsImporting)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(ProfileName))
        {
            var errorMsg = localizationService?.GetString("GameProfiles.ImportInspection.Error.EmptyName") ?? "Profile name cannot be empty.";
            SetError(errorMsg);
            return;
        }

        if (ProfileName.Trim().Length > ProfileSharingConstants.MaxProfileNameLength)
        {
            var errorFormat = localizationService?.GetString("GameProfiles.ImportInspection.Error.NameTooLong") ?? "Profile name cannot exceed {0} characters.";
            SetError(string.Format(System.Globalization.CultureInfo.CurrentCulture, errorFormat, ProfileSharingConstants.MaxProfileNameLength));
            return;
        }

        if (SelectedInstallation == null)
        {
            var errorMsg = localizationService?.GetString("GameProfiles.ImportInspection.Error.SelectInstallation") ?? "Please select a valid game installation.";
            SetError(errorMsg);
            return;
        }

        CancellationTokenSource? cts = null;
        try
        {
            IsImporting = true;
            HasError = false;
            ErrorMessage = string.Empty;
            CurrentOperationName = localizationService?.GetString("GameProfiles.ImportInspection.Status.StartingImport") ?? "Starting import...";
            ImportProgressPercentage = 0;

            _importCts = new CancellationTokenSource();
            cts = _importCts;

            var defaultProcessing = localizationService?.GetString("GameProfiles.ImportInspection.Status.ProcessingContent") ?? "Processing content...";
            var progress = new Progress<ContentAcquisitionProgress>(p =>
            {
                ImportProgressPercentage = (int)Math.Round(p.ProgressPercentage);
                CurrentOperationName = p.CurrentOperation ?? defaultProcessing;
            });

            var request = new SharedProfileImportRequest
            {
                Package = inspectionResult.Package,
                ProfileName = ProfileName.Trim(),
                GameInstallationId = SelectedInstallation.Id,
                WorkspaceStrategy = inspectionResult.ProfileMetadata.WorkspaceStrategy,
                IncludeGameSettings = IncludeGameSettings,
            };

            var importTask = profileSharingService.ImportSharedProfileAsync(request, progress, cts.Token);
            _importTask = importTask;
            var result = await importTask;

            if (result.Success && result.Data != null)
            {
                logger.LogInformation("Profile {ProfileName} imported successfully.", ProfileName);
                var successTitle = localizationService?.GetString("GameProfiles.ImportInspection.Notification.ImportSuccessTitle") ?? "Profile Imported";
                var successMessageFormat = localizationService?.GetString("GameProfiles.ImportInspection.Notification.ImportSuccess") ?? "Successfully imported '{0}'.";
                notificationService?.ShowSuccess(successTitle, string.Format(System.Globalization.CultureInfo.CurrentCulture, successMessageFormat, ProfileName));
                RequestClose?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                var fallbackError = localizationService?.GetString("GameProfiles.ImportInspection.Error.ImportFailedDefault") ?? "Failed to import profile.";
                SetError(result.FirstError ?? fallbackError);
            }
        }
        catch (OperationCanceledException ex) when (cts is { IsCancellationRequested: false })
        {
            logger.LogError(ex, "Profile import timed out.");
            var timeoutMsg = localizationService?.GetString("GameProfiles.ImportInspection.Error.ImportTimeout") ?? "Profile import timed out. Please check your connection and try again.";
            SetError(timeoutMsg);
        }
        catch (OperationCanceledException ex)
        {
            logger.LogInformation(ex, "Profile import was cancelled by user.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error during shared profile import.");
            var errorFormat = localizationService?.GetString("GameProfiles.ImportInspection.Error.ImportFailed") ?? "Import failed: {0}";
            SetError(string.Format(System.Globalization.CultureInfo.CurrentCulture, errorFormat, ex.Message));
        }
        finally
        {
            IsImporting = false;
            if (_importCts != null)
            {
                _importCts.Dispose();
                _importCts = null;
            }
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        _importCts?.Cancel();
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    private void SetError(string message)
    {
        ErrorMessage = message;
        HasError = true;
        var errorTitle = localizationService?.GetString("GameProfiles.ImportInspection.Notification.ImportFailedTitle") ?? "Profile Import Failed";
        notificationService?.ShowError(errorTitle, message);
    }
}
