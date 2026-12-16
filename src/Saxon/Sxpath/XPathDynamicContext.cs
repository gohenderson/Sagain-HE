// Ported from net/sf/saxon/sxpath/XPathDynamicContext.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Sxpath;

/// <summary>
/// The dynamic context for evaluating a free-standing XPath expression: the context item and
/// the values of the external variables. Made by <see cref="XPathExpression.CreateDynamicContext()"/>.
/// </summary>
internal class XPathDynamicContext
{
    private readonly IItemType _contextItemType;
    private readonly XPathContextMajor _contextObject;
    private readonly SlotManager _stackFrameMap;

    /// <summary>Creates the dynamic context.</summary>
    /// <param name="contextItemType">The required type of the context item.</param>
    /// <param name="contextObject">The evaluation context.</param>
    /// <param name="stackFrameMap">The external variables' slots.</param>
    protected internal XPathDynamicContext(IItemType contextItemType, XPathContextMajor contextObject, SlotManager stackFrameMap)
    {
        _contextItemType = contextItemType;
        _contextObject = contextObject;
        _stackFrameMap = stackFrameMap;
    }

    /// <summary>Sets the context item.</summary>
    /// <param name="item">The context item.</param>
    /// <exception cref="XPathException">
    /// The item is a node built with an incompatible configuration (<c>SXXP0004</c>), or doesn't
    /// match the required context item type.
    /// </exception>
    public void SetContextItem(IItem item)
    {
        if (item is null)
        {
            throw new ArgumentNullException(nameof(item));
        }
        if (item is INodeInfo node && !node.Configuration.IsCompatible(_contextObject.Configuration))
        {
            throw new XPathException("Supplied node must be built using the same or a compatible Configuration", "SXXP0004");
        }
        if (!_contextItemType.Matches(item))
        {
            throw new XPathException("Supplied context item does not match required context item type " + _contextItemType);
        }
        _contextObject.CurrentIterator = new ManualIterator(item);
        // A document is registered under its system ID, so doc() on that URI gives this node.
        if (item is INodeInfo { NodeKind: SaxonType.Document, SystemId: { } systemId } doc
            && _contextObject.Controller is { } controller)
        {
            var pool = controller.DocumentPool;
            var key = new DocumentKey(systemId);
            if (pool.Find(key) is null)
            {
                pool.Add(doc.TreeInfo, key);
            }
        }
    }

    /// <summary>The context item, or null.</summary>
    public IItem? ContextItem => _contextObject.ContextItem;

    /// <summary>Sets the value of an external variable.</summary>
    /// <param name="variable">The variable, declared in the static context the expression was compiled with.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="XPathException">
    /// The value doesn't match the variable's required type, contains a node from an
    /// incompatible configuration, or the variable belongs to another static context.
    /// </exception>
    public void SetVariable(XPathVariable variable, ISequence value)
    {
        if (variable is null)
        {
            throw new ArgumentNullException(nameof(variable));
        }
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        var requiredType = variable.RequiredType;
        if (requiredType != SequenceType.AnySequence)
        {
            var err = TypeChecker.TestConformance(value, requiredType, _contextObject);
            if (err is not null)
            {
                throw err;
            }
        }
        var iter = value.Iterate();
        for (var item = iter.Next(); item is not null; item = iter.Next())
        {
            if (item is INodeInfo node && !node.Configuration.IsCompatible(_contextObject.Configuration))
            {
                throw new XPathException("Supplied node must be built using the same or a compatible Configuration", "SXXP0004");
            }
        }
        var slot = variable.LocalSlotNumber;
        var expectedName = slot >= _stackFrameMap.NumberOfVariables ? null : _stackFrameMap.VariableMap[slot];
        if (!variable.VariableQName.Equals(expectedName))
        {
            throw new XPathException(
                "Supplied XPathVariable is bound to the wrong slot: perhaps it was created using a different static context");
        }
        _contextObject.SetLocalVariable(slot, value);
    }

    /// <summary>The underlying evaluation context.</summary>
    public IXPathContext XPathContextObject => _contextObject;

    /// <summary>
    /// The resource resolver for <c>doc()</c> and its relatives, set on this context alone and
    /// asked before the configuration's; on get, the controller's if none is set here, or null.
    /// </summary>
    public Lib.IResourceResolver? ResourceResolver
    {
        get => _contextObject.ResourceResolver;
        set => _contextObject.SetResourceResolver(value);
    }

    /// <summary>
    /// What <c>fn:collection</c> and <c>fn:uri-collection</c> use to dereference collection
    /// URIs: the controller's. (Java <c>getCollectionFinder</c> and <c>setCollectionFinder</c>.)
    /// </summary>
    public Lib.CollectionFinder? CollectionFinder
    {
        get => _contextObject.Controller!.CollectionFinder;
        set => _contextObject.Controller!.CollectionFinder = value;
    }

    /// <summary>
    /// What resolves the URIs given to <c>fn:unparsed-text()</c> and its relatives: the
    /// controller's, which is the configuration's unless one is set. (Java
    /// <c>getUnparsedTextURIResolver</c> and <c>setUnparsedTextURIResolver</c>.)
    /// </summary>
    public Lib.IUnparsedTextUriResolver UnparsedTextUriResolver
    {
        get => _contextObject.Controller!.UnparsedTextUriResolver;
        set => _contextObject.Controller!.UnparsedTextUriResolver = value;
    }

    /// <summary>
    /// The error reporter, set on this context alone; on get, the controller's if none is set
    /// here, which in turn defaults to the configuration's.
    /// </summary>
    public Lib.IErrorReporter ErrorReporter
    {
        get => _contextObject.ErrorReporter;
        set => _contextObject.SetErrorReporter(value);
    }

    /// <summary>Checks that every external variable has a value.</summary>
    /// <param name="stackFrameMap">The external variables' slots.</param>
    /// <param name="numberOfExternals">How many external variables there are.</param>
    /// <exception cref="XPathException">A variable has no value.</exception>
    protected internal void CheckExternalVariables(SlotManager stackFrameMap, int numberOfExternals)
    {
        if (stackFrameMap is null)
        {
            throw new ArgumentNullException(nameof(stackFrameMap));
        }
        var stack = _contextObject.StackFrame.Slots;
        for (var i = 0; i < numberOfExternals; i++)
        {
            if (stack[i] is null)
            {
                var qname = stackFrameMap.VariableMap[i];
                throw new XPathException("No value has been supplied for variable $" + qname.DisplayName);
            }
        }
    }
}
