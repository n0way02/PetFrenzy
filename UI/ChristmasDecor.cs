using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace PetFrenzy.UI;

/// <summary>
/// Lightweight, zero-allocation festive Christmas UI decorations for PetFrenzy:
/// drifting snowflakes, twinkling fairy-light garlands, and snowy card caps + icicles + holly!
/// </summary>
public static class ChristmasDecor
{
    public static bool IsChristmasEventActive { get; } = true;

    private static readonly Vector4[] BulbColors =
    [
        new(0.98f, 0.24f, 0.28f, 1f), // Festive Red
        new(1.00f, 0.86f, 0.22f, 1f), // Warm Gold
        new(0.24f, 0.86f, 0.46f, 1f), // Holly Green
        new(0.38f, 0.86f, 1.00f, 1f), // Frost Cyan
    ];

    /// <summary>
    /// Draws gentle, deterministic falling snowflakes across a window rect (0 allocations).
    /// </summary>
    public static void DrawSnowfall(ImDrawListPtr dl, Vector2 winMin, Vector2 winSize, float timeSec, int count = 36)
    {
        if (!IsChristmasEventActive || winSize.X < 60f || winSize.Y < 60f) return;

        for (var i = 0; i < count; i++)
        {
            // Deterministic pseudo-random seeds per flake
            var seed1 = MathF.Sin(i * 12.9898f + 1.23f) * 43758.5453f;
            var frac1 = seed1 - MathF.Floor(seed1);
            var seed2 = MathF.Sin(i * 78.233f + 4.56f) * 24634.6345f;
            var frac2 = seed2 - MathF.Floor(seed2);

            var speed = 16f + frac1 * 24f;
            var yNorm = ((frac2 + (timeSec * speed) / MathF.Max(120f, winSize.Y)) % 1f);
            var drift = MathF.Sin(timeSec * (0.9f + frac1 * 1.1f) + i * 1.7f) * (10f + frac2 * 14f);
            var x = winMin.X + ((frac1 * winSize.X + drift) % winSize.X + winSize.X) % winSize.X;
            var y = winMin.Y + yNorm * winSize.Y;

            var radius = 1.4f + (i % 3) * 0.85f;
            var alpha = 0.28f + (i % 4) * 0.14f;
            var col = Theme.Rgba(0.94f, 0.98f, 1.00f, alpha);
            var p = new Vector2(x, y);

            dl.AddCircleFilled(p, radius, col, 8);
            if (i % 5 == 0)
            {
                // Tiny crisp 4-point snowflake sparkle
                var arm = radius * 1.9f;
                dl.AddLine(p + new Vector2(-arm, 0), p + new Vector2(arm, 0), col, 1.0f);
                dl.AddLine(p + new Vector2(0, -arm), p + new Vector2(0, arm), col, 1.0f);
            }
        }
    }

    /// <summary>
    /// Draws a festive string of twinkling Christmas fairy lights along the top edge of a banner/window.
    /// </summary>
    public static void DrawFairyLightsGarland(ImDrawListPtr dl, Vector2 start, float width, float timeSec)
    {
        if (!IsChristmasEventActive || width < 80f) return;

        var bulbCount = Math.Clamp((int)(width / 34f), 6, 26);
        var step = width / bulbCount;
        var cordCol = Theme.Rgba(0.08f, 0.28f, 0.16f, 0.90f);

        Vector2 prev = start;
        for (var i = 0; i <= bulbCount; i++)
        {
            var x = start.X + i * step;
            var sag = MathF.Sin((i / (float)bulbCount) * MathF.PI * 3f);
            var y = start.Y + 4f + MathF.Abs(sag) * 6f;
            var cur = new Vector2(x, y);
            if (i > 0) dl.AddLine(prev, cur, cordCol, 1.6f);
            prev = cur;

            if (i > 0 && i < bulbCount)
            {
                var c = BulbColors[i % BulbColors.Length];
                var twinkle = 0.55f + 0.45f * MathF.Sin(timeSec * 3.4f + i * 1.15f);
                var bulbPos = cur + new Vector2(0, 3.5f);
                // Soft outer glow
                dl.AddCircleFilled(bulbPos, 6.2f * twinkle, Theme.Rgba(c.X, c.Y, c.Z, 0.22f * twinkle), 12);
                // Crisp glowing bulb
                dl.AddCircleFilled(bulbPos, 2.8f, Theme.Rgba(c.X, c.Y, c.Z, 0.78f + 0.22f * twinkle), 10);
                dl.AddCircleFilled(bulbPos + new Vector2(-0.7f, -0.7f), 0.9f, Theme.Rgba(1f, 1f, 1f, 0.75f * twinkle), 6);
            }
        }
    }

    /// <summary>
    /// Draws Character Select+ inspired fluffy snow mounds, hanging icicles, and a cute Christmas holly sprig on UiCards!
    /// </summary>
    public static void DrawCardSnowCap(ImDrawListPtr dl, Vector2 cardMin, Vector2 cardMax, float scale)
    {
        if (!IsChristmasEventActive) return;
        var w = cardMax.X - cardMin.X;
        if (w < 80f) return;

        var snowWhite = Theme.Rgba(0.95f, 0.98f, 1.00f, 0.92f);
        var snowShadow = Theme.Rgba(0.76f, 0.88f, 0.98f, 0.75f);
        var iceCol = Theme.Rgba(0.84f, 0.94f, 1.00f, 0.72f);

        // 1) Fluffy snow mound perched on the top-left corner of the card!
        var baseL = cardMin + new Vector2(6f * scale, 1f * scale);
        dl.AddRectFilled(baseL + new Vector2(-1f * scale, -5f * scale), baseL + new Vector2(33f * scale, 3f * scale), snowShadow, 4f * scale);
        dl.AddCircleFilled(baseL + new Vector2(8f * scale, -3.5f * scale), 6.5f * scale, snowWhite, 12);
        dl.AddCircleFilled(baseL + new Vector2(18f * scale, -4.5f * scale), 7.5f * scale, snowWhite, 12);
        dl.AddCircleFilled(baseL + new Vector2(28f * scale, -2.5f * scale), 5.2f * scale, snowWhite, 10);
        // Little snow drip down the left edge
        dl.AddTriangleFilled(
            cardMin + new Vector2(1f * scale, 2f * scale),
            cardMin + new Vector2(6f * scale, 2f * scale),
            cardMin + new Vector2(2.5f * scale, 15f * scale),
            snowWhite);

        // 2) Subtle frosted snow rim & delicate icicles hanging off the top border
        dl.AddLine(cardMin + new Vector2(36f * scale, 0.5f * scale), new Vector2(cardMax.X - 24f * scale, cardMin.Y + 0.5f * scale), Theme.Rgba(0.90f, 0.96f, 1.00f, 0.45f), 2.0f * scale);
        var icicleCount = Math.Clamp((int)(w / 82f), 2, 6);
        for (var i = 0; i < icicleCount; i++)
        {
            var ix = cardMin.X + 46f * scale + i * ((w - 86f * scale) / Math.Max(1, icicleCount - 1));
            var ih = (5.5f + (i % 2) * 3.5f) * scale;
            dl.AddTriangleFilled(
                new Vector2(ix - 2.2f * scale, cardMin.Y + 1f * scale),
                new Vector2(ix + 2.2f * scale, cardMin.Y + 1f * scale),
                new Vector2(ix, cardMin.Y + 1f * scale + ih),
                iceCol);
        }

        // 3) Cute miniature Christmas Holly sprig on the top-right corner!
        var holly = new Vector2(cardMax.X - 14f * scale, cardMin.Y + 2f * scale);
        var leafGreen = Theme.Rgba(0.14f, 0.68f, 0.34f, 0.95f);
        var berryRed = Theme.Rgba(0.95f, 0.18f, 0.24f, 0.98f);
        dl.AddTriangleFilled(holly, holly + new Vector2(-10f * scale, -4.5f * scale), holly + new Vector2(-6f * scale, 3.5f * scale), leafGreen);
        dl.AddTriangleFilled(holly, holly + new Vector2(10f * scale, -3.5f * scale), holly + new Vector2(6f * scale, 4.0f * scale), leafGreen);
        dl.AddCircleFilled(holly + new Vector2(-1.8f * scale, 0.5f * scale), 2.4f * scale, berryRed, 8);
        dl.AddCircleFilled(holly + new Vector2(2.2f * scale, 1.0f * scale), 2.4f * scale, berryRed, 8);
        dl.AddCircleFilled(holly + new Vector2(0.2f * scale, -2.0f * scale), 2.2f * scale, berryRed, 8);
    }
}
