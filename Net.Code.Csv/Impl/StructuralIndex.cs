#if NET
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Net.Code.Csv.Impl;

/// <summary>
/// The positions of the characters that end a run (delimiter, quote, line feed, carriage return) in the reader's
/// buffer, found in one vectorized pass per buffer instead of one search per field.
/// </summary>
internal sealed class StructuralIndex(char delimiter, char quote)
{
    private int[] _positions = [];
    private int _count;
    private int _next;
    private int _version = -1;

    public int[] Positions => _positions;
    public int Count => _count;

    /// <summary>The index in <see cref="Positions"/> of the first position at or after <paramref name="start"/>.</summary>
    public int Seek(char[] buffer, int start, int end, int version)
    {
        if (version != _version)
        {
            Build(buffer, start, end);
            _version = version;
        }
        var positions = _positions;
        var next = _next;
        while (next < _count && positions[next] < start)
        {
            next++;
        }
        _next = next;
        return next;
    }

    /// <summary>Continues at <paramref name="next"/>, which the caller reached by walking the positions.</summary>
    public void MoveTo(int next) => _next = next;

    private void Build(char[] buffer, int start, int end)
    {
        // Every step writes up to one vector's worth of positions past the count.
        if (_positions.Length < end - start + Vector256<ushort>.Count)
        {
            _positions = new int[Math.Max(end - start, buffer.Length) + Vector256<ushort>.Count];
        }
        _next = 0;
        var count = 0;
        var i = start;
        ref var source = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetArrayDataReference(buffer));
        ref var target = ref MemoryMarshal.GetArrayDataReference(_positions);
        if (Vector128.IsHardwareAccelerated)
        {
            var d = Vector256.Create((ushort)delimiter);
            var q = Vector256.Create((ushort)quote);
            var lf = Vector256.Create((ushort)'\n');
            var cr = Vector256.Create((ushort)'\r');
            for (; i <= end - Vector256<ushort>.Count; i += Vector256<ushort>.Count)
            {
                var v = Vector256.LoadUnsafe(ref source, (nuint)i);
                var hits = Vector256.Equals(v, d) | Vector256.Equals(v, q) | Vector256.Equals(v, lf) | Vector256.Equals(v, cr);
                var mask = hits.ExtractMostSignificantBits();
                while (mask != 0)
                {
                    Unsafe.Add(ref target, count++) = i + BitOperations.TrailingZeroCount(mask);
                    mask &= mask - 1;
                }
            }
        }
        for (; i < end; i++)
        {
            var c = buffer[i];
            if (c == delimiter || c == quote || c == '\n' || c == '\r')
            {
                _positions[count++] = i;
            }
        }
        _count = count;
    }
}
#endif
