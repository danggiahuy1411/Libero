using Libero.Services;
using Libero.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Libero.Views;

public partial class ShellView : UserControl
{
    private readonly DispatcherTimer poll = new() { Interval = TimeSpan.FromSeconds(45) };
    private readonly DispatcherTimer dismiss = new() { Interval = TimeSpan.FromSeconds(4) };
    private bool? compact;

    public ShellView()
    {
        InitializeComponent();
        dismiss.Tick += (_, _) => { Toast.Visibility = Visibility.Collapsed; dismiss.Stop(); };
        poll.Tick += (_, _) => Sync();
        Loaded += (_, _) =>
        {
            Resize();
            Feedback.Toast += ShowToast;
            ShoppingService.CartChanged += OnCartChanged;
            ShoppingService.CartCountChanged += OnCartCountChanged;
            poll.Start();
            Sync();
            SyncCart();
        };
        Unloaded += (_, _) =>
        {
            Feedback.Toast -= ShowToast;
            ShoppingService.CartChanged -= OnCartChanged;
            ShoppingService.CartCountChanged -= OnCartCountChanged;
            poll.Stop();
            dismiss.Stop();
        };
        DataContextChanged += (_, _) =>
        {
            compact = null;
            Resize();
            if (IsLoaded)
            {
                Sync();
                SyncCart();
            }
        };
        SizeChanged += (_, _) => Resize();
    }

    private void Resize()
    {
        if (DataContext is not ShellViewModel vm || ActualWidth <= 0) return;
        var small = ActualWidth < 1030;
        if (small != compact) vm.IsNavCollapsed = small;
        compact = small;
    }

    private void Sync()
    {
        if (DataContext is ShellViewModel vm) _ = vm.Mail.Sync();
    }

    private void SyncCart()
    {
        if (DataContext is ShellViewModel vm) _ = vm.SyncCartAsync();
    }

    private void OnCartChanged() => SyncCart();
    private void OnCartCountChanged(int count)
    {
        if (DataContext is ShellViewModel vm) vm.SetCartCount(count);
    }

    private void ShowToast(string message)
    {
        ToastText.Text = message;
        Toast.Visibility = Visibility.Visible;
        dismiss.Stop();
        dismiss.Start();
        Sync();
    }
}
