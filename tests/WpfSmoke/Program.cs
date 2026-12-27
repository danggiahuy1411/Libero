using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Libero;
using Libero.Services;
using Libero.Shared.DTOs;
using Libero.ViewModels;
using Libero.Views;

internal sealed class Program : HttpMessageHandler
{
    public sealed class TestPageViewModel : BaseViewModel { }

    private static readonly BookDto Book = new() { Id = 1, Author = "Author", Title = "Test book", Price = 12000, StockQuantity = 4, IsActive = true };

    public string DeliveryState { get; set; } = "Pending";
    public BookDto[]? Inventory { get; set; }
    public SalesReport? Report { get; set; }
    private int? lastQuantity;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (request.Method == HttpMethod.Put && request.RequestUri!.AbsolutePath == "/api/cart/1")
        {
            lastQuantity = request.Content!.ReadFromJsonAsync<QuantityRequest>().Result!.Quantity;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
        }
        object result = request.RequestUri!.AbsolutePath switch
        {
            "/api/staff/overview" => new Overview(24, 99, 0, 5, 12, 1, 0),
            "/api/staff/categories" => new[] { new CategoryChoice(1, "Fiction") },
            "/api/staff/books" => new[] { new WarehouseBook(1, Book.Title, Book.Author, null, 1,
                "Fiction", Book.Price, null, null, 4, true, Guid.NewGuid()) },
            "/api/staff/movements" => new[] { new Movement(1, DateTime.UtcNow, 1, Book.Title, 4, 4, "staff", "Received", null) },
            "/api/staff/orders" => new[] { new StaffOrder(new Purchase(10, DateTime.UtcNow, DeliveryState,
                24000, "Customer", "0901234567", "HCM", null, "COD", [new OrderLine(1, Book.Title, 2, Book.Price)]),
                "buyer", null, DeliveryState == "Pending"
                    ? [new StatusEntry(DateTime.UtcNow, "buyer", "Pending", null)]
                    : new[] { "Pending", "Confirmed", "Shipping", "DeliveryFailed", "Returning" }
                        .Select((status, i) => new StatusEntry(DateTime.UtcNow.AddHours(i - 4), i == 0 ? "buyer" : "staff",
                            status, status == "DeliveryFailed" ? "Khách từ chối nhận" : null, i + 1)).ToList()) },
            "/api/books/search" => new CatalogPage(240, Inventory!.Skip(request.RequestUri.Query.Contains("page=1") ? 12 : 0).Take(12).ToList()),
            "/api/books" => Inventory ?? new[] { Book },
            "/api/notifications" => new Inbox(1, [new Notice(1, "Cập nhật đơn #10",
                "Nhà sách đã xác nhận đơn hàng.", "order", false, DateTime.UtcNow)]),
            "/api/admin/reports" => Report!,
            "/api/admin/catalog" => new CatalogSetup([new Taxon(1, "Sách tổng hợp", 24)],
                [new Taxon(1, "Văn học", 1)], [new ClassifiedBook(1, Book.Title, 1, [1], Guid.NewGuid())]),
            "/api/users" => new[] { new AdminUser(1, "demo.staff", "Nguyễn Hà My", "0901234567",
                "staff@example.org", DateTime.UtcNow, "Staff", true, Guid.NewGuid()) },
            "/api/customer/addresses" => new[] { new SavedAddress(1, "Nguyễn Hà My", "0901234567", "TP.HCM", true) },
            "/api/commerce/orders" => new[] { new ServiceCase(10,"Completed",24000,"COD","Return","Test",null,null,0,0) },
            "/api/commerce/offers" => Array.Empty<Promotion>(),
            "/api/commerce/reviews" => Array.Empty<Moderation>(),
            "/api/orders/quote" => new Pricing(24000,0,0,123,"Bạc"),
            "/api/admin/members" => new[] { new MemberRow(1,"user","Minh","0900000000",null,true,Guid.NewGuid()) },
            "/api/admin/members/1/history" => new MemberHistory(1,40000,4,[new MemberPurchase(7,DateTime.UtcNow,"Cash","Completed",40000,0)]),
            "/api/retail/access" => new Assignment(5,"staff",Capability.All),
            "/api/register/shifts" => new[] { new TillShift { Id=12, OperatorId=5, Opening=50000 } },
            "/api/retail/restock" => Array.Empty<Restock>(),
            "/api/finance/staff" => new[] { new Assignment(7,"cashier",Capability.Register) },
            "/api/finance/debts" => Array.Empty<Debt>(),
            "/api/finance/entries" => Array.Empty<MoneyEntry>(),
            "/api/operations/suppliers" => new[] { new Supplier { Id=1,Name="ABC",Contact="test" } },
            "/api/operations/stock" => new[] { new StockChoice(1,"Test",1,"Books",20,null) },
            "/api/operations/receipts" => Array.Empty<ReceiptRow>(),
            "/api/operations/audit" => Array.Empty<AuditRow>(),
            "/api/cart" => new[] { new CartLine(Book, 2) },
            "/api/orders" => new[] { new Purchase(10, DateTime.UtcNow, "Pending", 24000, "Customer",
                "0901234567", "HCM", null, "COD", [new OrderLine(1, Book.Title, 2, Book.Price)]) },
            _ => throw new InvalidOperationException(request.RequestUri.AbsolutePath)
        };
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(result) });
    }

    private static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T element) yield return element;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in Find<T>(VisualTreeHelper.GetChild(root, i))) yield return child;
    }

    private static void VerifyExports(SalesReport report)
    {
        var output = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            Task.Run(() => ReportWriter.Write(report, output + ".xlsx", false)).GetAwaiter().GetResult();
            using var excel = new ClosedXML.Excel.XLWorkbook(output + ".xlsx");
            if (excel.Worksheets.Count != 5 || excel.Worksheet(1).Cell("B5").GetValue<decimal>() != report.Revenue)
                throw new Exception("Excel totals mismatch");
            Task.Run(() => ReportWriter.Write(report, output + ".pdf", true)).GetAwaiter().GetResult();
            using var pdf = PdfSharp.Pdf.IO.PdfReader.Open(output + ".pdf", PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
            if (pdf.PageCount < 5) throw new Exception("Missing PDF pages");
            Console.WriteLine($"PASS XLSX {excel.Worksheets.Count} sheets and PDF {pdf.PageCount} pages");
        }
        finally
        {
            File.Delete(output + ".xlsx");
            File.Delete(output + ".pdf");
        }
    }

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.InitializeComponent();
            // Finish startup before the preview installs its non-persistent theme.
            app.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            app.MainWindow?.Hide();
            using var handler = new Program();
            using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
            var shop = new ShoppingService(http);
            var books = new BookApiService(http);
            var window = new Window { Width = 1100, Height = 760, Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
            window.Show();
            void Render(object model, int commands, string? expected = null)
            {
                window.Content = model;
                for (int i = 0; i < 300; i++)
                {
                    window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    foreach (var expander in Find<Expander>(window).ToList()) expander.IsExpanded = true;
                    window.UpdateLayout();
                    if (Find<TextBlock>(window).Any(t => t.Text == (expected ?? Book.Title)) &&
                        Find<Button>(window).Count(b => b.Command != null) >= commands)
                    {
                        Console.WriteLine($"PASS {model.GetType().Name}");
                        return;
                    }
                    Thread.Sleep(20);
                }
                throw new Exception($"Missing content or commands: {model.GetType().Name}");
            }
            if (args.Contains("--admin-api"))
            {
                using var live = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:5189/") };
                live.DefaultRequestHeaders.Authorization = new("Bearer",
                    Environment.GetEnvironmentVariable("LIBERO_TEST_SESSION") ?? throw new Exception("Missing session"));
                var api = new AdminService(live);
                var users = new AdminUsersViewModel(api, new UserSessionService { UserId = 3 });
                Render(users, 3, "Test Employee");
                users.Query = "newemployee";
                if (users.Rows.Single().RoleName != "Customer") throw new Exception("User search mismatch");
                var setup = new AdminCatalogViewModel(api);
                Render(setup, 5, "Khoa học viễn tưởng");
                setup.Filter = "Thể loại";
                setup.Query = "Edited";
                if (setup.Rows.Single().Name != "History" || setup.Book?.Title != "Edited")
                    throw new Exception("Book classification mismatch");
                var overview = new AdminHomepageViewModel(api);
                Render(overview, 1, "Đã bán 3 cuốn");
                var reports = new AdminReportsViewModel(api);
                Render(reports, 7, "Đã bán 3 cuốn");
                var report = reports.Report ?? throw new Exception("Missing report");
                if (report.Revenue <= 0 || report.Revenue != overview.Report?.Revenue ||
                    report.Completed != 1 || reports.Bars.Sum(b => b.Revenue) != report.Revenue)
                    throw new Exception("Summary mismatch");
                VerifyExports(report);
                window.Close();
                app.Shutdown();
                return 0;
            }

            if (args.Contains("--staff-api"))
            {
                using var live = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:5189/") };
                live.DefaultRequestHeaders.Authorization = new("Bearer",
                    Environment.GetEnvironmentVariable("LIBERO_TEST_SESSION") ?? throw new Exception("Missing session"));
                var api = new StaffService(live);
                var dashboard = new StaffHomepageViewModel(api);
                Render(dashboard, 1, "25");
                if (dashboard.Summary?.Titles != 25) throw new Exception("Unexpected dashboard");
                var inventory = new WarehouseViewModel(api);
                Render(inventory, 4, "Edited");
                if (inventory.Selected?.StockQuantity != 5 || inventory.Draft.Title != "Edited")
                    throw new Exception("Stock data mismatch");
                var ledger = new StockHistoryViewModel(api);
                Render(ledger, 1, "Edited");
                if (ledger.Rows.First().Remaining != 5) throw new Exception("Stock history mismatch");
                var queue = new StaffOrdersViewModel(api);
                Render(queue, 3, "Edited");
                if (queue.Selected?.Order.Status != "Cancelled" || queue.Selected.CanAdvance ||
                    queue.Selected.Data.History.Last().Reason != "Customer request")
                    throw new Exception("Order history mismatch");
                window.Close();
                app.Shutdown();
                return 0;
            }

            var date = new DateOnly(2026, 1, 1);
            var sample = new SalesReport(date, date.AddDays(30), DateTime.UtcNow, 12000, 0, 1, 1, 0, 3, 1, 1, 0,
                Enumerable.Range(0, 31).Select(i => new SalesPoint(date.AddDays(i), i == 0 ? 12000 : 0, i == 0 ? 1 : 0)).ToList(),
                [new ProductSales(1, "Tiếng Việt · Đường về nhà", 1, 12000)], [new StaffSales("employee", 1, 12000)],
                [new StockSummary("Văn học", 1, 5, 1, 0, 60000)], []);
            if (args.Contains("--preview"))
            {
                handler.Report = sample with
                {
                    Trend = sample.Trend.Select((p, i) => p with { Revenue = 50000 * (i * 7 % 13), Sales = i % 4 }).ToList()
                };
                handler.Inventory = System.Text.Json.JsonSerializer.Deserialize<BookDto[]>(File.ReadAllText("Libero.API/Data/books.json"))!;
                int id = 0;
                foreach (var b in handler.Inventory) { b.Id = ++id; b.Category = "Sách tổng hợp"; b.IsActive = true; }
                handler.DeliveryState = "Returning";
                Preview.Run(http);
                window.Close();
                app.Shutdown();
                return 0;
            }
            var pager = new PageSlice<string>(2);
            string? row = null;
            pager.Reset(["first", "second", "third"], "third", item => row = item);
            if (row != "third" || pager.NextAvailable || !pager.PreviousAvailable) throw new Exception("Selection across pages");
            pager.PreviousCommand.Execute(null);
            if (row != "first" || pager.Items.Count != 2) throw new Exception("Page navigation");
            pager.Reset([]);
            if (pager.Items.Count != 0 || pager.Multiple) throw new Exception("Empty results");
            Console.WriteLine("PASS paged selection and empty state");
            if (App.ApiAddress(null).Port != 5000 || App.ApiAddress("https://example.org/store").AbsolutePath != "/store/")
                throw new Exception("Invalid API address normalization");
            foreach (var url in new[] { "http://example.org", "ftp://localhost", "https://user@example.org", "invalid" })
            {
                try { App.ApiAddress(url); throw new Exception("Invalid address accepted"); }
                catch (ArgumentException) { }
            }
            Console.WriteLine("PASS API address validation");
            VerifyExports(sample);
            Render(new CustomerHomepageViewModel(books, shop), 2);
            var catalog = new CustomerBookListViewModel(books, shop);
            Render(catalog, 2);
            handler.Inventory = Enumerable.Range(1, 25).Select(i => new BookDto
            {
                Id = i, Title = $"Đường về {i}", Category = "Văn học", Genres = ["Truyện ngắn"],
                Price = 10000 * i, StockQuantity = i % 2
            }).ToArray();
            var reload = catalog.LoadBooksCommand.ExecuteAsync(null);
            for (var i = 0; i < 300 && !reload.IsCompleted; i++)
            {
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                Thread.Sleep(10);
            }
            if (!reload.IsCompletedSuccessfully) throw new Exception("Catalog reload");
            if (catalog.Books.Count != 12 || !catalog.CanNext) throw new Exception("Pagination");
            catalog.NextCommand.Execute(null);
            catalog.NextCommand.Execute(null);
            if (catalog.Books.Count != 1 || catalog.CanNext) throw new Exception("Last page");
            catalog.SearchKeyword = "duong ve";
            catalog.Available = true;
            catalog.Sort = "Giá tăng dần";
            catalog.Price = "Dưới 100.000 đ";
            if (catalog.Books.Count != 5 || catalog.Books[0].Id != 1 || catalog.CanBack) throw new Exception("Catalog filters");
            catalog.Field = "Thể loại";
            catalog.SearchKeyword = "truyen ngan";
            if (catalog.Books.Count != 5) throw new Exception("Genre filter");
            catalog.SearchKeyword = "missing";
            if (catalog.Books.Count != 0 || catalog.Message == "") throw new Exception("Empty search");
            catalog.ResetCommand.Execute(null);
            if (!catalog.CanNext || catalog.Books.Count != 12) throw new Exception("Reset filters");
            catalog.Books[0].Sold = 3;
            catalog.Books[1].Sold = 8;
            catalog.Books[0].IsFavorite = true;
            catalog.Sort = "Bán chạy";
            if (catalog.Books.Count != 2 || catalog.Books[0].Sold != 8) throw new Exception("Best sellers");
            catalog.FavoritesOnly = true;
            if (catalog.Books.Single().Sold != 3) throw new Exception("Favorites");
            catalog.ResetCommand.Execute(null);
            handler.Inventory=Enumerable.Range(1,240).Select(i => new BookDto { Id=i,Title=$"Book {i}" }).ToArray();
            var large=catalog.LoadBooksCommand.ExecuteAsync(null);
            for(int i=0; i<200 && !large.IsCompleted; i++)
            {
                window.Dispatcher.Invoke(() => { },DispatcherPriority.ApplicationIdle);
                Thread.Sleep(10);
            }
            if (!large.IsCompletedSuccessfully || !catalog.CanNext) throw new Exception("Large catalog");
            catalog.NextCommand.Execute(null);
            for(int i=0; i<200 && !catalog.CanBack; i++)
            {
                window.Dispatcher.Invoke(() => { },DispatcherPriority.ApplicationIdle);
                Thread.Sleep(10);
            }
            if (catalog.Books[0].Id != 13) throw new Exception("Server paging");
            Console.WriteLine("PASS large catalog paging");
            handler.Inventory = null;
            Console.WriteLine("PASS search, sort, price, availability, paging and reset");
            var cart = new CustomerCartViewModel(shop, new UserSessionService { Token = "test" });
            Render(cart, 6);
            if (cart.TotalPrice != 24000 || !cart.CanCheckout) throw new Exception("Cart totals");
            if (cart.SelectedAddress?.Id != 1 || cart.Address != "TP.HCM") throw new Exception("Default address");
            var stale = new CartLine(Book, 7);
            cart.DecreaseQuantityCommand.Execute(stale);
            if (handler.lastQuantity != Book.StockQuantity) throw new Exception("Stock adjustment");
            Render(new CustomerOrdersViewModel(shop), 2);
            var staff = new StaffService(http);
            Render(new StaffHomepageViewModel(staff), 1, "99");
            var warehouse = new WarehouseViewModel(staff);
            Render(warehouse, 4);
            if (!warehouse.Existing || warehouse.Draft.CategoryId != 1) throw new Exception("Book selection");
            warehouse.Filter = "Sắp hết";
            if (warehouse.Rows.Count() != 1) throw new Exception("Low stock filter");
            warehouse.NewBookCommand.Execute(null);
            if (warehouse.Existing || warehouse.Draft.Title != "") throw new Exception("New book");
            Render(new StockHistoryViewModel(staff), 1);
            var orders = new StaffOrdersViewModel(staff);
            Render(orders, 3);
            if (orders.Selected?.Next != "Confirmed" || !orders.Selected.CanCancel) throw new Exception("Order controls");
            var delivery = orders.Selected.Data;
            var failed = new StaffOrderRow(delivery with { Order = delivery.Order with { Status = "DeliveryFailed" } });
            if (failed.Next != "Shipping" || failed.Alternative != "Returning" || failed.CanCancel)
                throw new Exception("Failed delivery actions");
            handler.DeliveryState = "Returning";
            var receipt = new StaffOrdersViewModel(staff);
            Render(receipt, 2, "Kiểm hàng hoàn");
            if (receipt.Selected?.Next != "Returned" || receipt.Selected.Checks.Single().Quantity != "")
                throw new Exception("Return quantities must be entered explicitly");
            receipt.AdvanceCommand.Execute(null);
            if (!receipt.Message.Contains("Nhập số lượng")) throw new Exception("Uncounted return accepted");
            receipt.Selected.Checks.Single().Quantity = "0";
            receipt.AdvanceCommand.Execute(null);
            if (!receipt.Message.Contains("lý do")) throw new Exception("Missing rejection reason accepted");
            Console.WriteLine("PASS delivery retry, return receipt and damaged stock validation");
            orders.Filter = "Hoàn thành";
            if (orders.Rows.Any() || orders.Selected != null) throw new Exception("Order status filter");
            foreach (var role in new[] { "Customer", "Staff", "Admin" })
            {
                var commerce = new CommerceWindow(shop, role) { Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
                commerce.Show();
                commerce.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                if (((TabItem)commerce.FindName("ModerationTab")).Visibility == Visibility.Visible != (role == "Admin") ||
                    ((ListBox)commerce.FindName("Cases")).Items.Count != 1 ||
                    ((Button)commerce.FindName("Refund")).Visibility == Visibility.Visible != (role == "Admin"))
                    throw new Exception("Service permissions " + role);
                commerce.Close();
                Console.WriteLine("PASS commerce " + role);
            }
            foreach (bool admin in new[] { false, true })
            {
                var ops = new OperationsWindow(shop, admin) { Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
                ops.Show();
                ops.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                if (((TabItem)ops.FindName("AuditTab")).Visibility == Visibility.Visible != admin ||
                    ((ComboBox)ops.FindName("Books")).Items.Count != 1) throw new Exception("Operations permissions");
                ops.Close();
            }
            foreach (bool admin in new[]{false,true})
            {
                var till=new RetailWindow(shop,admin) { Opacity=0,ShowInTaskbar=false,ShowActivated=false };
                till.Show();
                for(int spin=0;spin<150 && !((DockPanel)till.FindName("Body")).IsEnabled;spin++)
                {
                    till.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                    Thread.Sleep(10);
                }
                if (((TabItem)till.FindName("MoneyTab")).Visibility==Visibility.Visible != admin ||
                    ((TabItem)till.FindName("AccessTab")).Visibility==Visibility.Visible != admin ||
                    ((ListBox)till.FindName("Shifts")).Items.Count!=1 ||
                    !((Button)till.FindName("Pay")).IsEnabled) throw new Exception("Register role");
                if (((TabItem)till.FindName("MembersTab")).Visibility==Visibility.Visible != admin)
                    throw new Exception("Member role");
                if (admin)
                {
                    ((TabControl)till.FindName("Tabs")).SelectedItem=till.FindName("MembersTab");
                    ((ListBox)till.FindName("Members")).SelectedIndex=0;
                    for (int i=0; i<150 && ((ListBox)till.FindName("MemberOrders")).Items.Count==0;i++)
                    {
                        till.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                        Thread.Sleep(10);
                    }
                    if (((ListBox)till.FindName("MemberOrders")).Items.Count!=1 ||
                        !((TextBlock)till.FindName("MemberStats")).Text.Contains("4 điểm")) throw new Exception("Member history");
                }
                till.Close();
            }
            if (IsbnCode.Normalize("0-306-40615-2")!="9780306406157" ||
                IsbnCode.Normalize("9780306406158")!=null || IsbnCode.Normalize("080442957X")!="9780804429573")
                throw new Exception("ISBN check");
            string sheetPath=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xlsx");
            try
            {
                var rows=new List<ImportRow> { new("0306406152","Đường về","Tác giả",1,20000,8,15000) };
                BookSheet.Write(sheetPath,rows);
                if (!BookSheet.Read(sheetPath).SequenceEqual(rows)) throw new Exception("Workbook changed data");
            }
            finally { File.Delete(sheetPath); }
            Console.WriteLine("PASS retail roles, ISBN check digits and workbook round trip");
            var finance=new FinanceReport(date,date,DateTime.UtcNow,
                new IncomeStatement(new Margin(120000,40000,0,0),0,0,20000,5000,10000),
                [new LedgerLine(1,DateTime.UtcNow,"Tax",5000,"Thuế",null)], [new Debt(1,"A01","Vendor",40000,10000)],
                [new TillShift { Id=1,Opening=0,Sales=120000,Counted=120000 }],[]);
            var financePath=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
            try
            {
                ReportWriter.Write(finance,financePath+".xlsx",false);
                ReportWriter.Write(finance,financePath+".pdf",true);
                using var excel=new ClosedXML.Excel.XLWorkbook(financePath+".xlsx");
                using var pdf=PdfSharp.Pdf.IO.PdfReader.Open(financePath+".pdf",PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
                if (excel.Worksheets.Count!=5 || excel.Worksheet(1).Cell("B13").GetValue<decimal>()!=55000 ||
                    excel.Worksheet(1).Cell("B15").GetValue<decimal>()!=30000 || pdf.PageCount!=5)
                    throw new Exception("Finance exports");
                Console.WriteLine("PASS member lookup and financial statements in XLSX and PDF");
            }
            finally { File.Delete(financePath+".xlsx"); File.Delete(financePath+".pdf"); }
            var testBill = new Bill(1, DateTime.UtcNow, "Độc giả", "COD", 0, 0, 500000, 10000,
                Enumerable.Range(1, 50).Select(i => new BillLine(i, "Đường về", 1, 10000, 0, 0)).ToList());
            var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".pdf");
            try
            {
                InvoiceWriter.Pdf(testBill, file);
                using var invoice = PdfSharp.Pdf.IO.PdfReader.Open(file, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
                if (invoice.PageCount < 4 || !InvoiceWriter.Rows(testBill).Any(s => s.Contains($"{490000:N0}")))
                    throw new Exception("Invoice totals or pages");
                Console.WriteLine("PASS operations and multi-page sales invoice");
            }
            finally { File.Delete(file); }
            var detailsViewModel = new BookDetailsViewModel(Book, shop);
            var details = new BookDetailsView { DataContext = detailsViewModel };
            window.Content = details;
            details.UpdateLayout();
            if (!Find<TextBlock>(details).Any(t => t.Text == Book.Title)) throw new Exception("Book title");
            if (details.ActualWidth < window.ActualWidth - 32) throw new Exception("BookDetailsView did not stretch to its host");
            if (!detailsViewModel.AddToCartCommand.CanExecute(null)) throw new Exception("Book add command gate");
            detailsViewModel.CloseCommand.Execute(null);
            details.UpdateLayout();
            if (details.Visibility != Visibility.Collapsed) throw new Exception("Book close command");
            var pageViewModel = new TestPageViewModel();
            var shellView = new ShellView { DataContext = new { CurrentPageViewModel = pageViewModel } };
            window.Content = shellView;
            shellView.UpdateLayout();
            if (Find<BookDetailsView>(shellView).Any(view => view.IsVisible))
                throw new Exception("BookDetails shown without selection");
            pageViewModel.BookDetails = new BookDetailsViewModel(Book, shop);
            shellView.UpdateLayout();
            var popup = Find<BookDetailsView>(shellView).SingleOrDefault(view => view.IsVisible);
            if (popup is null)
                throw new Exception("BookDetails not shown after selection");
            if (popup.ActualWidth < shellView.ActualWidth - 2 || popup.ActualHeight < shellView.ActualHeight - 2)
                throw new Exception("BookDetails popup does not fill its host");
            pageViewModel.BookDetails.CloseCommand.Execute(null);
            shellView.UpdateLayout();
            if (Find<BookDetailsView>(shellView).Any(view => view.IsVisible))
                throw new Exception("BookDetails remained open after close");
            var unavailableDetails = new BookDetailsViewModel(
                new BookDto { IsActive = true, StockQuantity = 0 }, shop);
            if (unavailableDetails.AddToCartCommand.CanExecute(null)) throw new Exception("Book stock command gate");
            Console.WriteLine("PASS BookDetailsView");
            var confirm = new ConfirmWindow("Xác nhận", "Kiểm tra số lượng trước khi lưu")
                { Owner = window, Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
            confirm.Show();
            confirm.UpdateLayout();
            if (Find<Button>(confirm).Count() < 2) throw new Exception("Confirmation controls missing");
            confirm.Close();
            Console.WriteLine("PASS confirmation dialog");
            window.Close();
            app.Shutdown();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}
