using ReLogic.Content;

namespace SilkyUIFramework.UserInterfaces;

/// <summary>在原画坐标中逐层合成鹈鹕与日出云海。</summary>
internal sealed class PelicanFlightScene
{
    private const int SceneWidth = 1600;
    private const int SceneHeight = 900;
    private const string AssetDirectory = "SilkyUIFramework/Assets/Images/PelicanFlight/";

    // 原 SVG 的颗粒滤镜输出固定透明度的黑色。柔光合成等于在原色与原色平方之间插值。
    private static readonly BlendState _filmBlend = new()
    {
        ColorSourceBlend = Blend.DestinationColor,
        ColorDestinationBlend = Blend.InverseSourceAlpha,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
    };

    private readonly struct Layer(string name, Vector2 position, float scale = 1f)
    {
        private readonly Asset<Texture2D> _texture = ModContent.Request<Texture2D>(AssetDirectory + name, AssetRequestMode.ImmediateLoad);

        public int TextureWidth => _texture.Value.Width;

        public void Draw(SpriteBatch batch, Vector2 offset = default, Color? tint = null) =>
            batch.Draw(_texture.Value, position + offset, null, tint ?? Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
    }

    private readonly Layer _sky = new("Sky", Vector2.Zero);
    private readonly Layer _cirrus = new("Cirrus", new(-40f, -10f));
    private readonly Layer _horizon = new("Horizon", new(0f, 128f));
    private readonly Layer _distantBirds = new("DistantBirds", new(145f, 415f), 0.5f);
    private readonly Layer _middleClouds = new("MiddleClouds", new(0f, 500f));
    private readonly Layer _frontClouds = new("FrontClouds", new(0f, 730f));
    private readonly Layer _feet = new("Feet", new(458f, 511f), 0.5f);
    private readonly Layer _tail = new("Tail", new(396f, 460f), 0.5f);
    private readonly Layer _body = new("Body", new(465f, 366f), 0.5f);
    private readonly Layer _shoulder = new("Shoulder", new(702f, 415f), 0.5f);
    private readonly Layer _wingArm = new("WingArm", new(-60f, -76f), 0.5f);
    private readonly Layer _wingHand = new("WingHand", new(173f, -64f), 0.5f);
    private readonly Layer _farWingArm = new("FarWingArm", new(-60f, -76f), 0.5f);
    private readonly Layer _farWingHand = new("FarWingHand", new(173f, -64f), 0.5f);
    private readonly Layer _vignette = new("Vignette", Vector2.Zero);

    private double _seconds;

    public void Draw(GameTime gameTime, SpriteBatch batch, Vector2 position, Vector2 size)
    {
        var scale = Math.Min(size.X / SceneWidth, size.Y / SceneHeight);
        if (scale <= 0f) return;
        var imageSize = new Vector2(SceneWidth, SceneHeight) * scale;
        var origin = position + (size - imageSize) / 2f;
        var device = batch.GraphicsDevice;
        var transform = batch.transformMatrix;
        var bindings = device.GetRenderTargets();
        var viewport = device.Viewport;
        var scissor = device.ScissorRectangle;
        var pool = SilkyUISystem.ServiceProvider.GetRequiredService<RenderTargetPool>();
        var target = pool.Rent(SceneWidth, SceneHeight);
        batch.End();
        try
        {
            try
            {
                device.SetRenderTarget(target);
                DrawLayers(batch, _seconds);
            }
            finally
            {
                device.RestoreRenderTargets(bindings);
                device.Viewport = viewport;
                device.ScissorRectangle = scissor;
            }

            batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, null,
                SilkyUI.ScissorRasterizerState, null, transform);
            batch.Draw(target, origin, null, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            batch.End();

            batch.Begin(SpriteSortMode.Deferred, _filmBlend, SamplerState.LinearClamp, null,
                SilkyUI.ScissorRasterizerState, null, transform);
            batch.Draw(target, origin, null, Color.White * (0.54f * 0.26f), 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            batch.End();
        }
        finally
        {
            pool.Return(target);
            batch.Begin(SpriteSortMode.Deferred, null, null, null, SilkyUI.ScissorRasterizerState, null, transform);
        }

        if (Main.instance.IsActive)
            _seconds += Math.Min(0.07, gameTime.ElapsedGameTime.TotalSeconds);
    }

    private void DrawLayers(SpriteBatch batch, double time)
    {
        var phrase = time % 22.4;
        var phase = Math.Tau * phrase / 2.24 + 0.16;
        var glide = Smooth(6.5, 9.2, phrase) * (1 - Smooth(16.9, 19.8, phrase));
        var effort = 1 - 0.88 * glide;
        var air = 0.022 * Math.Sin(Math.Tau * time / 12.1);
        var nearPitch = 0.45 + 0.30 * effort * Stroke(phase) + air;
        var farPitch = -0.462 + 0.28 * effort * Stroke(phase - 0.16) - air;
        var flex = effort * Math.Cos(phase - 0.34);
        var driftX = 26 * Math.Sin(Math.Tau * time / 26.4) + 6 * Math.Sin(Math.Tau * time / 9.7);
        var driftY = 16 * Math.Sin(Math.Tau * time / 12.1) + 6.5 * effort * Math.Sin(phase - 1.16);
        var bank = 3.7 * Math.Sin(Math.Tau * time / 17.7 - 0.29) + 0.86 * effort * Math.Sin(phase - 0.60);
        var flight = RotateAt(bank, new(765f, 459f)) * Matrix.CreateTranslation(Round(driftX), Round(driftY), 0f);

        Begin(Matrix.Identity);
        _sky.Draw(batch);
        _cirrus.Draw(batch, new(Round(-29 * Math.Sin(time * 0.071)), Round(4 * Math.Sin(time * 0.086))));
        _horizon.Draw(batch);
        _distantBirds.Draw(batch, new(Round(35 * Math.Sin(time * 0.095)), Round(4.5 * Math.Sin(time * 0.40))));
        DrawClouds(_middleClouds, 7 + time * 17.1);
        batch.End();

        var farWing = WingMatrix(-0.86 + 0.099 * farPitch * farPitch - 0.014 * flex, farPitch,
            -0.831, 0.147 - 0.052 * flex, new(774f, 446f)) * flight;
        DrawWing(_farWingArm, _farWingHand, farWing, 0.8 + 3.9 * effort * Math.Sin(phase - 1.04), 0.997 + 0.026 * flex, Color.White * 0.98f);

        Begin(flight);
        _feet.Draw(batch);
        batch.End();

        Begin(RotateAt(1.9 * Math.Sin(Math.Tau * time / 7.1) + 1.3 * flex, new(552f, 500f)) * flight);
        _tail.Draw(batch);
        batch.End();

        Begin(flight);
        _body.Draw(batch);
        batch.End();

        var nearWing = WingMatrix(-0.844 + 0.099 * nearPitch * nearPitch + 0.016 * flex, nearPitch,
            -0.968, -0.147 + 0.051 * flex, new(761f, 478f)) * flight;
        DrawWing(_wingArm, _wingHand, nearWing, -1.1 + 4.35 * effort * Math.Sin(phase - 0.83), 0.995 + 0.031 * flex, Color.White);

        Begin(flight);
        _shoulder.Draw(batch);
        batch.End();

        Begin(Matrix.Identity);
        DrawClouds(_frontClouds, 14 + time * 37.4);
        _vignette.Draw(batch);
        batch.End();

        void Begin(Matrix matrix) => batch.Begin(SpriteSortMode.Deferred, null, SamplerState.LinearClamp, null,
            RasterizerState.CullNone, null, matrix);

        void DrawClouds(Layer clouds, double distance)
        {
            var period = clouds.TextureWidth;
            var x = Round(-(distance % period));
            clouds.Draw(batch, new(x, 0f));
            clouds.Draw(batch, new(x + period, 0f));
        }

        void DrawWing(Layer arm, Layer hand, Matrix wing, double angle, double span, Color tint)
        {
            var wrist = Matrix.CreateTranslation(-225f, 34f, 0f) * Matrix.CreateScale(Round(span), 1f, 1f) *
                Matrix.CreateRotationZ(MathHelper.ToRadians(Round(angle))) * Matrix.CreateTranslation(225f, -34f, 0f);
            Begin(wrist * wing);
            hand.Draw(batch, tint: tint);
            batch.End();
            Begin(wing);
            arm.Draw(batch, tint: tint);
            batch.End();
        }
    }

    private static Matrix WingMatrix(double a, double b, double c, double d, Vector2 origin) =>
        new(Round(a), Round(b), 0f, 0f, Round(c), Round(d), 0f, 0f, 0f, 0f, 1f, 0f, origin.X, origin.Y, 0f, 1f);

    private static Matrix RotateAt(double angle, Vector2 center) =>
        Matrix.CreateTranslation(-center.X, -center.Y, 0f) * Matrix.CreateRotationZ(MathHelper.ToRadians(Round(angle))) *
        Matrix.CreateTranslation(center.X, center.Y, 0f);

    private static float Round(double value) => (float)(Math.Floor(value * 100 + 0.5) / 100);

    private static double Stroke(double angle) => Math.Sin(angle) + 0.13 * Math.Sin(2 * angle - 0.64);

    private static double Smooth(double from, double to, double value)
    {
        var progress = Math.Clamp((value - from) / (to - from), 0, 1);
        return progress * progress * (3 - 2 * progress);
    }
}
