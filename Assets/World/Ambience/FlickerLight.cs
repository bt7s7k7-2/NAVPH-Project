using UnityEngine;

/// <summary>
/// Makes a light sprite flicker or slowly breathe by changing its opacity with smooth noise.
/// </summary>
public class FlickerLight : MonoBehaviour
{
    public float MinAlpha = 0.3f;
    public float MaxAlpha = 0.4f;
    public float Speed = 1.0f;

    private SpriteRenderer _sprite;
    private float _seed;

    void Awake()
    {
        _sprite = GetComponent<SpriteRenderer>();
        _seed = Random.value * 100.0f;
    }

    void Update()
    {
        var color = _sprite.color;
        color.a = Mathf.Lerp(MinAlpha, MaxAlpha, Mathf.PerlinNoise(_seed, Time.time * Speed));
        _sprite.color = color;
    }
}
