namespace IsletmeBulucuPro.Views;
public partial class MainWindow : System.Windows.Window
{
    public MainWindow() => InitializeComponent();
    private void OnKeySaveClicked(object sender, System.Windows.RoutedEventArgs e)
        => Dispatcher.BeginInvoke(() => ApiKeyBox.Clear());
    private void OnApiKeyChanged(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is IsletmeBulucuPro.ViewModels.MainViewModel viewModel && sender is System.Windows.Controls.PasswordBox box)
            viewModel.ApiKey = box.Password;
    }
}
