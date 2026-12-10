using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using IsletmeBulucuPro.Models;
using IsletmeBulucuPro.Services;

namespace IsletmeBulucuPro.ViewModels;

public sealed class MainViewModel(IEnumerable<IBusinessSearchService> providers, CrmViewModel crm) : INotifyPropertyChanged
{
    private readonly IReadOnlyList<IBusinessSearchService> _providers = providers.ToArray();
    private IBusinessSearchService? _selectedProvider;
    private string _query = "";
    private string _city = "İSTANBUL";
    private string _district = "";
    private string _sector = "";
    private string _apiKey = "";
    private bool _withoutWebsite;
    private bool _withPhone;
    private bool _withWebsite;
    private bool _showSettings;
    private bool _showCrm;
    private Business? _selectedBusiness;
    private string _connectionStatus = "Demo sağlayıcı · canlı API kapalı";
    private string? _nextPageToken;
    private bool _appendAcrossProviders;
    private readonly HashSet<string> _seen = [];
    private string _status = "Hazır · Demo sağlayıcı etkin";
    private CancellationTokenSource? _searchCancellation;
    private readonly ApiKeyVault _vault = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IsletmeBulucuPro", "places.key"));
    public ObservableCollection<Business> Results { get; } = [];
    public IReadOnlyList<IBusinessSearchService> Providers => _providers;
    public IBusinessSearchService SelectedProvider
    {
        get => _selectedProvider ??= _providers.First();
        set { _appendAcrossProviders = _selectedProvider is not null && _selectedProvider != value && Results.Count > 0; _selectedProvider = value; _nextPageToken = null; OnPropertyChanged(); OnPropertyChanged(nameof(Attribution)); OnPropertyChanged(nameof(HasNextPage)); Status = $"{value.DisplayName} seçildi · Ara ile sonuçlara ekleyin"; }
    }
    public string Attribution => SelectedProvider.Attribution;
    public ICommand TestConnectionCommand => new AsyncCommand(async () =>
    {
        try { Status = await SelectedProvider.TestConnectionAsync(CancellationToken.None) ? "Kaynağa bağlantı başarılı" : "Kaynağa erişilemiyor"; }
        catch (Exception) { Status = "Bağlantı testi başarısız"; }
    });
    public string Query { get => _query; set { _query = value; OnPropertyChanged(); } }
    public IReadOnlyList<string> Cities => TurkeyRegions.Cities;
    public IReadOnlyList<string> Districts => TurkeyRegions.Districts(City);
    public string City { get => _city; set { _city = value; District = ""; OnPropertyChanged(); OnPropertyChanged(nameof(Districts)); } }
    public string District { get => _district; set { _district = value; OnPropertyChanged(); } }
    public string Sector { get => _sector; set { _sector = value; OnPropertyChanged(); } }
    public string ApiKey { get => _apiKey; set { _apiKey = value; OnPropertyChanged(); } }
    public CrmViewModel Crm { get; } = crm;
    public Business? SelectedBusiness { get => _selectedBusiness; set { _selectedBusiness = value; OnPropertyChanged(); } }
    public bool ShowSettings { get => _showSettings; set { _showSettings = value; OnPropertyChanged(); OnPropertyChanged(nameof(ShowSearch)); } }
    public bool ShowCrm { get => _showCrm; set { _showCrm = value; OnPropertyChanged(); OnPropertyChanged(nameof(ShowSearch)); } }
    public bool ShowSearch => !ShowSettings && !ShowCrm;
    public string ConnectionStatus => _connectionStatus;
    public string QuotaStatus => "Günlük 0/30 · Aylık 0/900 (demo)";
    public int ResultCount => Results.Count;
    public bool HasNextPage => _nextPageToken is not null;
    public bool WithPhone { get => _withPhone; set { _withPhone = value; OnPropertyChanged(); } }
    public bool WithWebsite { get => _withWebsite; set { _withWebsite = value; OnPropertyChanged(); } }
    public bool WithoutWebsite { get => _withoutWebsite; set { _withoutWebsite = value; OnPropertyChanged(); } }
    public ICommand ShowSearchCommand => new RelayCommand(() => { ShowSettings = false; ShowCrm = false; });
    public ICommand ShowSettingsCommand => new RelayCommand(() => { ShowCrm = false; ShowSettings = true; });
    public ICommand ShowCrmCommand => new AsyncCommand(async () => { ShowSettings = false; ShowCrm = true; await Crm.RefreshAsync(); });
    public ICommand ImportBusinessCommand => new AsyncCommand(async () =>
    {
        if (SelectedBusiness is null) { Status = "Önce bir işletme seçin."; return; }
        await Crm.ImportAsync(SelectedBusiness, SelectedProvider);
        Status = Crm.Message;
    });
    public ICommand CrmRefreshCommand => new AsyncCommand(Crm.RefreshAsync);
    public ICommand CrmNewCommand => new RelayCommand(Crm.New);
    public ICommand CrmSaveCommand => new AsyncCommand(Crm.SaveAsync);
    public ICommand CrmDeleteCommand => new AsyncCommand(Crm.DeleteAsync);
    public ICommand CrmContactCommand => new AsyncCommand(Crm.AddContactAsync);
    public ICommand CrmAnalyzeCommand => new AsyncCommand(Crm.AnalyzeAsync);
    public ICommand ExportCsvCommand => new AsyncCommand(() => Crm.ExportAsync(false));
    public ICommand ExportXlsxCommand => new AsyncCommand(() => Crm.ExportAsync(true));
    public ICommand SaveKeyCommand => new RelayCommand(() => { try { _vault.Save(ApiKey); ApiKey = ""; Status = "API anahtarı Windows kasasında saklandı; canlı arama lisans doğrulamasına kadar kapalı."; } catch (Exception) { Status = "Anahtar saklanamadı."; } });
    public ICommand NextPageCommand => new AsyncCommand(() => SearchAsync(true));
    public string Status { get => _status; private set { _status = value; OnPropertyChanged(); } }
    public ICommand SearchCommand => new AsyncCommand(() => SearchAsync());
    public ICommand CancelCommand => new RelayCommand(() => _searchCancellation?.Cancel());
    private async Task SearchAsync(bool nextPage = false)
    {
        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        _searchCancellation = new CancellationTokenSource();
        try
        {
            if (!nextPage) { if (!_appendAcrossProviders) { Results.Clear(); _seen.Clear(); } _appendAcrossProviders = false; _nextPageToken = null; OnPropertyChanged(nameof(ResultCount)); OnPropertyChanged(nameof(HasNextPage)); }
            if (nextPage && _nextPageToken is null) { Status = "Başka sayfa yok."; return; }
            Status = "Aranıyor…";
            var page = await SelectedProvider.SearchAsync(new BusinessSearchQuery(City, District, Sector, Query, WithoutWebsite, _nextPageToken), _searchCancellation.Token);
            foreach (var business in page.Businesses) if ((!WithPhone || !string.IsNullOrWhiteSpace(business.Phone)) && (!WithWebsite || !string.IsNullOrWhiteSpace(business.Website)) && _seen.Add(BusinessIdentity.Key(business))) Results.Add(business);
            _nextPageToken = page.NextPageToken;
            OnPropertyChanged(nameof(ResultCount));
            OnPropertyChanged(nameof(HasNextPage));
            Status = $"{Results.Count} sonuç · {SelectedProvider.DisplayName}";
        }
        catch (OperationCanceledException) { Status = "Arama iptal edildi"; }
        catch (Exception) { Status = "Arama tamamlanamadı. Daha sonra tekrar deneyin."; }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
}

public sealed class RelayCommand(Action execute) : ICommand
{
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => execute();
}
public sealed class AsyncCommand(Func<Task> execute) : ICommand
{
    private bool _running;
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => !_running;
    public async void Execute(object? parameter)
    {
        if (_running) return;
        _running = true; CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        try { await execute(); }
        finally { _running = false; CanExecuteChanged?.Invoke(this, EventArgs.Empty); }
    }
}
