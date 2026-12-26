using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Net;
using System.Net.Http;

namespace Libero.ViewModels;

public abstract partial class RemotePage : BaseViewModel
{
    public override bool Busy => !Ready;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Busy))] private bool ready = true;
    [ObservableProperty] private string message = "";
    protected abstract Task Load();

    [RelayCommand]
    protected Task Refresh() => Run(Load);

    protected async Task Run(Func<Task> action)
    {
        if (!Ready) return;
        Ready = false;
        Message = "";
        try { await action(); }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Conflict) { Message = ex.Message; }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        { Message = "Dữ liệu không hợp lệ. Kiểm tra các trường trước khi lưu."; }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
        { Message = "Tài khoản không có quyền thực hiện thao tác này."; }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError(ex.ToString());
            Message = "Không thể xác nhận kết quả. Hãy tải lại dữ liệu trước khi thử lại.";
        }
        finally { Ready = true; }
    }

    protected static bool Matches(string query, params string?[] values) =>
        values.Any(s => s?.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase) == true);
}
