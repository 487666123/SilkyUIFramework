using SilkyUIFramework.Graphics2D.Paths;
using SilkyUIFramework.Graphics2D.Rectangles;

namespace SilkyUIFramework.Graphics2D;

internal static class GraphicsWarmup
{
    /// <summary>在主线程提交屏幕外图元，预热图形工具的全部 pass；调用时不能有进行中的批次。</summary>
    internal static void WarmUp(ReLogic.Content.AssetRepository assets)
    {
        var device = Main.graphics.GraphicsDevice;
        var viewport = device.Viewport;
        var position = new Vector2(viewport.Width + 32f, viewport.Height + 32f);
        var size = new Vector2(12f);
        var radii = new Vector4(4f);
        var vertexBuffers = device.GetVertexBuffers();
        var indexBuffer = device.Indices;
        var textures = new[] { device.Textures[0], device.Textures[1], device.Textures[2] };
        var samplers = new[] { device.SamplerStates[0], device.SamplerStates[1], device.SamplerStates[2] };
        var resumePass = Main.spriteBatch.spriteEffectPass;
        using var source = new Texture2D(device, 1, 1);
        source.SetData([Color.White]);
        var pathRenderer = PathRenderer.Instance;
        var projection = Matrix.CreateOrthographicOffCenter(0, viewport.Width, viewport.Height, 0, 0, 1);

        try
        {
            var renderer = new RectangleRenderer(device, ModAsset.RectangleEffect.Value, resumePass);
            renderer.DrawFill(position, size, radii, Color.White, Matrix.Identity);
            renderer.DrawBordered(position, size, radii, Color.White, 2f, Color.Gray, Matrix.Identity);
            renderer.DrawTexture(source, position, size, Vector2.Zero, Vector2.One, radii, Color.White, Matrix.Identity);
            renderer.DrawShadow(position, size, radii, Color.Black, 2f, Matrix.Identity);
            renderer.DrawBordered(position, size, radii, Color.White, new Vector4(2f), Color.Gray, Matrix.Identity);
            renderer.DrawBordered(position, size, radii, Color.White, new Vector4(2f),
                Color.Red, Color.Green, Color.Blue, Color.White, Matrix.Identity);

            SDFRectangle.DrawWithBorder(position, size, radii, Color.White, 2f, Color.Gray, Matrix.Identity);
            SDFRectangle.DrawWithoutBorder(position, size, radii, Color.White, Matrix.Identity);
            SDFRectangle.DrawTexture(source, position, size, Vector2.Zero, Vector2.One, radii, Color.White, Matrix.Identity);
            SDFRectangle.DrawShadow(position, size, radii, Color.Black, 2f, Matrix.Identity);

            SDFGraphics.HasBorderCross(position, size, 2f, Color.White, 1f, Color.Gray, Matrix.Identity);
            SDFGraphics.HasBorderRound(position, 12f, Color.White, 1f, Color.Gray, Matrix.Identity);
            SDFGraphics.NoBorderRound(position, 12f, Color.White, Matrix.Identity);
            SDFGraphics.HasBorderLine(position, position + size, 2f, Color.White, 1f, Color.Gray, Matrix.Identity);
            SDFGraphics.NoBorderLine(position, position + size, 2f, Color.White, Matrix.Identity);

            var vertices = new[]
            {
                new VertexPositionColor(new Vector3(position, 0), Color.White),
                new VertexPositionColor(new Vector3(position + new Vector2(size.X, 0), 0), Color.White),
                new VertexPositionColor(new Vector3(position + size, 0), Color.White)
            };
            var mesh = new PathMesh(vertices, [0, 1, 2]);
            pathRenderer.Draw(mesh, Color.White, resumePass: resumePass);
            pathRenderer.DrawGradient(mesh, PathGradient.Linear(position, position + size,
                [Color.White, Color.Black]), resumePass: resumePass);
            pathRenderer.DrawGradient(mesh, PathGradient.Linear(position, position + size,
                [Color.White, Color.Gray, Color.Black]), resumePass: resumePass);

            var colorEffect = assets.Request<Effect>("Graphics2D/ColorBlock", ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
            colorEffect.Parameters["MatrixTransform"].SetValue(projection);
            foreach (var pass in colorEffect.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.DrawUserPrimitives(PrimitiveType.TriangleList, vertices, 0, 1);
            }

            // 模糊和遮罩只提供像素着色器，先绑定带纹理坐标的顶点着色器。
            var texturedVertices = new[]
            {
                new VertexPositionColorTexture(new Vector3(position, 0), Color.White, Vector2.Zero),
                new VertexPositionColorTexture(new Vector3(position + new Vector2(size.X, 0), 0), Color.White, Vector2.UnitX),
                new VertexPositionColorTexture(new Vector3(position + size, 0), Color.White, Vector2.One)
            };
            var blur = ModAsset.BlurEffect.Value;
            blur.Parameters["uPixelSize"].SetValue(Vector2.One);
            blur.Parameters["uBlurRadius"].SetValue(1f);
            var mask = assets.Request<Effect>("Graphics2D/Mask", ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
            foreach (var effect in new[] { blur, mask })
            {
                foreach (var pass in effect.CurrentTechnique.Passes)
                {
                    resumePass.Apply();
                    pass.Apply();
                    device.Textures[0] = source;
                    device.Textures[1] = source;
                    device.Textures[2] = source;
                    device.DrawUserPrimitives(PrimitiveType.TriangleList, texturedVertices, 0, 1);
                }
            }
        }
        finally
        {
            resumePass.Apply();
            for (var i = 0; i < textures.Length; i++)
            {
                device.Textures[i] = textures[i];
                device.SamplerStates[i] = samplers[i];
            }
            device.SetVertexBuffers(vertexBuffers);
            device.Indices = indexBuffer;
        }
    }
}
