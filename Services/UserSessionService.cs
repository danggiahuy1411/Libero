using CommunityToolkit.Mvvm.ComponentModel;
using System.ComponentModel;

namespace Libero.Services;

public interface IUserSessionService : INotifyPropertyChanged
{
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
    [ObservableProperty]
    private int userId;

    [ObservableProperty]
    private string currentRole = "Customer";

    [ObservableProperty]
    private string userName = "Lê Minh Anh";

    [ObservableProperty]
    private string userInitials = "AL";

    [ObservableProperty]
    private string email = string.Empty;

    [ObservableProperty]
    private string phoneNumber = string.Empty;

    [ObservableProperty]
    private string address = string.Empty;

    [ObservableProperty]
    private string identityCard = string.Empty;
}