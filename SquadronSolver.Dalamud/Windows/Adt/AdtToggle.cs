using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace SquadronSolver.Dalamud.Windows.Adt;

/// <summary>
/// A toggle switch in the kit's visual style. Built the same way every other interactive
/// primitive here is: <see cref="AdtHit"/> for the hit area, <see cref="AdtMotion"/> for
/// hover/on-off easing, hand-drawn via <see cref="AdtPaint"/>. Use this for settings rows and
/// any enable/disable switch instead of a plain ImGui checkbox.
/// </summary>
internal static class AdtToggle
{
    private const float Width = 42f;
    private const float Height = 24f;

    /// <summary>Draws the toggle and returns true if this frame's click flipped <paramref name="value"/>
    /// (which is also mutated in place) - mirrors the ImGui ref-bool checkbox convention.</summary>
    public static bool Draw(string id, ref bool value, Vector4 accent, string? tooltip = null, bool enabled = true)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var size = new Vector2(Width, Height) * scale;
        var origin = ImGui.GetCursorScreenPos();
        var hit = AdtHit.Area(id, size, enabled);
        var hover = AdtMotion.Hover(AdtMotion.Key(id), hit.Hovered);
        var on = AdtMotion.Approach(AdtMotion.Key(id + "##on"), value ? 1f : 0f, 20f);

        var dl = ImGui.GetWindowDrawList();
        var end = origin + size;

        var track = Vector4.Lerp(AdtStyling.SliderBg, accent, on);
        if (!enabled)
            track = AdtStyling.WithAlpha(AdtStyling.Surface1, 0.6f);
        else if (hover > 0f)
            track = AdtStyling.Lighten(track, hover * 0.10f);

        AdtPaint.Pill(dl, origin, end, track, AdtStyling.WithAlpha(AdtStyling.BorderDim, 0.5f));

        var knobRadius = size.Y * 0.5f - 3f * scale;
        var travel = size.X - size.Y;
        var knobCenter = new Vector2(origin.X + size.Y * 0.5f + travel * on, origin.Y + size.Y * 0.5f);
        dl.AddCircleFilled(knobCenter, knobRadius, AdtPaint.Col(enabled ? AdtStyling.TextStrong : AdtStyling.TextMuted));

        if (hit.Hovered && tooltip is not null)
            AdtTooltip.Show(tooltip);

        if (!hit.Clicked)
            return false;

        value = !value;
        return true;
    }
}
