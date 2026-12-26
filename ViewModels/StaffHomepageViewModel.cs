using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Libero.Services;
using Libero.Shared.DTOs;

namespace Libero.ViewModels;

public abstract class StaffPage(StaffService service) : RemotePage
{
    protected StaffService Api => service;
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
    public PageSlice<Movement> Pager { get; } = new();
    public IEnumerable<Movement> Rows => all.Where(m =>
        Matches(Query, m.Title, m.Reason, m.Staff, m.OrderId?.ToString(), m.BookId.ToString()) &&
        Filter switch
        {
            "Nhập" => m.Change > 0, "Xuất" => m.Change < 0,
            "Theo đơn" => m.OrderId != null, "Điều chỉnh thủ công" => m.OrderId == null, _ => true
        });
    partial void OnQueryChanged(string value) => Pager.Reset(Rows);
    partial void OnFilterChanged(string value) => Pager.Reset(Rows);

    public StockHistoryViewModel(StaffService service) : base(service) => _ = Refresh();
    protected override async Task Load()
    {
        all = await Api.Movements();
        Pager.Reset(Rows);
        if (all.Count == 0) Message = "Chưa có giao dịch kho.";
    }
}
