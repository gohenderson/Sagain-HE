// Ported from net/sf/saxon/event/CheckSumFilter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Api;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Event;

/// <summary>
/// Passes events on unchanged while computing a checksum and a SHA-256 digest of them. SEF files
/// end with both, in the processing instructions <c>&lt;?Σ ...?&gt;</c> and
/// <c>&lt;?Σ2 ...?&gt;</c>; written by <see cref="Trace.ExpressionPresenter"/> and checked when a
/// SEF file is loaded, so that a file that was edited by hand isn't loaded.
/// </summary>
/// <remarks>Files from Saxon 12.5 on must have a correct digest as well as a correct checksum.
/// The Java also accepts any checksum when the system property <c>saxon-checksum</c> is
/// <c>skip</c>; the port has no system properties, so it doesn't.</remarks>
internal class CheckSumFilter : ProxyReceiver
{
    /// <summary>The target of the checksum processing instruction.</summary>
    public const string Sigma = "Σ";

    /// <summary>The target of the digest processing instruction.</summary>
    public const string Sigma2 = "Σ2";

    private readonly DigestMaker _digest = new();
    private int _checksum;
    private int _sequence;
    private bool _checksumCorrect;
    private bool _digestCorrect;
    private bool _requireDigest;
    private bool _rootElement = true;

    // The checksum is asked for after the document element ends but before endDocument, so the
    // depth says when the document element ends.
    private int _depth;
    private string _target = "unknown";

    /// <summary>Makes a filter.</summary>
    /// <param name="nextReceiver">Where the events go.</param>
    public CheckSumFilter(IReceiver nextReceiver)
        : base(nextReceiver)
    {
    }

    /// <summary>Whether to check the checksum and digest found in the input.</summary>
    public bool CheckExistingChecksum { get; set; }

    /// <summary>Whether a checksum processing instruction was found.</summary>
    public bool IsChecksumFound { get; private set; }

    /// <summary>Whether a digest processing instruction was found.</summary>
    public bool IsDigestFound { get; private set; }

    /// <summary>The checksum of the events so far.</summary>
    public int Checksum => _checksum;

    /// <summary>The digest of the events so far (fixed the first time it is asked for).</summary>
    public string Digest => _digest.Digest;

    /// <summary>Whether the checksum found was correct, and the digest too where one is
    /// needed.</summary>
    public bool IsChecksumCorrect => (!_requireDigest || _digestCorrect) && _checksumCorrect;

    /// <inheritdoc/>
    public override void EndDocument() => NextReceiver.EndDocument();

    /// <inheritdoc/>
    public override void Append(IItem item, ILocation location, int properties)
    {
        _checksum ^= Hash(item.ToString()!, _sequence++);
        base.Append(item, location, properties);
    }

    /// <inheritdoc/>
    public override void Characters(UnicodeString chars, ILocation location, int properties)
    {
        if (!Whitespace.IsAllWhite(chars))
        {
            _checksum ^= Hash(chars.ToString(), _sequence++);
        }
        base.Characters(chars, location, properties);
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        _checksum ^= Hash(elemName, _sequence++);
        _checksumCorrect = false;
        _depth++;
        if (_rootElement)
        {
            _rootElement = false;
            var scmSchema = elemName.NamespaceUri == NamespaceUri.Of("http://ns.saxonica.com/schema-component-model")
                && elemName.LocalPart == "schema";
            // A digest is needed from 12.5 on. SCM files don't have a version; very old SEF files
            // (before 9.8) don't either, and fail.
            var version = attributes.GetValue("saxonVersion");
            _requireDigest = version is null && !scmSchema;
            if (version is not null)
            {
                var minorVersion = "x";
                var dpos = version.IndexOf('.');
                if (dpos > 0)
                {
                    minorVersion = version.Substring(dpos + 1);
                    version = version.Substring(0, dpos);
                }
                if (!ParseJavaInt(version, out var major))
                {
                    _requireDigest = true;
                }
                else if (major > 12)
                {
                    _requireDigest = true;
                }
                else if (major == 12)
                {
                    _requireDigest = !ParseJavaInt(minorVersion, out var minor) || minor >= 5;
                }
            }
            _target = attributes.GetValue("target") ?? "unknown";
        }
        // The attributes go into the hash in order of local name then namespace.
        var atts = new SortedDictionary<string, AttributeInfo>(StringComparer.Ordinal);
        foreach (var att in attributes)
        {
            atts[att.NodeName.LocalPart + att.NodeName.NamespaceUri] = att;
        }
        foreach (var att in atts.Values)
        {
            _checksum ^= Hash(att.NodeName, _sequence);
            _checksum ^= Hash(att.Value, _sequence);
        }
        base.StartElement(elemName, type, attributes, namespaces, location, properties);
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        _depth--;
        if (_depth == 0 && _target.StartsWith("JS", StringComparison.Ordinal))
        {
            // SaxonJS's JSON form: the checksum includes the digest, as SaxonJS 2 sees it.
            var sigma2Hash = Digest;
            _checksum ^= Hash(Sigma2, 1);
            _checksum ^= Hash("", 1);
            _checksum ^= Hash(sigma2Hash, 1);
        }
        _checksum ^= 1;
        base.EndElement();
    }

    /// <inheritdoc/>
    public override void ProcessingInstruction(string name, UnicodeString data, ILocation location, int properties)
    {
        if (name == Sigma)
        {
            IsChecksumFound = true;
            if (CheckExistingChecksum)
            {
                _checksumCorrect = long.TryParse("0" + data, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out var found) && unchecked((int)found) == _checksum;
                if (data.ToString() == Digest)
                {
                    // the digest in place of the checksum: it trumps the checksum
                    IsDigestFound = true;
                    _digestCorrect = true;
                    _checksumCorrect = true;
                }
            }
        }
        if (name == Sigma2)
        {
            IsDigestFound = true;
            if (CheckExistingChecksum)
            {
                _digestCorrect = data.ToString() == Digest;
            }
        }
        base.ProcessingInstruction(name, data, location, properties);
    }

    // Java Integer.parseInt: an optional sign and decimal digits.
    private static bool ParseJavaInt(string s, out int value) =>
        int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

    private int Hash(string s, int sequence)
    {
        _digest.Update(sequence);
        _digest.Update(s);
        unchecked
        {
            var h = sequence << 8;
            foreach (var c in s)
            {
                h = (h << 1) + c;
            }
            return h;
        }
    }

    private int Hash(INodeName n, int sequence) =>
        Hash(n.LocalPart, sequence) ^ Hash(n.NamespaceUri.ToString(), sequence);
}
