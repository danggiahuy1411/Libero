namespace Libero.Shared.DTOs;

public record Notice(int Id, string Title, string Message, string? Type, bool IsRead, DateTime CreatedAt)
{
    public string Time => CreatedAt.ToUniversalTime().AddHours(7).ToString("HH:mm · dd/MM/yyyy");
}
public record Inbox(int Unread, List<Notice> Items, bool HasMore = false);
