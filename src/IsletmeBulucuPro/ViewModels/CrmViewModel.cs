using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.IO;
using Microsoft.Win32;
using IsletmeBulucuPro.Models;
using IsletmeBulucuPro.Services;

namespace IsletmeBulucuPro.ViewModels;

public sealed class CrmViewModel(CrmService crm, CustomerExportService exporter, WebsiteAnalyzer analyzer, BackupService backup) : INotifyPropertyChanged
{
    private Customer _editor = new();
    private Customer? _selectedCustomer;
    private string _message = "Müşteri kayıtları yükleniyor";
    private string _contactNote = "";
    private string _filterSector = "";
    private string _filterDistrict = "";
    private CustomerStatus? _filterStatus;
    private DateTime? _filterFrom;
    private DateTime? _filterTo;
    private string _filterTag = "";
    private CustomerStatus? _bulkStatus;
    private string _bulkTag = "";
    private WebsiteAudit? _lastAudit;
    public ObservableCollection<Customer> Customers { get; } = [];
    public ObservableCollection<ContactEvent> History { get; } = [];
    public IReadOnlyList<CustomerStatus> Statuses { get; } = Enum.GetValues<CustomerStatus>();
    public Customer Editor { get => _editor; set { _editor = value; Changed(); } }
    public Customer? SelectedCustomer
    {
        get => _selectedCustomer;
        set
        {
            _selectedCustomer = value;
            Editor = value is null ? new() : new Customer
            {
                Id = value.Id, Name = value.Name, Phone = value.Phone, Sector = value.Sector,
                District = value.District, Address = value.Address, Website = value.Website, Notes = value.Notes,
                Status = value.Status, ReminderUtc = value.ReminderUtc, CreatedUtc = value.CreatedUtc,
                SourceId = value.SourceId, CanExport = value.CanExport, Tags = value.Tags
            };
            Changed();
            _ = LoadHistoryAsync();
        }
    }
    public string Message { get => _message; private set { _message = value; Changed(); } }
    public string ContactNote { get => _contactNote; set { _contactNote = value; Changed(); } }
    public string FilterSector { get => _filterSector; set { _filterSector = value; Changed(); } }
    public string FilterDistrict { get => _filterDistrict; set { _filterDistrict = value; Changed(); } }
    public CustomerStatus? FilterStatus { get => _filterStatus; set { _filterStatus = value; Changed(); } }
    public IReadOnlyList<int> SelectedIds { get; set; } = [];
    public CustomerStatus? BulkStatus { get => _bulkStatus; set { _bulkStatus = value; Changed(); } }
    public string BulkTag { get => _bulkTag; set { _bulkTag = value; Changed(); } }
    public string FilterTag { get => _filterTag; set { _filterTag = value; Changed(); } }
    public DateTime? FilterFrom { get => _filterFrom; set { _filterFrom = value; Changed(); } }
    public DateTime? FilterTo { get => _filterTo; set { _filterTo = value; Changed(); } }
    public WebsiteAudit? LastAudit { get => _lastAudit; private set { _lastAudit = value; Changed(); } }
    private CustomerFilter CurrentFilter => new(FilterFrom, FilterTo, FilterSector, FilterDistrict, FilterStatus, FilterTag);

    public async Task RefreshAsync()
    {
        try
        {
            Customers.Clear();
            foreach (var customer in await crm.ListAsync(CurrentFilter)) Customers.Add(customer);
            Message = $"{Customers.Count} müşteri" + await SummaryTextAsync();
        }
        catch (Exception e) { Message = e.Message; }
    }
    private async Task<string> SummaryTextAsync()
    {
        try
        {
            var summary = await crm.SummaryAsync();
            var parts = new List<string>();
            if (summary.Overdue > 0) parts.Add($"⚠ {summary.Overdue} geciken hatırlatma");
            if (summary.DueToday > 0) parts.Add($"{summary.DueToday} hatırlatma bugün");
            var funnel = string.Join(", ", Statuses.Where(summary.ByStatus.ContainsKey).Select(x => $"{x} {summary.ByStatus[x]}"));
            if (funnel.Length > 0) parts.Add(funnel);
            return parts.Count == 0 ? "" : " · " + string.Join(" · ", parts);
        }
        catch { return ""; }
    }
    public async Task SaveAsync()
    {
        try { await crm.SaveAsync(Editor); SelectedCustomer = null; await RefreshAsync(); Message = "Müşteri kaydedildi."; }
        catch (Exception e) { Message = e.Message; }
    }
    public async Task DeleteAsync()
    {
        if (SelectedCustomer is null) { Message = "Silinecek müşteriyi seçin."; return; }
        if (System.Windows.MessageBox.Show($"{SelectedCustomer.Name} silinsin mi?", "Müşteri silme", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning) != System.Windows.MessageBoxResult.Yes) return;
        try { await crm.DeleteAsync(SelectedCustomer.Id); SelectedCustomer = null; await RefreshAsync(); Message = "Müşteri silindi."; }
        catch (Exception e) { Message = e.Message; }
    }
    public void New() => SelectedCustomer = null;
    public async Task AddContactAsync()
    {
        if (SelectedCustomer is null) { Message = "Önce kayıtlı bir müşteri seçin."; return; }
        try { await crm.AddContactAsync(SelectedCustomer.Id, ContactNote); ContactNote = ""; await LoadHistoryAsync(); Message = "Görüşme kaydedildi."; }
        catch (Exception e) { Message = e.Message; }
    }
    private async Task LoadHistoryAsync()
    {
        History.Clear();
        LastAudit = null;
        if (SelectedCustomer is null) return;
        try
        {
            foreach (var item in await crm.HistoryAsync(SelectedCustomer.Id)) History.Add(item);
            LastAudit = await crm.LatestAuditAsync(SelectedCustomer.Id);
        }
        catch (Exception e) { Message = e.Message; }
    }
    public async Task AnalyzeAsync()
    {
        if (SelectedCustomer is null) { Message = "Önce kayıtlı bir müşteri seçin."; return; }
        try
        {
            LastAudit = await analyzer.AnalyzeAsync(SelectedCustomer.Id, Editor.Website);
            await crm.AddAuditAsync(LastAudit);
            Message = LastAudit.Summary;
        }
        catch (Exception e) { Message = $"Analiz başarısız: {e.Message}"; }
    }
    public IReadOnlyList<string> TemplateNames { get; } = ContactLinks.Templates.Select(t => t.Name).ToArray();
    private string _selectedTemplate = ContactLinks.Templates[0].Name;
    public string SelectedTemplate { get => _selectedTemplate; set { _selectedTemplate = value; Changed(); } }
    private static void Open(string url) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
    public async Task WhatsAppAsync()
    {
        if (SelectedCustomer is null) { Message = "Önce kayıtlı bir müşteri seçin."; return; }
        var text = ContactLinks.Fill(ContactLinks.Templates.First(t => t.Name == SelectedTemplate).Text, SelectedCustomer.Name);
        var url = ContactLinks.WhatsAppUrl(SelectedCustomer.Phone, text);
        if (url is null) { Message = "Geçerli bir telefon numarası yok."; return; }
        try { Open(url); await crm.AddContactAsync(SelectedCustomer.Id, $"WhatsApp mesajı hazırlandı ({SelectedTemplate})"); await RefreshHistoryAsync(); Message = "WhatsApp açıldı."; }
        catch (Exception e) { Message = $"WhatsApp açılamadı: {e.Message}"; }
    }
    public async Task CallAsync()
    {
        if (SelectedCustomer is null) { Message = "Önce kayıtlı bir müşteri seçin."; return; }
        var url = ContactLinks.TelUrl(SelectedCustomer.Phone);
        if (url is null) { Message = "Geçerli bir telefon numarası yok."; return; }
        try { Open(url); await crm.AddContactAsync(SelectedCustomer.Id, "Arama başlatıldı"); await RefreshHistoryAsync(); }
        catch (Exception e) { Message = $"Arama başlatılamadı: {e.Message}"; }
    }
    private Task RefreshHistoryAsync() => LoadHistoryAsync();
    public async Task AnalyzeSelectedAsync()
    {
        var targets = Customers.Where(c => SelectedIds.Contains(c.Id) && !string.IsNullOrWhiteSpace(c.Website)).ToArray();
        if (targets.Length == 0) { Message = "Seçili müşterilerin web sitesi yok."; return; }
        int done = 0, failed = 0, scoreSum = 0;
        foreach (var customer in targets)
        {
            Message = $"Web analizi {done + failed + 1}/{targets.Length}: {customer.Name}";
            try
            {
                var audit = await analyzer.AnalyzeAsync(customer.Id, customer.Website);
                await crm.AddAuditAsync(audit);
                scoreSum += audit.Score; done++;
            }
            catch (Exception) { failed++; }
        }
        Message = $"Analiz bitti: {done} site" + (done > 0 ? $", ortalama puan {scoreSum / done}/100" : "") + (failed > 0 ? $", {failed} başarısız" : "") + ".";
    }
    public async Task BackupNowAsync()
    {
        var dialog = new SaveFileDialog { Filter = "Yedek dosyası (*.zip)|*.zip", FileName = $"isletme-yedek-{DateTime.Now:yyyyMMdd-HHmm}.zip" };
        if (dialog.ShowDialog() != true) return;
        try { await backup.BackupAsync(dialog.FileName); BackupMessage = "Yedek alındı."; }
        catch (Exception e) { BackupMessage = $"Yedekleme başarısız: {e.Message}"; }
    }
    public Task RestoreAsync()
    {
        var dialog = new OpenFileDialog { Filter = "Yedek dosyası (*.zip)|*.zip" };
        if (dialog.ShowDialog() != true) return Task.CompletedTask;
        if (System.Windows.MessageBox.Show("Mevcut müşteri verisi yedekle değiştirilecek (eski dosya .before-restore olarak saklanır). Devam edilsin mi?", "Geri yükleme",
                System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning) != System.Windows.MessageBoxResult.Yes) return Task.CompletedTask;
        try { backup.Restore(dialog.FileName); BackupMessage = "Geri yüklendi. Değişikliklerin görünmesi için uygulamayı kapatıp yeniden açın."; }
        catch (Exception e) { BackupMessage = $"Geri yükleme başarısız: {e.Message}"; }
        return Task.CompletedTask;
    }
    private string _backupMessage = "";
    public string BackupMessage { get => _backupMessage; private set { _backupMessage = value; Changed(); } }
    private List<Customer>? _queue;
    private int _queueIndex;
    public async Task QueueNextAsync()
    {
        if (_queue is null || _queueIndex >= _queue.Count)
        {
            var ids = SelectedIds.ToHashSet();
            _queue = Customers.Where(c => ids.Contains(c.Id) && ContactLinks.NormalizePhone(c.Phone).Length > 0).ToList();
            _queueIndex = 0;
            if (_queue.Count == 0) { _queue = null; Message = "Önce listeden telefonu olan müşterileri seçin."; return; }
        }
        var customer = _queue[_queueIndex++];
        var text = ContactLinks.Fill(ContactLinks.Templates.First(t => t.Name == SelectedTemplate).Text, customer.Name);
        var url = ContactLinks.WhatsAppUrl(customer.Phone, text)!;
        var finished = _queueIndex >= _queue.Count;
        var progress = $"{_queueIndex}/{_queue.Count}";
        try
        {
            Open(url);
            await crm.AddContactAsync(customer.Id, $"WhatsApp mesajı hazırlandı ({SelectedTemplate})");
            if (finished) _queue = null;
            Message = $"Kuyruk {progress}: {customer.Name} için WhatsApp açıldı. Mesajı kendiniz gönderin." + (finished ? " Kuyruk bitti." : " Sıradaki için düğmeye tekrar basın.");
        }
        catch (Exception e) { _queue = null; Message = $"Kuyruk durdu: {e.Message}"; }
    }
    public async Task SetReminderAsync(int days)
    {
        if (SelectedCustomer is null) { Message = "Önce kayıtlı bir müşteri seçin."; return; }
        try
        {
            var id = SelectedCustomer.Id;
            Editor.ReminderUtc = DateTime.Today.AddDays(days);
            await crm.SaveAsync(Editor);
            await RefreshAsync();
            SelectedCustomer = Customers.FirstOrDefault(x => x.Id == id);
            Message = $"Hatırlatma {DateTime.Today.AddDays(days):dd.MM.yyyy} tarihine ayarlandı.";
        }
        catch (Exception e) { Message = e.Message; }
    }
    public async Task OfferAsync()
    {
        if (SelectedCustomer is null) { Message = "Önce kayıtlı bir müşteri seçin."; return; }
        try
        {
            var audit = LastAudit ?? await crm.LatestAuditAsync(SelectedCustomer.Id);
            var path = Path.Combine(Path.GetTempPath(), $"Teklif-{Guid.NewGuid():N}.html");
            await File.WriteAllTextAsync(path, OfferBuilder.BuildHtml(SelectedCustomer, audit), new System.Text.UTF8Encoding(false));
            Open(path);
            Message = "Teklif tarayıcıda açıldı. Yazdır (Ctrl+P) ile PDF olarak kaydedebilirsiniz.";
        }
        catch (Exception e) { Message = $"Teklif hazırlanamadı: {e.Message}"; }
    }
    public async Task FindContactsAsync()
    {
        if (SelectedCustomer is null) { Message = "Önce kayıtlı bir müşteri seçin."; return; }
        if (string.IsNullOrWhiteSpace(Editor.Website)) { Message = "Müşterinin web sitesi yok."; return; }
        try
        {
            var found = await analyzer.FindContactsAsync(Editor.Website);
            var lines = found.Emails.Select(x => "E-posta: " + x).Concat(found.Socials.Select(x => "Sosyal: " + x))
                .Where(line => !Editor.Notes.Contains(line, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (lines.Length == 0) { Message = "Yeni e-posta veya sosyal medya bağlantısı bulunamadı."; return; }
            var id = SelectedCustomer.Id;
            Editor.Notes = string.IsNullOrWhiteSpace(Editor.Notes) ? string.Join("\n", lines) : Editor.Notes + "\n" + string.Join("\n", lines);
            await crm.SaveAsync(Editor);
            await RefreshAsync();
            SelectedCustomer = Customers.FirstOrDefault(x => x.Id == id);
            Message = $"{lines.Length} iletişim bilgisi notlara eklendi.";
        }
        catch (Exception e) { Message = $"İletişim bilgisi bulunamadı: {e.Message}"; }
    }
    public async Task ShowHotLeadsAsync()
    {
        try
        {
            var leads = HotLeadFinder.Find(await crm.ListAsync(new CustomerFilter()));
            if (leads.Count == 0) { Message = "Bugün aranacak uygun aday yok (telefonu olan yeni müşteri veya hatırlatma bulunamadı)."; return; }
            IsletmeBulucuPro.Views.ToolWindows.ShowHotLeads(leads,
                async customer =>
                {
                    var url = ContactLinks.WhatsAppUrl(customer.Phone, ContactLinks.Fill(ContactLinks.Templates.First(t => t.Name == SelectedTemplate).Text, customer.Name));
                    if (url is null) return "Geçerli telefon yok.";
                    Open(url);
                    await crm.AddContactAsync(customer.Id, $"WhatsApp mesajı hazırlandı ({SelectedTemplate})");
                    return $"{customer.Name} için WhatsApp açıldı.";
                },
                async customer =>
                {
                    var url = ContactLinks.TelUrl(customer.Phone);
                    if (url is null) return "Geçerli telefon yok.";
                    Open(url);
                    await crm.AddContactAsync(customer.Id, "Arama başlatıldı");
                    return $"{customer.Name} aranıyor.";
                });
        }
        catch (Exception e) { Message = e.Message; }
    }
    public async Task ShowDashboardAsync()
    {
        try { IsletmeBulucuPro.Views.ToolWindows.ShowDashboard(await crm.DashboardAsync()); }
        catch (Exception e) { Message = e.Message; }
    }
    public async Task ShowCalendarAsync()
    {
        try { IsletmeBulucuPro.Views.ToolWindows.ShowCalendar(await crm.WithRemindersAsync()); }
        catch (Exception e) { Message = e.Message; }
    }
    public async Task ShowDuplicatesAsync()
    {
        try
        {
            var groups = DuplicateFinder.Find(await crm.ListAsync(new CustomerFilter()));
            if (groups.Count == 0) { Message = "Benzer kayıt bulunamadı."; return; }
            IsletmeBulucuPro.Views.ToolWindows.ShowDuplicates(groups, async group =>
            {
                var keep = group.Customers[0];
                await crm.MergeAsync(keep.Id, group.Customers.Skip(1).Select(c => c.Id).ToArray());
                await RefreshAsync();
                return $"{group.Customers.Count} kayıt “{keep.Name}” altında birleştirildi.";
            });
        }
        catch (Exception e) { Message = e.Message; }
    }
    public async Task MarkAsync(string tag)
    {
        if (SelectedIds.Count == 0) { Message = "Önce listeden bir veya daha fazla müşteri seçin."; return; }
        try
        {
            var count = await crm.BulkUpdateAsync(SelectedIds, null, tag);
            await RefreshAsync();
            Message = $"{count} müşteri “{tag}” olarak işaretlendi · " + Message;
        }
        catch (Exception e) { Message = $"İşaretlenemedi: {e.Message}"; }
    }
    public async Task BulkApplyAsync(bool status)
    {
        if (SelectedIds.Count == 0) { Message = "Önce listeden bir veya daha fazla müşteri seçin."; return; }
        if (status && BulkStatus is null) { Message = "Uygulanacak durumu seçin."; return; }
        if (!status && CrmSchema.NormalizeTags(BulkTag).Length == 0) { Message = "Eklenecek etiketi yazın."; return; }
        try
        {
            var count = await crm.BulkUpdateAsync(SelectedIds, status ? BulkStatus : null, status ? null : BulkTag);
            if (!status) BulkTag = "";
            await RefreshAsync();
            Message = $"{count} müşteri güncellendi · " + Message;
        }
        catch (Exception e) { Message = $"Toplu işlem başarısız: {e.Message}"; }
    }
    public async Task ImportFileAsync()
    {
        var dialog = new OpenFileDialog { Filter = "Müşteri dosyası (*.csv;*.xlsx)|*.csv;*.xlsx" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var rows = await Task.Run(() => CustomerImportReader.Read(dialog.FileName));
            var result = await crm.ImportRowsAsync(rows);
            await RefreshAsync();
            Message = $"İçe aktarma: {result.Added} eklendi, {result.Duplicates} mükerrer atlandı, {result.Invalid} geçersiz · " + Message;
        }
        catch (Exception e) { Message = $"İçe aktarma başarısız: {e.Message}"; }
    }
    public async Task ExportAsync(bool xlsx)
    {
        var dialog = new SaveFileDialog
        {
            Filter = xlsx ? "Excel dosyası (*.xlsx)|*.xlsx" : "CSV dosyası (*.csv)|*.csv",
            FileName = xlsx ? "musteriler.xlsx" : "musteriler.csv"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            if (xlsx) await exporter.ExportXlsxAsync(dialog.FileName, CurrentFilter);
            else await exporter.ExportCsvAsync(dialog.FileName, CurrentFilter);
            Message = "Dışa aktarma tamamlandı.";
        }
        catch (Exception e) { Message = $"Dışa aktarma başarısız: {e.Message}"; }
    }
    public async Task<string> ImportManyAsync(IEnumerable<(Business Business, IBusinessSearchService? Provider)> items)
    {
        int added = 0, duplicates = 0, blocked = 0, failed = 0;
        foreach (var (business, provider) in items)
        {
            if (provider is null || !provider.CanExport || provider.ProviderId == "google-places" || business.IsDemo)
            { blocked++; continue; }
            try
            {
                await crm.SaveAsync(new Customer
                {
                    Name = business.Name, Phone = business.Phone ?? "", Sector = business.Category,
                    Address = business.Address, Website = business.Website ?? "", SourceId = provider.ProviderId,
                    CanExport = provider.CanExport
                });
                added++;
            }
            catch (InvalidOperationException) { duplicates++; }
            catch (Exception) { failed++; }
        }
        await RefreshAsync();
        var text = $"{added} işletme CRM'e eklendi";
        if (duplicates > 0) text += $", {duplicates} zaten kayıtlıydı";
        if (blocked > 0) text += $", {blocked} kaynak izni olmadığı için atlandı";
        if (failed > 0) text += $", {failed} kaydedilemedi";
        return text + ".";
    }
    public async Task ImportAsync(Business business, IBusinessSearchService provider)
    {
        if (!provider.CanExport || provider.ProviderId == "google-places" || business.IsDemo || business.SourceId != provider.ProviderId)
        { Message = "Bu kaynak kalıcı müşteri kaydına izin vermiyor."; return; }
        try
        {
            await crm.SaveAsync(new Customer
            {
                Name = business.Name, Phone = business.Phone ?? "", Sector = business.Category,
                Address = business.Address, Website = business.Website ?? "", SourceId = provider.ProviderId,
                CanExport = provider.CanExport
            });
            await RefreshAsync();
            Message = "İşletme CRM'e eklendi.";
        }
        catch (Exception e) { Message = e.Message; }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
}
