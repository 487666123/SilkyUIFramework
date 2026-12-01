using SilkyUIFramework.Graphics2D.Paths;

namespace SilkyUIFramework.UserInterfaces;

public sealed partial class VectorPathDemoUI
{
    private sealed class GalleryIcon : SUISvgIcon
    {
        private VectorPathDemoIcons.Icon _artwork;
        private IconPart[] _parts = [];
        private GalleryBox _drawBounds;
        private Vector2 _meshSize;
        private Matrix _meshTransform;
        private PathMesh _drawMesh;

        public void SetArtwork(VectorPathDemoIcons.Icon artwork, GalleryBox drawBounds)
        {
            _drawBounds = drawBounds;
            if (_artwork == artwork) return;
            _artwork = artwork;
            Icon = artwork?.Artwork;
            _parts = artwork is null ? [] : artwork.Parts.Select(part => new IconPart(part)).ToArray();
            _drawMesh = null;
        }

        public void HideArtwork() => _drawBounds = default;

        protected override (Vector2 Position, Vector2 Size) GetIconDrawBounds() => (_drawBounds.Position, _drawBounds.Size);

        protected override void CollectDrawMesh(GameTime gameTime, Vector2 size, Matrix transform, PathMeshPreparationBatch batch)
        {
            if (_artwork is null) return;
            var linear = GetLinear(transform);
            var geometryChanged = _meshSize != size || _meshTransform != linear;
            var seconds = gameTime.TotalGameTime.TotalSeconds + _artwork.Phase;
            if (!geometryChanged && _drawMesh is not null && !_parts.Any(part => part.NeedsPrepare(seconds))) return;

            // 工作线程只修改本次请求独占的部件副本，不能读取或修改控件。
            var icon = Icon;
            var parts = _parts.Select(part => part.Copy()).ToArray();
            batch.Add(() => BuildMesh(icon, parts, size, linear, seconds, geometryChanged), mesh =>
            {
                _parts = parts;
                _drawMesh = mesh;
                _meshSize = size;
                _meshTransform = linear;
            });
        }

        private static Matrix GetLinear(Matrix transform) =>
            new(transform.M11, transform.M12, 0f, 0f, transform.M21, transform.M22, 0f, 0f,
                0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f);

        protected override PathMesh PrepareDrawMesh(GameTime gameTime, Vector2 size, Matrix transform)
        {
            var linear = GetLinear(transform);
            var geometryChanged = _meshSize != size || _meshTransform != linear;
            var seconds = gameTime.TotalGameTime.TotalSeconds + _artwork.Phase;
            if (geometryChanged || _drawMesh is null || _parts.Any(part => part.NeedsPrepare(seconds)))
            {
                _drawMesh = BuildMesh(Icon, _parts, size, linear, seconds, geometryChanged);
                _meshSize = size;
                _meshTransform = linear;
            }
            return _drawMesh;
        }

        private static PathMesh BuildMesh(SvgIcon icon, IconPart[] parts, Vector2 size, Matrix linear,
            double seconds, bool geometryChanged)
        {
            var vertexCount = 0;
            var indexCount = 0;
            foreach (var part in parts)
            {
                part.Prepare(icon, size, linear, seconds, geometryChanged);
                vertexCount = checked(vertexCount + part.Mesh.Vertices.Length);
                indexCount = checked(indexCount + part.Mesh.Indices.Length);
            }

            var vertices = new VertexPositionColor[vertexCount];
            var indices = new int[indexCount];
            var vertexOffset = 0;
            var indexOffset = 0;
            foreach (var part in parts)
            {
                var mesh = part.Mesh;
                mesh.Vertices.CopyTo(vertices.AsSpan(vertexOffset));
                foreach (var index in mesh.Indices) indices[indexOffset++] = index + vertexOffset;
                vertexOffset += mesh.Vertices.Length;
            }
            return new PathMesh(vertices, indices);
        }
    }

    private sealed class IconPart(VectorPathDemoIcons.Part part)
    {
        private readonly VectorPathDemoIcons.Part _part = part;
        private PathMesh _restMesh;
        private PathMesh _endMesh;
        private float _progress;

        public PathMesh Mesh { get; private set; }

        public IconPart Copy() => (IconPart)MemberwiseClone();

        public bool NeedsPrepare(double seconds) => Mesh is null || GetProgress(seconds) != _progress;

        private float GetProgress(double seconds)
        {
            var motion = _part.Motion;
            var progress = motion.IsMoving || _part.BuildLayers is not null
                ? MotionProgress(seconds - motion.Delay, motion.Repeat)
                : 0f;
            return motion.Repeat && progress == 1f ? 0f : progress;
        }

        public void Prepare(SvgIcon icon, Vector2 size, Matrix transform, double seconds, bool geometryChanged)
        {
            var progress = GetProgress(seconds);
            if (!geometryChanged && Mesh is not null && progress == _progress) return;

            if (geometryChanged)
            {
                _restMesh = null;
                _endMesh = null;
            }
            // 只准备当前姿势，静止和结束网格在首次绘制对应姿势时生成。
            Mesh = progress switch
            {
                0f => _restMesh ??= PrepareMesh(icon, size, transform, progress),
                1f => _endMesh ??= PrepareMesh(icon, size, transform, progress),
                _ => PrepareMesh(icon, size, transform, progress),
            };
            _progress = progress;
        }

        private PathMesh PrepareMesh(SvgIcon icon, Vector2 size, Matrix transform, float progress)
        {
            var motion = _part.Motion;
            var deformation = Matrix.CreateScale(1f + motion.ScaleDelta.X * progress, 1f + motion.ScaleDelta.Y * progress, 1f);
            if (motion.PageFlip)
            {
                // 书脊固定。纸页转到侧面时投影收窄，翻过书脊后宽度变为负数。
                var angle = MathHelper.Pi * progress;
                deformation.M11 = MathF.Cos(angle);
                deformation.M12 = -0.28f * MathF.Sin(angle);
                if (MathF.Abs(deformation.M11) < 0.01f) return new PathMesh([], []);
            }
            var pose = progress == 0f ? Matrix.Identity :
                Matrix.CreateTranslation(-motion.Pivot.X, -motion.Pivot.Y, 0f) * deformation *
                Matrix.CreateRotationZ(motion.Angle * progress) *
                Matrix.CreateTranslation(motion.Pivot.X + motion.Shift.X * progress, motion.Pivot.Y + motion.Shift.Y * progress, 0f);
            if (progress != 0f && _part.BuildLayers is { } buildLayers)
                return SUISvgIcon.CompileLayers(icon.ViewBox, buildLayers(progress), size, transform, pose);

            return SUISvgIcon.CompileLayers(icon.ViewBox, icon.Layers.Slice(_part.FirstLayer, _part.LayerCount), size, transform, pose);
        }
    }

    private static float MotionProgress(double seconds, bool repeat)
    {
        const double duration = 0.46d;
        const double returnStart = 1.06d;
        const double period = 2.45d;
        var time = seconds % period;
        if (time < 0d) time += period;
        if (time < duration) return EaseMotion((float)(time / duration));
        if (repeat || time < returnStart) return 1f;
        return time < returnStart + duration ? 1f - EaseMotion((float)((time - returnStart) / duration)) : 0f;
    }

    private static float EaseMotion(float progress)
    {
        if (progress is <= 0f or >= 1f) return progress;
        var left = 0f;
        var right = 1f;
        for (var i = 0; i < 12; i++)
        {
            var t = (left + right) * 0.5f;
            var remaining = 1f - t;
            var x = 3f * remaining * t * (0.22f * remaining + 0.36f * t) + t * t * t;
            if (x < progress) left = t;
            else right = t;
        }
        var u = 1f - (left + right) * 0.5f;
        return 1f - u * u * u;
    }
}
