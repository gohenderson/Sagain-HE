// Ported from net/sf/saxon/event/PushToReceiver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Api.Push;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>
/// The push API (<see cref="IPush"/>) on a receiver: the documents and elements the application
/// builds are sent to the receiver, through a <see cref="ComplexContentOutputter"/> and a
/// <see cref="RegularSequenceChecker"/>.
/// </summary>
internal class PushToReceiver : IPush
{
    private readonly ComplexContentOutputter _cco;

    /// <summary>Makes the push provider.</summary>
    /// <param name="cco">The receiver the events go to.</param>
    public PushToReceiver(IReceiver cco)
    {
        _cco = new ComplexContentOutputter(new RegularSequenceChecker(cco, false));
    }

    /// <inheritdoc/>
    public IDocument Document(bool wellFormed)
    {
        try
        {
            _cco.Open();
        }
        catch (XPathException e)
        {
            throw new SaxonApiException(e);
        }
        return new DocImpl(_cco, wellFormed);
    }

    private abstract class ContainerImpl : IContainer
    {
        private readonly ComplexContentOutputter _cco;
        private string _defaultNamespace;
        private ElemImpl? _elementAwaitingClosure;
        private bool _closed;

        protected ContainerImpl(ComplexContentOutputter cco, string defaultNamespace)
        {
            _defaultNamespace = defaultNamespace;
            _cco = cco;
        }

        protected ComplexContentOutputter Outputter => _cco;

        protected Configuration Configuration => _cco.Configuration;

        public void SetDefaultNamespace(string uri) =>
            _defaultNamespace = uri ?? throw new ArgumentNullException(nameof(uri));

        public virtual IElement Element(QName name)
        {
            if (name is null)
            {
                throw new ArgumentNullException(nameof(name));
            }
            try
            {
                ImplicitClose();
                var fp = new FingerprintedQName(name.StructuredQName, Configuration.NamePool);
                Outputter.StartElement(fp, Untyped.Instance, Loc.None, ReceiverOption.None);
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
            return _elementAwaitingClosure = new ElemImpl(Outputter, _defaultNamespace);
        }

        public virtual IElement Element(string name)
        {
            try
            {
                ImplicitClose();
                INodeName fp = _defaultNamespace.Length == 0
                    ? new NoNamespaceName(name)
                    : new FingerprintedQName("", NamespaceUri.Of(_defaultNamespace), name);
                _cco.StartElement(fp, Untyped.Instance, Loc.None, ReceiverOption.None);
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
            return _elementAwaitingClosure = new ElemImpl(Outputter, _defaultNamespace);
        }

        public IContainer Text(string? value)
        {
            try
            {
                ImplicitClose();
                if (!string.IsNullOrEmpty(value))
                {
                    Outputter.Characters(StringView.Of(value!), Loc.None, ReceiverOption.None);
                }
                return this;
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }

        public IContainer Comment(string? value)
        {
            try
            {
                ImplicitClose();
                if (value is not null)
                {
                    Outputter.Comment(StringView.Of(value), Loc.None, ReceiverOption.None);
                }
                return this;
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }

        public IContainer ProcessingInstruction(string name, string? value)
        {
            try
            {
                ImplicitClose();
                if (value is not null)
                {
                    Outputter.ProcessingInstruction(name, StringView.Of(value), Loc.None, ReceiverOption.None);
                }
                return this;
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }

        public void Close()
        {
            if (!_closed)
            {
                ImplicitClose();
                SendEndEvent();
                _closed = true;
            }
        }

        private void ImplicitClose()
        {
            if (_closed)
            {
                throw new SaxonApiException("The container has been closed");
            }
            if (_elementAwaitingClosure is not null)
            {
                _elementAwaitingClosure.Close();
                _elementAwaitingClosure = null;
            }
        }

        protected abstract void SendEndEvent();
    }

    private sealed class DocImpl : ContainerImpl, IDocument
    {
        private readonly bool _wellFormed;
        private bool _foundElement;

        internal DocImpl(ComplexContentOutputter cco, bool wellFormed)
            : base(cco, "")
        {
            try
            {
                _wellFormed = wellFormed;
                cco.StartDocument(ReceiverOption.None);
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }

        public override IElement Element(QName name)
        {
            if (_wellFormed && _foundElement)
            {
                throw new SaxonApiException("A well-formed document cannot have more than one element child");
            }
            _foundElement = true;
            return base.Element(name);
        }

        public override IElement Element(string name)
        {
            if (_wellFormed && _foundElement)
            {
                throw new SaxonApiException("A well-formed document cannot have more than one element child");
            }
            _foundElement = true;
            return base.Element(name);
        }

        public new IDocument Text(string? value)
        {
            if (_wellFormed && !string.IsNullOrEmpty(value))
            {
                throw new SaxonApiException("A well-formed document cannot contain text outside any element");
            }
            base.Text(value);
            return this;
        }

        IContainer IContainer.Text(string? value) => Text(value);

        public new IDocument Comment(string? value)
        {
            base.Comment(value);
            return this;
        }

        IContainer IContainer.Comment(string? value) => Comment(value);

        public new IDocument ProcessingInstruction(string name, string? value)
        {
            base.ProcessingInstruction(name, value);
            return this;
        }

        IContainer IContainer.ProcessingInstruction(string name, string? value) => ProcessingInstruction(name, value);

        protected override void SendEndEvent()
        {
            try
            {
                if (_wellFormed && !_foundElement)
                {
                    throw new SaxonApiException("A well-formed document must contain an element node");
                }
                Outputter.EndDocument();
                Outputter.Close();
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }
    }

    private sealed class ElemImpl : ContainerImpl, IElement
    {
        private bool _foundChild;

        internal ElemImpl(ComplexContentOutputter cco, string defaultNamespace)
            : base(cco, defaultNamespace)
        {
        }

        public IElement Attribute(QName name, string? value)
        {
            CheckChildNotFound();
            try
            {
                if (value is not null)
                {
                    var fp = new FingerprintedQName(name.StructuredQName, Configuration.NamePool);
                    Outputter.Attribute(fp, BuiltInAtomicType.UntypedAtomic, value, Loc.None, ReceiverOption.None);
                }
                return this;
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }

        public IElement Attribute(string name, string? value)
        {
            CheckChildNotFound();
            try
            {
                if (value is not null)
                {
                    INodeName fp = new NoNamespaceName(name);
                    Outputter.Attribute(fp, BuiltInAtomicType.UntypedAtomic, value, Loc.None, ReceiverOption.None);
                }
                return this;
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }

        public IElement Namespace(string prefix, string uri)
        {
            CheckChildNotFound();
            try
            {
                Outputter.DeclareNamespace(prefix, NamespaceUri.Of(uri), ReceiverOption.None);
                return this;
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }

        private void CheckChildNotFound()
        {
            if (_foundChild)
            {
                throw new SaxonApiException("Attribute nodes must be attached to an element before any children");
            }
        }

        public override IElement Element(QName name)
        {
            _foundChild = true;
            return base.Element(name);
        }

        public override IElement Element(string name)
        {
            _foundChild = true;
            return base.Element(name);
        }

        public new IElement Text(string? value)
        {
            _foundChild = true;
            base.Text(value);
            return this;
        }

        IContainer IContainer.Text(string? value) => Text(value);

        public new IElement Comment(string? value)
        {
            _foundChild = true;
            base.Comment(value);
            return this;
        }

        IContainer IContainer.Comment(string? value) => Comment(value);

        public new IElement ProcessingInstruction(string name, string? value)
        {
            _foundChild = true;
            base.ProcessingInstruction(name, value);
            return this;
        }

        IContainer IContainer.ProcessingInstruction(string name, string? value) => ProcessingInstruction(name, value);

        protected override void SendEndEvent()
        {
            try
            {
                Outputter.EndElement();
            }
            catch (XPathException e)
            {
                throw new SaxonApiException(e);
            }
        }
    }
}
