using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Shared.DTOs;
using Libero.Services;
using Libero.ViewModels;
using MaterialDesignThemes.Wpf;
using System;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http;
using System.Windows.Threading;

namespace Libero.ViewModels;

public partial class LoginSignupViewModel : BaseViewModel
{
    private readonly INavigationService _navigationService;
    private readonly IUserSessionService _userSession;
    private readonly IAccountApiService _accountApiService;

    private readonly HttpClient _http;
    [RelayCommand] private void ForgotPassword() => new Libero.Views.EmailWindow(_http, true).ShowDialog();

    public LoginSignupViewModel(
        INavigationService navigationService,
        IUserSessionService userSession,
        IAccountApiService accountApiService, HttpClient http)
    {
        _navigationService = navigationService;
        _userSession = userSession;
        _accountApiService = accountApiService;
        _http = http;

        CheckOperatingStatus();
        _operatingTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(10)
        };
        _operatingTimer.Tick += (_, _) => CheckOperatingStatus();
        _operatingTimer.Start();
    }

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Nhập Tên đăng nhập / Số điện thoại")]
    private string _account = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Nhập mật khẩu")]
    private string _password = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Nhập Tên đăng nhập")]
    [MaxLength(50, ErrorMessage = "Tên đăng nhập không được vượt quá 50 ký tự")]
    private string _regAccount = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Nhập số điện thoại")]
    [RegularExpression(ShopRules.PhonePattern, ErrorMessage = ShopRules.PhoneMessage)]
    private string _regPhone = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Nhập mật khẩu")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Mật khẩu cần từ 8 đến 128 ký tự")]
    private string _regPassword = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Nhập lại mật khẩu")]
    private string _confirmPassword = string.Empty;

    // Dùng để điều khiển tab Đăng nhập / Đăng ký từ ViewModel (nếu muốn tự chuyển tab)
    [ObservableProperty]
    private bool _isLoginTabSelected = true;

    [ObservableProperty]
    private bool _isRegisterTabSelected = false;

    public SnackbarMessageQueue ToastQueue { get; } = new SnackbarMessageQueue(TimeSpan.FromSeconds(3));

    [RelayCommand]
    private async Task Login()
    {
        ClearErrors(nameof(RegAccount));
        ClearErrors(nameof(RegPhone));
        ClearErrors(nameof(RegPassword));
        ClearErrors(nameof(ConfirmPassword));
        ValidateProperty(Account, nameof(Account));
        ValidateProperty(Password, nameof(Password));

        if (HasErrors)
        {
            return;
        }

        try
        {
            var response = await _accountApiService.LoginAsync(new LoginRequestDto
            {
                Account = Account.Trim(),
                Password = Password
            });

            var role = response.RoleId switch
            {
                1 => "Customer",
                2 => "Staff",
                3 => "Admin",
                _ => null
            };

            if (role is null)
            {
                ToastQueue.Enqueue("❌ Vai trò tài khoản không hợp lệ.");
                return;
            }

            _userSession.Token = response.AccessToken;
            _userSession.UserId = response.UserId;
            _userSession.CurrentRole = role;
            _userSession.UserInitials = role switch
            {
                "Admin" => "AD",
                "Staff" => "NV",
                _ => GetInitials(response.FullName ?? response.Username)
            };

            _userSession.UserName = string.IsNullOrWhiteSpace(response.FullName)
                ? response.Username
                : response.FullName;
            _userSession.Email = response.Email ?? string.Empty;
            _userSession.PhoneNumber = response.Phone ?? string.Empty;
            _userSession.Address = response.Address ?? string.Empty;
            _userSession.IdentityCard = response.IdentityCard ?? string.Empty;

            _operatingTimer.Stop();
            Password = string.Empty;
            _navigationService.NavigateTo<ShellViewModel>();
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            ToastQueue.Enqueue("❌ Tài khoản hoặc mật khẩu không đúng!");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.TooManyRequests)
        {
            ToastQueue.Enqueue("Đã gửi quá nhiều yêu cầu. Vui lòng thử lại sau một phút.");
            return;
        }
        catch (HttpRequestException)
        {
            ToastQueue.Enqueue("❌ Không thể kết nối đến máy chủ. Vui lòng thử lại.");
        }
        catch (TaskCanceledException)
        {
            ToastQueue.Enqueue("⚠️ Yêu cầu đăng nhập hết thời gian chờ. Vui lòng thử lại.");
        }
    }

    // Hàm phụ trợ lấy 2 chữ cái đầu làm Avatar Initials cho Customer
    private static string GetInitials(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "US";

        var parts = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1)
        {
            return parts[0].Length >= 2
                ? parts[0][..2].ToUpper()
                : parts[0].ToUpper();
        }

        return $"{parts[0][0]}{parts[^1][0]}".ToUpper();
    }

    [RelayCommand]
    private async Task Register()
    {
        ClearErrors(nameof(Account));
        ClearErrors(nameof(Password));
        ValidateProperty(RegAccount, nameof(RegAccount));
        ValidateProperty(RegPhone, nameof(RegPhone));
        ValidateProperty(RegPassword, nameof(RegPassword));
        ValidateProperty(ConfirmPassword, nameof(ConfirmPassword));

        // Kiểm tra thêm mật khẩu nhập lại có khớp không
        if (RegPassword != ConfirmPassword)
        {
            ToastQueue.Enqueue("⚠️ Mật khẩu nhập lại chưa khớp!");
            return;
        }

        if (HasErrors)
        {
            return;
        }
        var username = RegAccount.Trim();
        try
        {
            await _accountApiService.RegisterAsync(new RegisterRequestDto
            {
                Username = username,
                Phone = RegPhone.Trim(),
                Password = RegPassword
            });
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            ToastQueue.Enqueue(ex.Message);
            return;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        {
            ToastQueue.Enqueue("Thông tin đăng ký không hợp lệ.");
            return;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.TooManyRequests)
        {
            ToastQueue.Enqueue("Đã gửi quá nhiều yêu cầu. Vui lòng thử lại sau một phút.");
            return;
        }
        catch (HttpRequestException)
        {
            ToastQueue.Enqueue("Không thể kết nối hoặc lưu tài khoản. Vui lòng thử lại.");
            return;
        }
        catch (TaskCanceledException)
        {
            ToastQueue.Enqueue("Yêu cầu đăng ký hết thời gian chờ. Vui lòng thử lại.");
            return;
        }

        // Điền sẵn tài khoản vừa đăng ký sang form Đăng nhập và xóa trắng form Đăng ký.
        Account = username;
        Password = string.Empty;
        RegAccount = string.Empty;
        RegPhone = string.Empty;
        RegPassword = string.Empty;
        ConfirmPassword = string.Empty;

        IsLoginTabSelected = true;
        IsRegisterTabSelected = false;

        ToastQueue.Enqueue("🎉 Đăng ký tài khoản Libero thành công!");
    }

    private readonly DispatcherTimer _operatingTimer;

    [ObservableProperty]
    private string _openHours = "07:30";

    [ObservableProperty]
    private string _closeHours = "20:00";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private bool _isOperating;

    public string StatusText => IsOperating ? "Đang mở" : "Đã đóng";

    partial void OnOpenHoursChanged(string value) => CheckOperatingStatus();
    partial void OnCloseHoursChanged(string value) => CheckOperatingStatus();

    private void CheckOperatingStatus()
    {
        DateTime now = DateTime.UtcNow.AddHours(7);

        if (now.DayOfWeek == DayOfWeek.Sunday)
        {
            IsOperating = false;
            return;
        }

        if (TimeSpan.TryParse(OpenHours, out TimeSpan start) &&
            TimeSpan.TryParse(CloseHours, out TimeSpan end))
        {
            TimeSpan current = now.TimeOfDay;
            IsOperating = current >= start && current < end;
        }
        else
        {
            IsOperating = false;
        }
    }
}