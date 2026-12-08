// New in the port: Java's java.util.Properties, as Saxon uses it for serialization parameters.
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Lib;

/// <summary>
/// Serialization parameters by name, each a string, with an optional set of defaults that
/// is looked in for a parameter this set hasn't got (Java's <c>java.util.Properties</c>).
/// </summary>
/// <remarks>
/// Names are Saxon's: a standard parameter by its local name, and others in Clark notation,
/// such as <c>{http://saxon.sf.net/}indent-spaces</c> (see <see cref="SaxonOutputKeys"/>).
/// </remarks>
public sealed class OutputProperties
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
    private readonly OutputProperties? _defaults;

    /// <summary>An empty set of parameters.</summary>
    public OutputProperties()
    {
    }

    /// <summary>An empty set of parameters with defaults (Java <c>new Properties(defaults)</c>).</summary>
    /// <param name="defaults">The defaults, or null.</param>
    public OutputProperties(OutputProperties? defaults)
    {
        _defaults = defaults;
    }

    /// <summary>A parameter's value, from the defaults if it isn't set here; null if neither has it.</summary>
    /// <param name="key">The parameter's name.</param>
    public string? GetProperty(string key) =>
        _values.TryGetValue(key ?? throw new ArgumentNullException(nameof(key)), out var v) ? v : _defaults?.GetProperty(key);

    /// <summary>A parameter's value, or a default.</summary>
    /// <param name="key">The parameter's name.</param>
    /// <param name="defaultValue">What to give if the parameter isn't set.</param>
    public string GetProperty(string key, string defaultValue) => GetProperty(key) ?? defaultValue;

    /// <summary>Sets a parameter.</summary>
    /// <param name="key">The parameter's name.</param>
    /// <param name="value">The value.</param>
    public void SetProperty(string key, string value) =>
        _values[key ?? throw new ArgumentNullException(nameof(key))] = value ?? throw new ArgumentNullException(nameof(value));

    /// <summary>Takes a parameter away from this set (not from its defaults).</summary>
    /// <param name="key">The parameter's name.</param>
    public void Remove(string key) => _values.Remove(key);

    /// <summary>The names of the parameters set here or in the defaults (Java <c>stringPropertyNames</c>).</summary>
    public IReadOnlyCollection<string> PropertyNames
    {
        get
        {
            var names = new HashSet<string>(_values.Keys, StringComparer.Ordinal);
            if (_defaults is not null)
            {
                names.UnionWith(_defaults.PropertyNames);
            }
            return names;
        }
    }

    /// <summary>A copy with the same parameters (and the same defaults).</summary>
    public OutputProperties Clone()
    {
        var c = new OutputProperties(_defaults);
        foreach (var e in _values)
        {
            c._values[e.Key] = e.Value;
        }
        return c;
    }
}
