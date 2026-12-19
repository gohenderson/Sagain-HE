// Ported from net/sf/saxon/expr/StaticProperty.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// The bits of an expression's static properties: its dependencies on the context, its
/// cardinality, and special properties such as whether its nodes are in document order.
/// </summary>
internal static class StaticProperty
{
    /// <summary>Bit setting: Expression depends on current() item</summary>
    public const int DependsOnCurrentItem = 1;

    /// <summary>Bit setting: Expression depends on context item. This setting is NOT used where the expression depends only on the context document: that is indicated by <see cref="DependsOnContextDocument"/>.</summary>
    public const int DependsOnContextItem = 1 << 1;

    /// <summary>Bit setting: Expression depends on position()</summary>
    public const int DependsOnPosition = 1 << 2;

    /// <summary>Bit setting: Expression depends on last()</summary>
    public const int DependsOnLast = 1 << 3;

    /// <summary>Bit setting: Expression depends on the document containing the context node</summary>
    public const int DependsOnContextDocument = 1 << 4;

    /// <summary>Bit setting: Expression depends on current-group() and/or current-grouping-key()</summary>
    public const int DependsOnCurrentGroup = 1 << 5;

    /// <summary>Bit setting: Expression depends on regex-group()</summary>
    public const int DependsOnRegexGroup = 1 << 6;

    /// <summary>Bit setting: Expression depends on local variables (excluding local variables declared within the expression itself)</summary>
    public const int DependsOnLocalVariables = 1 << 7;

    /// <summary>Bit setting: Expression depends on user-defined functions</summary>
    public const int DependsOnUserFunctions = 1 << 8;

    /// <summary>Bit setting: Expression depends on assignable global variables</summary>
    public const int DependsOnAssignableGlobals = 1 << 9;

    /// <summary>Bit setting: Expression can't be evaluated at compile time for reasons other than the above</summary>
    public const int DependsOnRuntimeEnvironment = 1 << 10;

    /// <summary>Bit setting: Expression depends on the static context, specifically, a part of the static context that can vary from one expression in a query/stylesheet to another; the main examples of this are the static base URI and the default collation</summary>
    public const int DependsOnStaticContext = 1 << 11;

    /// <summary>Bit setting: Expression binds (and typically references) its own range variables</summary>
    public const int DependsOnOwnRangeVariables = 1 << 12;

    /// <summary>Combination of bits representing dependencies on the XSLT context</summary>
    public const int DependsOnXsltContext = DependsOnCurrentItem | DependsOnCurrentGroup | DependsOnRegexGroup | DependsOnAssignableGlobals;

    /// <summary>Combination of bits representing dependencies on the focus</summary>
    public const int DependsOnFocus = DependsOnContextItem | DependsOnPosition | DependsOnLast | DependsOnContextDocument;

    /// <summary>Combination of bits representing dependencies on the focus, but excluding dependencies on the current document</summary>
    public const int DependsOnNonDocumentFocus = DependsOnContextItem | DependsOnPosition | DependsOnLast;

    /// <summary>Bit set if an empty sequence is allowed</summary>
    public const int AllowsZero = 1 << 13;

    /// <summary>Bit set if a single value is allowed</summary>
    public const int AllowsOne = 1 << 14;

    /// <summary>Bit set if multiple values are allowed</summary>
    public const int AllowsMany = 1 << 15;

    /// <summary>Mask for all cardinality bits</summary>
    public const int CardinalityMask = AllowsZero | AllowsOne | AllowsMany;

    /// <summary>Occurence indicator for "one or more" (+)</summary>
    public const int AllowsOneOrMore = AllowsOne | AllowsMany;

    /// <summary>Occurrence indicator for "zero or more" (*)</summary>
    public const int AllowsZeroOrMore = AllowsZero | AllowsOne | AllowsMany;

    /// <summary>Occurence indicator for "zero or one" (?)</summary>
    public const int AllowsZeroOrOne = AllowsZero | AllowsOne;

    /// <summary>Occurence indicator for "exactly one" (default occurrence indicator)</summary>
    public const int ExactlyOne = AllowsOne;

    /// <summary>Occurrence indicator when an empty sequence is required</summary>
    public const int Empty = AllowsZero;

    /// <summary>Expression property: the nodes in the result are all in the same document as the context node (for node-valued expressions).</summary>
    public const int ContextDocumentNodeset = 1 << 16;

    /// <summary>Expression property: this bit is set by getProperties() in the case of an expression whose item type is node, when the nodes in the result are in document order.</summary>
    public const int OrderedNodeset = 1 << 17;

    /// <summary>Expression property: this bit is set by getProperties() in the case of an expression that delivers items in the reverse of the correct order, when unordered retrieval is requested.</summary>
    public const int ReverseDocumentOrder = 1 << 18;

    /// <summary>Expression property: this bit is set by getProperties() in the case of an expression that delivers a set of nodes with the guarantee that no node in the set will be an ancestor of any other. This property is useful in deciding whether the results of a path expression are pre-sorted. The property is only used in the case where the ORDERED_NODESET property is true, so there is no point in setting it in other cases.</summary>
    public const int PeerNodeset = 1 << 19;

    /// <summary>Expression property: this bit is set by getProperties() in the case of an expression that delivers a set of nodes with the guarantee that every node in the result will be a descendant or self, or attribute or namespace, of the context node</summary>
    public const int SubtreeNodeset = 1 << 20;

    /// <summary>Expression property: this bit is set by getProperties() in the case of an expression that delivers a set of nodes with the guarantee that every node in the result will be an attribute or namespace of the context node</summary>
    public const int AttributeNsNodeset = 1 << 21;

    /// <summary>Expression property: this bit indicates that the expression will always create new nodes: more specifically, any node in the result of the expression is guaranteed to be a newly created node.</summary>
    public const int AllNodesNewlyCreated = 1 << 22;

    /// <summary>Expression property: this bit is set in the case of an expression that will never return newly created nodes, nor a value that depends on the identity of newly created nodes (for example generate-id(new-node())). Expressions that are capable of creating new nodes cannot be moved out of loops as this could cause too few nodes to be created: for example if f() creates a new node, then count(for $i in 1 to 5 return f()) must be 5.</summary>
    public const int NoNodesNewlyCreated = 1 << 23;

    /// <summary>Expression property: this bit is set in the case of an expression that delivers a set of nodes that are all in the same document (not necessarily the same document as the context node).</summary>
    public const int SingleDocumentNodeset = 1 << 24;

    /// <summary>Expression property: this bit indicates that an expression has (or might have) side-effects. This property is applied to calls on extension functions and to certain instructions such as xsl:result-document and xsl:message.</summary>
    public const int HasSideEffects = 1 << 25;

    /// <summary>Expression property: this bit indicates that although the static type of the expression permits untyped atomic values, it is known that the value will not be untyped atomic.</summary>
    public const int NotUntypedAtomic = 1 << 26;

    /// <summary>Expression property: this bit indicates that in the result of an expression, any element and attribute nodes that are present will have type annotation xs:untyped or xs:untypedAtomic respectively, and that any document nodes that are present will have no element children whose type annotation is anything other than xs:untyped</summary>
    public const int AllNodesUntyped = 1 << 27;

    /// <summary>Expression property: this bit indicates that the result of an expression will be a function other than a map or array</summary>
    public const int ComputedFunction = 1 << 28;

    /// <summary>Mask to select all the dependency bits</summary>
    public const int DependencyMask = DependsOnContextDocument | DependsOnContextItem | DependsOnCurrentGroup | DependsOnRegexGroup | DependsOnCurrentItem | DependsOnFocus | DependsOnLocalVariables | DependsOnUserFunctions | DependsOnAssignableGlobals | DependsOnRuntimeEnvironment | DependsOnStaticContext | DependsOnOwnRangeVariables | HasSideEffects;

    /// <summary>Mask for "special properties": that is, all properties other than cardinality and dependencies</summary>
    public const int SpecialPropertyMask = ContextDocumentNodeset | OrderedNodeset | ReverseDocumentOrder | PeerNodeset | SubtreeNodeset | AttributeNsNodeset | SingleDocumentNodeset | NoNodesNewlyCreated | HasSideEffects | NotUntypedAtomic | AllNodesUntyped | AllNodesNewlyCreated | ComputedFunction;

    /// <summary>Mask for nodeset-related properties</summary>
    public const int NodesetProperties = ContextDocumentNodeset | OrderedNodeset | ReverseDocumentOrder | PeerNodeset | SubtreeNodeset | AttributeNsNodeset | SingleDocumentNodeset | AllNodesUntyped;

    /// <summary>The cardinality bits reduced to a number from 0 to 7.</summary>
    /// <param name="cardinality">An expression's cardinality.</param>
    public static int GetCardinalityCode(int cardinality) => (cardinality & CardinalityMask) >> 13;

    /// <summary>The properties in a short form, for diagnostics.</summary>
    /// <param name="props">The properties.</param>
    public static string Display(int props)
    {
        var s = new StringBuilder(128);
        s.Append("D(");
        Flag(s, props, DependsOnCurrentItem, "U");
        Flag(s, props, DependsOnContextItem, "C");
        Flag(s, props, DependsOnPosition, "P");
        Flag(s, props, DependsOnLast, "L");
        Flag(s, props, DependsOnContextDocument, "D");
        Flag(s, props, DependsOnLocalVariables, "V");
        Flag(s, props, DependsOnAssignableGlobals, "A");
        Flag(s, props, DependsOnRegexGroup, "R");
        Flag(s, props, DependsOnRuntimeEnvironment, "E");
        Flag(s, props, DependsOnStaticContext, "S");
        s.Append(") C(");
        var m = Value.Cardinality.AllowsMany(props);
        var z = Value.Cardinality.AllowsZero(props);
        s.Append(m && z ? "*" : m ? "+" : z ? "?" : "1");
        s.Append(") S(");
        Flag(s, props, HasSideEffects, "E");
        Flag(s, props, NoNodesNewlyCreated, "N");
        Flag(s, props, NotUntypedAtomic, "T");
        Flag(s, props, OrderedNodeset, "O");
        Flag(s, props, PeerNodeset, "P");
        Flag(s, props, ReverseDocumentOrder, "R");
        Flag(s, props, SingleDocumentNodeset, "S");
        Flag(s, props, SubtreeNodeset, "D");
        s.Append(')');
        return s.ToString();
    }

    private static void Flag(StringBuilder s, int props, int bit, string code)
    {
        if ((props & bit) != 0)
        {
            s.Append(code);
        }
    }
}
