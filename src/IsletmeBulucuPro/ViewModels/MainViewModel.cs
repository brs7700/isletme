using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using IsletmeBulucuPro.Models;
using IsletmeBulucuPro.Services;

namespace IsletmeBulucuPro.ViewModels;

public sealed class MainViewModel(IBusinessSearchService searchService) : INotifyPropertyChanged
{
    private string _query = "";
    private string _status = "Hazır · Demo sağlayıcı etkin";
    private CancellationTokenSource? _searchCancellation;
    public ObservableCollection<Business> Results { get; } = [];
    public string Query { get => _query; set { _query = value; OnPropertyChanged(); } }
    public string Status { get => _status; private set { _status = value; OnPropertyChanged(); } }
    public ICommand SearchCommand => new AsyncCommand(SearchAsync);
    public ICommand CancelCommand => new RelayCommand(() => _searchCancellation?.Cancel());
    private async Task SearchAsync()
    {
        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        _searchCancellation = new CancellationTokenSource();
        try
        {
            Status = "Aranıyor…";
            var found = await searchService.SearchAsync(new BusinessSearchQuery(Query), _searchCancellation.Token);
            Results.Clear();
            foreach (var business in found) Results.Add(business);
            Status = $"{Results.Count} sonuç · Örnek veriler";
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
