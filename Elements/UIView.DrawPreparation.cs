using SilkyUIFramework.Graphics2D.Paths;

namespace SilkyUIFramework.Elements;

/// <summary>主线程准备遍历的固定坐标和裁剪上下文；裁剪矩形使用视口内像素坐标。</summary>
public readonly record struct DrawPreparationContext(
    PathMeshPreparationBatch Batch, Matrix Transform, Rectangle PixelBounds, Rectangle ClipBounds);

public partial class UIView
{
    /// <summary>在实际绘制前收集 CPU 计算请求；不得在这里执行绘制或切换图形设备状态。</summary>
    public virtual void HandlePrepareDraw(GameTime gameTime, DrawPreparationContext context) => PrepareDraw(gameTime, context);

    /// <summary>主线程确定本帧状态并提交固定输入。父容器先执行此方法，再准备子元素。</summary>
    protected virtual void PrepareDraw(GameTime gameTime, DrawPreparationContext context) { }
}

public partial class UIElementGroup
{
    /// <inheritdoc/>
    public override void HandlePrepareDraw(GameTime gameTime, DrawPreparationContext context)
    {
        base.HandlePrepareDraw(gameTime, context);
        PrepareChildrenDraw(gameTime, context);
    }

    /// <summary>沿绘制顺序收集子元素；自定义子元素筛选的容器需同步覆写此方法。</summary>
    protected virtual void PrepareChildrenDraw(GameTime gameTime, DrawPreparationContext context)
    {
        if (OverflowHidden)
        {
            var clip = Rectangle.Intersect(context.ClipBounds, TransformBoundsToClipping(GetVisibleArea(), context.Transform));
            if (clip.Width <= 0 || clip.Height <= 0) return;
            context = context with { ClipBounds = clip };
        }

        foreach (var child in ElementsInOrder)
        {
            if (OverflowHidden && !child.OuterBounds.Intersects(InnerBounds)) continue;
            child.HandlePrepareDraw(gameTime, context);
        }
    }
}
