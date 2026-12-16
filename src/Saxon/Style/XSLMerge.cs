// Ported from net/sf/saxon/style/XSLMerge.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:merge</c> instruction.</summary>
internal class XSLMerge : StyleElement
{
    private int _numberOfMergeSources;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => false;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        foreach (var att in Attributes())
        {
            CheckUnknownAttribute(att.NodeName);
        }
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        var childMask = 0;
        var mergeSourceNames = new HashSet<string?>();
        foreach (var child in Children())
        {
            if (child is XSLMergeSource source)
            {
                var name = source.SourceName;
                if (mergeSourceNames.Contains(name))
                {
                    CompileError("Duplicate xsl:merge-source/@name", "XTSE3190");
                }
                mergeSourceNames.Add(name);
                childMask |= 1;
                _numberOfMergeSources++;
            }
            else if (child is XSLMergeAction)
            {
                if ((childMask & 2) == 2)
                {
                    CompileError("xsl:merge must have only one xsl:merge-action child element", "XTSE0010");
                }
                childMask |= 2;
            }
            else if (child.NodeKind == SaxonType.Text)
            {
                if (!Whitespace.IsAllWhite(child.UnicodeStringValue))
                {
                    // The Java's error code is "XXXX" (SAXON-BUGS.md, bug 84)
                    CompileError("No character data is allowed within xsl:merge", "XTSE0010");
                }
            }
            else if (child is XSLFallback)
            {
                if ((childMask & 2) == 0)
                {
                    CompileError("xsl:fallback child of xsl:merge can appear only after xsl:merge-action", "XTSE0010");
                }
            }
            else
            {
                CompileError("Child element " + Err.Wrap(child.DisplayName, Err.Element) +
                             " is not allowed as a child of xsl:merge", "XTSE0010");
            }
        }
        if (childMask == 1)
        {
            CompileError("xsl:merge element requires an xsl:merge-action", "XTSE0010");
        }
        else if (childMask == 2)
        {
            CompileError("xsl:merge element requires at least one xsl:merge-source child element", "XTSE0010");
        }
    }

    // Checks that the fixed attributes of corresponding merge keys agree (those that aren't
    // fixed are checked when the instruction is evaluated).
    private void CheckCompatibleMergeKeys(MergeInstr.MergeSource[] sources)
    {
        for (var i = 0; i < sources[0].MergeKeyDefinitions.Size; i++)
        {
            if (!sources[0].MergeKeyDefinitions.GetSortKeyDefinition(i).IsFixed)
            {
                break;
            }
            for (var z = 1; z < sources.Length; z++)
            {
                if (!sources[z].MergeKeyDefinitions.GetSortKeyDefinition(i).IsFixed)
                {
                    break;
                }
                if (!CompareSortKeyDefinitions(sources[z].MergeKeyDefinitions.GetSortKeyDefinition(i),
                        sources[0].MergeKeyDefinitions.GetSortKeyDefinition(i)))
                {
                    CompileError("The " + RoleDiagnostic.Ordinal(i + 1) + " merge key definition of the "
                                 + RoleDiagnostic.Ordinal(z + 1) + " merge source is incompatible with the " +
                                 RoleDiagnostic.Ordinal(i + 1) + " merge key definition of the first merge source",
                        "XTDE2210");
                }
            }
        }
    }

    private static bool CompareSortKeyDefinitions(SortKeyDefinition sd1, SortKeyDefinition sd2) =>
        SameFixedExpression(sd1.Language, sd2.Language) &&
        SameFixedExpression(sd1.Order, sd2.Order) &&
        SameFixedExpression(sd1.CollationNameExpression, sd2.CollationNameExpression) &&
        SameFixedExpression(sd1.CaseOrder, sd2.CaseOrder) &&
        SameFixedExpression(sd1.DataTypeExpression, sd2.DataTypeExpression);

    private static bool SameFixedExpression(Expression? e1, Expression? e2) =>
        (e1 is null && e2 is null) || (e1 is not null && e1.Equals(e2));

    /// <inheritdoc/>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        var merge = new MergeInstr();
        merge.SetLocation(SaveLocation());
        merge.SetRetainedStaticContext(MakeRetainedStaticContext());
        var sources = new MergeInstr.MergeSource[_numberOfMergeSources];
        Expression action = Literal.MakeEmptySequence();
        var w = 0;
        var sortKeyDefLen = 0;
        foreach (var node in Children())
        {
            if (node is XSLMergeSource source)
            {
                var sortKeyDefs = source.MakeSortKeys(compilation, decl)!;
                if (sortKeyDefLen == 0)
                {
                    sortKeyDefLen = sortKeyDefs.Size;
                }
                else if (sortKeyDefLen != sortKeyDefs.Size)
                {
                    CompileError("Each xsl:merge-source must have the same number of xsl:merge-key children", "XTSE2200");
                }
                var select = source.Select;
                if (source.IsSortBeforeMerge)
                {
                    select = new SortExpression(select!, (SortKeyDefinitionList)sortKeyDefs.Copy(new RebindingMap()));
                }
                var ms = source.MakeMergeSource(merge, select);
                ms.MergeKeyDefinitions = sortKeyDefs;
                sources[w++] = ms;
            }
            else if (node is XSLMergeAction mergeAction)
            {
                action = mergeAction.CompileSequenceConstructor(compilation, decl, true) ?? Literal.MakeEmptySequence();
                try
                {
                    action = action.Simplify();
                }
                catch (XPathException e)
                {
                    CompileError(e);
                }
            }
        }
        CheckCompatibleMergeKeys(sources);
        merge.Init(sources, action);
        return merge;
    }
}
