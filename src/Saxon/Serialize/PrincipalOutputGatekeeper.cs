// Ported from net/sf/saxon/serialize/PrincipalOutputGatekeeper.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Serialize;

/// <summary>
/// Stands in front of the principal output destination of a transformation that may also
/// write secondary results, to make sure it's written either by the principal result or by
/// one <c>xsl:result-document</c> with the base output URI, but not both (XTDE1490).
/// </summary>
internal class PrincipalOutputGatekeeper : ProxyReceiver
{
    private readonly XsltController _controller;
    private bool _usedAsPrimaryResult;
    private bool _usedAsSecondaryResult;
    private bool _opened;
    private bool _closed;

    /// <summary>A gatekeeper for a controller's principal output.</summary>
    /// <param name="controller">The controller.</param>
    /// <param name="next">The principal output destination.</param>
    public PrincipalOutputGatekeeper(XsltController controller, IReceiver next)
        : base(next)
    {
        _controller = controller ?? throw new ArgumentNullException(nameof(controller));
    }

    /// <inheritdoc/>
    public override void Open()
    {
        if (_closed)
        {
            var uri = SystemId == Controller.AnonymousPrincipalOutputUri ? "(no URI supplied)" : SystemId;
            throw new XPathException(
                "Cannot write more than one result document to the principal output destination: " + uri, "XTDE1490");
        }
        base.Open();
        _opened = true;
    }

    /// <inheritdoc/>
    public override void StartDocument(int properties)
    {
        lock (this)
        {
            if (!_opened)
            {
                Open();
            }
            UseAsPrimary();
            NextReceiver.StartDocument(properties);
        }
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        UseAsPrimary();
        NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        lock (this)
        {
            UseAsPrimary();
            NextReceiver.Characters(chars, location, properties);
        }
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        UseAsPrimary();
        NextReceiver.ProcessingInstruction(name, data, location, properties);
    }

    /// <inheritdoc/>
    public override void Comment(UnicodeString content, ILocation location, int properties)
    {
        UseAsPrimary();
        NextReceiver.Comment(content, location, properties);
    }

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties)
    {
        UseAsPrimary();
        NextReceiver.Append(item, location, properties);
    }

    private void UseAsPrimary()
    {
        lock (this)
        {
            if (_closed)
            {
                throw new XPathException(
                    "Cannot write to the principal output destination as it has already been closed: " + IdentifySystemId(),
                    "XTDE1490");
            }
            if (_usedAsSecondaryResult)
            {
                throw new XPathException(
                    "Cannot write to the principal output destination as it has already been used by xsl:result-document: " +
                    IdentifySystemId(), "XTDE1490");
            }
            if (!_usedAsPrimaryResult)
            {
                lock (_controller)
                {
                    var key = new DocumentKey(IdentifySystemId());
                    if (!_controller.CheckUniqueOutputDestination(key))
                    {
                        throw new XPathException(
                            "Cannot write to the principal output destination as it has already been used by xsl:result-document: " +
                            IdentifySystemId(), "XTDE1490");
                    }
                    _controller.AddUnavailableOutputDestination(key);
                }
            }
            _usedAsPrimaryResult = true;
        }
    }

    /// <summary>
    /// Records that <c>xsl:result-document</c> is writing to the principal output destination.
    /// </summary>
    /// <exception cref="XPathException">XTDE1490: the principal result, or another
    /// <c>xsl:result-document</c>, has already written to it.</exception>
    public void UseAsSecondary()
    {
        lock (this)
        {
            if (_usedAsPrimaryResult)
            {
                throw new XPathException(
                    "Cannot use xsl:result-document to write to a destination already used for the principal output: " +
                    IdentifySystemId(), "XTDE1490");
            }
            if (_usedAsSecondaryResult)
            {
                throw new XPathException(
                    "Cannot write more than one xsl:result-document to the principal output destination: " +
                    IdentifySystemId(), "XTDE1490");
            }
            _usedAsSecondaryResult = true;
        }
    }

    /// <summary>
    /// A receiver that writes a secondary result to the principal destination, with its own
    /// serialization parameters, or null if the controller has no
    /// <see cref="XsltController.PrincipalDestination"/> or the destination can't give one
    /// (it throws a <see cref="SaxonApiException"/>).
    /// </summary>
    /// <param name="parameters">The serialization parameters.</param>
    public IReceiver? MakeReceiver(SerializationProperties parameters)
    {
        try
        {
            return _controller.PrincipalDestination?.Invoke(_controller.MakePipelineConfiguration(), parameters);
        }
        catch (SaxonApiException)
        {
            return null;
        }
    }

    private string IdentifySystemId() => _controller.BaseOutputUri ?? "(no URI supplied)";

    /// <inheritdoc/>
    public override void Close()
    {
        if (_usedAsSecondaryResult)
        {
            PipelineConfiguration.Abort(NextReceiver);
        }
        _closed = true;
        NextReceiver.Close();
    }
}
