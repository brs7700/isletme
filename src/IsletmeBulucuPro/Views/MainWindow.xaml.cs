namespace IsletmeBulucuPro.Views;
public partial class MainWindow : System.Windows.Window
{
    public MainWindow()
    {
        InitializeComponent();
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
    private void OnKeySaveClicked(object sender, System.Windows.RoutedEventArgs e)
        => Dispatcher.BeginInvoke(() => ApiKeyBox.Clear());
    private void OnApiKeyChanged(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is IsletmeBulucuPro.ViewModels.MainViewModel viewModel && sender is System.Windows.Controls.PasswordBox box)
            viewModel.ApiKey = box.Password;
    }
}
