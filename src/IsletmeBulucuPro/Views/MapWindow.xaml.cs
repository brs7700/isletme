using System.IO;
using Microsoft.Web.WebView2.Wpf;

namespace IsletmeBulucuPro.Views;

public partial class MapWindow : System.Windows.Window
{
    private MapWindow() => InitializeComponent();

    // Returns false when the WebView2 runtime is missing so the caller can fall back to the browser.
    public static bool TryShow(System.Windows.Window? owner, string htmlPath)
    {
        MapWindow? window = null;
        try
        {
            window = new MapWindow { Owner = owner };
            var view = new WebView2
            {
                CreationProperties = new CoreWebView2CreationProperties
                {
                    UserDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IsletmeBulucuPro", "webview2")
                },
                Source = new Uri(htmlPath)
            };
            view.CoreWebView2InitializationCompleted += (_, e) =>
            {
                if (!e.IsSuccess) window.Close();
            };
            window.Host.Children.Add(view);
            window.Show();
            return true;
        }
        catch (Exception)
        {
            window?.Close();
            return false;
        }
    }
}
