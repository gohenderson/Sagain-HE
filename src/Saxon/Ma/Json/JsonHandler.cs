// Ported from net/sf/saxon/ma/json/JsonHandler.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Json;

/// <summary>Receives what the JSON parser finds; this class ignores it all.</summary>
internal class JsonHandler
{
    /// <summary>Whether the <c>escape</c> option is on.</summary>
    public bool Escape { get; set; }

    /// <summary>Checks that characters are valid XML.</summary>
    protected Func<int, bool>? CharChecker { get; set; }

    /// <summary>The dynamic context.</summary>
    public IXPathContext? Context { get; set; }

    /// <summary>The <c>fallback</c> option's function, or null.</summary>
    public IFunctionItem? FallbackFunction { get; private set; }

    /// <summary>The result of the parse.</summary>
    /// <returns>The result, or null.</returns>
    public virtual ISequence? GetResult() => null;

    /// <summary>Sets the key of the next entry of an object.</summary>
    /// <param name="key">The key, unescaped (a backslash in it is not an escape).</param>
    /// <returns>Whether the object already has the key.</returns>
    public virtual bool SetKey(UnicodeString key) => false;

    /// <summary>Starts an array.</summary>
    public virtual void StartArray()
    {
    }

    /// <summary>Ends the current array.</summary>
    public virtual void EndArray()
    {
    }

    /// <summary>Starts an object.</summary>
    public virtual void StartMap()
    {
    }

    /// <summary>Ends the current object.</summary>
    public virtual void EndMap()
    {
    }

    /// <summary>Writes a number.</summary>
    /// <param name="asString">The number as written.</param>
    /// <param name="parsedValue">Its value: usually an xs:double, but the <c>number-parser</c> option decides.</param>
    public virtual void WriteNumeric(string asString, IItem parsedValue)
    {
    }

    /// <summary>Writes a string.</summary>
    /// <param name="val">The string, with JSON escapes in it or not, as the options say.</param>
    public virtual void WriteString(UnicodeString val)
    {
    }

    /// <summary>Writes a boolean.</summary>
    /// <param name="value">The value.</param>
    public virtual void WriteBoolean(bool value)
    {
    }

    /// <summary>Writes null.</summary>
    public virtual void WriteNull()
    {
    }

    /// <summary>Marks a string or key that holds escape sequences.</summary>
    /// <param name="escaped">The string.</param>
    /// <param name="isKey">Whether it is a key.</param>
    protected virtual void MarkAsEscaped(UnicodeString escaped, bool isKey)
    {
    }

    /// <summary>Sets the fallback function from the <c>fallback</c> option.</summary>
    /// <param name="options">The checked options.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">The option isn't a function of one string (FOJS0005, XPTY0004).</exception>
    public void SetFallbackFunction(IDictionary<string, IGroundedValue> options, IXPathContext context)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }
        if (options.TryGetValue("fallback", out var val) && val is not null)
        {
            if (val.Head() is IFunctionItem fn)
            {
                FallbackFunction = fn;
                if (fn.Arity != 1)
                {
                    throw new XPathException("Fallback function must have arity=1", "FOJS0005");
                }
                var required = new SpecificFunctionType([SequenceType.SingleString], SequenceType.AnySequence);
                if (!required.Matches(fn))
                {
                    throw new XPathException("Fallback function does not match the required type", "XPTY0004");
                }
            }
            else
            {
                throw new XPathException("Value of option 'fallback' is not a function", "XPTY0004");
            }
        }
    }
}
