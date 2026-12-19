// Ported from net/sf/saxon/tree/util/SteppingNavigator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Type;
using Sagain.Type.GNode;

namespace Sagain.Tree.Util;

/// <summary>
/// Walks the descendants of an <see cref="ISteppingNode"/> by stepping from node to node.
/// (Java <c>SteppingNavigator</c>.)
/// </summary>
/// <remarks>The Java's <c>FollowingElementStepper</c>, which nothing uses, isn't ported.</remarks>
internal static class SteppingNavigator
{
    /// <summary>
    /// The node after <paramref name="start"/> in document order, within the subtree rooted at
    /// <paramref name="anchor"/>, or null if there is none.
    /// </summary>
    /// <param name="start">The node to start from.</param>
    /// <param name="anchor">The root of the subtree.</param>
    internal static ISteppingNode? GetFollowingNode(ISteppingNode start, ISteppingNode anchor)
    {
        var nodei = start.FirstChild;
        if (nodei is not null)
        {
            return nodei;
        }
        if (start.Equals(anchor))
        {
            return null;
        }
        nodei = start;
        var parenti = start.Parent;
        do
        {
            nodei = nodei!.NextSibling;
            if (nodei is not null)
            {
                return nodei;
            }
            else if (parenti!.Equals(anchor))
            {
                return null;
            }
            nodei = parenti;
            parenti = parenti.Parent;
        }
        while (parenti is not null);
        return null;
    }

    private interface IStepper
    {
        ISteppingNode? Step(ISteppingNode node);
    }

    private sealed class FollowingNodeStepper(ISteppingNode anchor) : IStepper
    {
        public ISteppingNode? Step(ISteppingNode node) => GetFollowingNode(node, anchor);
    }

    private sealed class FollowingFilteredNodeStepper(ISteppingNode anchor, INodePredicate? test) : IStepper
    {
        public ISteppingNode? Step(ISteppingNode node)
        {
            ISteppingNode? n = node;
            do
            {
                n = GetFollowingNode(n, anchor);
            }
            while (n is not null && !test!.Test(n));
            return n;
        }
    }

    private sealed class FollowingFingerprintedElementStepper(ISteppingNode anchor, int fingerprint) : IStepper
    {
        public ISteppingNode? Step(ISteppingNode node)
        {
            ISteppingNode? n = node;
            do
            {
                n = GetFollowingNode(n, anchor);
            }
            while (n is not null && n.Fingerprint != fingerprint);
            return n;
        }
    }

    /// <summary>
    /// The descendant (or descendant-or-self) axis of a stepping node, in document order.
    /// (Java <c>SteppingNavigator.DescendantAxisIterator</c>.)
    /// </summary>
    public sealed class DescendantAxisIterator : ISequenceIterator
    {
        private readonly ISteppingNode _start;
        private readonly IStepper _stepper;
        private ISteppingNode? _current;
        private bool _done;

        /// <summary>Iterates the descendants of a node that satisfy a predicate.</summary>
        /// <param name="start">The node whose descendants are wanted.</param>
        /// <param name="includeSelf">Whether <paramref name="start"/> itself is included, if it satisfies the predicate.</param>
        /// <param name="predicate">The condition, or null for none.</param>
        public DescendantAxisIterator(ISteppingNode start, bool includeSelf, INodePredicate? predicate)
        {
            _start = start ?? throw new ArgumentNullException(nameof(start));
            if (!(includeSelf && (predicate is null || predicate.Test(start))))
            {
                // Set current to the start node so that the first call of Next() steps past it
                _current = start;
            }
            IStepper? stepper = null;
            if (predicate is null || ReferenceEquals(predicate, AnyGNodeType.Instance))
            {
                stepper = new FollowingNodeStepper(start);
            }
            else if (predicate is INamedXNodePredicate fpTest)
            {
                var fingerprint = fpTest.RequiredFingerprint;
                if (fingerprint != -1
                    && start.TreeInfo.IsFingerprinted
                    && fpTest.NodeKind == SaxonType.Element
                    && fpTest.IsFingerprintSufficient)
                {
                    stepper = new FollowingFingerprintedElementStepper(start, fingerprint);
                }
            }
            _stepper = stepper ?? new FollowingFilteredNodeStepper(start, predicate);
        }

        /// <summary>The next node, or null at the end.</summary>
        public IItem? Next()
        {
            if (_done)
            {
                return null;
            }
            if (_current is null)
            {
                // implies includeSelf: first time round, return the start node
                _current = _start;
                return _start;
            }
            var curr = _stepper.Step(_current);
            if (curr is null)
            {
                _done = true;
            }
            return _current = curr;
        }

        /// <summary>Does nothing: there is nothing to release.</summary>
        public void Dispose()
        {
        }
    }
}
