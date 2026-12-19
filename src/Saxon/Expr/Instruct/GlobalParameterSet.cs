// Ported from net/sf/saxon/expr/instruct/GlobalParameterSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Type.Coercion;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>The values supplied for the global parameters of a query or stylesheet, by name.</summary>
internal class GlobalParameterSet
{
    private readonly Dictionary<StructuredQName, IGroundedValue> _params;

    /// <summary>An empty set.</summary>
    public GlobalParameterSet()
    {
        _params = new Dictionary<StructuredQName, IGroundedValue>(10);
    }

    /// <summary>A copy of another set.</summary>
    /// <param name="parameterSet">The set to copy.</param>
    public GlobalParameterSet(GlobalParameterSet parameterSet)
    {
        _params = new Dictionary<StructuredQName, IGroundedValue>(
            (parameterSet ?? throw new ArgumentNullException(nameof(parameterSet)))._params);
    }

    /// <summary>Sets a parameter's value, or removes it if the value is null.</summary>
    /// <param name="qName">The parameter's name.</param>
    /// <param name="value">The value, or null.</param>
    public void Put(StructuredQName qName, IGroundedValue? value)
    {
        if (value is null)
        {
            _params.Remove(qName);
        }
        else
        {
            _params[qName] = value;
        }
    }

    /// <summary>A parameter's value, or null.</summary>
    /// <param name="qName">The parameter's name.</param>
    public IGroundedValue? Get(StructuredQName qName) => _params.TryGetValue(qName, out var v) ? v : null;

    /// <summary>Whether a parameter has a value.</summary>
    /// <param name="qName">The parameter's name.</param>
    public bool ContainsKey(StructuredQName qName) => _params.ContainsKey(qName);

    /// <summary>
    /// A parameter's value, converted to its required type by the coercion rules of an XPath
    /// version (or, for version 0, only checked against the type); null if there's no value.
    /// </summary>
    /// <param name="qName">The parameter's name.</param>
    /// <param name="requiredType">The required type, or null.</param>
    /// <param name="coercion">The XPath version whose coercion rules apply, or 0 for none.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="Trans.XPathException">The value isn't of the required type.</exception>
    public IGroundedValue? ConvertParameterValue(StructuredQName qName, SequenceType? requiredType, int coercion,
        IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        ISequence? val = Get(qName);
        if (val is null)
        {
            return null;
        }
        if (requiredType is not null)
        {
            if (coercion != 0)
            {
                var config = context.Configuration;
                var coercionRules = CoercionRules.ForVersion(config, coercion);
                val = coercionRules.Coerce(val, requiredType, SequenceType.AnySequence, config,
                    () => new RoleDiagnostic(RoleDiagnostic.Variable, qName.DisplayName, -1), Loc.None);
            }
            else
            {
                var err = TypeChecker.TestConformance(val, requiredType, context);
                if (err is not null)
                {
                    throw err;
                }
            }
        }
        return val.Materialize();
    }

    /// <summary>Removes every value.</summary>
    public void Clear() => _params.Clear();

    /// <summary>The names of the parameters with values.</summary>
    public ICollection<StructuredQName> Keys => _params.Keys;

    /// <summary>The number of parameters with values.</summary>
    public int NumberOfKeys => _params.Count;
}
