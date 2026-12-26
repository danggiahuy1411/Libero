using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Shared.DTOs;
using Libero.Services;
using System.Net.Http;
using System.Net.Http.Json;

namespace Libero.ViewModels;

public partial class InboxViewModel(HttpClient http, IUserSessionService session) : BaseViewModel
{
    private readonly string? token = session.Token;
    private readonly SemaphoreSlim gate = new(1);
    [ObservableProperty] private bool isOpen;
    [ObservableProperty] private string message = "";
    [ObservableProperty] private List<Notice> items = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasUnread))]
    private int unread;
    public bool HasUnread => Unread > 0;
    partial void OnIsOpenChanged(bool value)
    {
        if (value) _ = Sync();
    }

    [RelayCommand] private void Close() => IsOpen = false;
    [RelayCommand] private Task Refresh() => Sync();
    [RelayCommand] private Task Read(Notice item) => item.IsRead ? Task.CompletedTask : Sync($"{item.Id}/read");
    [RelayCommand] private Task ReadAll() => Items.Count == 0 ? Task.CompletedTask : Sync($"read-through/{Items[0].Id}");

    public async Task Sync(string? action = null)
    {
        if (action == null && gate.CurrentCount == 0) return;
        await gate.WaitAsync();
        try
        {
            if (token == null || session.Token != token) return;
            if (action != null)
            {
                using var result = await http.PutAsync($"api/notifications/{action}", null);
                result.EnsureSuccessStatusCode();
            }
            if (session.Token != token) return;
            var inbox = await http.GetFromJsonAsync<Inbox>("api/notifications");
            if (inbox == null || session.Token != token) return;
            Unread = inbox.Unread;
            if (!Items.SequenceEqual(inbox.Items)) Items = inbox.Items;
            Message = Items.Count == 0 ? "Chưa có thông báo." : "Hiển thị tối đa 50 thông báo gần nhất.";
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            Message = "Không tải được thông báo. Hãy kiểm tra kết nối và tải lại.";
        }
        finally { gate.Release(); }
    }
}
