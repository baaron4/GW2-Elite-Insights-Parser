using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;

namespace GW2EIParserAvalonia.Collections;

internal sealed class FilteredCollectionView :
    IReadOnlyList<object>,
    IList,
    INotifyCollectionChanged,
    INotifyPropertyChanged
{
    private readonly IEnumerable _source;
    private readonly List<object> _items = [];

    private Func<object, bool>? _filter;

    public FilteredCollectionView(IEnumerable source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _source = source;

        if (_source is INotifyCollectionChanged observable)
        {
            observable.CollectionChanged += OnSourceCollectionChanged;
        }

        Refresh();
    }

    public Func<object, bool>? Filter
    {
        get => _filter;
        set
        {
            _filter = value;
            Refresh();
        }
    }

    public int Count => _items.Count;

    public object this[int index] => _items[index];

    bool IList.IsReadOnly => true;

    bool IList.IsFixedSize => true;

    object? IList.this[int index]
    {
        get => _items[index];
        set => throw new NotSupportedException();
    }

    int IList.Add(object? value) => throw new NotSupportedException();

    void IList.Clear() => throw new NotSupportedException();

    bool IList.Contains(object? value) => value is not null && _items.Contains(value);

    int IList.IndexOf(object? value) => value is null ? -1 : _items.IndexOf(value);

    void IList.Insert(int index, object? value) => throw new NotSupportedException();

    void IList.Remove(object? value) => throw new NotSupportedException();

    void IList.RemoveAt(int index) => throw new NotSupportedException();

    bool ICollection.IsSynchronized => false;

    object ICollection.SyncRoot => ((ICollection)_items).SyncRoot;

    void ICollection.CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);

    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool PassesFilter(object item)
    {
        return Filter?.Invoke(item) ?? true;
    }

    public void Refresh()
    {
        var filteredItems = new List<object>();

        foreach (var item in _source)
        {
            if (item is not null && PassesFilter(item))
            {
                filteredItems.Add(item);
            }
        }

        _items.Clear();
        _items.AddRange(filteredItems);

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Count)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }

    private void OnSourceCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Refresh();
    }

    public IEnumerator<object> GetEnumerator()
    {
        return _items.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
