using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using System.ComponentModel.DataAnnotations;
using System.Windows;
using PasswordBox = System.Windows.Controls.PasswordBox;

namespace Libero.ViewModels;

public partial class AdminUsersViewModel : RemotePage
{
    private readonly AdminService api;
    private readonly int actor;
    private List<AdminUser> users = [];
    [ObservableProperty] private string query = "";
    [ObservableProperty] private string filter = "Tất cả";
    [ObservableProperty] private AdminUser? selected;
    [ObservableProperty] private bool active;
    [ObservableProperty] private string role = "";
    [ObservableProperty] private string username = "";
    [ObservableProperty] private string fullName = "";
    [ObservableProperty] private string phone = "";
    [ObservableProperty] private bool creating;
    public string[] Roles { get; } = ["Customer", "Staff", "Admin"];
    public string[] Filters { get; } = ["Tất cả", "Customer", "Staff", "Admin", "Đã khóa"];
    public bool Editable => Selected != null && Selected.Id != actor;
    public IEnumerable<AdminUser> Rows => users.Where(u =>
        Matches(Query, u.Username, u.FullName, u.Phone, u.Email) &&
        (Filter == "Tất cả" || Filter == u.RoleName || (Filter == "Đã khóa" && !u.IsActive)));

    public AdminUsersViewModel(AdminService service, IUserSessionService session)
    {
        api = service;
        actor = session.UserId;
        _ = Refresh();
    }

    partial void OnQueryChanged(string value) => Select(Selected?.Id);
    partial void OnFilterChanged(string value) => Select(Selected?.Id);
    partial void OnSelectedChanged(AdminUser? value)
    {
        Role = value?.RoleName ?? "";
        Active = value?.IsActive ?? false;
        OnPropertyChanged(nameof(Editable));
    }

    private void Select(int? id)
    {
        OnPropertyChanged(nameof(Rows));
        Selected = Rows.FirstOrDefault(u => u.Id == id) ?? Rows.FirstOrDefault();
        OnSelectedChanged(Selected);
    }

    protected override async Task Load()
    {
        users = await api.Users();
        Select(Selected?.Id);
    }

    [RelayCommand]
    private Task Create(PasswordBox password) => Run(async () =>
    {
        var data = new CreateStaff(Username.Trim(), FullName.Trim(), Phone.Trim(), password.Password);
        password.Clear();
        if (!Validator.TryValidateObject(data, new ValidationContext(data), new List<ValidationResult>(), true)
            || string.IsNullOrWhiteSpace(data.Username) || string.IsNullOrWhiteSpace(data.FullName)
            || data.Password.Length is < 8 or > 128 || !System.Text.RegularExpressions.Regex.IsMatch(data.Phone, @"^[+]?[0-9]{9,15}$"))
        {
            Message = "Nhập tên, họ tên, điện thoại 9–15 chữ số và mật khẩu 8–128 ký tự.";
            return;
        }
        var id = await api.Create(data);
        Username = FullName = Phone = Query = "";
        Filter = "Tất cả";
        Creating = false;
        users = await api.Users();
        Select(id);
        Message = $"Đã tạo tài khoản nhân viên {data.Username}.";
    });

    [RelayCommand]
    private Task Save() => Run(async () =>
    {
        if (Selected is not { } user || !Editable) return;
        if (Role == user.RoleName && Active == user.IsActive) { Message = "Chưa có thay đổi."; return; }
        var state = Active ? "Hoạt động" : "Khóa tài khoản";
        if (MessageBox.Show($"{user.Username} · {Role} · {state}\nCác phiên hiện tại sẽ hết hiệu lực.",
            "Xác nhận thay đổi quyền", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
        await api.Access(user.Id, new ChangeAccess(Role, Active, user.AccessVersion));
        await Load();
        Message = $"Đã cập nhật quyền cho {user.Username}.";
    });
}
