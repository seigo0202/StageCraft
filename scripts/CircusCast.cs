using Godot;

internal static class CircusCast
{
    private static readonly string[] Names = { "ゾウ", "ライオン", "アシカ", "ウマ" };

    // 透過部分を省いた領域。各ポーズの足元を基準に位置を揃える。
    private static readonly Rect2[,] Frames =
    {
        { new(54, 99, 317, 372), new(450, 74, 280, 397), new(842, 137, 223, 333), new(1194, 71, 268, 400) },
        { new(58, 590, 318, 364), new(447, 564, 287, 391), new(846, 624, 230, 330), new(1186, 562, 282, 393) }
    };

    internal static string Name(int actor) => Names[actor];

    internal static void Draw(CanvasItem item, Texture2D atlas, int actor, Vector2 feet, Vector2 limit, bool stride = false)
    {
        if (atlas is null)
            return;

        Rect2 idle = Frames[0, actor];
        Rect2 frame = Frames[stride ? 1 : 0, actor];
        float scale = Mathf.Min(limit.X / Mathf.Max(idle.Size.X, frame.Size.X), limit.Y / idle.Size.Y);
        Vector2 size = frame.Size * scale;
        var bounds = new Rect2(feet - new Vector2(size.X / 2, size.Y), size);
        item.DrawTextureRectRegion(atlas, bounds, frame);
    }
}
