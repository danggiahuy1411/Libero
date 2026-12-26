using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using MaterialDesignThemes.Wpf;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace Libero.ViewModels;

public partial class AccountSettingViewModel : BaseViewModel
{
    private readonly IUserSessionService _userSession;
    private readonly IAccountApiService _accountApiService;

    private readonly INavigationService _navigation;

    private readonly HttpClient _http;
    [RelayCommand] private void VerifyEmail() => new Libero.Views.EmailWindow(_http, false).ShowDialog();

    public AccountSettingViewModel(INavigationService navigation, IUserSessionService userSession, IAccountApiService accountApiService, HttpClient http)
    {
        _userSession = userSession;
        _accountApiService = accountApiService;
        _http = http;
        _navigation = navigation;

        FullName = userSession.UserName ?? string.Empty;
        Email = userSession.Email ?? string.Empty;
        PhoneNumber = userSession.PhoneNumber ?? string.Empty;
        Address = userSession.Address ?? string.Empty;
        IdentityCard = userSession.IdentityCard ?? string.Empty;
    }

    public SnackbarMessageQueue ToastQueue { get; } = new(TimeSpan.FromSeconds(3));

    // --- Phần Hồ sơ ---
    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Vui lòng nhập họ tên")]
    [MaxLength(100, ErrorMessage = "Họ tên không được vượt quá 100 ký tự")]
    private string fullName = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Vui lòng nhập email")]
    [EmailAddress(ErrorMessage = "Email không đúng định dạng")]
    [MaxLength(255, ErrorMessage = "Email không được vượt quá 255 ký tự")]
    private string email = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Vui lòng nhập số điện thoại")]
    [RegularExpression(ShopRules.PhonePattern, ErrorMessage = ShopRules.PhoneMessage)]
    private string phoneNumber = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Vui lòng nhập địa chỉ")]
    [MaxLength(255, ErrorMessage = "Địa chỉ không được vượt quá 255 ký tự")]
    private string address = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [MaxLength(30, ErrorMessage = "Thẻ CCCD không được vượt quá 30 ký tự")]
    private string identityCard = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Nhập mật khẩu hiện tại để lưu hồ sơ")]
    private string profilePassword = string.Empty;

    // --- Phần Đổi mật khẩu ---
    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Nhập mật khẩu hiện tại")]
    private string currentPassword = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Nhập mật khẩu mới")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Mật khẩu mới cần từ 8 đến 128 ký tự")]
    private string newPassword = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Nhập lại mật khẩu mới")]
    private string confirmNewPassword = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSubmit))]
    private bool isBusy;

    public bool CanSubmit => !IsBusy;

    private static readonly string[] ProfileFields =
    [
        nameof(FullName),
        nameof(Email),
        nameof(PhoneNumber),
        nameof(Address),
        nameof(IdentityCard),
        nameof(ProfilePassword)
    ];

    private static readonly string[] PasswordFields =
    [
        nameof(CurrentPassword),
        nameof(NewPassword),
        nameof(ConfirmNewPassword)
    ];

    private bool ValidateFields(IEnumerable<string> propertyNames)
    {
        foreach (var name in propertyNames)
        {
            var value = GetType().GetProperty(name)?.GetValue(this);
            ValidateProperty(value, name);
        }

        return !GetErrors().Any(e => propertyNames.Contains(e.MemberNames.FirstOrDefault() ?? string.Empty));
    }

    private void ClearFields(IEnumerable<string> propertyNames)
    {
        foreach (var name in propertyNames)
            ClearErrors(name);
    }

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private async Task SaveProfile()
    {
        ClearFields(PasswordFields);
        if (!ValidateFields(ProfileFields)) return;

        var trimmedName = FullName.Trim();
        var trimmedEmail = Email.Trim();
        var trimmedPhone = PhoneNumber.Trim();
        var trimmedAddress = Address.Trim();
        var trimmedIdCard = IdentityCard.Trim();

        IsBusy = true;
        try
        {
            await _accountApiService.UpdateProfileAsync(_userSession.UserId, new UpdateProfileRequestDto
            {
                CurrentPassword = ProfilePassword,
                FullName = trimmedName,
                Email = trimmedEmail,
                Phone = trimmedPhone,
                Address = trimmedAddress,
                IdentityCard = trimmedIdCard
            });

            _userSession.UserName = trimmedName;
            _userSession.UserInitials = _userSession.CurrentRole switch
            {
                "Admin" => "AD",
                "Staff" => "NV",
                _ => GetInitials(trimmedName)
            };
            _userSession.Email = trimmedEmail;
            _userSession.PhoneNumber = trimmedPhone;
            _userSession.Address = trimmedAddress;
            _userSession.IdentityCard = trimmedIdCard;

            ProfilePassword = string.Empty;
            ClearErrors(nameof(ProfilePassword));
            ToastQueue.Enqueue("Đã lưu thông tin hồ sơ.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.UnprocessableEntity)
        {
            ToastQueue.Enqueue("Mật khẩu hiện tại không đúng.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            ToastQueue.Enqueue("Không tìm thấy tài khoản cần cập nhật.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict)
        {
            ToastQueue.Enqueue("Thông tin hồ sơ không hợp lệ hoặc đã bị trùng.");
        }
        catch (HttpRequestException)
        {
            ToastQueue.Enqueue("Không thể lưu hồ sơ. Vui lòng thử lại.");
        }
        catch (TaskCanceledException)
        {
            ToastQueue.Enqueue("Yêu cầu lưu hồ sơ hết thời gian chờ. Vui lòng thử lại.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private async Task ChangePassword()
    {
        ClearFields(ProfileFields);
        if (!ValidateFields(PasswordFields)) return;

        if (NewPassword != ConfirmNewPassword)
        {
            ToastQueue.Enqueue("Mật khẩu mới nhập lại chưa khớp.");
            return;
        }

        IsBusy = true;
        try
        {
            await _accountApiService.ChangePasswordAsync(_userSession.UserId, new ChangePasswordRequestDto
            {
                CurrentPassword = CurrentPassword,
                NewPassword = NewPassword
            });

            CurrentPassword = string.Empty;
            NewPassword = string.Empty;
            ConfirmNewPassword = string.Empty;
            ProfilePassword = string.Empty;

            ClearFields(PasswordFields);
            await _navigation.LogoutAsync();
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.UnprocessableEntity)
        {
            ToastQueue.Enqueue("Mật khẩu hiện tại không đúng.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            ToastQueue.Enqueue("Không tìm thấy tài khoản cần cập nhật.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        {
            ToastQueue.Enqueue("Mật khẩu mới không đáp ứng yêu cầu.");
        }
        catch (HttpRequestException)
        {
            ToastQueue.Enqueue("Không thể cập nhật mật khẩu. Vui lòng thử lại.");
        }
        catch (TaskCanceledException)
        {
            ToastQueue.Enqueue("Yêu cầu đổi mật khẩu hết thời gian chờ. Vui lòng thử lại.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string GetInitials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "US";
        if (parts.Length == 1) return parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant();
        return $"{parts[0][0]}{parts[^1][0]}".ToUpperInvariant();
    }
}