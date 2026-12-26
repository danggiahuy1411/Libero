using Microsoft.Extensions.DependencyInjection;
using Libero.Services;
using Libero.ViewModels;
using Libero.Views;
using System.Net.Http;
using System.Windows;

namespace Libero;

public partial class App : Application
{
    private ServiceProvider _serviceProvider;
    public static Uri ApiAddress(string? value)
    {
        if (!Uri.TryCreate((value ?? "http://localhost:5000").Trim().TrimEnd('/') + "/", UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
            || uri.UserInfo.Length + uri.Query.Length + uri.Fragment.Length != 0)
            throw new ArgumentException("LIBERO_API_URL cần dùng HTTPS hoặc HTTP trên máy cục bộ.");
        return uri;
    }

    public App()
    {
        ServiceCollection services = new();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();
    }

    public static void ConfigureServices(ServiceCollection services)
    {
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IUserSessionService, UserSessionService>();
        services.AddSingleton(sp => new HttpClient(new SessionHandler(
            sp.GetRequiredService<IUserSessionService>(), sp.GetRequiredService<INavigationService>()))
        {
            BaseAddress = ApiAddress(Environment.GetEnvironmentVariable("LIBERO_API_URL")),
            Timeout = TimeSpan.FromSeconds(30)
        });
        services.AddSingleton<IBookApiService, BookApiService>();
        services.AddSingleton<ICartApiService, CartApiService>();
        services.AddSingleton<IAccountApiService, AccountApiService>();

        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        services.AddTransient<LoginSignupViewModel>();
        services.AddTransient<ShellViewModel>();
        services.AddTransient<CustomerHomepageViewModel>();
        services.AddTransient<CustomerBookListViewModel>();
        services.AddSingleton<ShoppingService>();
        services.AddTransient<CustomerCartViewModel>();
        services.AddTransient<CustomerOrdersViewModel>();
        services.AddTransient<InboxViewModel>();
        services.AddSingleton<StaffService>();
        services.AddTransient<WarehouseViewModel>();
        services.AddTransient<StockHistoryViewModel>();
        services.AddTransient<StaffOrdersViewModel>();
        services.AddTransient<StaffHomepageViewModel>();
        services.AddSingleton<AdminService>();
        services.AddTransient<AdminHomepageViewModel>();
        services.AddTransient<AdminUsersViewModel>();
        services.AddTransient<AdminCatalogViewModel>();
        services.AddTransient<AdminReportsViewModel>();
        services.AddTransient<AccountSettingViewModel>();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try { _serviceProvider.GetRequiredService<HttpClient>(); }
        catch (ArgumentException ex)
        {
            MessageBox.Show(ex.Message, "Libero", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }
        var mainWindow = _serviceProvider
            .GetRequiredService<MainWindow>();

        mainWindow.DataContext = _serviceProvider
            .GetRequiredService<MainViewModel>();

        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider.Dispose();
        base.OnExit(e);
    }
}