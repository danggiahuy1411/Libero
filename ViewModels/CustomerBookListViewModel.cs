using Libero.Services;

namespace Libero.ViewModels;

public sealed class CustomerBookListViewModel(IBookApiService books, ShoppingService shopping)
    : CatalogViewModel(books, shopping, false);
