using StbImageNext;

namespace SilkyUIFramework.Elements;

/// <summary>
/// 缩放，位置这些都还没做适配，代码一共就这么多。
/// </summary>
public class GifRenderer
{
    private readonly Texture2D[] _texture2Ds;
    private readonly int[] _frameDelays;
    private double _frameTimer;
    private int _currentFrame;

    public readonly int Width;
    public readonly int Height;

    public Vector2 Size => new(Width, Height);

    private GifRenderer(Texture2D[] texture2Ds, int[] frameDelays)
    {
        _texture2Ds = texture2Ds;
        _frameDelays = frameDelays;
        _frameTimer = 0;
        _currentFrame = 0;

        Width = _texture2Ds.Max(i => i.Width);
        Height = _texture2Ds.Max(i => i.Height);
    }

    /// <summary>
    /// 提取 Gif 帧数据
    /// </summary>
    /// <param name="gifBytes">原始数据</param>
    public static GifRenderer ExtractGifFrames(byte[] gifBytes)
    {
        using var stream = new MemoryStream(gifBytes, writable: false);
        var textures = new List<Texture2D>();
        var frameDelays = new List<int>();
        try
        {
            foreach (var frame in ImageResult.AnimatedGifFramesFromStream(stream, ColorComponents.RedGreenBlueAlpha))
            {
                // 解码器会复用像素缓冲区，读取下一帧前先上传纹理。
                var texture = new Texture2D(Main.graphics.GraphicsDevice, frame.Width, frame.Height);
                textures.Add(texture);
                texture.SetData(frame.Data);

                // GIF 的最小非零帧间隔为 10 毫秒，避免全零间隔导致播放循环卡住。
                frameDelays.Add(Math.Max(10, frame.DelayInMs));
            }

            if (textures.Count == 0) throw new InvalidDataException("GIF 中没有可解码的帧。");

            return new GifRenderer(textures.ToArray(), frameDelays.ToArray());
        }
        catch
        {
            foreach (var texture in textures) texture.Dispose();
            throw;
        }
    }

    /// <summary>
    /// 更新当前帧率
    /// </summary>
    /// <param name="gameTime"></param>
    public void Update(GameTime gameTime)
    {
        // Accumulate the elapsed time
        _frameTimer += gameTime.ElapsedGameTime.TotalMilliseconds;

        // Check if it's time to change frames
        while (_frameTimer >= _frameDelays[_currentFrame])
        {
            _frameTimer -= _frameDelays[_currentFrame];
            _currentFrame = (_currentFrame + 1) % _texture2Ds.Length;
        }
    }

    /// <summary>
    /// 绘制图像
    /// </summary>
    /// <param name="spriteBatch"></param>
    public void Draw(SpriteBatch spriteBatch, Vector2 position)
    {
        var device = Main.graphics.GraphicsDevice;
        var viewportSize = new Vector2(device.Viewport.Width, device.Viewport.Height);
        spriteBatch.Draw(_texture2Ds[_currentFrame],
            position, null, Microsoft.Xna.Framework.Color.White, 0f, Size / 2, 0.5f, 0, 0f);
    }
}
