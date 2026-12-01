using SilkyUIFramework.Graphics2D.Paths;

namespace SilkyUIFramework.Elements;

/// <summary>在布局区域内居中、等比绘制 SVG 路径或多层矢量图标。</summary>
[XmlElementMapping("SvgIcon")]
public class SUISvgIcon : UIView
{
    private static readonly PathMesh EmptyMesh = new([], []);
    private VectorPath _path;
    private SvgIcon _icon;
    private PathFillRule _fillRule;
    private Vector4 _viewBox = new(0f, 0f, 24f, 24f);
    private PathMesh _mesh;
    private MeshKey _meshKey;

    /// <summary>SVG 的 path d 数据。赋空值可清除内联路径。</summary>
    public string PathData
    {
        get;
        set
        {
            if (field == value) return;
            _path = string.IsNullOrWhiteSpace(value) ? null : VectorPath.ParseSvgPathData(value, _fillRule);
            field = value;
        }
    }

    /// <summary>内联路径的视框，顺序为 X、Y、宽度和高度。</summary>
    public Vector4 ViewBox
    {
        get => _viewBox;
        set
        {
            SvgIcon.ValidateViewBox(value);
            if (_viewBox == value) return;
            _viewBox = value;
            InvalidateIntrinsicSize();
        }
    }

    /// <summary>内联路径的填充规则，默认为非零环绕。</summary>
    public PathFillRule FillRule
    {
        get => _fillRule;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (_fillRule == value) return;
            _path = _path is null ? null : VectorPath.ParseSvgPathData(PathData, value);
            _fillRule = value;
        }
    }

    /// <summary>内联路径的填充颜色。透明色隐藏填充。</summary>
    public Color FillColor { get; set; } = Color.Black;

    /// <summary>内联路径的描边颜色。透明色隐藏描边。</summary>
    public Color StrokeColor { get; set; } = Color.Transparent;

    /// <summary>内联路径的描边宽度，使用视框坐标。零表示一个设备像素。</summary>
    public float StrokeWidth
    {
        get;
        set
        {
            if (!float.IsFinite(value) || value < 0f) throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
        }
    } = 1f;

    /// <summary>内联路径描边的端帽。</summary>
    public PathLineCap StrokeLineCap { get; set; }

    /// <summary>内联路径描边的转角连接方式。</summary>
    public PathLineJoin StrokeLineJoin { get; set; }

    /// <summary>可共享的多层图标。设置后优先使用该图标及其视框。</summary>
    public SvgIcon Icon
    {
        get => _icon;
        set
        {
            if (_icon == value) return;
            _icon = value;
            _mesh = null;
            _meshKey = default;
            InvalidateIntrinsicSize();
        }
    }

    internal bool DrawFromParent { get; set; }

    /// <summary>创建默认尺寸为 24 × 24 的图标控件。</summary>
    public SUISvgIcon() => SetSize(24f, 24f);

    /// <inheritdoc/>
    public override void Measure(float width, float height)
    {
        base.Measure(width, height);
        var viewBox = Icon?.ViewBox ?? ViewBox;
        if (FitWidth) SetInnerBoundsWidthRaw(viewBox.Z);
        if (FitHeightToContent) SetInnerBoundsHeightRaw(viewBox.W);
        ApplyAspectRatioHeight();
    }

    /// <inheritdoc/>
    protected override void PrepareDraw(GameTime gameTime, DrawPreparationContext context)
    {
        base.PrepareDraw(gameTime, context);
        if (DrawFromParent) return;
        var (_, size) = GetIconDrawBounds();
        if (size.X <= 0f || size.Y <= 0f) return;
        CollectDrawMesh(gameTime, size, context.Transform, context.Batch);
    }

    /// <summary>在主线程检查缓存并提交固定输入；自定义动态图标需覆写以收集自己的计算。</summary>
    protected virtual void CollectDrawMesh(GameTime gameTime, Vector2 size, Matrix transform, PathMeshPreparationBatch batch)
    {
        if (Icon is null && _path is null) return;
        var key = GetMeshKey(size, LinearPart(transform));
        if (_mesh is not null && _meshKey == key) return;
        batch.Add(() => CompileMesh(key), mesh =>
        {
            _mesh = mesh;
            _meshKey = key;
        });
    }

    /// <inheritdoc/>
    protected override void Draw(GameTime gameTime, SpriteBatch spriteBatch)
    {
        base.Draw(gameTime, spriteBatch);
        if (DrawFromParent) return;

        var (position, size) = GetIconDrawBounds();
        if (size.X <= 0f || size.Y <= 0f) return;
        var transform = spriteBatch.transformMatrix;
        var mesh = PrepareDrawMesh(gameTime, size, transform);
        if (mesh.IsEmpty) return;
        var origin = PixelOrigin(position, transform);
        PathRenderer.Instance.DrawInUI(spriteBatch, mesh, Color.White, origin);
    }

    /// <summary>获取图标在当前界面坐标中的绘制区域。</summary>
    protected virtual (Vector2 Position, Vector2 Size) GetIconDrawBounds() => (InnerBounds.Position, InnerBounds.Size);

    /// <summary>按绘制时的状态准备图标网格。</summary>
    protected virtual PathMesh PrepareDrawMesh(GameTime gameTime, Vector2 size, Matrix transform) => PrepareMesh(size, transform);

    internal static Point PixelOrigin(Vector2 position, Matrix transform)
    {
        var pixel = Vector2.Transform(position, transform);
        return new Point((int)MathF.Round(pixel.X), (int)MathF.Round(pixel.Y));
    }

    internal PathMesh PrepareMesh(Vector2 size, Matrix transform)
    {
        if (size.X <= 0f || size.Y <= 0f || (Icon is null && _path is null)) return EmptyMesh;
        var key = GetMeshKey(size, LinearPart(transform));
        if (_mesh is not null && _meshKey == key) return _mesh;
        _mesh = CompileMesh(key);
        _meshKey = key;
        return _mesh;
    }

    private MeshKey GetMeshKey(Vector2 size, Matrix linear) => Icon is { } artwork
        ? new MeshKey(artwork, null, default, default, default, 0f, default, default, size, linear)
        : new MeshKey(null, _path, ViewBox, FillColor, StrokeColor, StrokeWidth, StrokeLineCap, StrokeLineJoin, size, linear);

    private static PathMesh CompileMesh(MeshKey key)
    {
        if (key.Icon is { } icon)
            return CompileLayers(icon.ViewBox, icon.Layers, key.Size, key.Linear);

        var fill = new SvgIconLayer(key.Path, key.Fill);
        SvgIconLayer[] layers = key.Stroke.A == 0
            ? [fill]
            : [fill, new SvgIconLayer(key.Path, key.Stroke, new PathStroke(key.StrokeWidth, key.Cap, key.Join))];
        return CompileLayers(key.ViewBox, layers, key.Size, key.Linear);
    }

    private static Matrix LinearPart(Matrix transform) =>
        new(transform.M11, transform.M12, 0f, 0f, transform.M21, transform.M22, 0f, 0f,
            0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f);

    internal static PathMesh CompileLayers(Vector4 viewBox, ReadOnlySpan<SvgIconLayer> layers, Vector2 size, Matrix linear,
        Matrix? pose = null)
    {
        if (linear.M11 * linear.M22 - linear.M12 * linear.M21 == 0f) return EmptyMesh;
        var viewSize = new Vector2(viewBox.Z, viewBox.W);
        var fit = Math.Min(size.X / viewSize.X, size.Y / viewSize.Y);
        if (!(fit > 0f) || !float.IsFinite(fit)) return EmptyMesh;
        var topLeft = (size - viewSize * fit) / 2f - new Vector2(viewBox.X, viewBox.Y) * fit;
        var pathTransform = Matrix.CreateScale(fit, fit, 1f) * Matrix.CreateTranslation(topLeft.X, topLeft.Y, 0f) * linear;
        if (pose is Matrix localPose) pathTransform = localPose * pathTransform;
        var width = Vector2.TransformNormal(new Vector2(size.X, 0f), linear);
        var height = Vector2.TransformNormal(new Vector2(0f, size.Y), linear);
        var min = Vector2.Min(Vector2.Min(Vector2.Zero, width), Vector2.Min(height, width + height));
        var max = Vector2.Max(Vector2.Max(Vector2.Zero, width), Vector2.Max(height, width + height));
        var bounds = new Rectangle((int)MathF.Floor(min.X), (int)MathF.Floor(min.Y),
            (int)MathF.Ceiling(max.X) - (int)MathF.Floor(min.X), (int)MathF.Ceiling(max.Y) - (int)MathF.Floor(min.Y));
        VectorPathBuilder.CheckTransform(pathTransform);
        if (bounds.Width <= 0 || bounds.Height <= 0) return new PathMesh([], [], pathTransform);
        var inverse = Matrix.Invert(pathTransform);
        var flattener = new PathFlattener(pathTransform);
        // 同次编译的图层使用同一变换，同一路径只展平一次。
        var contoursByPath = layers.Length > 1 ? new Dictionary<VectorPath, List<PathContour>>() : null;
        // 只临时保存图层网格引用；最终结果数组独立持有，不归还数组池。
        var meshes = System.Buffers.ArrayPool<PathMesh>.Shared.Rent(layers.Length);
        try
        {
            var vertexCount = 0;
            var indexCount = 0;
            for (var i = 0; i < layers.Length; i++)
            {
                var layer = layers[i];
                var end = layer.BottomColor ?? layer.Color;
                if (layer.Color.A == 0 && end.A == 0) continue;
                if (contoursByPath is null || !contoursByPath.TryGetValue(layer.Path, out var contours))
                {
                    contours = flattener.Flatten(layer.Path);
                    contoursByPath?.Add(layer.Path, contours);
                }
                var mesh = layer.Stroke is { } stroke
                    ? PathRenderer.PrepareStroke(contours, stroke, pathTransform, bounds)
                    : PathRenderer.PrepareFill(contours, layer.Path.FillRule, pathTransform, bounds);
                meshes[i] = mesh;
                vertexCount = checked(vertexCount + mesh.Vertices.Length);
                indexCount = checked(indexCount + mesh.Indices.Length);
            }

            var vertices = new VertexPositionColor[vertexCount];
            var indices = new int[indexCount];
            var vertexOffset = 0;
            var indexOffset = 0;
            for (var i = 0; i < layers.Length; i++)
            {
                var layer = layers[i];
                var end = layer.BottomColor ?? layer.Color;
                if (layer.Color.A == 0 && end.A == 0) continue;
                var mesh = meshes[i];
                var startIndex = vertexOffset;
                foreach (var vertex in mesh.Vertices)
                {
                    var color = layer.Color;
                    if (end != color)
                    {
                        var localY = Vector2.Transform(new Vector2(vertex.Position.X, vertex.Position.Y), inverse).Y;
                        color = Color.Lerp(color, end, Math.Clamp((localY - viewBox.Y) / viewBox.W, 0f, 1f));
                    }
                    vertices[vertexOffset++] = new VertexPositionColor(vertex.Position, color * (vertex.Color.A / 255f));
                }
                foreach (var index in mesh.Indices) indices[indexOffset++] = index + startIndex;
            }
            return new PathMesh(vertices, indices, pathTransform);
        }
        finally
        {
            // 清除引用，避免数组池长期持有已经失效的图层网格。
            System.Buffers.ArrayPool<PathMesh>.Shared.Return(meshes, clearArray: true);
        }
    }

    private void InvalidateIntrinsicSize()
    {
        if (FitWidth || FitHeight) MarkLayoutDirty();
    }

    private readonly record struct MeshKey(SvgIcon Icon, VectorPath Path, Vector4 ViewBox,
        Color Fill, Color Stroke, float StrokeWidth, PathLineCap Cap, PathLineJoin Join, Vector2 Size, Matrix Linear);
}
