// Ported from net/sf/saxon/functions/hof/LoadXqueryModule.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions.Hof;

/// <summary>
/// <c>fn:load-xquery-module</c>: loads an XQuery library module and gives a map of its public
/// variables and functions. (Java <c>LoadXqueryModule</c>.)
/// </summary>
/// <remarks>
/// In Saxon-HE the function needs the Saxon-EE feature <c>ENTERPRISE_XQUERY</c>, so every call
/// fails with <c>FOQM0006</c>, as it does in the Java. The rest of the Java method (finding,
/// compiling and linking the library module) can't run in Saxon-HE, because it also needs
/// <c>StaticQueryContext.compileLibrary</c> and <c>QueryLibrary</c>, which are Saxon-EE only, and
/// it isn't ported (ARCHITECTURE.md, "Differences").
/// </remarks>
internal class LoadXqueryModule : SystemFunction, ICallable
{
    /// <summary>Makes the options parameter of the two-argument form.</summary>
    /// <param name="version">The XPath version, such as 31.</param>
    /// <returns>The options the function accepts, with their types.</returns>
    public static OptionsParameter MakeOptionsParameter(int version)
    {
        var op = new OptionsParameter(version);
        op.AddAllowedOption("xquery-version", BuiltInAtomicType.Decimal.One());
        op.AddAllowedOption("location-hints", SequenceType.StringSequence);
        op.AddAllowedOption("context-item", SequenceType.OptionalItem);
        op.AddAllowedOption("content", SequenceType.OptionalString);
        op.AddAllowedOption("variables", new MapType(BuiltInAtomicType.QName, SequenceType.AnySequence).One());
        op.AddAllowedOption("vendor-options", new MapType(BuiltInAtomicType.QName, SequenceType.AnySequence).One());
        return op;
    }

    /// <summary>The type of the result: a record of the module's variables and functions. (Java
    /// <c>RESULT_TYPE</c>, renamed because <see cref="SystemFunction.ResultType"/> is taken.)</summary>
    public static readonly IItemType ResultRecordType = RecordType.NonExtensible(
        new RecordType.Field("variables",
            new MapType(BuiltInAtomicType.QName, SequenceType.AnySequence).One(), false),
        new RecordType.Field("functions",
            new MapType(BuiltInAtomicType.QName,
                new MapType(BuiltInAtomicType.Integer, AnyFunctionType.Instance.One()).One()).One(), false));

    /// <inheritdoc/>
    public override IXPathContext MakeNewContext(IXPathContext callingContext, IContextOriginator? originator) =>
        callingContext;

    /// <inheritdoc/>
    /// <exception cref="XPathException">Always, with the error code <c>FOQM0006</c>, because
    /// Saxon-HE has no XQuery library loading.</exception>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        try
        {
            context.Configuration.CheckLicensedFeature(
                Configuration.LicenseFeature.EnterpriseXQuery, "fn:load-xquery-module", -1);
        }
        catch (LicenseException e)
        {
            throw new XPathException(e.Message, "FOQM0006");
        }
        // Saxon-HE never gets here: CheckLicensedFeature always throws.
        throw new XPathException("fn:load-xquery-module requires Saxon-EE", "FOQM0006");
    }
}
