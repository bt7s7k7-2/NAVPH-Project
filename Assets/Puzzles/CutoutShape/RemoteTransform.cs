using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Events;

/// <summary>
/// Allows to set a transforms position and size to match another object. Mostly used to align game
/// objects that cannot be part of the UI with existing UI elements.
/// </summary>
public class RemoteTransform : MonoBehaviour
{
    public Transform Target;
    public Axis PositionCopy = Axis.X | Axis.Y;
    public Axis RotationCopy = Axis.None;
    public Transform SizeReference;
    public Axis ScaleCopy = Axis.None;
    public Vector3 ScaleMultiplier = Vector3.one;
    public UnityEvent<bool> VisibilityDelegate;

    void Update()
    {
        VisibilityDelegate.Invoke(Target.gameObject.activeInHierarchy);

        if (PositionCopy != Axis.None)
        {
            var targetPosition = Target.position;
            var currentPosition = transform.position;

            transform.position = new Vector3(
                PositionCopy.HasFlag(Axis.X) ? targetPosition.x : currentPosition.x,
                PositionCopy.HasFlag(Axis.Y) ? targetPosition.y : currentPosition.y,
                PositionCopy.HasFlag(Axis.Z) ? targetPosition.z : currentPosition.z
            );
        }

        if (RotationCopy != Axis.None)
        {
            var targetRotation = Target.localEulerAngles;
            var currentRotation = transform.localEulerAngles;

            transform.localEulerAngles = new Vector3(
                RotationCopy.HasFlag(Axis.X) ? targetRotation.x : currentRotation.x,
                RotationCopy.HasFlag(Axis.Y) ? targetRotation.y : currentRotation.y,
                RotationCopy.HasFlag(Axis.Z) ? targetRotation.z : currentRotation.z
            );
        }

        if (ScaleCopy != Axis.None)
        {
            if (SizeReference != null)
            {
                var targetPosition = Target.position;
                var targetScale = (SizeReference.position - targetPosition) * 2.0f;
                var currentScale = transform.localScale;

                transform.localScale = new Vector3(
                    ScaleCopy.HasFlag(Axis.X) ? Mathf.Abs(targetScale.x) * ScaleMultiplier.x : currentScale.x,
                    ScaleCopy.HasFlag(Axis.Y) ? Mathf.Abs(targetScale.y) * ScaleMultiplier.y : currentScale.y,
                    ScaleCopy.HasFlag(Axis.Z) ? Mathf.Abs(targetScale.z) * ScaleMultiplier.z : currentScale.z
                );
            }
            else
            {
                var targetScale = Target.localScale;
                var currentScale = transform.localScale;

                transform.localScale = new Vector3(
                    ScaleCopy.HasFlag(Axis.X) ? targetScale.x : currentScale.x,
                    ScaleCopy.HasFlag(Axis.Y) ? targetScale.y : currentScale.y,
                    ScaleCopy.HasFlag(Axis.Z) ? targetScale.z : currentScale.z
                );
            }
        }
    }
}
