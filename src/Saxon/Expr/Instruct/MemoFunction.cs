// Ported from net/sf/saxon/expr/instruct/MemoFunction.java (Saxon-HE 13.1).
// Copyright (c) 2020-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Om;
using Sagain.Tree.Tiny;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// A user-defined function that is declared as a memo function, meaning that it remembers the
/// results of earlier calls: an <c>xsl:function</c> with <c>cache="yes"</c> or
/// <c>new-each-time="no"</c>.
/// </summary>
/// <remarks>
/// The cache belongs to the transformation (it's held as the controller's user data), so a
/// call with the same arguments gives the same result, nodes included, for the rest of the
/// transformation. A Java bug isn't kept (SAXON-BUGS.md): an argument holding several nodes
/// matched a cached one on its first node that wasn't the same object, ignoring the rest. And
/// an entry is built before it goes into the cache, where the Java adds each argument as it
/// goes and leaves those before an argument it can't cache (a streamed or mutable node) in
/// the bucket (ARCHITECTURE.md).
/// </remarks>
internal class MemoFunction : UserFunction
{
    private readonly object _lock = new();
    private bool _lookForNodes; // true if the function signature allows nodes within argument values

    /// <inheritdoc/>
    public override void SetParameterDefinitions(UserFunctionParameter[] parameters)
    {
        base.SetParameterDefinitions(parameters);
        foreach (var param in parameters)
        {
            if (param.RequiredType.PrimaryType.UType.Overlaps(UType.XNode))
            {
                _lookForNodes = true;
            }
        }
    }

    /// <summary>Decides how the body is evaluated: always eagerly.</summary>
    public override void ComputeEvaluationMode() =>
        BodyEvaluator = (Body ?? throw new InvalidOperationException("No body")).MakeElaborator().Eagerly();

    /// <inheritdoc/>
    public override bool IsMemoFunction => true;

    /// <summary>Calls the function, or returns the result of an earlier call with the same arguments.</summary>
    /// <param name="context">A clean context for the function (see <see cref="UserFunction.Call"/>).</param>
    /// <param name="arguments">The arguments, of the right types and number; they are materialized in place.</param>
    /// <returns>The result, materialized.</returns>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        // Ensure the arguments are all grounded
        for (var i = 0; i < arguments.Length; i++)
        {
            arguments[i] = arguments[i].Materialize();
        }
        var controller = context.Controller!;
        MemoFunctionCache cache;
        lock (_lock)
        {
            if (controller.GetUserData(this, "memo-function-cache") is MemoFunctionCache existing)
            {
                cache = existing;
            }
            else
            {
                cache = new MemoFunctionCache(_lookForNodes);
                controller.SetUserData(this, "memo-function-cache", cache);
            }
        }

        // If the function makes tail calls, copy the arguments, because a tail call might
        // overwrite them
        var savedArgs = IsTailRecursive || ContainsTailCalls ? (ISequence[])arguments.Clone() : arguments;
        var hash = MemoFunctionCache.Hash(arguments);
        var value = cache.Get(hash, arguments);
        if (value is not null)
        {
            return value;
        }
        value = base.Call(context, arguments).Materialize();
        cache.Put(hash, savedArgs, value);
        return value;
    }

    // The cache: buckets of groups of (arity + 1) values, the arguments and then the result,
    // indexed by the hash code of the arguments. Temporary nodes among the arguments are held
    // as surrogates, so that the cache doesn't keep them from being collected.
    private sealed class MemoFunctionCache(bool lookForNodes)
    {
        private readonly Dictionary<int, List<IGroundedValue>> _cacheMap = [];

        // The hash code of a set of argument values (all grounded).
        public static int Hash(ISequence[] args)
        {
            var h = 0x389247ab;
            foreach (var arg in args)
            {
                var val = (IGroundedValue)arg;
                if (val is IItem item)
                {
                    h ^= HashItem(item) + 1;
                }
                else
                {
                    foreach (var it in val.Items())
                    {
                        h ^= HashItem(it) + 1;
                    }
                }
            }
            return h;
        }

        // The hash codes of atomic values don't reflect the stricter equality needed here, but
        // hash codes aren't unique anyway.
        private static int HashItem(IItem it) => it.GetHashCode();

        public IGroundedValue? Get(int hash, ISequence[] args)
        {
            var arity = args.Length;
            lock (_cacheMap)
            {
                if (!_cacheMap.TryGetValue(hash, out var bucket))
                {
                    return null;
                }
                for (var i = 0; i < bucket.Count; i += arity + 1)
                {
                    var found = true;
                    for (var j = 0; j < arity; j++)
                    {
                        if (!SameValue((IGroundedValue)args[j], bucket[i + j]))
                        {
                            found = false;
                            break;
                        }
                    }
                    if (found)
                    {
                        return bucket[i + arity];
                    }
                }
                return null;
            }
        }

        // Whether two values are the same for caching: stronger than XPath equality or
        // identity, they must be indistinguishable (for example, have the same type
        // annotation). The second value is the one in the cache, where a node may be a surrogate.
        private static bool SameValue(IGroundedValue v0, IGroundedValue v1)
        {
            if (v0.Length != v1.Length)
            {
                return false;
            }
            for (var i = 0; i < v0.Length; i++)
            {
                var it0 = v0.ItemAt(i)!;
                var it1 = v1.ItemAt(i)!;
                if (ReferenceEquals(it0, it1))
                {
                    continue;
                }
                if (it0 is INodeInfo n0)
                {
                    // The Java returns this test's answer, so in a sequence it never looks past
                    // the first such node (SAXON-BUGS.md).
                    var same = it1 switch
                    {
                        NodeSurrogate surrogate => surrogate.Value(n0),
                        INodeInfo n1 => n0.Equals(n1),
                        _ => false,
                    };
                    if (!same)
                    {
                        return false;
                    }
                    continue;
                }
                if (it0.Genre != it1.Genre)
                {
                    return false;
                }
                if (it0.Genre == Genre.Atomic)
                {
                    var av0 = (AtomicValue)it0;
                    var av1 = (AtomicValue)it1;
                    if (!av0.ItemType.Equals(av1.ItemType))
                    {
                        return false;
                    }
                    if (!av0.IsIdentical(av1))
                    {
                        return false;
                    }
                    if (av0 is NumericValue nv0 && nv0.IsNegativeZero != ((NumericValue)av1).IsNegativeZero)
                    {
                        return false; // IsIdentical treats positive and negative zero as identical
                    }
                }
                else if (!it0.Equals(it1))
                {
                    return false;
                }
            }
            return true;
        }

        public void Put(int hash, ISequence[] args, IGroundedValue result)
        {
            // Nodes are replaced by surrogates, so that a node in the cache doesn't keep it
            // from being collected once it's no longer needed (its surrogate stays).
            var entry = new List<IGroundedValue>(args.Length + 1);
            foreach (var val in args)
            {
                var gVal = (IGroundedValue)val;
                if (gVal is AtomicValue or IFunctionItem or EmptySequence)
                {
                    entry.Add(gVal);
                }
                else if (gVal is INodeInfo node)
                {
                    var subs = Substitute(node);
                    if (subs is null)
                    {
                        // Not cacheable, such as a streamed or mutable node. The Java returns
                        // here having added the earlier arguments to the bucket.
                        return;
                    }
                    entry.Add(subs);
                }
                else if (lookForNodes)
                {
                    var newSeq = new List<IItem>(gVal.Length);
                    foreach (var it in gVal.Items())
                    {
                        if (it is INodeInfo n)
                        {
                            var subs = Substitute(n);
                            if (subs is null)
                            {
                                // Not cacheable, such as a streamed or mutable node
                                return;
                            }
                            newSeq.Add(subs);
                        }
                        else
                        {
                            newSeq.Add(it);
                        }
                    }
                    entry.Add(SequenceExtent.MakeSequenceExtent(newSeq));
                }
                else
                {
                    entry.Add(gVal);
                }
            }
            entry.Add(result);
            lock (_cacheMap)
            {
                if (!_cacheMap.TryGetValue(hash, out var bucket))
                {
                    bucket = new List<IGroundedValue>(args.Length + 1);
                    _cacheMap[hash] = bucket;
                }
                bucket.AddRange(entry);
            }
        }
    }

    // Surrogates are only needed so that temporary nodes can be collected, so a lasting node
    // (one likely to stay in memory for the whole transformation) is kept as it is.
    private static IItem? Substitute(INodeInfo node) =>
        node.TreeInfo.Durability switch
        {
            Durability.Lasting or Durability.Undefined => node,
            Durability.Temporary => new NodeSurrogate(node),
            _ => null,
        };

    /// <summary>
    /// A value that stands for a node in the cache: it holds a function that tells whether a
    /// node is the one it stands for.
    /// </summary>
    public class NodeSurrogate : ObjectValue<Func<INodeInfo, bool>>
    {
        /// <summary>Makes a surrogate for a node.</summary>
        /// <param name="node">The node.</param>
        protected internal NodeSurrogate(INodeInfo node)
            : base(Matcher(node ?? throw new ArgumentNullException(nameof(node))))
        {
        }

        private static Func<INodeInfo, bool> Matcher(INodeInfo node)
        {
            if (node is TinyAttributeImpl attribute)
            {
                var docNr = node.TreeInfo.DocumentNumber;
                var nodeNr = attribute.NodeNumber;
                return node1 => node1 is TinyAttributeImpl a1
                                && docNr == node1.TreeInfo.DocumentNumber
                                && nodeNr == a1.NodeNumber;
            }
            if (node is TinyNodeImpl tiny)
            {
                var docNr = node.TreeInfo.DocumentNumber;
                var nodeNr = tiny.NodeNumber;
                return node1 => node1 is TinyNodeImpl t1
                                && docNr == node1.TreeInfo.DocumentNumber
                                && nodeNr == t1.NodeNumber;
            }
            var generatedId = GenerateId(node);
            return node1 => generatedId == GenerateId(node1);
        }

        private static string GenerateId(INodeInfo node)
        {
            var sb = new StringBuilder();
            node.GenerateId(sb);
            return sb.ToString();
        }
    }
}
