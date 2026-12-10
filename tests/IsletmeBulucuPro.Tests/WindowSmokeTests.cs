using System.Threading;
using IsletmeBulucuPro.Views;
using Xunit;

namespace IsletmeBulucuPro.Tests;

public class WindowSmokeTests
{
    [Fact]
    public void Main_window_xaml_constructs_on_sta_thread()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var window = new MainWindow();
                Assert.Equal("İşletme Bulucu Pro", window.Title);
                window.Close();
            }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "WPF pencere oluşturma zaman aşımına uğradı.");
        Assert.Null(failure);
    }
}
