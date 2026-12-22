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
    private static readonly BookDto Book = new() { Id = 1, Author = "Author", Title = "Test book", Price = 12000, StockQuantity = 4, IsActive = true };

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
            "/api/books" => new[] { Book },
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

    [STAThread]
    public static int Main()
    {
        try
        {
            var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.InitializeComponent();
            using var handler = new Program();
            using var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
            var shop = new ShoppingService(http);
            var books = new BookApiService(http);
            var window = new Window { Width = 1100, Height = 760, Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
            window.Show();
            void Render(object model, int commands)
            {
                window.Content = model;
                for (int i = 0; i < 100; i++)
                {
                    window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    foreach (var expander in Find<Expander>(window).ToList()) expander.IsExpanded = true;
                    window.UpdateLayout();
                    if (Find<TextBlock>(window).Any(t => t.Text == Book.Title) &&
                        Find<Button>(window).Count(b => b.Command != null) >= commands)
                    {
                        Console.WriteLine($"PASS {model.GetType().Name}");
                        return;
                    }
                    Thread.Sleep(20);
                }
                throw new Exception($"Missing content or commands: {model.GetType().Name}");
            }
            Render(new CustomerHomepageViewModel(books, shop), 2);
            Render(new CustomerBookListViewModel(books, shop), 2);
            var cart = new CustomerCartViewModel(shop, new UserSessionService { Token = "test" });
            Render(cart, 6);
            if (cart.TotalPrice != 24000 || !cart.CanCheckout) throw new Exception("Cart totals");
            var stale = new CartLine(Book, 7);
            cart.DecreaseQuantityCommand.Execute(stale);
            if (handler.lastQuantity != Book.StockQuantity) throw new Exception("Stock adjustment");
            Render(new CustomerOrdersViewModel(shop), 2);
            var details = new BookDetailsWindow { DataContext = Book, Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
            details.Show();
            details.UpdateLayout();
            if (!Find<TextBlock>(details).Any(t => t.Text == Book.Title)) throw new Exception("Book title");
            Console.WriteLine("PASS BookDetailsWindow");
            details.Close();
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
