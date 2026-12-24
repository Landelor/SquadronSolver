using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.Utility;
using System.Numerics;
using Adt = SquadronSolver.Dalamud.Windows.Adt;

namespace SquadronSolver.Dalamud.Windows;

public sealed class MainWindow : Window
{
    private readonly Plugin plugin;
    private System.IDisposable? chrome;
    private Vector2? manualSize;
    private static readonly Vector2 MinSize = new(600, 400);
    private static readonly Vector2 MaxSize = new(float.MaxValue, float.MaxValue);

    public MainWindow(Plugin plugin) : base(
        "SquadronSolver##MainWindow",
        ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = MinSize,
            MaximumSize = MaxSize,
        };
    }

    public override void PreDraw()
    {
        base.PreDraw();
        Flags |= ImGuiWindowFlags.NoResize;
        if (manualSize is { } wanted)
        {
            Size = wanted;
            SizeCondition = ImGuiCond.Always;
        }

        chrome = Adt.AdtStyling.PushChrome(Vector2.Zero);
    }

    public override void PostDraw()
    {
        chrome?.Dispose();
        chrome = null;
        base.PostDraw();
    }

    public override void Draw()
    {
        DrawHeaderBar();

        var scale = ImGuiHelpers.GlobalScale;
        var bodyInset = 28f * scale;
        var bodySize = ImGui.GetContentRegionAvail() - new Vector2(bodyInset, bodyInset);
        using (global::Dalamud.Interface.Utility.Raii.ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(16f, 12f) * scale))
        using (var body = global::Dalamud.Interface.Utility.Raii.ImRaii.Child("##body", bodySize, false, ImGuiWindowFlags.AlwaysUseWindowPadding))
        {
            if (body) DrawBodyContent();
        }

        DrawResizeGrip();
    }

    private void DrawHeaderBar()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var avail = ImGui.GetContentRegionAvail();
        var origin = ImGui.GetCursorScreenPos();
        var height = 40f * scale;
        var end = origin + new Vector2(avail.X, height);
        var dl = ImGui.GetWindowDrawList();
        Adt.AdtPaint.Fill(dl, origin, end, Adt.AdtStyling.Surface1, Adt.AdtStyling.WindowRounding * scale, ImDrawFlags.RoundCornersTop);
        using (Adt.AdtFonts.PushHeadline())
            Adt.AdtTextDraw.At("SquadronSolver", origin + new Vector2(16f * scale, 10f * scale), Adt.AdtStyling.TextStrong);
        ImGui.Dummy(new Vector2(avail.X, height));
    }

    private void DrawBodyContent()
    {
        ImGui.TextUnformatted("SquadronSolver");
    }

    private void DrawResizeGrip()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var hit = 22f * scale;
        var windowPos = ImGui.GetWindowPos();
        var windowSize = ImGui.GetWindowSize();
        var corner = windowPos + windowSize;

        // Corner grip (diagonal resize)
        ImGui.SetCursorScreenPos(corner - new Vector2(hit, hit));
        ImGui.InvisibleButton("##resize_grip", new Vector2(hit, hit));
        if (ImGui.IsItemHovered() || ImGui.IsItemActive())
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeNwse);
        if (ImGui.IsItemActive())
        {
            var current = manualSize ?? windowSize / scale;
            var next = current + ImGui.GetIO().MouseDelta / scale;
            manualSize = Vector2.Clamp(next, MinSize, MaxSize);
        }

        // Right edge (width only)
        const float headerHeight = 40f;
        ImGui.SetCursorScreenPos(new Vector2(corner.X - hit, windowPos.Y + headerHeight * scale));
        ImGui.InvisibleButton("##resize_right", new Vector2(hit, windowSize.Y - headerHeight * scale - hit));
        if (ImGui.IsItemHovered() || ImGui.IsItemActive())
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeEw);
        if (ImGui.IsItemActive())
        {
            var current = manualSize ?? windowSize / scale;
            manualSize = Vector2.Clamp(current with { X = current.X + ImGui.GetIO().MouseDelta.X / scale }, MinSize, MaxSize);
        }

        // Bottom edge (height only)
        ImGui.SetCursorScreenPos(new Vector2(windowPos.X, corner.Y - hit));
        ImGui.InvisibleButton("##resize_bottom", new Vector2(windowSize.X - hit, hit));
        if (ImGui.IsItemHovered() || ImGui.IsItemActive())
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeNs);
        if (ImGui.IsItemActive())
        {
            var current = manualSize ?? windowSize / scale;
            manualSize = Vector2.Clamp(current with { Y = current.Y + ImGui.GetIO().MouseDelta.Y / scale }, MinSize, MaxSize);
        }
    }

    public void Dispose()
    {
    }
}
