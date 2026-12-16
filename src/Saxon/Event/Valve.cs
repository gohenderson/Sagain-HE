// Ported from net/sf/saxon/event/Valve.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>
/// A filter that passes its events to one of two receivers, chosen by the namespace of the first
/// element: the primary one, or the alternative if the element is in the test namespace. Used
/// to send an exported (SEF) package, rather than XSLT source, to the package loader.
/// (Java <c>Valve</c>.)
/// </summary>
internal class Valve : ProxyReceiver
{
    private bool _started;
    private readonly NamespaceUri _testNamespace;
    private readonly IReceiver _alternativeReceiver;

    /// <summary>Makes the valve.</summary>
    /// <param name="testNamespace">The namespace that diverts the events.</param>
    /// <param name="primary">The receiver for other documents.</param>
    /// <param name="secondary">The receiver for documents whose first element is in the test
    /// namespace.</param>
    public Valve(NamespaceUri testNamespace, IReceiver primary, IReceiver secondary)
        : base(primary)
    {
        _testNamespace = testNamespace ?? throw new ArgumentNullException(nameof(testNamespace));
        _alternativeReceiver = secondary ?? throw new ArgumentNullException(nameof(secondary));
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (elemName is null)
        {
            throw new ArgumentNullException(nameof(elemName));
        }
        if (!_started)
        {
            _started = true;
            if (elemName.NamespaceUri.Equals(_testNamespace))
            {
                _alternativeReceiver.Open();
                _alternativeReceiver.StartDocument(ReceiverOption.None);
                try
                {
                    NextReceiver.Close();
                }
                catch (Trans.XPathException)
                {
                    // ignore the failure, as the Java does
                }
                NextReceiver = _alternativeReceiver;
            }
        }
        base.StartElement(elemName, type, attributes, namespaces, location, properties);
    }

    /// <summary>Whether the events went to the alternative receiver.</summary>
    public bool WasDiverted => ReferenceEquals(NextReceiver, _alternativeReceiver);
}
