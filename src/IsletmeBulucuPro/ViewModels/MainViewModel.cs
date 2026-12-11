using System.Net.Http;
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
    private string _status = "Hazır · Demo sağlayıcı etkin";
    private CancellationTokenSource? _searchCancellation;
    private ICommand? _searchCommand;
    private ICommand? _nextPageCommand;
    private readonly ApiKeyVault _vault = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IsletmeBulucuPro", "places.key"));
    private readonly SavedSearchStore _savedStore = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IsletmeBulucuPro", "saved-searches.json"));
    private ObservableCollection<SavedSearch>? _savedSearches;
    private SavedSearch? _selectedSavedSearch;
    private string _savedSearchName = "";
    public Func<string, bool>? EmbeddedMapOpener { get; set; }
    public ObservableCollection<SavedSearch> SavedSearches => _savedSearches ??= new(_savedStore.Load());
    public SavedSearch? SelectedSavedSearch { get => _selectedSavedSearch; set { _selectedSavedSearch = value; if (value is not null) SavedSearchName = value.Name; OnPropertyChanged(); } }
    public string SavedSearchName { get => _savedSearchName; set { _savedSearchName = value; OnPropertyChanged(); } }
    private void ReloadSaved(IReadOnlyList<SavedSearch> list)
    {
        SavedSearches.Clear();
        foreach (var item in list) SavedSearches.Add(item);
    }
    public ICommand SaveSearchCommand => new RelayCommand(() =>
    {
        try
        {
            if (string.IsNullOrWhiteSpace(SavedSearchName)) { Status = "Kayıtlı arama için bir ad yazın."; return; }
            var name = SavedSearchName.Trim();
            ReloadSaved(_savedStore.Save(new SavedSearch(name, SelectedProvider.ProviderId, Query, City, District, Sector, WithPhone, WithWebsite, WithoutWebsite)));
            SelectedSavedSearch = SavedSearches.FirstOrDefault(x => x.Name == name);
            Status = $"“{name}” araması kaydedildi.";
        }
        catch (Exception e) { Status = $"Arama kaydedilemedi: {e.Message}"; }
    });
    public ICommand ApplySearchCommand => new RelayCommand(() =>
    {
        if (SelectedSavedSearch is not { } s) { Status = "Önce kayıtlı bir arama seçin."; return; }
        var provider = Providers.FirstOrDefault(p => p.ProviderId == s.ProviderId);
        if (provider is not null && !ReferenceEquals(provider, SelectedProvider)) SelectedProvider = provider;
        Query = s.Keyword; City = s.City; District = s.District; Sector = s.Sector;
        WithPhone = s.WithPhone; WithWebsite = s.WithWebsite; WithoutWebsite = s.WithoutWebsite;
        Status = $"“{s.Name}” uygulandı · Ara'ya basın.";
    });
    public ICommand DeleteSearchCommand => new RelayCommand(() =>
    {
        if (SelectedSavedSearch is not { } s) { Status = "Silinecek kayıtlı aramayı seçin."; return; }
        try { ReloadSaved(_savedStore.Delete(s.Name)); SelectedSavedSearch = null; SavedSearchName = ""; Status = $"“{s.Name}” silindi."; }
        catch (Exception e) { Status = $"Arama silinemedi: {e.Message}"; }
    });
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
    // City change clears extras: they belong to the previous city.
    public string City { get => _city; set { _city = value; District = ""; ExtraDistricts = ""; OnPropertyChanged(); OnPropertyChanged(nameof(Districts)); } }
    public string District { get => _district; set { _district = value; OnPropertyChanged(); } }
    private string _extraDistricts = "";
    public string ExtraDistricts { get => _extraDistricts; set { _extraDistricts = value; OnPropertyChanged(); } }
    public ICommand AllDistrictsCommand => new RelayCommand(() =>
    {
        ExtraDistricts = string.Join(", ", Districts.Where(d => !CrmSchema.TagComparer.Equals(d, District)));
        Status = $"{Districts.Count} ilçenin tümü seçildi. Google Maps Scraper ile her ilçe ayrı sürer; Durdur ile bırakabilirsiniz.";
    });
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
    private readonly List<RejectedResult> _clientRejected = [];
    public IReadOnlyList<RejectedResult> LastRejected { get; private set; } = [];
    public ICommand ShowRejectedCommand => new RelayCommand(() =>
    {
        if (LastRejected.Count == 0) { Status = "Elenen sonuç yok (ya da Google Maps Scraper araması yapılmadı)."; return; }
        IsletmeBulucuPro.Views.ToolWindows.ShowRejected(LastRejected);
    });
    public IReadOnlyList<Business> SelectedBusinesses { get; set; } = [];
    public ICommand ImportSelectedCommand => new AsyncCommand(async () =>
    {
        if (SelectedBusinesses.Count == 0) { Status = "Önce listeden işletme seçin veya Tümünü seç'e basın."; return; }
        Status = await Crm.ImportManyAsync(SelectedBusinesses.Select(b => (b, Providers.FirstOrDefault(p => p.ProviderId == b.SourceId))).ToArray());
    });
    public ICommand ShowMapCommand => new RelayCommand(() =>
    {
        var source = SelectedBusinesses.Count > 0 ? SelectedBusinesses : Results.ToArray();
        if (ResultsMapBuilder.CountMappable(source) == 0) { Status = "Haritada gösterilecek konum bilgisi olan sonuç yok."; return; }
        try
        {
            var path = Path.Combine(Path.GetTempPath(), "IsletmeBulucuPro-harita.html");
            File.WriteAllText(path, ResultsMapBuilder.BuildHtml(source), new System.Text.UTF8Encoding(false));
            var count = ResultsMapBuilder.CountMappable(source);
            if (EmbeddedMapOpener?.Invoke(path) == true) { Status = $"{count} işletme uygulama içi haritada (internet bağlantısı gerekir)."; return; }
            File.WriteAllText(path, ResultsMapBuilder.BuildHtml(source, osmTiles: false), new System.Text.UTF8Encoding(false));
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            Status = $"{count} işletme tarayıcıda açıldı (uygulama içi harita kullanılamadı; internet bağlantısı gerekir).";
        }
        catch (Exception e) { Status = $"Harita açılamadı: {e.Message}"; }
    });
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
    public ICommand CrmBulkStatusCommand => new AsyncCommand(() => Crm.BulkApplyAsync(true));
    public ICommand CrmBulkTagCommand => new AsyncCommand(() => Crm.BulkApplyAsync(false));
    public ICommand CrmWhatsAppCommand => new AsyncCommand(Crm.WhatsAppAsync);
    public ICommand CrmCallCommand => new AsyncCommand(Crm.CallAsync);
    public ICommand CrmAnalyzeSelectedCommand => new AsyncCommand(Crm.AnalyzeSelectedAsync);
    public ICommand BackupCommand => new AsyncCommand(Crm.BackupNowAsync);
    public ICommand RestoreCommand => new AsyncCommand(Crm.RestoreAsync);
    public ICommand CrmQueueCommand => new AsyncCommand(Crm.QueueNextAsync);
    public ICommand CrmRemind1Command => new AsyncCommand(() => Crm.SetReminderAsync(1));
    public ICommand CrmRemind3Command => new AsyncCommand(() => Crm.SetReminderAsync(3));
    public ICommand CrmRemind7Command => new AsyncCommand(() => Crm.SetReminderAsync(7));
    public ICommand CrmRemind14Command => new AsyncCommand(() => Crm.SetReminderAsync(14));
    public ICommand CrmOfferCommand => new AsyncCommand(Crm.OfferAsync);
    public ICommand CrmFindContactsCommand => new AsyncCommand(Crm.FindContactsAsync);
    public ICommand CrmHotLeadsCommand => new AsyncCommand(Crm.ShowHotLeadsAsync);
    public ICommand CrmDashboardCommand => new AsyncCommand(Crm.ShowDashboardAsync);
    public ICommand CrmCalendarCommand => new AsyncCommand(Crm.ShowCalendarAsync);
    public ICommand CrmDuplicatesCommand => new AsyncCommand(Crm.ShowDuplicatesAsync);
    public IReadOnlyList<SectorPack> SectorPackList => SectorPacks.All;
    private SectorPack? _selectedPack;
    public SectorPack? SelectedPack
    {
        get => _selectedPack;
        set { _selectedPack = value; if (value is not null) { Query = value.Keyword; Sector = value.Sector; Status = $"“{value.Name}” paketi uygulandı · il/ilçe seçip Ara'ya basın."; } OnPropertyChanged(); }
    }
    public ICommand CrmMarkVerifiedCommand => new AsyncCommand(() => Crm.MarkAsync("teyitli"));
    public ICommand CrmMarkClosedCommand => new AsyncCommand(() => Crm.MarkAsync("kapanmış"));
    public ICommand CrmImportCommand => new AsyncCommand(Crm.ImportFileAsync);
    public ICommand ExportCsvCommand => new AsyncCommand(() => Crm.ExportAsync(false));
    public ICommand ExportXlsxCommand => new AsyncCommand(() => Crm.ExportAsync(true));
    public ICommand SaveKeyCommand => new RelayCommand(() => { try { _vault.Save(ApiKey); ApiKey = ""; Status = "API anahtarı Windows kasasında saklandı; canlı arama lisans doğrulamasına kadar kapalı."; } catch (Exception) { Status = "Anahtar saklanamadı."; } });
    public ICommand NextPageCommand => _nextPageCommand ??= new AsyncCommand(() => SearchAsync(true));
    public string Status { get => _status; private set { _status = value; OnPropertyChanged(); } }
    public ICommand SearchCommand => _searchCommand ??= new AsyncCommand(() => SearchAsync());
    public ICommand CancelCommand => new RelayCommand(() => _searchCancellation?.Cancel());
    private async Task SearchAsync(bool nextPage = false)
    {
        if (nextPage && _searchCancellation is not null) return;
        _searchCancellation?.Cancel();
        var cancellation = new CancellationTokenSource();
        _searchCancellation = cancellation;
        try
        {
            if (!nextPage) { if (!_appendAcrossProviders) { Results.Clear(); } _appendAcrossProviders = false; _nextPageToken = null; OnPropertyChanged(nameof(ResultCount)); OnPropertyChanged(nameof(HasNextPage)); }
            if (nextPage && _nextPageToken is null) { Status = "Başka sayfa yok."; return; }
            Status = "Aranıyor…";
            Action<string>? scraperProgress = null;
            var scraper = SelectedProvider as GoogleMapsScraperImportService;
            if (scraper is not null)
            {
                scraperProgress = message => System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                { if (ReferenceEquals(_searchCancellation, cancellation)) Status = message; }));
                scraper.ProgressChanged += scraperProgress;
            }
            try
            {
            _clientRejected.Clear();
            var targets = nextPage ? [District] : SearchTargets.Build(City, District, ExtraDistricts);
            var countBefore = Results.Count;
            var rawTotal = 0;
            var rejectedAll = new List<RejectedResult>();
            BusinessSearchPage? page = null;
            for (var i = 0; i < targets.Count; i++)
            {
                if (targets.Count > 1) Status = $"Aranıyor: {targets[i]} ({i + 1}/{targets.Count})…";
                page = await SelectedProvider.SearchAsync(new BusinessSearchQuery(City, targets[i], Sector, Query, WithoutWebsite, i == 0 ? _nextPageToken : null), cancellation.Token);
                foreach (var business in page.Businesses)
                {
                    if (WithPhone && string.IsNullOrWhiteSpace(business.Phone)) { _clientRejected.Add(new RejectedResult(business.Name, business.Address, "Telefonu yok (\"Telefonu olan\" filtresi)", business.Phone, business.SourceUrl)); continue; }
                    if (WithWebsite && string.IsNullOrWhiteSpace(business.Website)) { _clientRejected.Add(new RejectedResult(business.Name, business.Address, "Web sitesi yok (\"Web sitesi olan\" filtresi)", business.Phone, business.SourceUrl)); continue; }
                    var existing = Results.FirstOrDefault(item => BusinessMerger.SameBusiness(item, business));
                    if (existing is null) Results.Add(business);
                    else Results[Results.IndexOf(existing)] = BusinessMerger.Merge(existing, business);
                }
                if (scraper is not null) { rawTotal += scraper.RawResultCount; rejectedAll.AddRange(scraper.Rejected); }
                OnPropertyChanged(nameof(ResultCount));
            }
            LastRejected = rejectedAll.Concat(_clientRejected).ToArray();
            _nextPageToken = targets.Count > 1 ? null : page?.NextPageToken;
            OnPropertyChanged(nameof(ResultCount));
            OnPropertyChanged(nameof(HasNextPage));
            var where = targets.Count > 1 ? $" · {targets.Count} ilçe" : "";
            Status = scraper is not null
                ? $"Ham {rawTotal} · Elenen {Math.Max(0, rawTotal - (Results.Count - countBefore))} · Tabloda {Results.Count}{where}" +
                  (Results.Count == 0 ? " · Sonuç bulunamadı" : "")
                : Results.Count == 0 ? "Sonuç bulunamadı. Bölge veya sektör filtresini değiştirin." :
                  $"{Results.Count} sonuç · {SelectedProvider.DisplayName}{where}";
            }
            finally { if (scraperProgress is not null && scraper is not null) scraper.ProgressChanged -= scraperProgress; }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            if (ReferenceEquals(_searchCancellation, cancellation)) Status = "Arama kullanıcı tarafından iptal edildi.";
        }
        catch (TimeoutException) { Status = "Kaynak zaman aşımına uğradı. Daha sonra tekrar deneyin."; }
        catch (HttpRequestException e) { Status = $"Kaynağa bağlanılamadı: {e.Message}"; }
        catch (Exception e) { Status = $"Arama başarısız: {e.Message}"; }
        finally
        {
            if (ReferenceEquals(_searchCancellation, cancellation)) _searchCancellation = null;
            cancellation.Dispose();
        }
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
