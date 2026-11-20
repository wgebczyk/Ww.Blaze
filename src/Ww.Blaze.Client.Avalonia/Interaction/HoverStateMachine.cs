namespace Ww.Blaze.Client.Avalonia.Interaction;

public enum HoverPhase { Idle, Waiting, Tip, Details }

/// <summary>
/// Timing rules of the hover pattern (HoverPattern board), with no UI and no clock of its own: the host calls
/// <see cref="Advance"/> with the elapsed time. The pointer resting on a target shows the tip after 0.15 s; the same box
/// grows with the details 2.5 s after the tip; leaving cancels; keyboard focus shows the tip at once; holding Shift opens the
/// details at once. A target without details never grows.
/// </summary>
public sealed class HoverStateMachine
{
    public const double TipDelayMs = 150;
    public const double DetailsAfterTipMs = 2500;

    private bool _pointer;
    private bool _focus;
    private bool _shift;
    private double _elapsedMs;

    public HoverStateMachine(bool hasDetails) => HasDetails = hasDetails;

    public bool HasDetails { get; set; }

    public void PointerEnter() { _pointer = true; _elapsedMs = 0; }
    public void PointerLeave() { _pointer = false; _elapsedMs = 0; }
    public void FocusChanged(bool focused) => _focus = focused;
    public void ShiftChanged(bool down) => _shift = down;

    /// <summary>Time passes while the pointer rests on the target.</summary>
    public void Advance(double ms)
    {
        if (_pointer) _elapsedMs += ms;
    }

    public bool Active => _pointer || _focus;

    public HoverPhase Phase
    {
        get
        {
            if (!Active) return HoverPhase.Idle;
            if (_shift && HasDetails) return HoverPhase.Details;
            if (!_pointer) return HoverPhase.Tip; // focus only
            if (_elapsedMs < TipDelayMs) return _focus ? HoverPhase.Tip : HoverPhase.Waiting;
            if (HasDetails && _elapsedMs >= TipDelayMs + DetailsAfterTipMs) return HoverPhase.Details;
            return HoverPhase.Tip;
        }
    }

    /// <summary>Fill of the wait line under the tip, 0 to 1. Zero when there is nothing to wait for.</summary>
    public double WaitProgress
    {
        get
        {
            if (Phase != HoverPhase.Tip || !HasDetails || !_pointer) return 0;
            return Math.Clamp((_elapsedMs - TipDelayMs) / DetailsAfterTipMs, 0, 1);
        }
    }

    /// <summary>True while the wait line is drawn.</summary>
    public bool ShowsWaitLine => Phase == HoverPhase.Tip && HasDetails && _pointer;
}
