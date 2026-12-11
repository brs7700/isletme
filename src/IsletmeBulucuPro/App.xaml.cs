using System.IO;
using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using IsletmeBulucuPro.Models;
using IsletmeBulucuPro.Services;
using IsletmeBulucuPro.ViewModels;
using IsletmeBulucuPro.Views;

namespace IsletmeBulucuPro;

public partial class App : System.Windows.Application
{
    private IHost? _host;
    private async void OnStartup(object sender, StartupEventArgs e)
    {
        var dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IsletmeBulucuPro");
        Directory.CreateDirectory(dataDirectory);
        _host = Host.CreateDefaultBuilder().ConfigureServices(services =>
        {
            services.AddDbContext<AppDbContext>(options => options.UseSqlite($"Data Source={Path.Combine(dataDirectory, "isletme.db")}"));
            services.AddDbContextFactory<CrmDbContext>(options => options.UseSqlite($"Data Source={Path.Combine(dataDirectory, "crm.db")}"));
            services.AddTransient<CrmService>();
            services.AddTransient<CustomerExportService>();
            services.AddSingleton<PublicUrlGuard>();
            services.AddSingleton(provider => new WebsiteAnalyzer(WebsiteAnalyzer.CreateProtectedClient(provider.GetRequiredService<PublicUrlGuard>()), provider.GetRequiredService<PublicUrlGuard>()));
            services.AddTransient<CrmViewModel>();
            services.AddSingleton<IBusinessSearchService, DemoBusinessSearchService>();
            services.AddHttpClient<OverpassSearchService>(client => { client.Timeout = Timeout.InfiniteTimeSpan; client.DefaultRequestHeaders.UserAgent.ParseAdd("IsletmeBulucuPro/0.3 (contact: GitHub brs7700/isletme)"); });
            services.AddTransient<IBusinessSearchService>(provider => provider.GetRequiredService<OverpassSearchService>());
            services.AddSingleton<GoogleMapsScraperImportService>();
            services.AddSingleton<IBusinessSearchService>(provider => provider.GetRequiredService<GoogleMapsScraperImportService>());
            services.AddTransient<MainViewModel>();
            services.AddTransient<MainWindow>();
        }).Build();
        await _host.StartAsync();
        using var scope = _host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreatedAsync();
        await using (var crm = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<CrmDbContext>>().CreateDbContextAsync())
            await crm.Database.EnsureCreatedAsync();
        var window = _host.Services.GetRequiredService<MainWindow>();
        window.DataContext = _host.Services.GetRequiredService<MainViewModel>();
        window.Show();
    }
    private async void OnExit(object sender, ExitEventArgs e)
    {
        if (_host is not null) { await _host.StopAsync(); _host.Dispose(); }
    }
}
