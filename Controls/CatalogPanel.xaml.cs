using System.Windows.Controls;

namespace Libero.Controls;

public partial class CatalogPanel : UserControl
{
    public static readonly System.Windows.DependencyProperty CardWidthProperty =
        System.Windows.DependencyProperty.Register(nameof(CardWidth), typeof(double), typeof(CatalogPanel),
            new System.Windows.PropertyMetadata(210d));
    public double CardWidth
    {
        get => (double)GetValue(CardWidthProperty);
        set => SetValue(CardWidthProperty, value);
    }

    public CatalogPanel()
    {
        InitializeComponent();
        SizeChanged += (_, _) =>
        {
            var width = Math.Max(210, ActualWidth - 66);
            var columns = Math.Clamp((int)(width / 207), 2, 6);
            CardWidth = Math.Floor(width / columns);
        };
    }

    private void PageChanged(object sender, System.Windows.RoutedEventArgs e) => Scroller.ScrollToTop();
}
