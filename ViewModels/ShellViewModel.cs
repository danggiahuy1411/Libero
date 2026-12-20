using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Models;
using Libero.Services;
using MaterialDesignThemes.Wpf;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.ObjectModel;

namespace Libero.ViewModels;

public partial class ShellViewModel : BaseViewModel
{
    private readonly INavigationService _navigationService;
    private readonly IServiceProvider _serviceProvider;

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

        UserName = userSession.UserName;
        UserInitials = userSession.UserInitials;

        // Phải truyền userSession.CurrentRole vào đây thay vì chữ "Customer" cứng
        SetRole(userSession.CurrentRole);
    }

    public void SetRole(string role)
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
                new() { PageKey = "CustomerCart", Title = "Giỏ hàng", Icon = PackIconKind.CartOutline },
                new() { PageKey = "AccountSetting", Title = "Tài khoản", Icon = PackIconKind.AccountOutline, SectionHeader = "Cá nhân" }
            },
            "Staff" => new ObservableCollection<NavItemModel>
            {
                new() { PageKey = "StaffHomepage", Title = "Tổng quan", Icon = PackIconKind.ViewDashboardOutline },
                new() { PageKey = "BookWarehouse", Title = "Kho sách", Icon = PackIconKind.BookMultipleOutline },
                new() { PageKey = "AccountSetting", Title = "Tài khoản", Icon = PackIconKind.AccountOutline, SectionHeader = "Cá nhân" }
            },
            "Admin" => new ObservableCollection<NavItemModel>
            {
                new() { PageKey = "AdminHomepage", Title = "Thống kê", Icon = PackIconKind.ChartBoxOutline },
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

        CurrentPageKey = pageKey;

        CurrentPageViewModel = pageKey switch
        {
            "CustomerHomepage" => _serviceProvider.GetRequiredService<CustomerHomepageViewModel>(),
            "CustomerBookList" => _serviceProvider.GetRequiredService<CustomerBookListViewModel>(),
            "AccountSetting" => _serviceProvider.GetRequiredService<AccountSettingViewModel>(),
            "CustomerCart" => _serviceProvider.GetRequiredService<CustomerCartViewModel>(),
            "StaffHomepage" => _serviceProvider.GetRequiredService<StaffHomepageViewModel>(),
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
    private void SwitchRole(string role)
    {
        SetRole(role);
    }

    [RelayCommand]
    private void Logout()
    {
        _navigationService.NavigateTo<LoginSignupViewModel>();
    }
}