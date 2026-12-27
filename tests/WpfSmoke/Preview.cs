using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Libero;
using Libero.Services;
using Libero.ViewModels;
using Libero.Views;
using Microsoft.Extensions.DependencyInjection;

internal static class Preview
{
    public static void Run(HttpClient http)
    {
        var services = new ServiceCollection();
        App.ConfigureServices(services);
        services.AddSingleton(http);
        services.AddSingleton<IThemeService>(new ThemeService(false));
        using var provider = services.BuildServiceProvider();
        var session = provider.GetRequiredService<IUserSessionService>();
        var nav = provider.GetRequiredService<INavigationService>();
        var main = provider.GetRequiredService<MainViewModel>();
        var window = provider.GetRequiredService<MainWindow>();
        window.DataContext = main;
        window.Opacity = 0;
        window.ShowInTaskbar = false;
        window.ShowActivated = false;
        window.Show();
        var dir = Directory.CreateDirectory("obj/previews");
        void Capture(string key, Window? source=null)
        {
            for (var i = 0; i < 4; i++)
            {
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                window.UpdateLayout();
                Thread.Sleep(30);
            }
            source ??= window;
            source.UpdateLayout();
            var root = (FrameworkElement)source.Content;
            var background = (SolidColorBrush)Application.Current.FindResource("BackgroundBrush");
            if ((background.Color.R < 100) != key.StartsWith("dark-"))
                throw new InvalidOperationException("Unexpected palette: " + key);
            var image = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            image.Render(root);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using var file = File.Create(Path.Combine(dir.FullName, key + ".png"));
            png.Save(file);
            Console.WriteLine("Rendered " + key);
        }
        foreach (var mode in new[] { "light", "dark" })
        {
            if (mode == "dark") main.ToggleThemeCommand.Execute(null);
            window.Width = mode == "dark" ? 840 : 1280;
            window.Height = mode == "dark" ? 620 : 820;
            if (mode == "dark") nav.NavigateTo<LoginSignupViewModel>();
            Capture(mode + "-login");
            var till=new RetailWindow(new ShoppingService(http),true) { Opacity=0,ShowInTaskbar=false,ShowActivated=false,
                Width=mode=="light"?1140:950,Height=mode=="light"?750:620 };
            till.Show();
            var tabs=(System.Windows.Controls.TabControl)till.FindName("Tabs");
            Capture(mode+"-SaleTab",till);
            foreach (var tab in tabs.Items.OfType<System.Windows.Controls.TabItem>().Skip(1))
            {
                tabs.SelectedItem=tab;
                if (tab.Name=="MembersTab") ((System.Windows.Controls.ListBox)till.FindName("Members")).SelectedIndex=0;
                Capture(mode+"-"+tab.Name,till);
            }
            till.Close();
            foreach (var role in new[] { "Customer", "Staff", "Admin" })
            {
                session.UserId = 10;
                session.UserName = "Nguyễn Thanh Hương";
                session.UserInitials = "TH";
                session.CurrentRole = role;
                session.Token = "preview";
                nav.NavigateTo<ShellViewModel>();
                var shell = (ShellViewModel)nav.CurrentViewModel!;
                foreach (var page in shell.NavigationItems)
                {
                    shell.NavigateCommand.Execute(page.PageKey);
                    Capture(mode + "-" + page.PageKey);
                }
                if (role == "Admin")
                {
                    shell.Mail.IsOpen = true;
                    Capture(mode + "-inbox");
                }
            }
        }
        window.Close();
    }
}
