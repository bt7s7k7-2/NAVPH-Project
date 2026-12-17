using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ScissorsAnimation : MonoBehaviour
{
    public Sprite ClosedSprite;
    public Sprite OpenSprite;
    public Image SpriteHost;
    public float TimeUntilStop = 0.1f;
    public float SwitchInterval = 0.5f;
    public AudioClip SnipSound;

    protected float _timeUntilStop = 0.0f;
    protected float _timeUntilSwitch = 0.0f;

    public void HandleMovement()
    {
        _timeUntilStop = TimeUntilStop;
    }

    public void StartAnimation()
    {
        enabled = true;
    }

    public void StopAnimation()
    {
        enabled = false;
        SpriteHost.transform.localRotation = Quaternion.identity;
    }

    void Update()
    {
        var delta = Mouse.current.delta.value;
        if (delta.magnitude > Mathf.Epsilon)
        {
            delta = delta.normalized;
            SpriteHost.transform.localRotation = Quaternion.AngleAxis(Vector2.SignedAngle(Vector2.up, delta), Vector3.forward);
        }

        _timeUntilStop -= Time.deltaTime;
        if (_timeUntilStop < 0.0f)
        {
            _timeUntilStop = 0.0f;
            return;
        }

        _timeUntilSwitch -= Time.deltaTime;
        if (_timeUntilSwitch > 0.0f) return;

        _timeUntilSwitch = SwitchInterval;

        SpriteHost.sprite = SpriteHost.sprite == OpenSprite ? ClosedSprite : OpenSprite;
        if (SpriteHost.sprite == ClosedSprite) GameAudio.PlaySound(SnipSound);
    }
}
