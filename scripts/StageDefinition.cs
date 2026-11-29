// ステージごとの地形、スタート、ゴール、配置範囲を定義する。

using Godot;

[GlobalClass]
public partial class StageDefinition : Resource
{
    [Export] public string DisplayName { get; set; } = "";
    [Export] public string Description { get; set; } = "";
    [Export] public Texture2D TheaterBackdrop { get; set; }
    [Export] public Godot.Collections.Array<Rect2> Platforms { get; set; } = new();
    [Export] public Godot.Collections.Array<Rect2> Spikes { get; set; } = new();
    [Export] public Rect2 StartArea { get; set; }
    [Export] public Vector2[] SpawnPoints { get; set; } = System.Array.Empty<Vector2>();
    [Export] public Rect2 Goal { get; set; }
    [Export] public Rect2 BuildArea { get; set; }
    [Export] public Vector2 InitialCursor { get; set; }
    [Export] public Godot.Collections.Array<Rect2> ProtectedAreas { get; set; } = new();
}
