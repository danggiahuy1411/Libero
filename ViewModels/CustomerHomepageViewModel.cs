using Libero.Services;

namespace Libero.ViewModels;

public sealed class CustomerHomepageViewModel(IBookApiService books, ShoppingService shopping)
    : CatalogViewModel(books, shopping, true);
