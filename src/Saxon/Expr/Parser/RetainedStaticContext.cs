// Ported from net/sf/saxon/expr/parser/RetainedStaticContext.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;

namespace Sagain.Expr.Parser;

/// <summary>
/// The parts of the static context an expression needs at run time: its package, base URI,
/// default collation, namespaces and default element namespace, and XPath 1.0 compatibility.
/// Expressions share one where these are the same.
/// </summary>
/// <remarks>
/// Not ported: the imported schema (<c>setImportedSchema</c>, <c>getImportedSchema</c>,
/// <c>getImportedSchemaRoleName</c>: Saxon-EE). The Java's <c>java.net.URI</c> is the internal
/// <c>JavaUri</c>, so <see cref="GetStaticBaseUri"/> is internal.
/// </remarks>
internal class RetainedStaticContext : INamespaceResolver, IEquatable<RetainedStaticContext>
{
    private JavaUri? _staticBaseUri;
    private INamespaceResolver _namespaces;
    private NamespaceUri? _defaultElementNamespace;

    /// <summary>A retained static context for a configuration, with a new package.</summary>
    /// <param name="config">The configuration.</param>
    public RetainedStaticContext(Configuration config)
        : this(config, new PackageData(config))
    {
    }

    /// <summary>A retained static context for a configuration and package.</summary>
    /// <param name="config">The configuration.</param>
    /// <param name="pack">The package.</param>
    public RetainedStaticContext(Configuration config, PackageData pack)
    {
        Configuration = config ?? throw new ArgumentNullException(nameof(config));
        PackageData = pack ?? throw new ArgumentNullException(nameof(pack));
        _namespaces = NamespaceMap.Empty;
        DefaultCollationName = NamespaceConstant.CodepointCollationUri;
    }

    /// <summary>A retained static context with the run-time parts of a static context.</summary>
    /// <param name="sc">The static context.</param>
    public RetainedStaticContext(IStaticContext sc)
    {
        if (sc is null)
        {
            throw new ArgumentNullException(nameof(sc));
        }
        Configuration = sc.Configuration;
        PackageData = sc.PackageData;
        if (sc.StaticBaseUri is not null)
        {
            StaticBaseUriString = sc.StaticBaseUri;
            try
            {
                _staticBaseUri = ExpressionTool.GetBaseUri(sc, null, true);
            }
            catch (Trans.XPathException)
            {
                _staticBaseUri = null;
            }
        }
        DefaultCollationName = sc.DefaultCollationName;
        _defaultElementNamespace = sc.DefaultElementNamespace;
        IsBackwardsCompatibility = sc.IsInBackwardsCompatibleMode;
        _namespaces = sc.NamespaceResolver;
        DecimalFormatManager = sc.DecimalFormatManager;
    }

    /// <summary>The decimal formats that <c>format-number()</c> can name, or null.</summary>
    public Trans.DecimalFormatManager? DecimalFormatManager { get; set; }

    /// <summary>The configuration.</summary>
    public Configuration Configuration { get; }

    /// <summary>The package.</summary>
    public PackageData PackageData { get; set; }

    /// <summary>The static base URI, as a string, or null. Setting null is ignored, as in the Java.</summary>
    public string? StaticBaseUriString
    {
        get;
        set
        {
            if (value is not null)
            {
                field = value;
                try
                {
                    _staticBaseUri = new JavaUri(value);
                }
                catch (FormatException)
                {
                    _staticBaseUri = null;
                }
            }
        }
    }

    /// <summary>The static base URI as a URI.</summary>
    /// <returns>The static base URI, or null if it isn't known.</returns>
    /// <exception cref="Trans.XPathException">The static base URI isn't a valid URI.</exception>
    internal JavaUri? GetStaticBaseUri()
    {
        if (_staticBaseUri is null)
        {
            if (string.IsNullOrEmpty(StaticBaseUriString))
            {
                return null;
            }
            throw new Trans.XPathException("Supplied static base URI " + StaticBaseUriString + " is not a valid URI");
        }
        return _staticBaseUri;
    }

    /// <summary>The default collation's URI.</summary>
    public string DefaultCollationName { get; set; }

    /// <summary>The default namespace for element names (the empty namespace if none).</summary>
    public NamespaceUri DefaultElementNamespace
    {
        get => _defaultElementNamespace ?? NamespaceUri.Null;
        set => _defaultElementNamespace = value;
    }

    /// <summary>Whether XPath 1.0 compatibility mode is on.</summary>
    public bool IsBackwardsCompatibility { get; set; }

    /// <summary>Declares a namespace (only where the namespaces are a <see cref="NamespaceMap"/>).</summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="uri">The namespace.</param>
    /// <exception cref="NotSupportedException">The namespaces aren't a namespace map.</exception>
    public void DeclareNamespace(string prefix, NamespaceUri uri)
    {
        if (_namespaces is NamespaceMap map)
        {
            _namespaces = map.Put(prefix, uri);
        }
        else
        {
            throw new NotSupportedException();
        }
    }

    /// <inheritdoc/>
    public NamespaceUri? GetUriForPrefix(string prefix, bool useDefault) => _namespaces.GetUriForPrefix(prefix, useDefault);

    /// <inheritdoc/>
    public IEnumerable<string> Prefixes() => _namespaces.Prefixes();

    /// <summary>Whether two retained static contexts declare the same namespaces.</summary>
    /// <param name="other">The other.</param>
    public bool DeclaresSameNamespaces(RetainedStaticContext other) =>
        other is not null && _namespaces.Equals(other._namespaces);

    /// <summary>Sets the namespace bindings.</summary>
    /// <param name="resolver">The namespaces.</param>
    public void SetNamespaces(INamespaceResolver resolver) =>
        _namespaces = resolver ?? throw new ArgumentNullException(nameof(resolver));

    /// <summary>The namespace bindings, as a namespace map.</summary>
    public NamespaceMap NamespaceMap => NamespaceMap.FromNamespaceResolver(_namespaces);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = 0x2457cbce;
        if (StaticBaseUriString is not null)
        {
            h ^= Str.StringTool.JavaHashCode(StaticBaseUriString);
        }
        h ^= Str.StringTool.JavaHashCode(DefaultCollationName);
        h ^= _namespaces.GetHashCode();
        return h;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as RetainedStaticContext);

    /// <summary>Whether two retained static contexts have the same base URI, default collation and namespaces.</summary>
    /// <param name="other">The other.</param>
    public bool Equals(RetainedStaticContext? other) =>
        other is not null
        && StaticBaseUriString == other.StaticBaseUriString
        && DefaultCollationName == other.DefaultCollationName
        && _namespaces.Equals(other._namespaces);

    /// <summary>
    /// Makes a static context with the same settings as this, so that an expression can be compiled
    /// at run time (by <c>function-lookup()</c>, for example).
    /// </summary>
    /// <remarks>
    /// The Java also copies the imported schema, which isn't ported.
    /// </remarks>
    public Sxpath.IndependentContext Reinstate()
    {
        var ic = new Sxpath.IndependentContext(Configuration)
        {
            DefaultCollationName = DefaultCollationName,
            BaseUri = StaticBaseUriString,
            PackageData = PackageData,
        };
        if (DecimalFormatManager is not null)
        {
            ic.DecimalFormatManager = DecimalFormatManager;
        }
        ic.SetNamespaceResolver(this);
        return ic;
    }
}
