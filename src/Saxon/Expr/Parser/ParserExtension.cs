// Ported from net/sf/saxon/expr/parser/ParserExtension.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Om;
using Sagain.Style;
using Sagain.Value;

namespace Sagain.Expr.Parser;

/// <summary>
/// Parsing of the parts of XPath that need more than the XPath parser itself.
/// </summary>
/// <remarks>
/// Only <see cref="TemporaryXsltVariableBinding"/>. The Java's parsing of inline functions and
/// dot functions is in <see cref="XPathParser"/> in the port. Not ported: the hooks that
/// Saxon-PE and Saxon-EE override for their extensions, XQuery Update and schema imports
/// (<c>lookupStar</c>, <c>needExtension</c>, <c>needUpdate</c>,
/// <c>handleExternalFunctionDeclaration</c>, <c>parseExtendedItemType</c>,
/// <c>parseTypePattern</c>, <c>parseItemTypeDeclaration</c>, <c>parseRevalidationDeclaration</c>,
/// <c>parseUpdatingFunctionDeclaration</c>, <c>parseExtendedExprSingle</c>,
/// <c>processSchemaImports</c>, <c>parseDeepUpdateExpression</c>), which in Saxon-HE only
/// report that the feature needs another edition.
/// </remarks>
internal static class ParserExtension
{
    /// <summary>
    /// A stand-in binding for an XSLT local variable used inside an inline function declared
    /// within its scope: the variable's value is passed to the function as an implicit argument,
    /// and the reference that supplies it is bound to the variable once the variable is compiled.
    /// (Java <c>TemporaryXSLTVariableBinding</c>.)
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible",
        Justification = "Keeps the Java's structure: ParserExtension.TemporaryXSLTVariableBinding.")]
    public sealed class TemporaryXsltVariableBinding : ILocalBinding
    {
        /// <summary>Creates the binding.</summary>
        /// <param name="decl">The XSLT variable's declaration.</param>
        public TemporaryXsltVariableBinding(SourceBinding decl)
        {
            Declaration = decl ?? throw new ArgumentNullException(nameof(decl));
        }

        /// <summary>The XSLT variable's declaration.</summary>
        public SourceBinding Declaration { get; }

        /// <inheritdoc/>
        public SequenceType RequiredType => Declaration.GetInferredType(true)!;

        /// <inheritdoc/>
        /// <exception cref="NotSupportedException">Always: the binding is replaced before evaluation.</exception>
        public ISequence EvaluateVariable(IXPathContext context) => throw new NotSupportedException();

        /// <inheritdoc/>
        public bool IsGlobal => false;

        /// <inheritdoc/>
        public bool IsAssignable => false;

        /// <inheritdoc/>
        public int LocalSlotNumber => 0;

        /// <inheritdoc/>
        public StructuredQName VariableQName => Declaration.VariableQName;

        /// <inheritdoc/>
        public void AddReference(VariableReference reference, bool isLoopingReference)
        {
        }

        /// <inheritdoc/>
        public void SetIndexedVariable()
        {
        }

        /// <inheritdoc/>
        public bool IsIndexedVariable => false;
    }
}
