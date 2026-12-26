using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Libero.ViewModels;

public partial class PageSlice<T>(int size = 20) : ObservableObject where T : class
{
    private List<T> source = [];
    private int index;
    private Action<T?>? select;
    public IReadOnlyList<T> Items { get; private set; } = [];
    public bool Multiple => source.Count > size;
    public bool PreviousAvailable => index > 0;
    public bool NextAvailable => (index + 1) * size < source.Count;
    public string Range => source.Count == 0 ? "Không có kết quả" :
        $"{index * size + 1}–{index * size + Items.Count} / {source.Count}";

    public void Reset(IEnumerable<T> filtered, T? preferred = null, Action<T?>? selection = null)
    {
        source = filtered.ToList();
        select = selection;
        var position = preferred == null ? -1 : source.IndexOf(preferred);
        Present(Math.Max(position, 0) / size, position < 0 ? null : source[position]);
    }

    private void Present(int page, T? preferred = null)
    {
        index = page;
        Items = source.Skip(index * size).Take(size).ToList();
        OnPropertyChanged(string.Empty);
        select?.Invoke(preferred ?? Items.FirstOrDefault());
    }

    [RelayCommand] private void Previous() { if (PreviousAvailable) Present(index - 1); }
    [RelayCommand] private void Next() { if (NextAvailable) Present(index + 1); }
}
