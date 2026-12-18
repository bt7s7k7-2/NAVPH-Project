using System;
using System.Collections.Generic;
using UnityEngine;

public class TransitionController : MonoBehaviour
{
    public readonly struct FlipState
    {
        public readonly Vector3 Position;
        public readonly Vector2 Size;

        public FlipState(Vector3 position, Vector2 size)
        {
            Position = position;
            Size = size;
        }

        public FlipState WithOffset(Vector3 offset) => new FlipState(Position + offset, Size);
        public FlipState WithScale(float scale) => new FlipState(Position, Size * scale);

        public void ApplyTo(Transform target)
        {
            target.position = Position;
            if (target is RectTransform rectTransform)
            {
                var nativeSize = rectTransform.rect.size;
                rectTransform.localScale = Size / nativeSize;
            }
            else
            {
                target.localScale = Size;
            }
        }

        public Transition TransitionTo(FlipState state, Transform target, float duration, Func<float, float> interpolation)
        {
            return Transition.Create(this, state, duration, Lerp, v => v.ApplyTo(target), interpolation);
        }

        public static FlipState Lerp(FlipState from, FlipState to, float t) => new FlipState(
            Vector3.Lerp(from.Position, to.Position, t),
            Vector2.Lerp(from.Size, to.Size, t)
        );

        public static FlipState Capture(Transform element)
        {
            var position = element.position;
            var size = element is RectTransform rectTransform
                ? rectTransform.rect.size * rectTransform.localScale
                : (Vector2)element.localScale;

            return new FlipState(position, size);
        }

        public static FlipState CaptureUnscaled(Transform element)
        {
            var position = element.position;
            var size = element is RectTransform rectTransform
                ? rectTransform.rect.size
                : (Vector2)element.localScale;

            return new FlipState(position, size);
        }
    }

    public abstract class Transition
    {
        public readonly float StartTime;
        public readonly float EndTime;

        public abstract void TryUpdate(float time, out bool shouldDestroy);
        public abstract Awaitable WaitUntilFinished();

        public static readonly Func<float, float> LINEAR_INTERPOLATION = t => t;
        public static readonly Func<float, float> CUBIC_INTERPOLATION = t => Mathf.SmoothStep(0.0f, 1.0f, t);
        public static readonly Func<float, float> CUBIC_IN_INTERPOLATION = t => Mathf.SmoothStep(0.0f, 1.0f, t * 0.5f) * 2;
        public static readonly Func<float, float> CUBIC_OUT_INTERPOLATION = t => (Mathf.SmoothStep(0.0f, 1.0f, t * 0.5f + 0.5f) - 0.5f) * 2;

        protected Transition(float startTime, float endTime)
        {
            StartTime = startTime;
            EndTime = endTime;
        }

        public static Transition<T> Create<T>(T startValue, T endValue, float duration, Func<T, T, float, T> interpolator, Action<T> valueSetter, Func<float, float> interpolation)
        {
            return new Transition<T>(Time.time, Time.time + duration, t => interpolator(startValue, endValue, interpolation(t)), valueSetter);
        }
    }

    public class Transition<T> : Transition
    {
        public readonly Func<float, T> ValueSupplier;
        public readonly Action<T> ValueSetter;

        public Transition(float startTime, float endTime, Func<float, T> valueSupplier, Action<T> valueSetter) : base(startTime, endTime)
        {
            ValueSupplier = valueSupplier;
            ValueSetter = valueSetter;
            // Debug.Log($"Start transition {GetHashCode()}, {startTime:F2} -> {endTime:F2}");
        }

        public override void TryUpdate(float time, out bool shouldDestroy)
        {
            var t = Mathf.InverseLerp(StartTime, EndTime, time);
            shouldDestroy = false;
            if (t >= 1.0f)
            {
                t = 1.0f;
                shouldDestroy = true;
                // Debug.Log($"End transition {GetHashCode()}, {StartTime:F2} -> {EndTime:F2}");
            }

            ValueSetter(ValueSupplier(t));
        }

        public override Awaitable WaitUntilFinished()
        {
            if (Time.time >= EndTime) return Awaitable.EndOfFrameAsync();
            return Awaitable.WaitForSecondsAsync(EndTime - Time.time);
        }
    }

    protected List<Transition> _activeTransitions = new();

    public Transition Execute(Transition transition)
    {
        transition.TryUpdate(transition.StartTime, out _);
        _activeTransitions.Add(transition);
        return transition;
    }

    public bool HasActiveTransitions => _activeTransitions.Count > 0;

    public void FinishTransitionsNow()
    {
        foreach (var transition in _activeTransitions)
        {
            transition.TryUpdate(Single.PositiveInfinity, out var shouldDestroy);
            if (!shouldDestroy) Debug.LogWarning($"Tried to skip transition {transition.GetHashCode()}, but it did not report destruction at infinity");
        }

        _activeTransitions.Clear();
    }

    void Update()
    {
        _activeTransitions.RemoveAll(transition =>
        {
            transition.TryUpdate(Time.time, out var shouldDestroy);
            return shouldDestroy;
        });
    }
}
