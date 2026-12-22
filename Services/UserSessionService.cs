using CommunityToolkit.Mvvm.ComponentModel;
using System.ComponentModel;

namespace Libero.Services;

public interface IUserSessionService : INotifyPropertyChanged
{
    string? Token { get; set; }
    void Reset();
    int UserId { get; set; }
    string CurrentRole { get; set; }
    string UserName { get; set; }
    string UserInitials { get; set; }
    string Email { get; set; }
    string PhoneNumber { get; set; }
    string Address { get; set; }
    string IdentityCard { get; set; }
}

public partial class UserSessionService : ObservableObject, IUserSessionService
{
    public string? Token { get; set; }

    public void Reset()
    {
        Token = null;
        UserId = 0;
        CurrentRole = UserName = UserInitials = Email = PhoneNumber = Address = IdentityCard = string.Empty;
    }

    [ObservableProperty]
    private int userId;

    [ObservableProperty]
    private string currentRole = string.Empty;

    [ObservableProperty]
    private string userName = string.Empty;

    [ObservableProperty]
    private string userInitials = string.Empty;

    [ObservableProperty]
    private string email = string.Empty;

    [ObservableProperty]
    private string phoneNumber = string.Empty;

    [ObservableProperty]
    private string address = string.Empty;

    [ObservableProperty]
    private string identityCard = string.Empty;
}