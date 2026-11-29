using System;
using System.Collections.Generic;

enum DwellTarget { None, AutoClick, RightClick, DoubleClick, Drag, DragDrop, MoveKeyboard, MoveDragKey, UndockDragKey, ResizeLeft, ResizeRight, ResizeTop, ResizeBottom, ResizeTopLeft, ResizeTopRight, ResizeBottomLeft, ResizeBottomRight, SoftKeyControl, SoftKeyRepeat, External, ToggleKeyboard, ToggleKeyboardHeader, MiddleDrag, RightDrag, CloseSoftKey, MoveKeyboardEdge }

// Tracks one dwell visit with a rolling SofType-style Jitter Box.
// Distinct SoftKey controls still start a fresh dwell even inside the jitter box.
sealed class DwellTracker
{
    const int RearmDistancePx = 4;
    const int RearmDelayMs = 120;
    const int MaxRearmSampleGapMs = 200;
    int anchorX, anchorY;
    double since;
    DwellTarget target;
    object control;
    (int X, int Y) lastPoint;
    (int X, int Y)? lastMotionPoint;
    readonly List<(int X, int Y, double Time)> visitSamples = new();
    readonly Queue<(int X, int Y, double Time)> recentMotion = new();
    AxisTravel horizontalTravel, verticalTravel;
    DwellMotionTuning motion = DwellMotionTuning.Standard;
    (int X, int Y)? clickPoint;
    DwellTarget clickedTarget;
    object clickedControl;
    double? outsideClickAreaSince;
    double? outsideSameTargetAreaSince;
    double lastOutsideSample;
    bool initialized, repeating;

    public int VisitVersion { get; private set; }

    public DwellMotionFilter MotionFilter { get; private set; } = DwellMotionFilter.Off;

    public void SetMotionFilter(DwellMotionFilter filter, DwellMotionTuning? custom = null)
    {
        var tuning = filter switch
        {
            DwellMotionFilter.Gentle => DwellMotionTuning.Gentle,
            DwellMotionFilter.Custom when custom is { IsValid: true } => custom.Value,
            _ => DwellMotionTuning.Standard
        };
        if (MotionFilter == filter && motion == tuning) return;
        MotionFilter = filter;
        motion = tuning;
        lastMotionPoint = null;
        recentMotion.Clear();
        horizontalTravel = verticalTravel = default;
        Reset();
    }

    public void Reset()
    {
        // A redraw or transient hit-test failure is not pointer movement.
        initialized = false;
        control = null;
        repeating = false;
        visitSamples.Clear();
        VisitVersion++;
    }

    static bool MovedBeyond(int x, int y, int fromX, int fromY, int tolerance)
        => Math.Abs((long)x - fromX) > tolerance || Math.Abs((long)y - fromY) > tolerance;

    // Sample movement and advance the rolling jitter window continuously.
    public bool ObserveMovement(int x, int y, int jitterPx, double now)
    {
        bool moving = MotionFilter != DwellMotionFilter.Off && ObserveTravel(x, y, now);
        if (clickPoint is { } origin) ObserveClickDeparture(x, y, origin, jitterPx, now);
        if (initialized)
        {
            if (moving || (repeating && MovedBeyond(x, y, anchorX, anchorY, jitterPx))) Reset();
            else if (!repeating) SlideWindow(x, y, jitterPx, now);
        }
        return repeating || !clickPoint.HasValue || outsideClickAreaSince.HasValue;
    }

    void SlideWindow(int x, int y, int jitterPx, double now)
    {
        if (visitSamples.Count > 0 && visitSamples[^1].X == x && visitSamples[^1].Y == y) return;
        visitSamples.Add((x, y, now));
        int validStart = 0;
        while (validStart < visitSamples.Count - 1)
        {
            var candidate = visitSamples[validStart];
            bool allInside = true;
            for (int i = validStart + 1; i < visitSamples.Count; i++)
            {
                if (MovedBeyond(visitSamples[i].X, visitSamples[i].Y, candidate.X, candidate.Y, jitterPx))
                {
                    allInside = false;
                    break;
                }
            }
            if (allInside) break;
            validStart++;
        }
        if (validStart > 0)
        {
            visitSamples.RemoveRange(0, validStart);
            anchorX = visitSamples[0].X;
            anchorY = visitSamples[0].Y;
            since = visitSamples[0].Time;
            VisitVersion++;
        }
    }

    bool ObserveTravel(int x, int y, double now)
    {
        var previous = lastMotionPoint;
        lastMotionPoint = (x, y);
        if (previous is not { } point)
        {
            recentMotion.Enqueue((x, y, now));
            return false;
        }
        if (point.X == x && point.Y == y) return false;

        while (recentMotion.TryPeek(out var oldest) && now - oldest.Time > motion.RecentPeriodMs) recentMotion.Dequeue();
        int recentTolerance = motion.RecentDistancePx;
        bool travelled = MovedBeyond(x, y, point.X, point.Y, recentTolerance);
        if (!travelled)
        {
            foreach (var sample in recentMotion)
            {
                if (!MovedBeyond(x, y, sample.X, sample.Y, recentTolerance)) continue;
                travelled = true;
                break;
            }
        }
        recentMotion.Enqueue((x, y, now));

        // Slow movement in one direction can be meaningful before it leaves the recent movement area.
        bool horizontal = horizontalTravel.Observe((long)x - point.X, now, motion.DirectionalDistancePx, motion.DirectionalGapMs);
        bool vertical = verticalTravel.Observe((long)y - point.Y, now, motion.DirectionalDistancePx, motion.DirectionalGapMs);
        return travelled || horizontal || vertical;
    }

    struct AxisTravel
    {
        const int MinSamples = 3;
        int direction, samples;
        long distance;
        double lastMove;

        public bool Observe(long delta, double now, int minDistancePx, int maxGapMs)
        {
            if (delta == 0) return false;
            int nextDirection = Math.Sign(delta);
            if (direction != nextDirection || now - lastMove > maxGapMs)
            {
                direction = nextDirection;
                samples = 0;
                distance = 0;
            }
            lastMove = now;
            samples = Math.Min(samples + 1, MinSamples);
            distance = Math.Min(distance + Math.Abs(delta), minDistancePx);
            return samples >= MinSamples && distance >= minDistancePx;
        }
    }

    void ObserveClickDeparture(int x, int y, (int X, int Y) origin, int jitterPx, double now)
    {
        int minRearmTolerance = Math.Min(jitterPx, RearmDistancePx - 1);
        bool outside = MovedBeyond(x, y, origin.X, origin.Y, minRearmTolerance);
        if (!outside)
        {
            if (outsideClickAreaSince.HasValue && !repeating) Reset();
            outsideClickAreaSince = null;
            outsideSameTargetAreaSince = null;
            return;
        }

        if (!outsideClickAreaSince.HasValue || now - lastOutsideSample > MaxRearmSampleGapMs)
        {
            if (!repeating && (!initialized || IsDistinctClickTarget(target, control) || outsideSameTargetAreaSince.HasValue))
                Reset();
            outsideClickAreaSince = now;
            outsideSameTargetAreaSince = null;
        }
        lastOutsideSample = now;

        if (!MovedBeyond(x, y, origin.X, origin.Y, jitterPx))
        {
            if (outsideSameTargetAreaSince.HasValue && initialized && !repeating && !IsDistinctClickTarget(target, control)) Reset();
            outsideSameTargetAreaSince = null;
            return;
        }

        if (!outsideSameTargetAreaSince.HasValue)
        {
            if (initialized && !repeating && !IsDistinctClickTarget(target, control)) Reset();
            outsideSameTargetAreaSince = now;
        }
        if (now - outsideSameTargetAreaSince.Value < RearmDelayMs) return;
        clickPoint = null;
        clickedControl = null;
        outsideClickAreaSince = null;
        outsideSameTargetAreaSince = null;
    }

    bool IsDistinctClickTarget(DwellTarget nextTarget, object nextControl)
    {
        if (clickedTarget == DwellTarget.None || nextTarget == DwellTarget.External) return false;
        if (clickedControl != null && nextControl != null) return !Equals(clickedControl, nextControl);
        return clickedTarget != nextTarget;
    }

    public bool Update(int x, int y, DwellTarget nextTarget, double now, int dwellMs, int jitterPx, bool repeat,
        object nextControl = null)
    {
        if (!ObserveMovement(x, y, jitterPx, now)) return false;
        if (nextTarget == DwellTarget.None) { Reset(); return false; }
        bool sameVisit = initialized && target == nextTarget && Equals(control, nextControl);
        bool differentTarget = outsideClickAreaSince.HasValue && IsDistinctClickTarget(nextTarget, nextControl);
        if (clickPoint.HasValue && !(repeating && sameVisit) && !differentTarget && !outsideSameTargetAreaSince.HasValue)
        {
            if (initialized && !sameVisit) Reset();
            return false;
        }
        if (!sameVisit)
        {
            visitSamples.Clear();
            visitSamples.Add((x, y, now));
            anchorX = x;
            anchorY = y;
            target = nextTarget;
            control = nextControl;
            since = now;
            initialized = true;
            repeating = false;
            lastPoint = (x, y);
            return false;
        }
        lastPoint = (x, y);
        // The current target can accumulate dwell time while the pointer's departure is being confirmed.
        bool rearmed = !clickPoint.HasValue || (differentTarget && now - outsideClickAreaSince.Value >= RearmDelayMs);
        return (repeating ? repeat : rearmed) && now - since >= dwellMs;
    }

    public void Complete(double now, bool allowRepeat)
    {
        if (initialized)
        {
            clickPoint = lastPoint;
            clickedTarget = target;
            clickedControl = control;
            visitSamples.Clear();
            visitSamples.Add((lastPoint.X, lastPoint.Y, now));
            anchorX = lastPoint.X;
            anchorY = lastPoint.Y;
        }
        outsideClickAreaSince = null;
        outsideSameTargetAreaSince = null;
        repeating = initialized && allowRepeat;
        since = now;
    }

    public double Progress(double now, int dwellMs)
    {
        if (!initialized) return 0;
        if (clickPoint.HasValue && !repeating && !outsideSameTargetAreaSince.HasValue) return 1;
        return Math.Clamp((now - since) / dwellMs, 0, 1);
    }

    public void Suppress(int x, int y)
    {
        Reset();
        clickPoint = (x, y);
        clickedTarget = DwellTarget.None;
        clickedControl = null;
        outsideClickAreaSince = null;
        outsideSameTargetAreaSince = null;
    }
}
