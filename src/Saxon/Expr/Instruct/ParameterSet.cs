// Ported from net/sf/saxon/expr/instruct/ParameterSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The parameters passed to a template (by <c>xsl:apply-templates</c>, <c>xsl:call-template</c>
/// and the rest): a small map from parameter names to values, which records for each value
/// whether it has already been checked against the parameter's declared type.
/// </summary>
internal class ParameterSet
{
    /// <summary>A parameter wasn't supplied.</summary>
    public const int NotSupplied = 0;

    /// <summary>A parameter was supplied, and its value must be checked against the declared type.</summary>
    public const int Supplied = 1;

    /// <summary>A parameter was supplied, and its value was already checked.</summary>
    public const int SuppliedAndChecked = 2;

    private StructuredQName[] _keys;
    private ISequence[] _values;
    private bool[] _typeChecked;

    /// <summary>An empty parameter set (which must not be changed).</summary>
    public static ParameterSet Empty { get; } = new(0);

    /// <summary>Creates an empty parameter set.</summary>
    public ParameterSet()
        : this(10)
    {
    }

    /// <summary>Creates an empty parameter set.</summary>
    /// <param name="capacity">The number of parameters expected.</param>
    public ParameterSet(int capacity)
    {
        _keys = new StructuredQName[capacity];
        _values = new ISequence[capacity];
        _typeChecked = new bool[capacity];
    }

    /// <summary>Creates a parameter set from a dictionary, with none of the values checked.</summary>
    /// <param name="map">The parameters.</param>
    public ParameterSet(IReadOnlyDictionary<StructuredQName, ISequence> map)
        : this((map ?? throw new ArgumentNullException(nameof(map))).Count)
    {
        var i = 0;
        foreach (var entry in map)
        {
            _keys[i] = entry.Key;
            _values[i] = entry.Value;
            _typeChecked[i++] = false;
        }
        Count = i;
    }

    /// <summary>Creates a copy of a parameter set, with room for more.</summary>
    /// <param name="existing">The parameter set to copy.</param>
    /// <param name="extra">The number of parameters that may be added.</param>
    public ParameterSet(ParameterSet existing, int extra)
        : this((existing ?? throw new ArgumentNullException(nameof(existing))).Count + extra)
    {
        for (var i = 0; i < existing.Count; i++)
        {
            Put(existing._keys[i], existing._values[i], existing._typeChecked[i]);
        }
    }

    /// <summary>The number of parameters.</summary>
    public int Count { get; private set; }

    /// <summary>Adds a parameter, or replaces the value of one with the same name.</summary>
    /// <param name="id">The parameter's name.</param>
    /// <param name="value">Its value.</param>
    /// <param name="isChecked">Whether the value has been checked against the parameter's declared type.</param>
    public void Put(StructuredQName id, ISequence value, bool isChecked)
    {
        for (var i = 0; i < Count; i++)
        {
            if (_keys[i].Equals(id))
            {
                _values[i] = value;
                _typeChecked[i] = isChecked;
                return;
            }
        }
        if (Count + 1 > _keys.Length)
        {
            var newLength = Count <= 5 ? 10 : Count * 2;
            Array.Resize(ref _values, newLength);
            Array.Resize(ref _keys, newLength);
            Array.Resize(ref _typeChecked, newLength);
        }
        _keys[Count] = id;
        _typeChecked[Count] = isChecked;
        _values[Count++] = value;
    }

    /// <summary>The parameters' names, in the order they were added.</summary>
    public IReadOnlyList<StructuredQName> ParameterNames => new ArraySegment<StructuredQName>(_keys, 0, Count);

    /// <summary>The index of a parameter.</summary>
    /// <param name="id">The parameter's name.</param>
    /// <returns>Its index, or -1 if there's no such parameter.</returns>
    public int GetIndex(StructuredQName id)
    {
        for (var i = 0; i < Count; i++)
        {
            if (_keys[i].Equals(id))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>The value of a parameter.</summary>
    /// <param name="index">The parameter's index.</param>
    /// <returns>Its value.</returns>
    public ISequence GetValue(int index) => _values[index];

    /// <summary>Whether a parameter's value has been checked against its declared type.</summary>
    /// <param name="index">The parameter's index.</param>
    /// <returns>True if it has.</returns>
    public bool IsTypeChecked(int index) => _typeChecked[index];

    /// <summary>Removes all the parameters.</summary>
    public void Clear() => Count = 0;

    /// <summary>Evaluates any parameter whose value is a closure (a lazily evaluated expression).</summary>
    public void MaterializeValues()
    {
        for (var i = 0; i < Count; i++)
        {
            if (_values[i] is Closure c)
            {
                _values[i] = c.Reduce();
            }
        }
    }
}
