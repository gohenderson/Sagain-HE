// Ported from net/sf/saxon/event/TypeCheckingFilter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Event;

/// <summary>
/// A filter on the push pipeline that checks the items written to it, at the top level, against
/// a required item type and cardinality: how <see cref="Expr.ItemChecker"/> and
/// <see cref="Expr.CardinalityChecker"/> check a result that is pushed rather than pulled.
/// </summary>
/// <remarks>Not ported: the unused <c>checkedElements</c> set.</remarks>
internal class TypeCheckingFilter : ProxyOutputter
{
    private IItemType _requiredType = AnyItemType.Instance;
    private int _cardinality;
    private RoleDiagnostic? _roleDiagnostic;
    private ILocation? _locator;
    private int _count;
    private int _level;
    private bool _allowAnyNode;
    private readonly TypeHierarchy _typeHierarchy;

    /// <summary>Makes the filter.</summary>
    /// <param name="next">The outputter that receives the events.</param>
    public TypeCheckingFilter(IOutputter next)
        : base(next)
    {
        _typeHierarchy = Configuration.TypeHierarchy;
    }

    /// <summary>Sets what to check.</summary>
    /// <param name="type">The required item type.</param>
    /// <param name="cardinality">The required cardinality.</param>
    /// <param name="roleDiagnostic">What the value is, for error messages.</param>
    /// <param name="locator">Where the check is, for error messages.</param>
    public void SetRequiredType(IItemType type, int cardinality, RoleDiagnostic roleDiagnostic, ILocation? locator)
    {
        _requiredType = type;
        _cardinality = cardinality;
        _roleDiagnostic = roleDiagnostic;
        _locator = locator;
        var aff = _typeHierarchy.Relationship(_requiredType, NodeKindType.Element);
        _allowAnyNode = aff is Affinity.SameType or Affinity.Subsumes;
    }

    private RoleDiagnostic Role => _roleDiagnostic ?? throw new InvalidOperationException("No required type set");

    /// <inheritdoc/>
    public override void DeclareNamespace(string prefix, NamespaceUri namespaceUri, int properties)
    {
        if (_level == 0)
        {
            if (++_count == 2)
            {
                CheckAllowsMany(Loc.None);
            }
            var ns = new Orphan(Configuration);
            ns.SetNodeKind(SaxonType.Namespace);
            ns.SetNodeName(new NoNamespaceName(prefix));
            CheckItem(ns, Loc.None);
        }
        NextOutputter.DeclareNamespace(prefix, namespaceUri, properties);
    }

    /// <inheritdoc/>
    public override void Attribute(INodeName attName, ISimpleType typeCode, string value, ILocation location, int properties)
    {
        if (_level == 0)
        {
            if (++_count == 2)
            {
                CheckAllowsMany(location);
            }
            var att = new Orphan(Configuration);
            att.SetNodeKind(SaxonType.Attribute);
            att.SetNodeName(attName);
            att.SetTypeAnnotation(typeCode);
            CheckItem(att, location);
        }
        NextOutputter.Attribute(attName, typeCode, value, location, properties);
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (_level == 0)
        {
            if (++_count == 2)
            {
                CheckAllowsMany(location);
            }
            var txt = new Orphan(Configuration);
            txt.SetNodeKind(SaxonType.Text);
            txt.SetStringValue(chars);
            CheckItem(txt, location);
        }
        NextOutputter.Characters(chars, location, properties);
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        if (_level == 0)
        {
            if (++_count == 2)
            {
                CheckAllowsMany(location);
            }
            var comment = new Orphan(Configuration);
            comment.SetNodeKind(SaxonType.Comment);
            CheckItem(comment, location);
        }
        NextOutputter.Comment(content, location, properties);
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        if (_level == 0)
        {
            if (++_count == 2)
            {
                CheckAllowsMany(location);
            }
            var pi = new Orphan(Configuration);
            pi.SetNodeKind(SaxonType.ProcessingInstruction);
            pi.SetNodeName(new NoNamespaceName(name));
            CheckItem(pi, location);
        }
        NextOutputter.ProcessingInstruction(name, data, location, properties);
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        if (_level == 0)
        {
            if (++_count == 2)
            {
                CheckAllowsMany(Loc.None);
            }
            CheckItemType(NodeKindType.Document, () => NewNode(SaxonType.Document), Loc.None);
        }
        _level++;
        NextOutputter.StartDocument(properties);
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType typeCode, ILocation location, int properties)
    {
        CheckElementStart(elemName, typeCode, location);
        NextOutputter.StartElement(elemName, typeCode, location, properties);
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes, NamespaceMap namespaces,
        ILocation location, int properties)
    {
        CheckElementStart(elemName, type, location);
        NextOutputter.StartElement(elemName, type, attributes, namespaces, location, properties);
    }

    private void CheckElementStart(INodeName elemName, ISchemaType elemType, ILocation location)
    {
        if (_level == 0)
        {
            if (++_count == 2)
            {
                CheckAllowsMany(location);
            }
            if (!_allowAnyNode)
            {
                var node = new Orphan(Configuration);
                node.SetNodeKind(SaxonType.Element);
                node.SetNodeName(elemName);
                node.SetTypeAnnotation(elemType);
                CheckItem(node, location);
            }
        }
        _level++;
    }

    /// <inheritdoc/>
    public override void EndDocument()
    {
        _level--;
        NextOutputter.EndDocument();
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        _level--;
        NextOutputter.EndElement();
    }

    /// <inheritdoc/>
    public override void Close()
    {
        FinalCheck();
        base.Close();
    }

    /// <summary>Checks, at the end, that an empty sequence was allowed if nothing was written.</summary>
    public void FinalCheck()
    {
        if (_count == 0 && !Cardinality.AllowsZero(_cardinality))
        {
            var errorCode = Role.ErrorCode;
            var err = new XPathException("An empty sequence is not allowed as the " + Role.Message).WithErrorCode(errorCode);
            if (errorCode != "XPDY0050")
            {
                err.IsTypeError = true;
            }
            throw err;
        }
    }

    private Orphan NewNode(short nodeKind)
    {
        var o = new Orphan(PipelineConfiguration.Configuration);
        o.SetNodeKind(nodeKind);
        o.SetTypeAnnotation(null);
        o.SetStringValue(EmptyUnicodeString.Instance);
        return o;
    }

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties)
    {
        if (_level == 0)
        {
            if (++_count == 2)
            {
                CheckAllowsMany(location);
            }
            CheckItem(item, location);
        }
        NextOutputter.Append(item, location, properties);
    }

    /// <inheritdoc/>
    public override void Append(IItem item)
    {
        if (_level == 0)
        {
            if (++_count == 2)
            {
                CheckAllowsMany(Loc.None);
            }
            CheckItem(item, Loc.None);
        }
        NextOutputter.Append(item);
    }

    /// <inheritdoc/>
    public override bool UsesTypeAnnotations => true;

    private void CheckItemType(IItemType type, Func<IItem> itemSupplier, ILocation location)
    {
        if (!_typeHierarchy.IsSubType(type, _requiredType))
        {
            ThrowTypeError(type, itemSupplier(), location);
        }
    }

    private void CheckItem(IItem item, ILocation location)
    {
        if (!_requiredType.Matches(item))
        {
            ThrowTypeError(_requiredType, item, location);
        }
    }

    private void ThrowTypeError(IItemType suppliedType, IItem? item, ILocation? location)
    {
        var message = item is null
            ? Role.ComposeErrorMessage(_requiredType, suppliedType)
            : Role.ComposeErrorMessage(_requiredType, item, _typeHierarchy);
        var errorCode = Role.ErrorCode;
        throw new XPathException(message, errorCode)
            .AsTypeErrorIf(errorCode != "XPDY0050")
            .WithLocation(location is null ? _locator : location.SaveLocation());
    }

    private void CheckAllowsMany(ILocation? location)
    {
        if (!Cardinality.AllowsMany(_cardinality))
        {
            throw new XPathException("A sequence of more than one item is not allowed as the " + Role.Message)
                .WithErrorCode(Role.ErrorCode)
                .AsTypeErrorIf(Role.ErrorCode != "XPDY0050")
                .WithLocation(location is null || ReferenceEquals(location, Loc.None) ? _locator : location);
        }
    }
}
