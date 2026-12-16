// Ported from net/sf/saxon/style/UseWhenStaticContext.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Functions;
using Sagain.Functions.Registry;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Sxpath;
using Sagain.Trans;

namespace Sagain.Style;

/// <summary>
/// The static context for an XPath expression evaluated while a stylesheet is read: a
/// <c>use-when</c> attribute, a shadow attribute, or a static variable or parameter.
/// </summary>
internal class UseWhenStaticContext : AbstractStaticContext
{
    private readonly INamespaceResolver _namespaceContext;
    private readonly FunctionLibraryList _functionLibrary;

    /// <summary>Makes the context.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <param name="namespaceContext">The namespaces in scope where the expression appears.</param>
    public UseWhenStaticContext(Compilation compilation, INamespaceResolver namespaceContext)
    {
        Compilation = compilation ?? throw new ArgumentNullException(nameof(compilation));
        var config = compilation.Configuration;
        SetConfiguration(config);
        if (compilation.PackageData is { } packageData)
        {
            PackageData = packageData;
        }
        _namespaceContext = namespaceContext;
        var version = compilation.CompilerInfo.XsltVersion;
        SetXPathLanguageLevel(version == 40 ? 40 : 31);
        var lib = new FunctionLibraryList();
        lib.AddFunctionLibrary(config.GetUseWhenFunctionLibrary(version));
        lib.AddFunctionLibrary(config.GetBuiltInExtensionLibraryList(version));
        lib.AddFunctionLibrary(new ConstructorFunctionLibrary(config));
        lib.AddFunctionLibrary(config.IntegratedFunctionLibrary);
        _functionLibrary = lib;
        DefaultCollationName = NamespaceConstant.CodepointCollationUri;
        DefaultFunctionNamespace = NamespaceUri.Fn;
        IsInBackwardsCompatibleMode = false;
        WarningHandler = (message, code, locator) =>
        {
            // (The Java's constructor needs a code; a warning without one is reported without one.)
            var incident = code is null ? new XmlProcessingIncident(message) : new XmlProcessingIncident(message, code);
            incident.Location = locator ?? Loc.None;
            compilation.CompilerInfo.ErrorReporter.Report(incident.AsWarning());
        };
    }

    /// <summary>The compilation.</summary>
    public Compilation Compilation { get; }

    /// <summary>
    /// The functions available in a static expression. Kept apart from the base class's
    /// library, as in the Java, so that setting the XPath language level (which a static
    /// variable's context does) doesn't replace it with the default one.
    /// </summary>
    public override IFunctionLibrary FunctionLibrary => _functionLibrary;

    /// <inheritdoc/>
    public override string? SystemId => StaticBaseUri;

    /// <summary>A reference to a static variable, as a literal holding its value.</summary>
    /// <exception cref="XPathException">XPST0008: the variable isn't a static variable in scope.</exception>
    public override Expression BindVariable(StructuredQName qName)
    {
        if (qName is null)
        {
            throw new ArgumentNullException(nameof(qName));
        }
        var val = Compilation.GetStaticVariable(qName);
        if (val is not null)
        {
            return Literal.MakeLiteral(val);
        }
        throw new XPathException(
            "Variables (other than XSLT 3.0 static variables) cannot be used in a static expression: " + qName.DisplayName,
            "XPST0008").AsStaticError();
    }

    /// <inheritdoc/>
    public override INamespaceResolver NamespaceResolver => _namespaceContext;

    /// <inheritdoc/>
    public override OptimizerOptions OptimizerOptions => Configuration.OptimizerOptions;
}
