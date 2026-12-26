using System.Numerics;
using FASTNVROM.Services;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.UI;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace FASTNVROM.Controls;

/// <summary>
/// Reusable Win2D Liquid Glass container adapted from pratikone/liquid-glass-WinUI.
/// Effect chain: Background Sample → GaussianBlur → Turbulence (radially masked) → DisplacementMap → Overlay Tint → Saturation → Contrast.
/// </summary>
[ContentProperty(Name = nameof(PanelContent))]
public sealed partial class LiquidGlassPanel : UserControl
{
    public static readonly DependencyProperty PanelContentProperty =
        DependencyProperty.Register(nameof(PanelContent), typeof(object), typeof(LiquidGlassPanel),
            new PropertyMetadata(null, OnPanelContentChanged));

    public static readonly DependencyProperty PanelCornerRadiusProperty =
        DependencyProperty.Register(nameof(PanelCornerRadius), typeof(double), typeof(LiquidGlassPanel),
            new PropertyMetadata(12.0, OnVisualPropertyChanged));

    public static readonly DependencyProperty PanelPaddingProperty =
        DependencyProperty.Register(nameof(PanelPadding), typeof(Thickness), typeof(LiquidGlassPanel),
            new PropertyMetadata(new Thickness(18), OnPaddingChanged));

    public static readonly DependencyProperty AccentGlowProperty =
        DependencyProperty.Register(nameof(AccentGlow), typeof(bool), typeof(LiquidGlassPanel),
            new PropertyMetadata(false, OnVisualPropertyChanged));

    public object? PanelContent
    {
        get => GetValue(PanelContentProperty);
        set => SetValue(PanelContentProperty, value);
    }

    public double PanelCornerRadius
    {
        get => (double)GetValue(PanelCornerRadiusProperty);
        set => SetValue(PanelCornerRadiusProperty, value);
    }

    public Thickness PanelPadding
    {
        get => (Thickness)GetValue(PanelPaddingProperty);
        set => SetValue(PanelPaddingProperty, value);
    }

    public bool AccentGlow
    {
        get => (bool)GetValue(AccentGlowProperty);
        set => SetValue(AccentGlowProperty, value);
    }

    private CanvasCommandList? _turbulenceMask;
    private double _lastMaskW;
    private double _lastMaskH;
    private bool _subscribed;
    private double _dpiScale = 1.0;

    public LiquidGlassPanel()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        SizeChanged += OnSizeChanged;
        ActualThemeChanged += OnActualThemeChanged;
    }

    private static void OnPanelContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LiquidGlassPanel panel)
            panel.BodyPresenter.Content = e.NewValue;
    }

    private static void OnPaddingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LiquidGlassPanel panel && e.NewValue is Thickness t)
            panel.RimBorder.Padding = t;
    }

    private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LiquidGlassPanel panel)
        {
            panel.UpdateRimVisual();
            panel.GlassCanvas.Invalidate();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_subscribed)
        {
            GlassSettings.Current.Changed += OnGlassSettingsChanged;
            _subscribed = true;
        }

        if (XamlRoot is not null)
        {
            _dpiScale = XamlRoot.RasterizationScale;
            XamlRoot.Changed += OnXamlRootChanged;
        }

        if (App.MainWindowInstance?.BackdropHost is { } host)
            host.SizeChanged += OnHostLayoutChanged;

        UpdateRimVisual();
        GlassCanvas.Invalidate();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_subscribed)
        {
            GlassSettings.Current.Changed -= OnGlassSettingsChanged;
            _subscribed = false;
        }

        if (XamlRoot is not null)
            XamlRoot.Changed -= OnXamlRootChanged;

        if (App.MainWindowInstance?.BackdropHost is { } host)
            host.SizeChanged -= OnHostLayoutChanged;

        _turbulenceMask?.Dispose();
        _turbulenceMask = null;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        GlassCanvas.Invalidate();
    }

    private void OnHostLayoutChanged(object sender, SizeChangedEventArgs e)
    {
        GlassCanvas.Invalidate();
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args)
    {
        UpdateRimVisual();
        GlassCanvas.Invalidate();
    }

    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        if (Math.Abs(sender.RasterizationScale - _dpiScale) > 0.001)
        {
            _dpiScale = sender.RasterizationScale;
            GlassCanvas.Invalidate();
        }
    }

    private void OnGlassSettingsChanged(object? sender, EventArgs e)
    {
        UpdateRimVisual();
        GlassCanvas.Invalidate();
    }

    private void UpdateRimVisual()
    {
        bool isDark = ActualTheme == ElementTheme.Dark;
        RimBorder.CornerRadius = new CornerRadius(PanelCornerRadius);
        RimBorder.Padding = PanelPadding;

        if (AccentGlow)
        {
            RimBorder.BorderBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1),
                GradientStops =
                {
                    new GradientStop { Color = isDark ? Color.FromArgb(0xB0, 0x76, 0xB9, 0x00) : Color.FromArgb(0x88, 0x3D, 0x8B, 0x40), Offset = 0.0 },
                    new GradientStop { Color = isDark ? Color.FromArgb(0x30, 0x22, 0xD3, 0xEE) : Color.FromArgb(0x35, 0x08, 0x91, 0xB2), Offset = 0.55 },
                    new GradientStop { Color = isDark ? Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x90, 0xFF, 0xFF, 0xFF), Offset = 1.0 }
                }
            };
        }
        else
        {
            RimBorder.BorderBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1),
                GradientStops =
                {
                    new GradientStop { Color = isDark ? Color.FromArgb(0x52, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF), Offset = 0.0 },
                    new GradientStop { Color = isDark ? Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF), Offset = 0.45 },
                    new GradientStop { Color = isDark ? Color.FromArgb(0x0E, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x35, 0x00, 0x00, 0x00), Offset = 0.72 },
                    new GradientStop { Color = isDark ? Color.FromArgb(0x32, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x90, 0xFF, 0xFF, 0xFF), Offset = 1.0 }
                }
            };
        }
    }

    private void GlassCanvas_CreateResources(CanvasControl sender, CanvasCreateResourcesEventArgs args)
    {
        _turbulenceMask?.Dispose();
        _turbulenceMask = null;
        _lastMaskW = 0;
        _lastMaskH = 0;
    }

    private void EnsureRadialMask(ICanvasResourceCreator creator, float width, float height)
    {
        if (_turbulenceMask is not null && Math.Abs(_lastMaskW - width) < 1 && Math.Abs(_lastMaskH - height) < 1)
            return;

        _turbulenceMask?.Dispose();
        _lastMaskW = width;
        _lastMaskH = height;

        var cmd = new CanvasCommandList(creator);
        using (var ds = cmd.CreateDrawingSession())
        {
            var center = new Vector2(width / 2f, height / 2f);
            float radiusX = Math.Max(width * 0.56f, 1f);
            float radiusY = Math.Max(height * 0.56f, 1f);

            var stops = new[]
            {
                new CanvasGradientStop { Position = 0.0f, Color = Colors.White },
                new CanvasGradientStop { Position = 0.68f, Color = Colors.White },
                new CanvasGradientStop { Position = 1.0f, Color = Colors.Transparent }
            };

            using var brush = new CanvasRadialGradientBrush(ds, stops)
            {
                Center = center,
                RadiusX = radiusX,
                RadiusY = radiusY
            };
            ds.FillRectangle(0, 0, width, height, brush);
        }

        _turbulenceMask = cmd;
    }

    private void GlassCanvas_Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        var session = args.DrawingSession;
        float w = (float)sender.Size.Width;
        float h = (float)sender.Size.Height;
        if (w < 2 || h < 2) return;

        float r = (float)Math.Min(PanelCornerRadius, Math.Min(w, h) * 0.5);
        bool isDark = ActualTheme == ElementTheme.Dark;
        var settings = GlassSettings.Current;

        using var clip = CanvasGeometry.CreateRoundedRectangle(session, 0, 0, w, h, r, r);

        if (!settings.Enabled)
        {
            Color flat = isDark ? Color.FromArgb(0xCC, 0x1E, 0x22, 0x2A) : Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF);
            session.FillGeometry(clip, flat);
            return;
        }

        try
        {
            // Sample the shared ambient mesh backdrop positioned behind this panel
            float hostW = w;
            float hostH = h;
            float offsetX = 0;
            float offsetY = 0;

            if (App.MainWindowInstance?.BackdropHost is { } host && host.ActualWidth > 1 && host.ActualHeight > 1)
            {
                hostW = (float)host.ActualWidth;
                hostH = (float)host.ActualHeight;
                var transform = TransformToVisual(host);
                var pos = transform.TransformPoint(new Point(0, 0));
                offsetX = (float)pos.X;
                offsetY = (float)pos.Y;
            }

            float overscan = 48f;
            using var bgSample = new CanvasCommandList(session);
            using (var bg = bgSample.CreateDrawingSession())
            {
                DrawAmbientBackdropRegion(bg, hostW, hostH, offsetX, offsetY, w, h, overscan, isDark);
            }

            // 1. Gaussian blur for frosted glass
            float blurAmt = (float)Math.Clamp(settings.FrostBlur * Math.Min(_dpiScale, 1.5), 0.1, 40.0);
            using var bgBlur = new GaussianBlurEffect
            {
                Source = bgSample,
                BlurAmount = blurAmt,
                BorderMode = EffectBorderMode.Soft
            };

            // 2. Turbulence + radial edge mask (from liquid-glass-WinUI)
            float freq = (float)Math.Clamp(settings.NoiseFrequency, 0.001, 0.05);
            using var turbulence = new TurbulenceEffect
            {
                Frequency = new Vector2(freq, freq),
                Octaves = 3,
                Seed = 92
            };

            using var turbBlur = new GaussianBlurEffect
            {
                Source = turbulence,
                BlurAmount = 2.0f * (float)Math.Min(_dpiScale, 1.5),
                BorderMode = EffectBorderMode.Soft
            };

            EnsureRadialMask(session, w, h);

            using var maskedTurb = new ArithmeticCompositeEffect
            {
                Source1 = turbBlur,
                Source2 = _turbulenceMask!,
                MultiplyAmount = 1.0f,
                Source1Amount = 0.0f,
                Source2Amount = 0.0f,
                Offset = 0.0f
            };

            // 3. Displacement map for liquid refraction
            using var displacement = new DisplacementMapEffect
            {
                Source = bgBlur,
                Displacement = maskedTurb,
                Amount = (float)(settings.DistortionStrength * 0.65),
                XChannelSelect = EffectChannelSelect.Red,
                YChannelSelect = EffectChannelSelect.Green
            };

            // 4. Overlay tint
            Color tint = isDark
                ? Color.FromArgb((byte)(255 * Math.Clamp(settings.TintOpacity, 0, 0.85)), 0x16, 0x1B, 0x24)
                : Color.FromArgb((byte)(255 * Math.Clamp(settings.TintOpacity + 0.35, 0, 0.92)), 0xF4, 0xF8, 0xFF);

            using var tintSource = new ColorSourceEffect { Color = tint };
            using var blended = new BlendEffect
            {
                Background = displacement,
                Foreground = tintSource,
                Mode = BlendEffectMode.Overlay
            };

            // 5. Saturation & subtle contrast boost for vibrancy
            using var saturated = new SaturationEffect { Source = blended, Saturation = 1.12f };
            using var contrasted = new ContrastEffect { Source = saturated, Contrast = 0.06f };

            using (session.CreateLayer(1.0f, clip))
            {
                session.DrawImage(contrasted);

                // Subtle specular frosted sheen layer for crisp readability
                Color sheen = isDark
                    ? Color.FromArgb((byte)(255 * Math.Clamp(0.28 + settings.TintOpacity * 0.8, 0.15, 0.72)), 0x0F, 0x13, 0x1B)
                    : Color.FromArgb((byte)(255 * Math.Clamp(0.55 + settings.TintOpacity * 0.5, 0.35, 0.88)), 0xFF, 0xFF, 0xFF);
                session.FillRectangle(0, 0, w, h, sheen);

                // Top-edge specular highlight gleam
                using var gleamBrush = new CanvasLinearGradientBrush(session,
                    new[]
                    {
                        new CanvasGradientStop { Position = 0.0f, Color = isDark ? Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF) },
                        new CanvasGradientStop { Position = 0.35f, Color = Colors.Transparent }
                    })
                {
                    StartPoint = new Vector2(0, 0),
                    EndPoint = new Vector2(0, Math.Min(h, 90f))
                };
                session.FillRectangle(0, 0, w, Math.Min(h, 90f), gleamBrush);
            }
        }
        catch
        {
            // Graceful fallback if Win2D effects fail
            Color fallback = isDark ? Color.FromArgb(0x99, 0x1A, 0x1F, 0x28) : Color.FromArgb(0xCC, 0xF8, 0xFA, 0xFC);
            session.FillGeometry(clip, fallback);
        }
    }

    private static void DrawAmbientBackdropRegion(
        CanvasDrawingSession ds,
        float hostW, float hostH,
        float offsetX, float offsetY,
        float panelW, float panelH,
        float overscan,
        bool isDark)
    {
        float x0 = -overscan;
        float y0 = -overscan;
        float drawW = panelW + overscan * 2f;
        float drawH = panelH + overscan * 2f;

        Color baseColor = isDark
            ? Color.FromArgb(0xFF, 0x0B, 0x0F, 0x16)
            : Color.FromArgb(0xFF, 0xEA, 0xF0, 0xF8);
        ds.FillRectangle(x0, y0, drawW, drawH, baseColor);

        // Draw the same 3 ambient orbs positioned in host-space so every card refracts a continuous scene
        DrawOrb(ds,
            cx: hostW * 0.16f - offsetX,
            cy: hostH * 0.18f - offsetY,
            rx: hostW * 0.42f,
            ry: hostH * 0.46f,
            color: isDark ? Color.FromArgb(0x90, 0x76, 0xB9, 0x00) : Color.FromArgb(0x55, 0x76, 0xB9, 0x00));

        DrawOrb(ds,
            cx: hostW * 0.84f - offsetX,
            cy: hostH * 0.24f - offsetY,
            rx: hostW * 0.40f,
            ry: hostH * 0.44f,
            color: isDark ? Color.FromArgb(0x88, 0x0E, 0xA5, 0xE9) : Color.FromArgb(0x55, 0x38, 0xBD, 0xF8));

        DrawOrb(ds,
            cx: hostW * 0.52f - offsetX,
            cy: hostH * 0.88f - offsetY,
            rx: hostW * 0.48f,
            ry: hostH * 0.42f,
            color: isDark ? Color.FromArgb(0x70, 0x63, 0x66, 0xF1) : Color.FromArgb(0x48, 0x81, 0x8C, 0xF8));
    }

    private static void DrawOrb(CanvasDrawingSession ds, float cx, float cy, float rx, float ry, Color color)
    {
        var stops = new[]
        {
            new CanvasGradientStop { Position = 0.0f, Color = color },
            new CanvasGradientStop { Position = 1.0f, Color = Color.FromArgb(0, color.R, color.G, color.B) }
        };
        using var brush = new CanvasRadialGradientBrush(ds, stops)
        {
            Center = new Vector2(cx, cy),
            RadiusX = Math.Max(rx, 1f),
            RadiusY = Math.Max(ry, 1f)
        };
        ds.FillEllipse(cx, cy, rx, ry, brush);
    }
}
