// Ported from net/sf/saxon/trans/KeyDefinition.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Saxon.Api;
using Saxon.Expr;
using Saxon.Expr.Elab;
using Saxon.Expr.Instruct;
using Saxon.Lib;
using Saxon.Om;
using Saxon.Pattern;
using Saxon.Type;

namespace Saxon.Trans;

/// <summary>
/// One <c>xsl:key</c> declaration: the nodes it indexes (the match pattern) and the values it
/// indexes them by (the use expression, the actor's body).
/// </summary>
/// <remarks>
/// Saxon's range keys (<c>saxon:range-key</c>) aren't supported on .NET, as in SaxonCS. Export
/// isn't ported.
/// </remarks>
public class KeyDefinition : Actor, IContextOriginator
{
    private readonly SymbolicName _symbolicName;
    private BuiltInAtomicType? _useType;
    private PullEvaluator? _useExpressionEvaluator;
    private readonly object _lock = new();

    /// <summary>Creates the key definition.</summary>
    /// <param name="symbolicName">The key's symbolic name.</param>
    /// <param name="match">The match pattern.</param>
    /// <param name="use">The use expression.</param>
    /// <param name="collationName">The collation's URI, or null for the codepoint collation.</param>
    /// <param name="collation">The collation, or null for the codepoint collation.</param>
    public KeyDefinition(SymbolicName symbolicName, MatchPattern match, Expression use, string? collationName, IStringCollator? collation)
    {
        _symbolicName = symbolicName;
        Match = match;
        Body = use;
        Collation = collation;
        CollationName = collationName;
    }

    /// <inheritdoc/>
    public override SymbolicName SymbolicName => _symbolicName;

    /// <summary>Whether this is a range key (always false on .NET).</summary>
    public bool IsRangeKey { get; set; }

    /// <summary>Whether this is a composite key (<c>composite="yes"</c>).</summary>
    public bool IsComposite { get; set; }

    /// <summary>The primitive type of the indexed values (<c>xs:anyAtomicType</c> if not known).</summary>
    public BuiltInAtomicType IndexedItemType
    {
        get => _useType ?? BuiltInAtomicType.AnyAtomic;
        set => _useType = value;
    }

    /// <summary>Whether the key was declared in XPath 1.0 compatibility mode.</summary>
    public bool IsBackwardsCompatible { get; set; }

    /// <summary>Whether values are compared strictly (unused in Saxon-HE).</summary>
    public bool IsStrictComparison { get; set; }

    /// <summary>Whether untyped values are converted to the type of the sought value.</summary>
    public bool IsConvertUntypedToOther { get; set; }

    /// <summary>The match pattern.</summary>
    public MatchPattern Match { get; }

    /// <summary>The use expression.</summary>
    public Expression Use => Body!;

    /// <summary>The collation's URI, or null for the codepoint collation.</summary>
    public string? CollationName { get; }

    /// <summary>The collation, or null for the codepoint collation.</summary>
    public IStringCollator? Collation { get; }

    /// <summary>The key's name.</summary>
    public StructuredQName ObjectName => _symbolicName.ComponentName;

    /// <summary>Sets the stack frame's layout, unless it's null (Java <c>setStackFrameMap</c>).</summary>
    /// <param name="map">The layout.</param>
    public void SetStackFrameMap(SlotManager? map)
    {
        if (map is not null)
        {
            StackFrameMap = map;
        }
    }

    /// <inheritdoc/>
    public override void AllocateAllBindingSlots(Style.StylesheetPackage pack)
    {
        base.AllocateAllBindingSlots(pack);
        AllocateBindingSlotsRecursive(pack, this, Match, DeclaringComponent!.ComponentBindings);
    }

    /// <summary>Sets the location from another.</summary>
    /// <param name="loc">The location.</param>
    public void SetLocation(ILocation loc)
    {
        if (loc is null)
        {
            throw new ArgumentNullException(nameof(loc));
        }
        SystemId = loc.SystemId;
        LineNumber = loc.LineNumber;
        ColumnNumber = loc.ColumnNumber;
    }

    /// <summary>The use expression's evaluator, made once.</summary>
    public PullEvaluator ObtainUseEvaluator()
    {
        lock (_lock)
        {
            return _useExpressionEvaluator ??= Body!.MakeElaborator().ElaborateForPull();
        }
    }
}
