// Ported from net/sf/saxon/om/MemoSequence.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Om;

/// <summary>
/// A sequence over an iterator that keeps the items as they're read, so it can be read again,
/// and by more than one reader at a time, without evaluating anything twice. (Java
/// <c>MemoSequence</c>.)
/// </summary>
internal class MemoSequence : ISequence
{
    private const string AlreadyFailed = "Attempting to read a local variable when an error in that variable has already been reported";

    /// <summary>A sequence over an iterator, which must be at its start.</summary>
    public MemoSequence(ISequenceIterator iterator)
    {
        InputIterator = iterator ?? throw new ArgumentNullException(nameof(iterator));
    }

    /// <summary>How far the sequence has been read (Java <c>State</c>, the name of the property here).</summary>
    internal enum MemoState
    {
        Unread,
        MaybeMore,
        AllRead,
        Busy,
        Empty,
        Error,
    }

    internal object SyncRoot { get; } = new();

    internal ISequenceIterator InputIterator { get; }

    internal IItem[]? Reservoir { get; private set; }

    internal int Used { get; private set; }

    internal MemoState State { get; set; } = MemoState.Unread;

    private LearningEvaluator? _learningEvaluator;
    private int _serialNumber;

    /// <summary>
    /// Sets the evaluator to tell when the sequence has been read to the end, which it uses to
    /// switch from lazy to eager evaluation.
    /// </summary>
    /// <param name="caller">The learning evaluator.</param>
    /// <param name="serialNumber">The serial number of the closure, for the evaluator.</param>
    public void SetLearningEvaluator(LearningEvaluator caller, int serialNumber)
    {
        _learningEvaluator = caller;
        _serialNumber = serialNumber;
    }

    // Tells the learning evaluator that the sequence was read to the end. Only completion is
    // reported, or constructs like "if (!empty(x)) then x" would report more than once.
    internal void ReportCompletion() => _learningEvaluator?.ReportCompletion(_serialNumber);

    /// <summary>The first item, or null.</summary>
    /// <exception cref="XPathException">Evaluating the first item failed.</exception>
    public IItem? Head() => Iterate().Next();

    /// <summary>An iterator over the items: those kept so far, then the rest as they're read.</summary>
    /// <exception cref="XPathException">
    /// The sequence is being evaluated already (a circular reference), or evaluating it failed
    /// before (XTDE0640).
    /// </exception>
    public ISequenceIterator Iterate()
    {
        lock (SyncRoot)
        {
            switch (State)
            {
                case MemoState.Unread:
                    State = MemoState.Busy;
                    if (InputIterator is EmptyIterator)
                    {
                        State = MemoState.Empty;
                        return InputIterator;
                    }
                    Reservoir = new IItem[50];
                    Used = 0;
                    State = MemoState.MaybeMore;
                    return new ProgressiveIterator(this);
                case MemoState.MaybeMore:
                    return new ProgressiveIterator(this);
                case MemoState.AllRead:
                    switch (Used)
                    {
                        case 0:
                            State = MemoState.Empty;
                            return EmptyIterator.Instance;
                        case 1:
                            return SingletonIterator.MakeIterator(Reservoir![0]);
                        default:
                            return new ArrayIterator<IItem>(Reservoir!, 0, Used);
                    }
                case MemoState.Busy:
                    throw new XPathException("Attempt to access a variable while it is being evaluated", "XTDE0640");
                case MemoState.Empty:
                    return EmptyIterator.Instance;
                case MemoState.Error:
                    throw new XPathException(AlreadyFailed, "XTDE0640");
                default:
                    throw new InvalidOperationException("Unknown iterator state");
            }
        }
    }

    // For an exception filter: marks the sequence as failed, and declines the error, which
    // passes without being caught (a catch block that throws the error again would use stack
    // for every level of a deep recursion that the error passes: StackGuard).
    internal bool NoteError()
    {
        State = MemoState.Error;
        return false;
    }

    /// <summary>The items, read now and held in memory.</summary>
    /// <exception cref="XPathException">Evaluating the sequence failed.</exception>
    public IGroundedValue Materialize() => SequenceTool.ToGroundedValue(Iterate());

    /// <summary>This sequence: it can be read more than once already.</summary>
    public ISequence MakeRepeatable() => this;

    /// <summary>The item at a position counted from 0, or null if there is none, reading only as far as that.</summary>
    /// <exception cref="XPathException">Evaluating the sequence failed, now or before (XTDE0640).</exception>
    public IItem? ItemAt(int n)
    {
        lock (SyncRoot)
        {
            if (n < 0)
            {
                return null;
            }
            if (Reservoir is not null && n < Used)
            {
                return Reservoir[n];
            }
            if (State is MemoState.AllRead or MemoState.Empty)
            {
                return null;
            }
            if (State == MemoState.Error)
            {
                throw new XPathException(AlreadyFailed, "XTDE0640");
            }
            if (State == MemoState.Unread)
            {
                var item = InputIterator.Next();
                if (item is null)
                {
                    State = MemoState.Empty;
                    return null;
                }
                State = MemoState.MaybeMore;
                Reservoir = new IItem[50];
                Append(item);
                if (n == 0)
                {
                    return item;
                }
            }
            var diff = n - Used + 1;
            try
            {
                while (diff-- > 0)
                {
                    var i = InputIterator.Next();
                    if (i is null)
                    {
                        State = MemoState.AllRead;
                        Condense();
                        return null;
                    }
                    Append(i);
                    State = MemoState.MaybeMore;
                }
            }
            catch (XPathException) when (NoteError())
            {
                throw;
            }
            return Reservoir![n];
        }
    }

    internal void Append(IItem item)
    {
        if (Used >= Reservoir!.Length)
        {
            var bigger = new IItem[Used * 2];
            System.Array.Copy(Reservoir, bigger, Used);
            Reservoir = bigger;
        }
        Reservoir[Used++] = item;
    }

    internal void Condense()
    {
        if (Reservoir is not null && Reservoir.Length - Used > 30)
        {
            var smaller = new IItem[Used];
            System.Array.Copy(Reservoir, smaller, Used);
            Reservoir = smaller;
        }
    }
}

/// <summary>
/// An iterator over a <see cref="MemoSequence"/>: it reads the items the sequence has kept,
/// then reads more from the sequence's iterator, keeping them, as it needs them. (Java
/// <c>MemoSequence.ProgressiveIterator</c>.)
/// </summary>
internal sealed class ProgressiveIterator : ILastPositionFinder, IGroundedIterator
{
    // The position in the reservoir of the item last read, from 0; -1 before the first and -2
    // after the end.
    private int _position = -1;

    /// <summary>An iterator over a <see cref="MemoSequence"/>, from its start.</summary>
    public ProgressiveIterator(MemoSequence container)
    {
        MemoSequence = container ?? throw new ArgumentNullException(nameof(container));
    }

    /// <summary>The sequence.</summary>
    public MemoSequence MemoSequence { get; }

    /// <summary>The next item, or null at the end.</summary>
    /// <exception cref="XPathException">Evaluating the next item failed.</exception>
    public IItem? Next()
    {
        var container = MemoSequence;
        lock (container.SyncRoot)
        {
            if (_position == -2)
            {
                return null;
            }
            if (++_position < container.Used)
            {
                return container.Reservoir![_position];
            }
            if (container.State == MemoSequence.MemoState.AllRead)
            {
                _position = -2;
                return null;
            }
            IItem? i;
            try
            {
                i = container.InputIterator.Next();
                if (i is null)
                {
                    container.State = MemoSequence.MemoState.AllRead;
                    container.Condense();
                    _position = -2;
                    container.ReportCompletion();
                    return null;
                }
            }
            catch (XPathException) when (container.NoteError())
            {
                throw;
            }
            _position = container.Used;
            container.Append(i);
            container.State = MemoSequence.MemoState.MaybeMore;
            return i;
        }
    }

    /// <summary>True.</summary>
    public bool SupportsGetLength => true;

    /// <summary>The number of items, reading the rest of the sequence if need be (which doesn't move this iterator).</summary>
    /// <exception cref="XPathException">Evaluating the sequence failed.</exception>
    public int GetLength()
    {
        var container = MemoSequence;
        if (container.State == MemoSequence.MemoState.AllRead)
        {
            return container.Used;
        }
        if (container.State == MemoSequence.MemoState.Empty)
        {
            return 0;
        }
        var savePos = _position;
        while (Next() is not null)
        {
        }
        _position = savePos;
        return container.Used;
    }

    /// <summary>True.</summary>
    public bool IsActuallyGrounded => true;

    /// <summary>All the items, reading the rest of the sequence if need be (which doesn't move this iterator).</summary>
    /// <exception cref="XPathException">Evaluating the sequence failed.</exception>
    public IGroundedValue Materialize()
    {
        var container = MemoSequence;
        if (container.State == MemoSequence.MemoState.AllRead)
        {
            return MakeExtent();
        }
        if (container.State == MemoSequence.MemoState.Empty)
        {
            return EmptySequence.Instance;
        }
        var savePos = _position;
        while (Next() is not null)
        {
        }
        _position = savePos;
        return MakeExtent();
    }

    private IGroundedValue MakeExtent()
    {
        var container = MemoSequence;
        var reservoir = container.Reservoir!;
        if (container.Used == reservoir.Length)
        {
            switch (container.Used)
            {
                case 0:
                    return EmptySequence.Instance;
                case 1:
                    return reservoir[0];
                default:
                    return new SequenceExtent<IItem>(reservoir);
            }
        }
        return SequenceExtent.MakeSequenceExtent(new ReadOnlyListSlice<IItem>(reservoir, 0, container.Used));
    }

    /// <summary>The items not yet read by this iterator, reading the rest of the sequence if need be (which doesn't move it).</summary>
    /// <exception cref="XPathException">Evaluating the sequence failed.</exception>
    public IGroundedValue GetResidue()
    {
        var container = MemoSequence;
        if (container.State == MemoSequence.MemoState.Empty || _position >= container.Used || _position == -2)
        {
            return EmptySequence.Instance;
        }
        if (container.State != MemoSequence.MemoState.AllRead)
        {
            var savePos = _position;
            while (Next() is not null)
            {
            }
            _position = savePos;
        }
        return SequenceExtent.MakeSequenceExtent(
            new ReadOnlyListSlice<IItem>(container.Reservoir!, _position + 1, container.Used - (_position + 1)));
    }

    /// <summary>Tells the learning evaluator, if the sequence has been read to the end.</summary>
    public void Dispose()
    {
        if (MemoSequence.State == MemoSequence.MemoState.AllRead)
        {
            MemoSequence.ReportCompletion();
        }
    }
}
