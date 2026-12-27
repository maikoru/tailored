// Ported from tailwind-merge lru-cache.ts (MIT, Copyright (c) 2021 Dany Castillo); see THIRD-PARTY-NOTICES.md.

using System.Collections.Concurrent;

namespace Tailored;

/// <summary>
/// Thread-safe approximation of an LRU cache, as upstream: two generations. New entries go to the
/// current one; when it exceeds the limit it becomes the previous one and the old previous one is
/// dropped. A hit in the previous generation is promoted, so hot entries survive a swap. The cache
/// never holds more than about twice the limit.
/// </summary>
internal sealed class LruCache
{
    private readonly int _maxSize;
    private readonly Lock _swapLock = new();
    private volatile ConcurrentDictionary<string, string> _current = new(StringComparer.Ordinal);
    private volatile ConcurrentDictionary<string, string> _previous = new(StringComparer.Ordinal);
    private int _currentCount;

    internal LruCache(int maxSize) => _maxSize = maxSize;

    internal int Count => _current.Count + _previous.Count;

    internal bool TryGet(string key, out string value)
    {
        if (_maxSize < 1)
        {
            value = string.Empty;
            return false;
        }

        if (_current.TryGetValue(key, out value!))
        {
            return true;
        }

        if (_previous.TryGetValue(key, out value!))
        {
            Set(key, value);
            return true;
        }

        return false;
    }

    internal void Set(string key, string value)
    {
        if (_maxSize < 1)
        {
            return;
        }

        var current = _current;
        if (!current.TryAdd(key, value))
        {
            current[key] = value;
            return;
        }

        if (Interlocked.Increment(ref _currentCount) <= _maxSize)
        {
            return;
        }

        // Swap, not eviction: crossing max size retires the whole generation to `previous` and
        // starts fresh. The re-check inside the lock is double-check-on-published-volatile: a
        // racing thread may already have swapped this exact generation (current == _current).
        // Adds that lose the race against the swap land in the retired generation and age out -
        // acceptable because misses are always correct (see type doc: deliberate approximation).
        lock (_swapLock)
        {
            if (current == _current && Volatile.Read(ref _currentCount) > _maxSize)
            {
                _previous = current;
                _current = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
                Volatile.Write(ref _currentCount, 0);
            }
        }
    }
}
