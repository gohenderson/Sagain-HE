// Ported from net/sf/saxon/trans/DecimalSymbols.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Om;
using Saxon.Str;

namespace Saxon.Trans;

/// <summary>The properties of a decimal format (Java <c>DecimalSymbols.Property</c>). In XPath 4.0 the separators, percent and
/// per-mille have a marker (in the picture) and a rendition (in the result).</summary>
public enum DecimalProperty
{
    /// <summary>The decimal separator in a picture.</summary>
    DecimalSeparatorMarker,

    /// <summary>The decimal separator in a result.</summary>
    DecimalSeparatorRendition,

    /// <summary>The grouping separator in a picture.</summary>
    GroupingSeparatorMarker,

    /// <summary>The grouping separator in a result.</summary>
    GroupingSeparatorRendition,

    /// <summary>The optional digit sign.</summary>
    Digit,

    /// <summary>The exponent separator in a picture.</summary>
    ExponentSeparatorMarker,

    /// <summary>The exponent separator in a result.</summary>
    ExponentSeparatorRendition,

    /// <summary>The string for infinity.</summary>
    Infinity,

    /// <summary>The minus sign.</summary>
    MinusSign,

    /// <summary>The string for NaN.</summary>
    NaN,

    /// <summary>The separator between the positive and negative sub-pictures.</summary>
    PatternSeparator,

    /// <summary>The percent sign in a picture.</summary>
    PercentMarker,

    /// <summary>The percent sign in a result.</summary>
    PercentRendition,

    /// <summary>The per-mille sign in a picture.</summary>
    PerMilleMarker,

    /// <summary>The per-mille sign in a result.</summary>
    PerMilleRendition,

    /// <summary>The zero digit, which chooses the digit family.</summary>
    ZeroDigit,
}

/// <summary>
/// The symbols of a decimal format, used by <c>format-number()</c>: XSLT's
/// <c>xsl:decimal-format</c> and XQuery's <c>declare decimal-format</c>.
/// </summary>
/// <remarks>Java's <c>export</c> (for packages exported as SEF files, which needs Saxon-EE)
/// isn't ported.</remarks>
public sealed class DecimalSymbols : IEquatable<DecimalSymbols>
{
    private const int ErrNotSingleChar = 0;
    private const int ErrNotUnicodeDigit = 1;
    private const int ErrSameCharInTwoRoles = 2;
    private const int ErrTwoValuesForSameProperty = 3;
    private static readonly string[] XsltCodes = ["XTSE0020", "XTSE1295", "XTSE1300", "XTSE1290"];
    private static readonly string[] XQueryCodes = ["XQST0097", "XQST0097", "XQST0098", "XQST0114"];

    private static readonly Dictionary<DecimalProperty, UnicodeString> DefaultProperties = new()
    {
        [DecimalProperty.DecimalSeparatorMarker] = new UnicodeChar('.'),
        [DecimalProperty.DecimalSeparatorRendition] = new UnicodeChar('.'),
        [DecimalProperty.GroupingSeparatorMarker] = new UnicodeChar(','),
        [DecimalProperty.GroupingSeparatorRendition] = new UnicodeChar(','),
        [DecimalProperty.Digit] = new UnicodeChar('#'),
        [DecimalProperty.ExponentSeparatorMarker] = new UnicodeChar('e'),
        [DecimalProperty.ExponentSeparatorRendition] = new UnicodeChar('e'),
        [DecimalProperty.Infinity] = new Twine8("Infinity"),
        [DecimalProperty.MinusSign] = new UnicodeChar('-'),
        [DecimalProperty.NaN] = new Twine8("NaN"),
        [DecimalProperty.PatternSeparator] = new UnicodeChar(';'),
        [DecimalProperty.PercentMarker] = new UnicodeChar('%'),
        [DecimalProperty.PercentRendition] = new UnicodeChar('%'),
        [DecimalProperty.PerMilleMarker] = new UnicodeChar('‰'),
        [DecimalProperty.PerMilleRendition] = new UnicodeChar('‰'),
        [DecimalProperty.ZeroDigit] = new UnicodeChar('0'),
    };

    private static readonly int[] ZeroDigits =
    [
        0x0030, 0x0660, 0x06f0, 0x0966, 0x09e6, 0x0a66, 0x0ae6, 0x0b66, 0x0be6, 0x0c66,
        0x0ce6, 0x0d66, 0x0e50, 0x0ed0, 0x0f20, 0x1040, 0x17e0, 0x1810, 0x1946, 0x19d0,
        0xff10, 0x104a0, 0x1d7ce, 0x1d7d8, 0x1d7e2, 0x1d7ec, 0x1d7f6,
    ];

    private readonly Dictionary<DecimalProperty, UnicodeString> _properties;
    private readonly Dictionary<DecimalProperty, int> _precedences;
    private readonly Dictionary<DecimalProperty, bool> _inconsistent;
    private string[] _errorCodes = XsltCodes;
    private int _languageLevel;

    /// <summary>The default symbols, for a host language and its version (times ten).</summary>
    /// <param name="language">The host language, which chooses the error codes.</param>
    /// <param name="languageLevel">The language version, times ten (separators of more than one
    /// character are allowed from 40).</param>
    public DecimalSymbols(HostLanguage language, int languageLevel)
    {
        _properties = new Dictionary<DecimalProperty, UnicodeString>(DefaultProperties);
        _precedences = new Dictionary<DecimalProperty, int>(20);
        _inconsistent = new Dictionary<DecimalProperty, bool>(20);
        SetHostLanguage(language, languageLevel);
    }

    /// <summary>A copy of a set of symbols.</summary>
    /// <param name="input">The symbols to copy.</param>
    public DecimalSymbols(DecimalSymbols input)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        _properties = new Dictionary<DecimalProperty, UnicodeString>(input._properties);
        _precedences = new Dictionary<DecimalProperty, int>(input._precedences);
        _inconsistent = new Dictionary<DecimalProperty, bool>(input._inconsistent);
        _errorCodes = input._errorCodes;
        _languageLevel = input._languageLevel;
    }

    /// <summary>Whether a name is a decimal format property's name, as in XSLT and XQuery.</summary>
    /// <param name="name">The name.</param>
    public static bool IsValidPropertyName(string name) => name switch
    {
        "decimal-separator" or "grouping-separator" or "digit" or "minus-sign" or "percent" or
            "per-mille" or "zero-digit" or "exponent-separator" or "pattern-separator" or
            "infinity" or "NaN" => true,
        _ => false,
    };

    /// <summary>The property for a property's name (the marker, for those that have two).</summary>
    /// <param name="name">The name.</param>
    /// <exception cref="ArgumentException">It isn't a property's name.</exception>
    public static DecimalProperty GetPropertyForName(string name) => name switch
    {
        "decimal-separator" => DecimalProperty.DecimalSeparatorMarker,
        "grouping-separator" => DecimalProperty.GroupingSeparatorMarker,
        "digit" => DecimalProperty.Digit,
        "minus-sign" => DecimalProperty.MinusSign,
        "percent" => DecimalProperty.PercentMarker,
        "per-mille" => DecimalProperty.PerMilleMarker,
        "zero-digit" => DecimalProperty.ZeroDigit,
        "exponent-separator" => DecimalProperty.ExponentSeparatorMarker,
        "pattern-separator" => DecimalProperty.PatternSeparator,
        "infinity" => DecimalProperty.Infinity,
        "NaN" => DecimalProperty.NaN,
        _ => throw new ArgumentException("Unknown decimal format property: " + name, nameof(name)),
    };

    /// <summary>Sets the host language, which chooses the error codes, and its version.</summary>
    /// <param name="language">The host language.</param>
    /// <param name="languageLevel">The version, times ten.</param>
    public void SetHostLanguage(HostLanguage language, int languageLevel)
    {
        _errorCodes = language == HostLanguage.XQUERY ? XQueryCodes : XsltCodes;
        _languageLevel = languageLevel;
    }

    /// <summary>A property's value.</summary>
    /// <param name="property">The property.</param>
    public UnicodeString GetProperty(DecimalProperty property) => _properties[property];

    /// <summary>A single-character property's character.</summary>
    /// <param name="marker">The property.</param>
    /// <exception cref="InvalidOperationException">The value isn't one character.</exception>
    public int GetMarker(DecimalProperty marker)
    {
        var val = _properties[marker];
        if (val.Length == 1)
        {
            return val.CodePointAt(0);
        }
        throw new InvalidOperationException("Invalid decimal property found");
    }

    /// <summary>Whether a property has its default value.</summary>
    /// <param name="property">The property.</param>
    public bool HasDefaultValue(DecimalProperty property) => _properties[property].Equals(DefaultProperties[property]);

    /// <summary>Sets a property by its name.</summary>
    /// <param name="propertyName">The name, as in XSLT and XQuery.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="XPathException">The name or value isn't allowed.</exception>
    public void SetProperty(string propertyName, UnicodeString value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        switch (propertyName)
        {
            case "decimal-separator":
                SetDualProperty(propertyName, DecimalProperty.DecimalSeparatorMarker, DecimalProperty.DecimalSeparatorRendition, value);
                break;
            case "grouping-separator":
                SetDualProperty(propertyName, DecimalProperty.GroupingSeparatorMarker, DecimalProperty.GroupingSeparatorRendition, value);
                break;
            case "digit":
                SetSingleCharProperty(propertyName, DecimalProperty.Digit, value);
                break;
            case "minus-sign":
                SetStringProperty(DecimalProperty.MinusSign, value);
                break;
            case "percent":
                SetDualProperty(propertyName, DecimalProperty.PercentMarker, DecimalProperty.PercentRendition, value);
                break;
            case "per-mille":
                SetDualProperty(propertyName, DecimalProperty.PerMilleMarker, DecimalProperty.PerMilleRendition, value);
                break;
            case "zero-digit":
                SetSingleCharProperty(propertyName, DecimalProperty.ZeroDigit, value);
                if (!IsValidZeroDigit(value.CodePointAt(0)))
                {
                    throw new XPathException("The value of the zero-digit attribute must be a Unicode digit with value zero",
                        _errorCodes[ErrNotUnicodeDigit]);
                }
                break;
            case "exponent-separator":
                SetDualProperty(propertyName, DecimalProperty.ExponentSeparatorMarker, DecimalProperty.ExponentSeparatorRendition, value);
                break;
            case "pattern-separator":
                SetSingleCharProperty(propertyName, DecimalProperty.PatternSeparator, value);
                break;
            case "infinity":
                SetStringProperty(DecimalProperty.Infinity, value);
                break;
            case "NaN":
                SetStringProperty(DecimalProperty.NaN, value);
                break;
            default:
                throw new XPathException("Unknown decimal format property: " + propertyName);
        }
    }

    private void SetSingleCharProperty(string propertyName, DecimalProperty prop, UnicodeString value)
    {
        if (value.Length32 != 1)
        {
            throw new XPathException("Decimal format property " + propertyName + " must be a single character",
                _errorCodes[ErrNotSingleChar]);
        }
        _properties[prop] = value;
        _precedences[prop] = 0;
    }

    private void SetStringProperty(DecimalProperty prop, UnicodeString value)
    {
        _properties[prop] = value;
        _precedences[prop] = 0;
    }

    private void SetDualProperty(string propertyName, DecimalProperty marker, DecimalProperty rendition, UnicodeString value)
    {
        // SAXON-BUGS.md 47: the Java tests "languageLevel < 4", which is never true of a level
        // times ten (31, 40), so 3.1 accepted XPath 4.0's "marker:rendition" values.
        if (value.Length32 == 1 || _languageLevel < 40)
        {
            SetSingleCharProperty(propertyName, marker, value);
            SetStringProperty(rendition, value);
        }
        else if (value.Length32 > 2 && value.CodePointAt(1) == ':')
        {
            SetSingleCharProperty(propertyName, marker, value.Substring(0, 1));
            SetStringProperty(rendition, value.Substring(2));
        }
        else
        {
            throw new XPathException("Value of decimal-format property " + propertyName + " must either be a single character, " +
                                     "or have a colon (:) as its second character", _errorCodes[ErrNotSingleChar]);
        }
        _precedences[marker] = 0;
        _precedences[rendition] = 0;
    }

    /// <summary>
    /// Sets a property at an import precedence: a higher precedence replaces the value, and a
    /// different value at the same precedence makes the property inconsistent (an error when
    /// <see cref="CheckConsistency"/> is called).
    /// </summary>
    /// <param name="prop">The property's name.</param>
    /// <param name="value">The value.</param>
    /// <param name="precedence">The import precedence.</param>
    /// <exception cref="XPathException">The name or value isn't allowed.</exception>
    public void SetProperty(string prop, UnicodeString value, int precedence)
    {
        if (!IsValidPropertyName(prop))
        {
            throw new XPathException("invalid decimal property name");
        }
        var p = GetPropertyForName(prop);
        var existingPrecedence = _precedences.TryGetValue(p, out var e) ? e : -1;
        if (precedence > existingPrecedence)
        {
            SetProperty(prop, value);
            _precedences[p] = precedence;
            _inconsistent[p] = false;
        }
        else if (precedence == existingPrecedence && !value.Equals(_properties[p]))
        {
            _inconsistent[p] = true;
        }
    }

    private static string GetPropertyName(DecimalProperty prop) => prop switch
    {
        DecimalProperty.DecimalSeparatorMarker => "decimal-separator-marker",
        DecimalProperty.DecimalSeparatorRendition => "decimal-separator",
        DecimalProperty.GroupingSeparatorMarker => "grouping-separator-marker",
        DecimalProperty.GroupingSeparatorRendition => "grouping-separator",
        DecimalProperty.Digit => "digit",
        DecimalProperty.ExponentSeparatorMarker => "decimal-separator-marker",
        DecimalProperty.ExponentSeparatorRendition => "exponent-separator",
        DecimalProperty.Infinity => "infinity",
        DecimalProperty.MinusSign => "minus-sign",
        DecimalProperty.NaN => "NaN",
        DecimalProperty.PatternSeparator => "pattern-separator",
        DecimalProperty.PercentMarker => "percent-marker",
        DecimalProperty.PercentRendition => "percent",
        DecimalProperty.PerMilleMarker => "per-mille-marker",
        DecimalProperty.PerMilleRendition => "per-mille",
        DecimalProperty.ZeroDigit => "zero-digit",
        _ => "",
    };

    /// <summary>Checks that no property has two values and no character has two roles.</summary>
    /// <param name="name">The decimal format's name, or null for the unnamed one.</param>
    /// <exception cref="XPathException">They're inconsistent.</exception>
    public void CheckConsistency(StructuredQName? name)
    {
        foreach (var prop in _properties.Keys)
        {
            if (_inconsistent.TryGetValue(prop, out var isInconsistent) && isInconsistent)
            {
                throw new XPathException(
                        "Inconsistency in " + FormatName(name) +
                        "There are two inconsistent values for decimal-format property " + GetPropertyName(prop) +
                        " at the same import precedence")
                    .WithErrorCode(_errorCodes[ErrTwoValuesForSameProperty])
                    .AsStaticError();
            }
        }
        var map = new Dictionary<int, string>(20)
        {
            [GetMarker(DecimalProperty.DecimalSeparatorMarker)] = "decimal-separator",
        };
        void Add(DecimalProperty marker, string role)
        {
            if (map.TryGetValue(GetMarker(marker), out var existing))
            {
                Duplicate(role, existing, name);
            }
            map[GetMarker(marker)] = role;
        }
        Add(DecimalProperty.GroupingSeparatorMarker, "grouping-separator");
        Add(DecimalProperty.PercentMarker, "percent");
        Add(DecimalProperty.PerMilleMarker, "per-mille");
        Add(DecimalProperty.Digit, "digit");
        Add(DecimalProperty.PatternSeparator, "pattern-separator");
        Add(DecimalProperty.ExponentSeparatorMarker, "exponent-separator");
        var zero = GetMarker(DecimalProperty.ZeroDigit);
        for (var i = zero; i < zero + 10; i++)
        {
            if (map.TryGetValue(i, out var role))
            {
                throw new XPathException(
                        "Inconsistent properties in " + FormatName(name) +
                        "The same character is used as digit " + (i - zero) +
                        " in the chosen digit family, and as the " + role)
                    .WithErrorCode(_errorCodes[ErrSameCharInTwoRoles]);
            }
        }
    }

    private static string FormatName(StructuredQName? name) =>
        name is null ? "unnamed decimal format. " : "decimal format " + name.DisplayName + ". ";

    private void Duplicate(string role1, string role2, StructuredQName? name) =>
        throw new XPathException(
                "Inconsistent properties in " + FormatName(name) +
                "The same character is used as the " + role1 + " and as the " + role2)
            .WithErrorCode(_errorCodes[ErrSameCharInTwoRoles]);

    /// <summary>Whether a character is the zero of a Unicode decimal digit family Saxon knows.</summary>
    /// <param name="zeroDigit">The character.</param>
    public static bool IsValidZeroDigit(int zeroDigit) => Array.BinarySearch(ZeroDigits, zeroDigit) >= 0;

    /// <inheritdoc/>
    public bool Equals(DecimalSymbols? other)
    {
        // The Java's Map.equals: the same properties with equal values.
        if (other is null || _properties.Count != other._properties.Count)
        {
            return false;
        }
        foreach (var kv in _properties)
        {
            if (!other._properties.TryGetValue(kv.Key, out var v) || !kv.Value.Equals(v))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is DecimalSymbols other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = 0;
        foreach (var kv in _properties)
        {
            h += kv.Key.GetHashCode() ^ kv.Value.GetHashCode();
        }
        return h;
    }
}
