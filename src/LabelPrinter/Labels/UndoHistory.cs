namespace LabelPrinter;

/// <summary>
/// Undo and redo over whole states (snapshots), e.g. the label document. Each recorded change keeps the state
/// before it; undo goes back to it, redo forward again. A new change after an undo drops what could be redone.
/// <para>
/// Snapshots rather than recorded actions: the label is small, and one comparison of states catches every kind
/// of change (text, font, code, picture …) without each control having to know about undo.
/// </para>
/// <para>
/// Typing is merged: changes that are "typing" (as <c>isTyping</c> decides) and come within
/// <see cref="MergeWindow"/> of each other become one step, so undo takes back a word, not a letter.
/// </para>
/// </summary>
/// <typeparam name="T">An immutable state with value equality, such as a record.</typeparam>
public sealed class UndoHistory<T> where T : class
{
    /// <summary>Most steps kept; the oldest are dropped beyond this.</summary>
    public const int MaxSteps = 100;

    /// <summary>Typing changes closer together than this are merged into one step.</summary>
    public static readonly TimeSpan MergeWindow = TimeSpan.FromSeconds(1.5);

    private readonly List<T> _undo = [];
    private readonly List<T> _redo = [];
    private readonly Func<T, T, bool> _isTyping;
    private T _current;
    private DateTime _lastChange = DateTime.MinValue;
    private bool _lastWasTyping;

    /// <param name="initial">The state to start from.</param>
    /// <param name="isTyping">Whether going from the first state to the second is typing (to be merged).</param>
    public UndoHistory(T initial, Func<T, T, bool> isTyping)
    {
        _current = initial;
        _isTyping = isTyping;
    }

    /// <summary>The state as last recorded.</summary>
    public T Current => _current;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Starts over from this state, e.g. after opening a file: nothing to undo or redo.</summary>
    public void Reset(T state)
    {
        _undo.Clear();
        _redo.Clear();
        _current = state;
        _lastWasTyping = false;
    }

    /// <summary>
    /// Takes this state as the current one without making it a step, for changes the user did not make
    /// (e.g. the counter moving on after printing).
    /// </summary>
    public void Rebase(T state) => _current = state;

    /// <summary>
    /// Records a change to <paramref name="state"/>. Returns false if nothing changed (an equal state).
    /// </summary>
    public bool Record(T state, DateTime now)
    {
        if (Equals(state, _current)) return false;

        bool typing = _isTyping(_current, state);
        bool merge = typing && _lastWasTyping && now - _lastChange < MergeWindow && _undo.Count > 0;
        if (!merge)
        {
            _undo.Add(_current);
            if (_undo.Count > MaxSteps) _undo.RemoveAt(0);
        }
        _redo.Clear();
        _current = state;
        _lastChange = now;
        _lastWasTyping = typing;
        return true;
    }

    /// <summary>The state before the last step, or null if there is none. It becomes the current state.</summary>
    public T? Undo() => Move(_undo, _redo);

    /// <summary>The state an undo went back from, or null if there is none. It becomes the current state.</summary>
    public T? Redo() => Move(_redo, _undo);

    private T? Move(List<T> from, List<T> to)
    {
        if (from.Count == 0) return null;
        to.Add(_current);
        _current = from[^1];
        from.RemoveAt(from.Count - 1);
        _lastWasTyping = false; // typing after an undo starts a new step
        return _current;
    }
}
