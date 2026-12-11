using System.IO;
using Microsoft.Web.WebView2.Core;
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
                }
            };
            view.CoreWebView2InitializationCompleted += (_, e) =>
            {
                if (!e.IsSuccess) { window.Close(); return; }
                // OpenStreetMap's tile policy requires an identifying Referer/User-Agent; a local page sends none.
                var core = view.CoreWebView2;
                core.AddWebResourceRequestedFilter("https://tile.openstreetmap.org/*", CoreWebView2WebResourceContext.Image);
                core.WebResourceRequested += (_, args) =>
                {
                    args.Request.Headers.SetHeader("Referer", "https://github.com/brs7700/isletme");
                    args.Request.Headers.SetHeader("User-Agent", "IsletmeBulucuPro/0.6.2 (+https://github.com/brs7700/isletme)");
                };
                view.Source = new Uri(htmlPath);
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
