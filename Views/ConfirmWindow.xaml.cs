using System.Windows;

namespace Libero.Views;

public partial class ConfirmWindow : Window
{
    public ConfirmWindow(string title, string message)
    {
        InitializeComponent();
        Title = title;
        Body.Text = message;
        Loaded += (_, _) => Back.Focus();
    }

    private void Proceed(object sender, RoutedEventArgs args) => DialogResult = true;
}
