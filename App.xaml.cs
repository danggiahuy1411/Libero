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
            BaseAddress = new Uri("http://localhost:5000/")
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