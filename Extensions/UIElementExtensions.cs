namespace SilkyUIFramework.Extensions;

public static class UIElementExtensions
{
    /// <summary>将窗口限制在屏幕内，四周保留 8 个 UI 单位；bounds 可包含窗口外的附属面板。</summary>
    public static void ConstrainToScreen(this UIView view, Bounds bounds)
    {
        Vector2 screen = GraphicsDeviceHelper.GetBackBufferSizeByUIScale();
        Vector2 size = bounds.Size;
        var margin = Vector2.Min(new Vector2(8f), Vector2.Max(Vector2.Zero, (screen - size) / 2f));
        var maximum = Vector2.Max(margin, screen - size - margin);
        var correction = Vector2.Clamp(bounds.Position, margin, maximum) - bounds.Position;
        if (correction == Vector2.Zero) return;

        view.DragOffset += correction;
        view.RecalculatePosition();
    }

    public static T Join<T>(this T uie, UIElementGroup parent) where T : UIView
    {
        parent.AddChild(uie);
        return uie;
    }
}