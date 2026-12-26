namespace FASTNVROM.Services;

/// <summary>
/// Holds live-tunable parameters for the Win2D Liquid Glass effect
/// (adapted from pratikone/liquid-glass-WinUI).
/// </summary>
public sealed class GlassSettings
{
    public static GlassSettings Current { get; } = new();

    public event EventHandler? Changed;

    private double _frostBlur = 10.0;
    private double _distortionStrength = 42.0;
    private double _noiseFrequency = 0.008;
    private double _tintOpacity = 0.14;
    private bool _enabled = true;

    public bool Enabled
    {
        get => _enabled;
        set { if (_enabled != value) { _enabled = value; Changed?.Invoke(this, EventArgs.Empty); } }
    }

    public double FrostBlur
    {
        get => _frostBlur;
        set { if (Math.Abs(_frostBlur - value) > 0.01) { _frostBlur = value; Changed?.Invoke(this, EventArgs.Empty); } }
    }

    public double DistortionStrength
    {
        get => _distortionStrength;
        set { if (Math.Abs(_distortionStrength - value) > 0.01) { _distortionStrength = value; Changed?.Invoke(this, EventArgs.Empty); } }
    }

    public double NoiseFrequency
    {
        get => _noiseFrequency;
        set { if (Math.Abs(_noiseFrequency - value) > 0.0001) { _noiseFrequency = value; Changed?.Invoke(this, EventArgs.Empty); } }
    }

    public double TintOpacity
    {
        get => _tintOpacity;
        set { if (Math.Abs(_tintOpacity - value) > 0.001) { _tintOpacity = value; Changed?.Invoke(this, EventArgs.Empty); } }
    }

    public void ResetDefaults()
    {
        _enabled = true;
        _frostBlur = 10.0;
        _distortionStrength = 42.0;
        _noiseFrequency = 0.008;
        _tintOpacity = 0.14;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
