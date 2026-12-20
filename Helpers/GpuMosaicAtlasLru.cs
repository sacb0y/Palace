namespace Palace.Helpers;

/// <summary>
/// GPU mosaic atlas slot LRU. Visible / uploading keys can be pinned so a
/// frame never evicts a tile it is about to draw. Off WinUI for Palace.Tests.
/// Native <c>palace_gpu</c> stores pixels in the slot this cache assigns.
/// </summary>
public sealed class GpuMosaicAtlasLru
{
    public const int DefaultCapacity = 128;

    private readonly int _capacity;
    private readonly Dictionary<string, int> _idToSlot = new(StringComparer.Ordinal);
    private readonly string?[] _slotToId;
    private readonly LinkedList<string> _order = new();
    private readonly Dictionary<string, LinkedListNode<string>> _nodes = new(StringComparer.Ordinal);
    private readonly Stack<int> _free = new();
    private readonly HashSet<string> _pins = new(StringComparer.Ordinal);

    public GpuMosaicAtlasLru(int capacity = DefaultCapacity)
    {
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _capacity = capacity;
        _slotToId = new string?[capacity];
        for (var i = capacity - 1; i >= 0; i--)
        {
            _free.Push(i);
        }
    }

    public int Capacity => _capacity;

    public int ResidentCount => _idToSlot.Count;

    public int FreeCount => _free.Count;

    public bool TryGetSlot(string id, out int slot)
    {
        if (_idToSlot.TryGetValue(id, out slot))
        {
            Touch(id);
            return true;
        }

        slot = -1;
        return false;
    }

    public bool TryInsert(string id, out int slot, out string? evicted)
    {
        if (!TryReserveSlot(id, out slot, out evicted))
        {
            return false;
        }

        if (!_idToSlot.ContainsKey(id))
        {
            CommitInsert(id, slot);
        }

        return true;
    }

    /// <summary>Reserve a slot for native upload; call <see cref="CommitInsert"/> only after upload succeeds.</summary>
    public bool TryReserveSlot(string id, out int slot, out string? evicted)
    {
        evicted = null;
        if (string.IsNullOrEmpty(id))
        {
            slot = -1;
            return false;
        }

        if (_idToSlot.TryGetValue(id, out slot))
        {
            Touch(id);
            return true;
        }

        if (_free.Count == 0)
        {
            if (!TryEvict(out var victim, out var victimSlot))
            {
                slot = -1;
                return false;
            }

            evicted = victim;
            slot = victimSlot;
            _slotToId[slot] = null;
            return true;
        }

        slot = _free.Pop();
        _slotToId[slot] = null;
        return true;
    }

    public void CommitInsert(string id, int slot)
    {
        if (string.IsNullOrEmpty(id) || slot < 0 || slot >= _capacity)
        {
            return;
        }

        if (_idToSlot.TryGetValue(id, out var existing) && existing == slot)
        {
            Touch(id);
            return;
        }

        _slotToId[slot] = id;
        _idToSlot[id] = slot;
        if (_nodes.TryGetValue(id, out var node))
        {
            _order.Remove(node);
        }

        _nodes[id] = _order.AddFirst(id);
    }

    public void AbortReserve(int slot, string? evicted)
    {
        if (slot < 0 || slot >= _capacity)
        {
            return;
        }

        if (!string.IsNullOrEmpty(_slotToId[slot]))
        {
            return;
        }

        if (!string.IsNullOrEmpty(evicted))
        {
            _slotToId[slot] = evicted;
            _idToSlot[evicted] = slot;
            _nodes[evicted] = _order.AddLast(evicted);
            return;
        }

        _slotToId[slot] = null;
        _free.Push(slot);
    }

    public void Pin(string id, bool pinned)
    {
        if (string.IsNullOrEmpty(id))
        {
            return;
        }

        if (pinned)
        {
            _pins.Add(id);
        }
        else
        {
            _pins.Remove(id);
        }
    }

    public void ClearPins() => _pins.Clear();

    public void Reset()
    {
        _idToSlot.Clear();
        _order.Clear();
        _nodes.Clear();
        _pins.Clear();
        _free.Clear();
        for (var i = 0; i < _capacity; i++)
        {
            _slotToId[i] = null;
        }

        for (var i = _capacity - 1; i >= 0; i--)
        {
            _free.Push(i);
        }
    }

    private void Touch(string id)
    {
        if (_nodes.TryGetValue(id, out var node))
        {
            _order.Remove(node);
            _nodes[id] = _order.AddFirst(id);
        }
    }

    private bool TryEvict(out string victim, out int slot)
    {
        for (var node = _order.Last; node is not null; node = node.Previous)
        {
            var id = node.Value;
            if (_pins.Contains(id))
            {
                continue;
            }

            victim = id;
            slot = _idToSlot[id];
            _order.Remove(node);
            _nodes.Remove(id);
            _idToSlot.Remove(id);
            _slotToId[slot] = null;
            return true;
        }

        victim = "";
        slot = -1;
        return false;
    }
}
