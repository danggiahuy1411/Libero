using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Models;
using Libero.Services;
using MaterialDesignThemes.Wpf;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace Libero.ViewModels;

public partial class ShellViewModel : BaseViewModel
{
    [RelayCommand]
    private void Commerce()
    {
        Mail.IsOpen = false;
        new Views.CommerceWindow(_serviceProvider.GetRequiredService<ShoppingService>(), _userSession.CurrentRole)
            { Owner = System.Windows.Application.Current.MainWindow }.ShowDialog();
    }

    public bool HasRetail => _userSession.CurrentRole is "Admin" or "Staff";
    [RelayCommand]
    private void Retail()
    {
        if (!HasRetail) return;
        Mail.IsOpen = false;
        new Views.RetailWindow(_serviceProvider.GetRequiredService<ShoppingService>(),_userSession.CurrentRole=="Admin")
            { Owner=System.Windows.Application.Current.MainWindow }.ShowDialog();
    }

    public InboxViewModel Mail { get; }
    public string PageTitle => NavigationItems.FirstOrDefault(i => i.PageKey == CurrentPageKey)?.Title ?? "Libero";
    partial void OnCurrentPageKeyChanged(string value) => OnPropertyChanged(nameof(PageTitle));

    private readonly INavigationService _navigationService;
    private readonly IServiceProvider _serviceProvider;
    private readonly IUserSessionService _userSession;

    [ObservableProperty]
    private bool isNavCollapsed;

    [ObservableProperty]
    private BaseViewModel? currentPageViewModel;

    [ObservableProperty]
    private string currentPageKey = string.Empty;

    [ObservableProperty]
    private ObservableCollection<NavItemModel> navigationItems = new();

    [ObservableProperty]
    private string userName = "Lê Minh Anh";

    [ObservableProperty]
    private string userInitials = "AL";

    [ObservableProperty]
    private string userRoleDisplay = "Khách hàng";

    public ShellViewModel(INavigationService navigationService, IServiceProvider serviceProvider, IUserSessionService userSession)
    {
        _navigationService = navigationService;
        _serviceProvider = serviceProvider;
        Mail = serviceProvider.GetRequiredService<InboxViewModel>();
        _userSession = userSession;

        UserName = userSession.UserName;
        UserInitials = userSession.UserInitials;
        PropertyChangedEventManager.AddHandler(userSession, OnUserSessionPropertyChanged, string.Empty);

        // Phải truyền userSession.CurrentRole vào đây thay vì chữ "Customer" cứng
        SetRole(userSession.CurrentRole);
    }

    private void OnUserSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IUserSessionService.UserName))
        {
            UserName = _userSession.UserName;
        }
        else if (e.PropertyName == nameof(IUserSessionService.UserInitials))
        {
            UserInitials = _userSession.UserInitials;
        }
    }

    private void SetRole(string role)
    {
        var homePageKey = role switch
        {
            "Customer" => "CustomerHomepage",
            "Staff" => "StaffHomepage",
            "Admin" => "AdminHomepage",
            _ => string.Empty
        };

        UserRoleDisplay = role switch
        {
            "Customer" => "Khách hàng",
            "Staff" => "Nhân viên",
            "Admin" => "Quản trị viên",
            _ => "Khách hàng"
        };

        NavigationItems = role switch
        {
            "Customer" => new ObservableCollection<NavItemModel>
            {
                new() { PageKey = "CustomerHomepage", Title = "Trang chủ", Icon = PackIconKind.ViewGridOutline },
                new() { PageKey = "CustomerBookList", Title = "Tất cả sách", Icon = PackIconKind.BookMultipleOutline },
                new() { PageKey = "CustomerOrders", Title = "Đơn mua", Icon = PackIconKind.Receipt },
                new() { PageKey = "CustomerCart", Title = "Giỏ hàng", Icon = PackIconKind.CartOutline },
                new() { PageKey = "AccountSetting", Title = "Tài khoản", Icon = PackIconKind.AccountOutline, SectionHeader = "Cá nhân" }
            },
            "Staff" => new ObservableCollection<NavItemModel>
            {
                new() { PageKey = "StaffHomepage", Title = "Tổng quan", Icon = PackIconKind.ViewDashboardOutline },
                new() { PageKey = "StaffOrders", Title = "Đơn hàng", Icon = PackIconKind.Receipt },
                new() { PageKey = "StockHistory", Title = "Lịch sử kho", Icon = PackIconKind.History },
                new() { PageKey = "BookWarehouse", Title = "Kho sách", Icon = PackIconKind.BookMultipleOutline },
                new() { PageKey = "AccountSetting", Title = "Tài khoản", Icon = PackIconKind.AccountOutline, SectionHeader = "Cá nhân" }
            },
            "Admin" => new ObservableCollection<NavItemModel>
            {
                new() { PageKey = "AdminHomepage", Title = "Tổng quan", Icon = PackIconKind.ChartBoxOutline },
                new() { PageKey = "AdminReports", Title = "Báo cáo", Icon = PackIconKind.ChartBar },
                new() { PageKey = "AdminCatalog", Title = "Phân loại sách", Icon = PackIconKind.TagMultipleOutline },
                new() { PageKey = "ManageUsers", Title = "Người dùng", Icon = PackIconKind.AccountGroupOutline },
                new() { PageKey = "AccountSetting", Title = "Tài khoản", Icon = PackIconKind.AccountOutline, SectionHeader = "Cá nhân" }
            },
            _ => new ObservableCollection<NavItemModel>()
        };

        if (!string.IsNullOrEmpty(homePageKey))
            Navigate(homePageKey);
    }

    [RelayCommand]
    private void Navigate(string pageKey)
    {
        if (string.IsNullOrWhiteSpace(pageKey)) return;

        if (!NavigationItems.Any(n => n.PageKey == pageKey)) return;
        Mail.IsOpen = false;
        CurrentPageKey = pageKey;

        CurrentPageViewModel = pageKey switch
        {
            "CustomerHomepage" => _serviceProvider.GetRequiredService<CustomerHomepageViewModel>(),
            "CustomerBookList" => _serviceProvider.GetRequiredService<CustomerBookListViewModel>(),
            "AccountSetting" => _serviceProvider.GetRequiredService<AccountSettingViewModel>(),
            "CustomerOrders" => _serviceProvider.GetRequiredService<CustomerOrdersViewModel>(),
            "CustomerCart" => _serviceProvider.GetRequiredService<CustomerCartViewModel>(),
            "BookWarehouse" => _serviceProvider.GetRequiredService<WarehouseViewModel>(),
            "StockHistory" => _serviceProvider.GetRequiredService<StockHistoryViewModel>(),
            "StaffOrders" => _serviceProvider.GetRequiredService<StaffOrdersViewModel>(),
            "StaffHomepage" => _serviceProvider.GetRequiredService<StaffHomepageViewModel>(),
            "ManageUsers" => _serviceProvider.GetRequiredService<AdminUsersViewModel>(),
            "AdminCatalog" => _serviceProvider.GetRequiredService<AdminCatalogViewModel>(),
            "AdminReports" => _serviceProvider.GetRequiredService<AdminReportsViewModel>(),
            "AdminHomepage" => _serviceProvider.GetRequiredService<AdminHomepageViewModel>(),
            _ => CurrentPageViewModel
        };
    }

    [RelayCommand]
    private void OpenProfile()
    {
        Navigate("AccountSetting");
    }

    [RelayCommand]
    private void CloseTopmostOverlay()
    {
        if (CurrentPageViewModel?.BookDetails is { IsOpen: true } details)
            details.CloseCommand.Execute(null);
        else if (Mail.IsOpen)
            Mail.CloseCommand.Execute(null);
    }

    [RelayCommand]
    private Task Logout() => _navigationService.LogoutAsync();
}