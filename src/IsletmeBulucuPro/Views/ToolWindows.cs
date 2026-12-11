using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using IsletmeBulucuPro.Models;
using IsletmeBulucuPro.Services;

namespace IsletmeBulucuPro.Views;

// Small tool windows built in code so they share the dark theme without extra XAML.
public static class ToolWindows
{
    private static readonly Brush Back = new SolidColorBrush(Color.FromRgb(0x0D, 0x14, 0x22));
    private static readonly Brush Panel = new SolidColorBrush(Color.FromRgb(0x18, 0x24, 0x3A));
    private static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(0x71, 0xD5, 0xC2));
    private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0xA9, 0xB9, 0xCD));

    private static Window Make(string title, double width, double height) => new()
    {
        Title = title, Width = width, Height = height, Background = Back, Foreground = Brushes.White,
        FontFamily = new FontFamily("Segoe UI"), WindowStartupLocation = WindowStartupLocation.CenterOwner,
        Owner = System.Windows.Application.Current?.MainWindow
    };

    private static TextBlock Text(string text, double size = 14, bool bold = false, Brush? brush = null) => new()
    {
        Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = brush ?? Brushes.White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2)
    };

    private static UIElement Bar(string label, int value, int max, double width = 320)
    {
        var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(Text(label, 13, false, Muted));
        var bar = new Border { Background = Accent, Height = 16, CornerRadius = new CornerRadius(3), Width = Math.Max(2, max == 0 ? 2 : width * value / max), HorizontalAlignment = HorizontalAlignment.Left };
        Grid.SetColumn(bar, 1); grid.Children.Add(bar);
        var count = Text(value.ToString(), 13); count.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(count, 2); grid.Children.Add(count);
        return grid;
    }

    public static void ShowDashboard(DashboardStats stats)
    {
        var window = Make("Pano", 620, 720);
        var stack = new StackPanel { Margin = new Thickness(24) };
        stack.Children.Add(Text("Satış panosu", 24, true));
        stack.Children.Add(Text($"Toplam müşteri: {stats.Total}   ·   Son 7 gün görüşme: {stats.ContactsLast7Days}   ·   Kazanma oranı: " +
            (stats.WinRate is double rate ? $"%{rate * 100:0}" : "henüz sonuçlanan yok"), 14, false, Muted));
        stack.Children.Add(Text("Aşamalara göre", 17, true, Accent));
        var max = Math.Max(1, stats.ByStatus.Values.DefaultIfEmpty(0).Max());
        foreach (var status in Enum.GetValues<CustomerStatus>()) stack.Children.Add(Bar(status.ToString(), stats.ByStatus.GetValueOrDefault(status), max));
        stack.Children.Add(Text("Haftalık yeni müşteri (son 8 hafta)", 17, true, Accent));
        var weekMax = Math.Max(1, stats.Weekly.Max(w => w.Count));
        foreach (var week in stats.Weekly) stack.Children.Add(Bar(week.WeekStart.ToString("dd.MM") + " haftası", week.Count, weekMax));
        window.Content = new ScrollViewer { Content = stack };
        window.Show();
    }

    public static void ShowRejected(IReadOnlyList<RejectedResult> rejected)
    {
        var window = Make("Elenen sonuçlar", 980, 560);
        var summary = string.Join("   ·   ", rejected.GroupBy(r => r.Reason).OrderByDescending(g => g.Count()).Select(g => $"{g.Key}: {g.Count()}"));
        var info = Text($"Toplam {rejected.Count} sonuç elendi.  {summary}", 13, false, Muted);
        var grid = new DataGrid
        {
            ItemsSource = rejected, AutoGenerateColumns = false, IsReadOnly = true, Background = Panel, Foreground = Brushes.White,
            RowBackground = Panel, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, HeadersVisibility = DataGridHeadersVisibility.Column, CanUserAddRows = false
        };
        grid.Columns.Add(new DataGridTextColumn { Header = "İşletme", Binding = new System.Windows.Data.Binding(nameof(RejectedResult.Name)), Width = new DataGridLength(2, DataGridLengthUnitType.Star) });
        grid.Columns.Add(new DataGridTextColumn { Header = "Adres", Binding = new System.Windows.Data.Binding(nameof(RejectedResult.Address)), Width = new DataGridLength(3, DataGridLengthUnitType.Star) });
        grid.Columns.Add(new DataGridTextColumn { Header = "Elenme sebebi", Binding = new System.Windows.Data.Binding(nameof(RejectedResult.Reason)), Width = new DataGridLength(2, DataGridLengthUnitType.Star) });
        grid.Columns.Add(new DataGridTextColumn { Header = "Telefon", Binding = new System.Windows.Data.Binding(nameof(RejectedResult.Phone)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        var panel = new DockPanel { Margin = new Thickness(20) };
        DockPanel.SetDock(info, Dock.Top);
        panel.Children.Add(info); panel.Children.Add(grid);
        window.Content = panel;
        window.Show();
    }

    public static void ShowHotLeads(IReadOnlyList<HotLead> leads, Func<Customer, Task<string>> whatsApp, Func<Customer, Task<string>> call)
    {
        var window = Make("Bugün ara", 880, 520);
        var list = new ListBox { Background = Panel, Foreground = Brushes.White, BorderThickness = new Thickness(0) };
        foreach (var lead in leads) list.Items.Add(lead);
        var info = Text($"{leads.Count} aday. Önce hatırlatması gelenler, sonra satış potansiyeli yüksek yeni adaylar. Listeden seçip WhatsApp veya Ara'ya basın.", 13, false, Muted);
        var message = Text("", 13, false, Accent);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 6) };
        Button MakeButton(string label, Func<Customer, Task<string>> action)
        {
            var b = new Button { Content = label, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0) };
            b.Click += async (_, _) =>
            {
                if (list.SelectedItem is not HotLead lead) { message.Text = "Önce bir aday seçin."; return; }
                try { message.Text = await action(lead.Customer); } catch (Exception e) { message.Text = e.Message; }
            };
            return b;
        }
        buttons.Children.Add(MakeButton("WhatsApp", whatsApp)); buttons.Children.Add(MakeButton("Ara", call));
        var panel = new DockPanel { Margin = new Thickness(20) };
        DockPanel.SetDock(info, Dock.Top); DockPanel.SetDock(message, Dock.Bottom); DockPanel.SetDock(buttons, Dock.Bottom);
        panel.Children.Add(info); panel.Children.Add(message); panel.Children.Add(buttons); panel.Children.Add(list);
        window.Content = panel;
        window.Show();
    }

    public static void ShowCalendar(IReadOnlyList<Customer> customers)
    {
        var window = Make("Hatırlatma takvimi", 860, 520);
        var grid = new Grid { Margin = new Thickness(20) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var calendar = new Calendar { Margin = new Thickness(0, 0, 20, 0), VerticalAlignment = VerticalAlignment.Top };
        var list = new ListBox { Background = Panel, Foreground = Brushes.White, BorderThickness = new Thickness(0) };
        var title = Text("", 15, true, Accent);
        var right = new DockPanel();
        var showAll = new Button { Content = "Tümünü göster", Margin = new Thickness(0, 10, 0, 0), Padding = new Thickness(12, 6, 12, 6) };
        DockPanel.SetDock(title, Dock.Top); DockPanel.SetDock(showAll, Dock.Bottom);
        right.Children.Add(title); right.Children.Add(showAll); right.Children.Add(list);
        void Fill(DateTime? day)
        {
            list.Items.Clear();
            var items = customers.Where(c => c.ReminderUtc is DateTime r && (day is null || r.Date == day.Value.Date)).ToArray();
            title.Text = day is null ? $"Tüm hatırlatmalar ({items.Length})" : $"{day:dd MMMM yyyy} ({items.Length})";
            foreach (var c in items)
                list.Items.Add($"{c.ReminderUtc:dd.MM.yyyy} · {c.Name} · {c.Status}" + (c.ReminderUtc!.Value.Date < DateTime.Today && c.Status is not (CustomerStatus.Kazanıldı or CustomerStatus.Reddedildi) ? "  ⚠ gecikti" : ""));
            if (items.Length == 0) list.Items.Add("Bu tarihte hatırlatma yok.");
        }
        calendar.SelectedDatesChanged += (_, _) => Fill(calendar.SelectedDate);
        showAll.Click += (_, _) => { calendar.SelectedDate = null; Fill(null); };
        Grid.SetColumn(right, 1);
        grid.Children.Add(calendar); grid.Children.Add(right);
        window.Content = grid;
        Fill(null);
        window.Show();
    }

    public static void ShowDuplicates(IReadOnlyList<DuplicateGroup> groups, Func<DuplicateGroup, Task<string>> merge)
    {
        var window = Make("Benzer kayıtlar", 820, 480);
        var list = new ListBox { Background = Panel, Foreground = Brushes.White, BorderThickness = new Thickness(0) };
        foreach (var group in groups) list.Items.Add(group);
        var info = Text("Gruplar benzer ad veya aynı telefondan bulundu. Birleştirmede en eski kayıt korunur; eksik alanlar, etiketler, görüşmeler ve analizler ona taşınır.", 13, false, Muted);
        var message = Text("", 13, false, Accent);
        var button = new Button { Content = "Seçili grubu birleştir", Padding = new Thickness(14, 7, 14, 7), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 6) };
        button.Click += async (_, _) =>
        {
            if (list.SelectedItem is not DuplicateGroup group) { message.Text = "Önce bir grup seçin."; return; }
            button.IsEnabled = false;
            try { message.Text = await merge(group); list.Items.Remove(group); }
            catch (Exception e) { message.Text = $"Birleştirilemedi: {e.Message}"; }
            finally { button.IsEnabled = true; }
        };
        var panel = new DockPanel { Margin = new Thickness(20) };
        DockPanel.SetDock(info, Dock.Top); DockPanel.SetDock(message, Dock.Bottom); DockPanel.SetDock(button, Dock.Bottom);
        panel.Children.Add(info); panel.Children.Add(message); panel.Children.Add(button); panel.Children.Add(list);
        window.Content = panel;
        window.Show();
    }
}
