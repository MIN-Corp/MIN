using System.Threading.Tasks;
using MIN.Desktop.Contracts.Interfaces;
using MIN.Desktop.ViewModels.Modals;
using MIN.DI.FeatureCollection;
using MIN.Helpers.Contracts.Texts;

namespace MIN.Desktop.Infrastructure.Services;

/// <inheritdoc cref="ITermsAcceptanceService"/>
public sealed class TermsAcceptanceService : ITermsAcceptanceService
{
    private readonly IDialogService dialogService;
    private readonly IMinFeatureCollection featureCollection;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="TermsAcceptanceService"/>
    /// </summary>
    public TermsAcceptanceService(IDialogService dialogService, IMinFeatureCollection featureCollection)
    {
        this.dialogService = dialogService;
        this.featureCollection = featureCollection;
    }

    /// <inheritdoc />
    public async Task<bool> EnsureAcceptedAsync()
    {
        var settings = featureCollection.Helper.SettingsProvider.GetSettings();

        if (settings.AcceptedTermsVersion >= TermsConditions.Version)
        {
            return true;
        }

        var result = await dialogService.ShowDialogAsync<TermsViewModel>();
        if (result! == false)
        {
            return false;
        }

        settings.AcceptedTermsVersion = TermsConditions.Version;
        await featureCollection.Helper.SettingsProvider.SaveSettings(settings);

        return true;
    }

    /// <inheritdoc />
    public Task ShowAsync()
        => dialogService.ShowDialogAsync<TermsViewModel>(vm => vm.IsReviewMode = true);
}
