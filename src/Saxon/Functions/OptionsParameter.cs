// Ported from net/sf/saxon/functions/OptionsParameter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Saxon.Expr;
using Saxon.Expr.Parser;
using Saxon.Ma.Map;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Type.Coercion;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>
/// The options a function's options map may have: their names, required types, defaults and
/// permitted values, and the checking of a supplied options map against them.
/// </summary>
public class OptionsParameter
{
    private readonly Dictionary<string, SequenceType> _allowedOptions = new(8);
    private readonly Dictionary<string, IGroundedValue> _defaultValues = new(8);
    private readonly HashSet<string> _requiredOptions = new();
    private readonly Dictionary<string, HashSet<string>> _allowedValues = new(8);
    private readonly int _languageVersion;
    private string? _errorCodeForDisallowedValue;

    /// <summary>Creates the option details.</summary>
    /// <param name="version">The XPath version, such as 31.</param>
    public OptionsParameter(int version) => _languageVersion = version;

    /// <summary>The error code when a required option is absent.</summary>
    public string ErrorCodeForAbsentValue { get; set; } = "SXJE9999";

    /// <summary>Whether a string may be cast to an option's atomic type.</summary>
    public bool IsAllowCastFromString { get; set; }

    /// <summary>Allows an option.</summary>
    /// <param name="name">The option's name (a string, or an EQName <c>Q{uri}local</c>).</param>
    /// <param name="type">Its required type.</param>
    public void AddAllowedOption(string name, SequenceType type) => _allowedOptions[name] = type;

    /// <summary>Requires an option.</summary>
    /// <param name="name">The option's name.</param>
    /// <param name="type">Its required type.</param>
    public void AddRequiredOption(string name, SequenceType type)
    {
        _allowedOptions[name] = type;
        _requiredOptions.Add(name);
    }

    /// <summary>Allows an option, with a default value.</summary>
    /// <param name="name">The option's name.</param>
    /// <param name="type">Its required type.</param>
    /// <param name="defaultValue">Its default value, or null.</param>
    public void AddAllowedOption(string name, SequenceType type, IGroundedValue? defaultValue)
    {
        _allowedOptions[name] = type;
        if (defaultValue is not null)
        {
            _defaultValues[name] = defaultValue;
        }
    }

    /// <summary>Lists the values an option may take.</summary>
    /// <param name="name">The option's name.</param>
    /// <param name="errorCode">The error code for any other value.</param>
    /// <param name="values">The permitted values.</param>
    public void SetAllowedValues(string name, string errorCode, params string[] values)
    {
        _allowedValues[name] = new HashSet<string>(values);
        _errorCodeForDisallowedValue = errorCode;
    }

    /// <summary>
    /// Checks a supplied options map: required options are there, each value is coerced to its
    /// option's type and is one of its permitted values, and absent options get their defaults.
    /// </summary>
    /// <param name="supplied">The options map.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="version">The XPath version, such as 31 (from 4.0, unknown options are an error).</param>
    /// <returns>The options' values, by name.</returns>
    /// <exception cref="XPathException">An option is missing or has a wrong value.</exception>
    public Dictionary<string, IGroundedValue> ProcessSuppliedOptions(MapItem supplied, IXPathContext context, int version)
    {
        if (supplied is null)
        {
            throw new ArgumentNullException(nameof(supplied));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var result = new Dictionary<string, IGroundedValue>();
        var config = context.Configuration;
        var coercionRules = CoercionRules.ForVersion(config, _languageVersion);
        foreach (var req in _requiredOptions)
        {
            if (supplied.Get(new StringValue(req)) is null)
            {
                throw new XPathException("No value supplied for required option: " + req, ErrorCodeForAbsentValue);
            }
        }
        // A 4.0 rule: reject mis-spelt option names
        if (version >= 40)
        {
            foreach (var kvp in supplied.KeyValuePairs())
            {
                if (!(kvp.Key is StringValue && _allowedOptions.ContainsKey(kvp.Key.StringValue)) &&
                    !(kvp.Key is QNameValue q && !q.NamespaceUri.IsEmpty))
                {
                    throw new XPathException("Unrecognized option: " + Err.Depict(kvp.Key), "XPTY0004").AsTypeError();
                }
            }
        }
        foreach (var allowedOption in _allowedOptions)
        {
            var nominalKey = allowedOption.Key;
            AtomicValue actualKey = nominalKey.StartsWith("Q{", StringComparison.Ordinal)
                ? new QNameValue(StructuredQName.FromEQName40(nominalKey), BuiltInAtomicType.QName)
                : new StringValue(nominalKey);
            var required = allowedOption.Value;
            var actual = supplied.Get(actualKey);
            if (actual is not null)
            {
                if (!required.Matches(actual))
                {
                    var ok = false;
                    if (actual is StringValue sv && IsAllowCastFromString && required.PrimaryType is IAtomicType at)
                    {
                        try
                        {
                            actual = Converter.Convert(sv, at, config.ConversionRules);
                            ok = true;
                        }
                        catch (XPathException)
                        {
                            ok = false;
                        }
                    }
                    if (!ok)
                    {
                        RoleDiagnostic Role() => new(RoleDiagnostic.Option, nominalKey, 0, "XPTY0004");
                        actual = coercionRules.Coerce(actual, required, SequenceType.AnySequence, config, Role, Loc.None).Materialize();
                    }
                }
                actual = actual.Materialize();
                if (_allowedValues.TryGetValue(nominalKey, out var permitted))
                {
                    if (actual is not AtomicValue av || !permitted.Contains(av.StringValue))
                    {
                        var message = new StringBuilder("Invalid option " + nominalKey + "=" + Err.DepictSequence(actual) + ". Valid values are:");
                        var i = 0;
                        foreach (var v in JavaHashSetOrder(permitted))
                        {
                            message.Append(i++ == 0 ? " " : ", ").Append(v);
                        }
                        throw new XPathException(message.ToString(), _errorCodeForDisallowedValue);
                    }
                }
                result[nominalKey] = actual;
            }
            else if (_defaultValues.TryGetValue(nominalKey, out var def))
            {
                result[nominalKey] = def;
            }
        }
        return result;
    }

    /// <summary>The default values of the options, by name.</summary>
    public Dictionary<string, IGroundedValue> GetDefaultOptions() => new(_defaultValues);

    // The order in which the Java's HashSet of the permitted values lists them (its message
    // lists them so): by bucket, the hash code's high half folded into its low half, in a table
    // of 16 buckets or more; within a bucket, in the order they were added.
    private static List<string> JavaHashSetOrder(HashSet<string> values)
    {
        var capacity = 16;
        while (capacity < (int)(values.Count / .75f) + 1)
        {
            capacity <<= 1;
        }
        var table = new List<string>?[capacity];
        foreach (var v in values)
        {
            var hash = Str.StringTool.JavaHashCode(v);
            (table[(hash ^ (int)((uint)hash >> 16)) & (capacity - 1)] ??= []).Add(v);
        }
        var ordered = new List<string>(values.Count);
        foreach (var bucket in table)
        {
            if (bucket is not null)
            {
                ordered.AddRange(bucket);
            }
        }
        return ordered;
    }
}
