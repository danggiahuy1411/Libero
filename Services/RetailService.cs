using Libero.Shared.DTOs;
using System.Net.Http;
using System.Net.Http.Json;

namespace Libero.Services;

public sealed partial class ShoppingService
{
    private async Task<T> Post<T>(string path,object input)
    {
        using var response=await http.PostAsJsonAsync(path,input);
        await Check(response);
        return await response.Content.ReadFromJsonAsync<T>() ?? throw new HttpRequestException();
    }

    public Task<MemberMatch> Match(string phone) => Post<MemberMatch>("api/register/member",phone);
    public Task<List<MemberRow>> Members(string q,int? before) =>
        Read<List<MemberRow>>($"api/admin/members?q={Uri.EscapeDataString(q)}&before={before}");
    public Task<MemberHistory> History(int id,int? before=null) =>
        Read<MemberHistory>($"api/admin/members/{id}/history?before={before}");
    public Task EditMember(int id,MemberEdit value) => Send(HttpMethod.Put,$"api/admin/members/{id}",value);
    public Task ChangeMember(MemberRow member) => Send(HttpMethod.Put,$"api/users/{member.Id}/access",
        new ChangeAccess("Customer",!member.Active,member.Version));
    public Task<FinanceReport> Financials(DateTime from,DateTime to) =>
        Read<FinanceReport>($"api/finance/report?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
    public Task<Assignment> Access() => Read<Assignment>("api/retail/access");
    public Task<List<Assignment>> Operators() => Read<List<Assignment>>("api/finance/staff");
    public Task Grant(int id,Capability rights) => Send(HttpMethod.Put,$"api/finance/staff/{id}",rights);
    public Task<List<TillShift>> Shifts() => Read<List<TillShift>>("api/register/shifts");
    public Task<TillShift> OpenShift(ShiftCash cash) => Post<TillShift>("api/register/open",cash);
    public Task<TillShift> CloseShift(int id,ShiftCash cash) => Post<TillShift>($"api/register/{id}/close",cash);
    public Task<List<SaleResult>> TillSales(int id) => Read<List<SaleResult>>($"api/register/{id}/sales");
    public Task<List<CounterBook>> FindBooks(string q) => Read<List<CounterBook>>($"api/register/books?q={Uri.EscapeDataString(q)}");
    public Task<SaleResult> Sell(SaleRequest request) => Post<SaleResult>("api/register/sell",request);
    public Task<List<Restock>> Restock() => Read<List<Restock>>("api/retail/restock");
    public Task AssignIsbn(int id,string code) => Send(HttpMethod.Put,$"api/retail/books/{id}/isbn",code);
    public Task<List<ImportRow>> ExportBooks() => Read<List<ImportRow>>("api/retail/export");
    public Task<ImportResult> ImportBooks(ImportBatch batch) => Post<ImportResult>("api/retail/import",batch);
    public Task<List<Debt>> Debts() => Read<List<Debt>>("api/finance/debts");
    public Task<List<MoneyEntry>> Entries(int? before=null) => Read<List<MoneyEntry>>($"api/finance/entries?before={before}");
    public Task<int> Record(MoneyRequest input) => Post<int>("api/finance/entries",input);
    public Task<IncomeStatement> Statement(DateTime from,DateTime to) =>
        Read<IncomeStatement>($"api/finance/statement?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");
}