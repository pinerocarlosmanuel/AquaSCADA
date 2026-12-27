using AquaScada.Core.Models;

namespace AquaScada.Core.Scada;

/// <summary>Buffer circular thread-safe con el histórico reciente de una señal.</summary>
public sealed class TagHistory
{
    private readonly object _gate = new();
    private readonly TagSample[] _buffer;
    private int _start;
    private int _count;

    public TagHistory(int capacity = 1800)
    {
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _buffer = new TagSample[capacity];
    }

    public int Capacity => _buffer.Length;

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _count;
            }
        }
    }

    public void Add(TagSample sample)
    {
        lock (_gate)
        {
            if (_count < _buffer.Length)
            {
                _buffer[(_start + _count) % _buffer.Length] = sample;
                _count++;
            }
            else
            {
                _buffer[_start] = sample;
                _start = (_start + 1) % _buffer.Length;
            }
        }
    }

    /// <summary>Copia todos los puntos en orden cronológico.</summary>
    public TagSample[] Snapshot()
    {
        lock (_gate)
        {
            var result = new TagSample[_count];
            for (var i = 0; i < _count; i++)
            {
                result[i] = _buffer[(_start + i) % _buffer.Length];
            }

            return result;
        }
    }

    /// <summary>Copia los puntos cuya marca de tiempo es posterior a <paramref name="minTimestamp"/>.</summary>
    public TagSample[] SnapshotSince(DateTimeOffset minTimestamp)
    {
        lock (_gate)
        {
            var result = new List<TagSample>(_count);
            for (var i = 0; i < _count; i++)
            {
                var s = _buffer[(_start + i) % _buffer.Length];
                if (s.Timestamp >= minTimestamp)
                {
                    result.Add(s);
                }
            }

            return result.ToArray();
        }
    }
}
