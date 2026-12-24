using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace SquadronSolver.Dalamud.Windows.Adt;

/// <summary>Port of Auto Daily Tribes' Windows/Components/IconButton.cs (AGPL-3.0): a round
/// hover-highlighted icon button, typically used for header close/collapse buttons AND for
/// nav-rail items (pass <paramref name="active"/> true for the selected tab so it gets a tinted
/// background instead of only the hover wash).</summary>
internal static class AdtIconButton
{
    public static bool Draw(FontAwesomeIcon icon, string id, float size, Vector4? color = null, string? tooltip = null, bool enabled = true, bool active = false)
    {
        var origin = ImGui.GetCursorScreenPos();
        var box = new Vector2(size, size);
        var hit = AdtHit.Area(id, box, enabled);
        var hover = AdtMotion.Hover(AdtMotion.Key(id), hit.Hovered);
        var dl = ImGui.GetWindowDrawList();
        var center = origin + box * 0.5f;

        if (active)
        {
            dl.AddCircleFilled(center, size * 0.5f, AdtPaint.Col(AdtStyling.WithAlpha(color ?? AdtStyling.AccentTeal, 0.28f)));
        }
        else if (hover > 0.01f)
        {
            var alpha = hover * (hit.Held ? 1f : 0.85f);
            dl.AddCircleFilled(center, size * 0.5f, AdtPaint.Col(AdtStyling.WithAlpha(AdtStyling.Surface3, alpha)));
        }

        var tint = color ?? AdtStyling.TextSecondary;
        var glyphColor = enabled
            ? active ? tint : Vector4.Lerp(tint, AdtStyling.TextStrong, hover * 0.55f)
            : AdtStyling.TextMuted;
        AdtTextDraw.IconCentered(icon, center, glyphColor);

        if (hit.Hovered && tooltip is not null) AdtTooltip.Show(tooltip);
        return hit.Clicked;
    }
}
