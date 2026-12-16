using System;
using System.Collections.Generic;
using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Windows.UI;

namespace ModManager.App.Services;

/// <summary>Which theme token an attached bloom emits.</summary>
public enum BloomToken { Accent, Danger }

/// <summary>
/// The glow rule's delivery mechanism (design language: "light means live"). A sanctioned surface
/// gets a composition DropShadow sized to it, hosted on an empty sibling Border BEHIND it, colored
/// from the theme's accent/danger token and shaped by the theme's accent_bloom (blur / alpha) —
/// exactly as the theme defines it. A theme with alpha 0 reads flat, and that is legitimate.
///
/// No toolkit dependency: hand-rolled on ElementCompositionPreview + Compositor.CreateDropShadow.
/// ThemeService.Apply calls OnThemeChanged so live re-theming restyles every bloom in lockstep.
/// </summary>
public static class Bloom
{
    private sealed record Attachment(SpriteVisual Sprite, DropShadow Shadow, BloomToken Token);

    // Attachments are pruned only by a language switch (L8a), which drops the old main window's with
    // DetachBefore — Attach is for WINDOW-LIFETIME surfaces only: shell elements (MainWindow) and
    // ListView-recycled template containers, whose pool is bounded and lives as long as the window.
    // Do not attach per-open-dialog or otherwise unbounded elements: each attachment roots its
    // composition visuals until its window is replaced. AttachStateGlow guards double-attach on
    // recycle via the host's existing child visual.
    private static readonly List<Attachment> Attachments = new();

    /// <summary>How many attachments exist. A window about to be replaced reads it before its successor attaches (L8a).</summary>
    public static int Mark => Attachments.Count;

    /// <summary>Drop the attachments made before <paramref name="mark"/>: their window is being replaced, and theme changes
    /// must stop reaching them. Removes only, never disposes: the old window's SizeChanged and visibility handlers still
    /// hold its sprites until it closes, and its compositor frees them with it. So this is safe at any point of a swap.
    /// UI thread only, like every other member.</summary>
    public static void DetachBefore(int mark) => MarkedList.RemoveBefore(Attachments, mark);

    /// <summary>Drop the attachments made at or after <paramref name="mark"/>: a new main window whose constructor threw
    /// (L8a). Removes only, like <see cref="DetachBefore"/>. UI thread only.</summary>
    public static void DetachFrom(int mark) => MarkedList.RemoveFrom(Attachments, mark);
    private static Color _accent = Color.FromArgb(255, 0x4d, 0xa3, 0xff);
    private static Color _danger = Color.FromArgb(255, 0xf2, 0x5c, 0x73);
    private static double _blur = 4;
    private static double _alpha; // default bloom is (4, 0) — flat until a theme says otherwise

    /// <summary>
    /// Attach a bloom to <paramref name="caster"/>, rendered on <paramref name="host"/> — an empty
    /// Border sharing the caster's layout slot, declared BEFORE it so the glow sits behind.
    /// </summary>
    public static void Attach(Border host, FrameworkElement caster, BloomToken token)
    {
        var compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;
        var shadow = compositor.CreateDropShadow();
        shadow.Offset = Vector3.Zero;
        var sprite = compositor.CreateSpriteVisual();
        sprite.Shadow = shadow;
        ElementCompositionPreview.SetElementChildVisual(host, sprite);

        var attachment = new Attachment(sprite, shadow, token);
        Attachments.Add(attachment);
        Restyle(attachment);

        // The host fills the shared wrapper, so its layout size IS the caster's footprint.
        host.SizeChanged += (_, e) =>
            sprite.Size = new Vector2((float)e.NewSize.Width, (float)e.NewSize.Height);
        if (host.ActualWidth > 0)
            sprite.Size = new Vector2((float)host.ActualWidth, (float)host.ActualHeight);

        // Glow only while the surface is live: track the caster's visibility, and fade the bloom
        // in over 160ms ease-out (design language: glow transitions) whenever it comes back.
        caster.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) =>
        {
            var visible = caster.Visibility == Visibility.Visible;
            sprite.IsVisible = visible;
            if (visible) FadeIn(compositor, sprite);
        });
        sprite.IsVisible = caster.Visibility == Visibility.Visible;
    }

    /// <summary>
    /// Text-shadow variant (Este's call on the ban-risk banner: a rect plate behind danger text
    /// was red-on-red and hard to read). The shadow is masked to the TextBlock's glyphs via
    /// GetAlphaMask() and nudged 2px down — a slight drop shadow under the letterforms instead
    /// of a filled rectangle. Same token discipline; same host-behind-caster layout contract.
    /// </summary>
    public static void AttachTextShadow(Border host, TextBlock caster, BloomToken token)
    {
        var compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;
        var shadow = compositor.CreateDropShadow();
        shadow.Offset = new Vector3(0, 2, 0);
        shadow.Mask = caster.GetAlphaMask();
        var sprite = compositor.CreateSpriteVisual();
        sprite.Shadow = shadow;
        ElementCompositionPreview.SetElementChildVisual(host, sprite);

        var attachment = new Attachment(sprite, shadow, token);
        Attachments.Add(attachment);
        Restyle(attachment);

        host.SizeChanged += (_, e) =>
        {
            sprite.Size = new Vector2((float)e.NewSize.Width, (float)e.NewSize.Height);
            shadow.Mask = caster.GetAlphaMask(); // re-mask after re-layout (text changed)
        };
        if (host.ActualWidth > 0)
            sprite.Size = new Vector2((float)host.ActualWidth, (float)host.ActualHeight);

        caster.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) =>
        {
            var visible = caster.Visibility == Visibility.Visible;
            sprite.IsVisible = visible;
            if (visible) FadeIn(compositor, sprite);
        });
        sprite.IsVisible = caster.Visibility == Visibility.Visible;
    }

    /// <summary>
    /// State-driven glow (F-077): the last two sanctioned surfaces — enabled toggles and active
    /// nav — are lit only while their state says so. <paramref name="isLit"/> is re-evaluated
    /// whenever <paramref name="watch"/> changes on the caster; the glow fades in on lighting
    /// (160ms ease-out) and vanishes on unlighting. Safe on ListView-recycled containers: a host
    /// that already carries a child visual is left alone.
    /// </summary>
    public static void AttachStateGlow(
        Border host, FrameworkElement caster, BloomToken token,
        Func<bool> isLit, params DependencyProperty[] watch)
    {
        if (ElementCompositionPreview.GetElementChildVisual(host) is not null) return; // recycled — already wired

        var compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;
        var shadow = compositor.CreateDropShadow();
        shadow.Offset = Vector3.Zero;
        var sprite = compositor.CreateSpriteVisual();
        sprite.Shadow = shadow;
        ElementCompositionPreview.SetElementChildVisual(host, sprite);

        var attachment = new Attachment(sprite, shadow, token);
        Attachments.Add(attachment);
        Restyle(attachment);

        host.SizeChanged += (_, e) =>
            sprite.Size = new Vector2((float)e.NewSize.Width, (float)e.NewSize.Height);
        if (host.ActualWidth > 0)
            sprite.Size = new Vector2((float)host.ActualWidth, (float)host.ActualHeight);

        void Sync(bool animate)
        {
            var lit = isLit();
            var was = sprite.IsVisible;
            sprite.IsVisible = lit;
            if (lit && !was && animate) FadeIn(compositor, sprite);
        }
        foreach (var dp in watch)
            caster.RegisterPropertyChangedCallback(dp, (_, _) => Sync(animate: true));
        Sync(animate: false);
    }

    /// <summary>Re-color every attached bloom from the freshly applied theme.</summary>
    public static void OnThemeChanged(Color accent, Color danger, double blur, double alpha)
    {
        _accent = accent;
        _danger = danger;
        _blur = blur;
        _alpha = alpha;
        foreach (var attachment in Attachments) Restyle(attachment);
    }

    private static void Restyle(Attachment attachment)
    {
        attachment.Shadow.Color = attachment.Token == BloomToken.Danger ? _danger : _accent;
        attachment.Shadow.BlurRadius = (float)Math.Max(0, _blur);
        attachment.Shadow.Opacity = (float)Math.Clamp(_alpha, 0, 1);
    }

    // prefers-reduced-motion (F-023): when Windows says animations off, the glow appears
    // instantly — the 160ms fade is the only motion the design language grants, and it's the
    // first thing dropped. UISettings is cheap to hold; the OS setting is read per fade so a
    // live settings change is honored without restart.
    private static readonly Windows.UI.ViewManagement.UISettings OsSettings = new();

    private static void FadeIn(Compositor compositor, SpriteVisual sprite)
    {
        if (!OsSettings.AnimationsEnabled) return; // reduced motion: appear, don't fade

        var ms = Application.Current.Resources.TryGetValue("MotionGlowMs", out var v) && v is double d ? d : 160;
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0f);
        fade.InsertKeyFrame(1f, 1f, compositor.CreateCubicBezierEasingFunction(
            new Vector2(0f, 0f), new Vector2(0.2f, 1f)));
        fade.Duration = TimeSpan.FromMilliseconds(ms);
        sprite.StartAnimation(nameof(sprite.Opacity), fade);
    }
}
