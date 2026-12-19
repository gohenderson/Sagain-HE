// Ported from net/sf/saxon/type/SpecificFunctionType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type.Coercion;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>A function type with a signature: <c>function(A, B) as R</c>.</summary>
/// <remarks>
/// Not ported: annotation assertions (XPath has none) and <c>makeFunctionSequenceCoercer</c>
/// (<see cref="IFunctionItemType"/>). A map matches the type as a function of one argument.
/// </remarks>
internal class SpecificFunctionType : AnyFunctionType
{
    private readonly SequenceType[] _argTypes;
    private readonly SequenceType _resultType;
    private bool _acceptReducedArity;

    /// <summary>Creates the type.</summary>
    /// <param name="argTypes">The argument types.</param>
    /// <param name="resultType">The result type.</param>
    public SpecificFunctionType(SequenceType[] argTypes, SequenceType resultType)
    {
        _argTypes = argTypes ?? throw new ArgumentNullException(nameof(argTypes));
        _resultType = resultType ?? throw new ArgumentNullException(nameof(resultType));
    }

    /// <summary>Creates the type from the argument types followed by the result type.</summary>
    /// <param name="types">The argument types, then the result type.</param>
    public SpecificFunctionType(params SequenceType[] types)
    {
        if (types is null || types.Length == 0)
        {
            throw new ArgumentException("No result type supplied", nameof(types));
        }
        _argTypes = new SequenceType[types.Length - 1];
        Array.Copy(types, _argTypes, types.Length - 1);
        _resultType = types[types.Length - 1];
    }

    /// <summary>The number of arguments.</summary>
    public int Arity => _argTypes.Length;

    /// <summary>Lets a function of fewer arguments match (XPath 4.0 coercion); returns this type.</summary>
    public SpecificFunctionType WithAcceptReducedArity()
    {
        _acceptReducedArity = true;
        return this;
    }

    /// <summary>Whether a function of fewer arguments is accepted.</summary>
    public bool IsAcceptReducedArity => _acceptReducedArity;

    /// <summary>Whether a supplied function type with the same or fewer arguments is accepted.</summary>
    /// <param name="supplied">The supplied type.</param>
    public bool AcceptsReducedArityFunction(IItemType supplied)
    {
        if (supplied is SpecificFunctionType actual)
        {
            if (!actual.ResultType.Equals(ResultType))
            {
                return false;
            }
            if (actual.Arity > Arity)
            {
                return false;
            }
            if (!_acceptReducedArity && actual.Arity < Arity)
            {
                return false;
            }
            for (var i = 0; i < actual.Arity; i++)
            {
                if (!actual.ArgumentTypes[i].Equals(ArgumentTypes[i]))
                {
                    return false;
                }
            }
            return true;
        }
        return false;
    }

    /// <inheritdoc/>
    public override SequenceType[] ArgumentTypes => _argTypes;

    /// <inheritdoc/>
    public override SequenceType ResultType => _resultType;

    /// <inheritdoc/>
    public override bool IsAtomizable
    {
        get
        {
            if (Arity != 1)
            {
                return false;
            }
            var argType = ArgumentTypes[0].PrimaryType;
            var rel = Subsumption.ComputeRelationship(BuiltInAtomicType.Integer, argType);
            return rel is Affinity.SameType or Affinity.SubsumedBy;
        }
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var sb = new StringBuilder(100);
        sb.Append("(function(");
        for (var i = 0; i < _argTypes.Length; i++)
        {
            sb.Append(_argTypes[i]);
            if (i < _argTypes.Length - 1)
            {
                sb.Append(", ");
            }
        }
        sb.Append(") as ").Append(_resultType).Append(')');
        return sb.ToString();
    }

    /// <inheritdoc/>
    public override string ToExportString()
    {
        var sb = new StringBuilder(100);
        sb.Append("(function(");
        for (var i = 0; i < _argTypes.Length; i++)
        {
            sb.Append(_argTypes[i].ToExportString());
            if (i < _argTypes.Length - 1)
            {
                sb.Append(", ");
            }
        }
        sb.Append(") as ").Append(_resultType.ToExportString()).Append(')');
        return sb.ToString();
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        if (obj is SpecificFunctionType f2)
        {
            if (!_resultType.NormalizeSequenceType().Equals(f2._resultType.NormalizeSequenceType()))
            {
                return false;
            }
            if (_argTypes.Length != f2._argTypes.Length)
            {
                return false;
            }
            for (var i = 0; i < _argTypes.Length; i++)
            {
                if (!_argTypes[i].NormalizeSequenceType().Equals(f2._argTypes[i].NormalizeSequenceType()))
                {
                    return false;
                }
            }
            return true;
        }
        return false;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = _resultType.GetHashCode() ^ _argTypes.Length;
        foreach (var argType in _argTypes)
        {
            h ^= argType.GetHashCode();
        }
        return h;
    }

    /// <inheritdoc/>
    public override Affinity Relationship(IFunctionItemType other)
    {
        if (other is null)
        {
            throw new ArgumentNullException(nameof(other));
        }
        if (ReferenceEquals(other, Instance))
        {
            return Affinity.SubsumedBy;
        }
        if (Equals(other))
        {
            return Affinity.SameType;
        }
        if (other.IsArrayType || other.IsMapType)
        {
            var rrel = other.Relationship(this);
            return rrel switch
            {
                Affinity.Subsumes => Affinity.SubsumedBy,
                Affinity.SubsumedBy => Affinity.Subsumes,
                _ => rrel,
            };
        }
        var otherArgs = other.ArgumentTypes!;
        if (_argTypes.Length != otherArgs.Length)
        {
            return Affinity.Disjoint;
        }
        var wider = false;
        var narrower = false;
        for (var i = 0; i < _argTypes.Length; i++)
        {
            var argRel = Subsumption.SequenceTypeRelationship(_argTypes[i], otherArgs[i]);
            switch (argRel)
            {
                case Affinity.Disjoint:
                    return Affinity.Disjoint;
                case Affinity.Subsumes:
                    narrower = true;
                    break;
                case Affinity.SubsumedBy:
                    wider = true;
                    break;
                case Affinity.Overlaps:
                    wider = true;
                    narrower = true;
                    break;
            }
        }
        var resRel = Subsumption.SequenceTypeRelationship(_resultType, other.ResultType);
        switch (resRel)
        {
            case Affinity.Disjoint:
                return Affinity.Disjoint;
            case Affinity.Subsumes:
                wider = true;
                break;
            case Affinity.SubsumedBy:
                narrower = true;
                break;
            case Affinity.Overlaps:
                wider = true;
                narrower = true;
                break;
        }
        if (wider)
        {
            return narrower ? Affinity.Overlaps : Affinity.Subsumes;
        }
        return narrower ? Affinity.SubsumedBy : Affinity.SameType;
    }

    /// <inheritdoc/>
    public override double DefaultPriority
    {
        get
        {
            double prio = 1;
            foreach (var st in ArgumentTypes)
            {
                prio *= st.PrimaryType.NormalizedDefaultPriority;
            }
            return prio;
        }
    }

    /// <inheritdoc/>
    public override bool Matches(IItem item)
    {
        if (item is not IFunctionItem f)
        {
            return false;
        }
        if (item is Ma.Map.MapItem map)
        {
            // Bug 2938: Essentially a map is an instance of function(X) as Y
            // if (a) X is a subtype of xs:anyAtomicType, and (b) all the values in the map are instances of Y
            // Bug 4692: Adds the condition that the empty sequence must be an instance of Y.
            if (Arity == 1 &&
                _argTypes[0].Cardinality == StaticProperty.ExactlyOne &&
                _argTypes[0].PrimaryType.IsPlainType &&
                Cardinality.AllowsZero(_resultType.Cardinality))
            {
                foreach (var pair in map.KeyValuePairs())
                {
                    if (!_resultType.Matches(pair.Value))
                    {
                        return false;
                    }
                }
                return true;
            }
            return false;
        }
        if (item is Ma.Arrays.ArrayItem array)
        {
            // Bug 2938: Essentially a array is an instance of function(X) as Y
            // if (a) X is a subtype of xs:integer, and (b) all the values in the array are instances of Y
            if (Arity == 1 &&
                _argTypes[0].Cardinality == StaticProperty.ExactlyOne &&
                _argTypes[0].PrimaryType.IsPlainType)
            {
                var rel = Subsumption.ComputeRelationship(_argTypes[0].PrimaryType, BuiltInAtomicType.Integer);
                if (!(rel is Affinity.SameType or Affinity.SubsumedBy))
                {
                    return false;
                }
                foreach (var member in array.Members())
                {
                    if (!_resultType.Matches(member))
                    {
                        return false;
                    }
                }
                return true;
            }
            return false;
        }
        var affinity = Subsumption.ComputeRelationship(f.FunctionItemType, this);
        return affinity is Affinity.SameType or Affinity.SubsumedBy;
    }

    /// <inheritdoc/>
    public override string? ExplainMismatch(IItem item)
    {
        if (item is not IFunctionItem f)
        {
            return null;
        }
        if (item is MapItem map)
        {
            if (Arity != 1)
            {
                return "The function arity is " + Arity + "; a map can only be supplied for a function type with arity 1";
            }
            if (_argTypes[0].Cardinality != StaticProperty.ExactlyOne || !_argTypes[0].PrimaryType.IsPlainType)
            {
                return "The function argument is of type " + _argTypes[0] +
                       "; a map can only be supplied for a function type whose argument type is atomic";
            }
            foreach (var pair in map.KeyValuePairs())
            {
                if (!_resultType.Matches(pair.Value))
                {
                    var s = "The supplied map contains an entry with key (" + pair.Key +
                            ") whose corresponding value (" + Err.DepictSequence(pair.Value) +
                            ") is not an instance of the return type in the function signature (" +
                            _resultType + ")";
                    var more = _resultType.ExplainMismatch(pair.Value);
                    return more is null ? s : s + ". " + more;
                }
            }
        }
        if (item is ArrayItem array)
        {
            // Bug 2938: an array is an instance of function(X) as Y if X is a subtype of
            // xs:integer and every member is an instance of Y
            if (Arity != 1)
            {
                return "The function arity is " + Arity + "; an array can only be supplied for a function type with arity 1";
            }
            if (_argTypes[0].Cardinality != StaticProperty.ExactlyOne || !_argTypes[0].PrimaryType.IsPlainType)
            {
                return "The function argument is of type " + _argTypes[0] +
                       "; an array can only be supplied for a function type whose argument type is xs:integer";
            }
            var rel = Subsumption.ComputeRelationship(_argTypes[0].PrimaryType, BuiltInAtomicType.Integer);
            if (rel is not (Affinity.SameType or Affinity.SubsumedBy))
            {
                return "The function expects an argument of type " + _argTypes[0] +
                       "; an array can only be supplied for a function that expects an integer";
            }
            foreach (var member in array.Members())
            {
                if (!_resultType.Matches(member))
                {
                    var s = "The supplied array contains an entry (" + Err.DepictSequence(member) +
                            ") is not an instance of the return type in the function signature (" +
                            _resultType + ")";
                    var more = _resultType.ExplainMismatch(member);
                    return more is null ? s : s + ". " + more;
                }
            }
        }
        var other = f.FunctionItemType;
        if (Arity != f.Arity)
        {
            return "The required function arity is " + Arity + "; the supplied function has arity " + f.Arity;
        }
        var affinity = Subsumption.SequenceTypeRelationship(_resultType, other.ResultType);
        if (affinity != Affinity.SameType && affinity != Affinity.Subsumes)
        {
            return "The return type of the required function is " + _resultType +
                   " but the return type of the supplied function is " + other.ResultType;
        }
        for (var j = 0; j < Arity; j++)
        {
            affinity = Subsumption.SequenceTypeRelationship(_argTypes[j], other.ArgumentTypes![j]);
            if (affinity != Affinity.SameType && affinity != Affinity.SubsumedBy)
            {
                return "The type of the " + RoleDiagnostic.Ordinal(j + 1) +
                       " argument of the required function is " + _argTypes[j] +
                       " but the declared type of the corresponding argument of the supplied function is " +
                       other.ArgumentTypes![j];
            }
        }
        return null;
    }

    /// <inheritdoc/>
    public override CoercionPlan? GetCoercionPlan(int version) => FunctionItemCoercionPlan.GetInstance(version);
}
