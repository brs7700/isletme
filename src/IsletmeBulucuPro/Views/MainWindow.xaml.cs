namespace IsletmeBulucuPro.Views;
public partial class MainWindow : System.Windows.Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, args) =>
        {
            if (args.NewValue is IsletmeBulucuPro.ViewModels.MainViewModel vm)
                vm.EmbeddedMapOpener = path => MapWindow.TryShow(this, path);
        };
        AddHandler(System.Windows.Documents.Hyperlink.RequestNavigateEvent,
            new System.Windows.Navigation.RequestNavigateEventHandler(OnSourceLink));
    }
    private void OnSourceLink(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        e.Handled = true;
        if (e.Uri.Scheme != Uri.UriSchemeHttps) return;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri)
        {
            UseShellExecute = true
        });
    }
    private void OnCrmSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (DataContext is IsletmeBulucuPro.ViewModels.MainViewModel viewModel && sender is System.Windows.Controls.DataGrid grid)
            viewModel.Crm.SelectedIds = grid.SelectedItems.OfType<IsletmeBulucuPro.Models.Customer>().Select(c => c.Id).ToArray();
    }
    private void OnResultsSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (DataContext is IsletmeBulucuPro.ViewModels.MainViewModel viewModel && sender is System.Windows.Controls.DataGrid grid)
            viewModel.SelectedBusinesses = grid.SelectedItems.OfType<IsletmeBulucuPro.Models.Business>().ToArray();
    }
    private void OnSelectAllResults(object sender, System.Windows.RoutedEventArgs e) { ResultsGrid.SelectAll(); ResultsGrid.Focus(); }
    private void OnClearResultSelection(object sender, System.Windows.RoutedEventArgs e) => ResultsGrid.UnselectAll();
    private void OnKeySaveClicked(object sender, System.Windows.RoutedEventArgs e)
        => Dispatcher.BeginInvoke(() => ApiKeyBox.Clear());
    private void OnApiKeyChanged(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is IsletmeBulucuPro.ViewModels.MainViewModel viewModel && sender is System.Windows.Controls.PasswordBox box)
            viewModel.ApiKey = box.Password;
    }
}
