using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;
using System.Net;
using System.Net.Http;

namespace Libero.ViewModels;

public abstract partial class StaffPage(StaffService service) : BaseViewModel
{
    protected StaffService Api => service;
    [ObservableProperty] private bool ready = true;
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

public partial class StaffHomepageViewModel : StaffPage
{
    [ObservableProperty] private Overview? summary;
    public StaffHomepageViewModel(StaffService service) : base(service) => _ = Refresh();
    protected override async Task Load() => Summary = await Api.Overview();
}

public partial class StockHistoryViewModel : StaffPage
{
    private List<Movement> all = [];
    [ObservableProperty] private string query = "";
    [ObservableProperty] private string filter = "Tất cả";
    public string[] Filters { get; } = ["Tất cả", "Nhập", "Xuất", "Theo đơn", "Điều chỉnh thủ công"];
    public IEnumerable<Movement> Rows => all.Where(m =>
        Matches(Query, m.Title, m.Reason, m.Staff, m.OrderId?.ToString(), m.BookId.ToString()) &&
        Filter switch
        {
            "Nhập" => m.Change > 0, "Xuất" => m.Change < 0,
            "Theo đơn" => m.OrderId != null, "Điều chỉnh thủ công" => m.OrderId == null, _ => true
        });
    partial void OnQueryChanged(string value) => OnPropertyChanged(nameof(Rows));
    partial void OnFilterChanged(string value) => OnPropertyChanged(nameof(Rows));

    public StockHistoryViewModel(StaffService service) : base(service) => _ = Refresh();
    protected override async Task Load()
    {
        all = await Api.Movements();
        OnPropertyChanged(nameof(Rows));
        if (all.Count == 0) Message = "Chưa có giao dịch kho.";
    }
}
