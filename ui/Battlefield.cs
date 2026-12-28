using Godot;

namespace Prismfront;

public partial class Front
{
    private TextureRect _valley = null!, _observatory = null!;
    private Texture2D _socket = null!;
    private Astrolabe? _astrolabe;
    private const float FullSocket = 116;
    private static Vector2 AxisEnd(int sign) => new(800 + sign * 740, AxisY);

    private Rect2 AstrolabeBox(int sign)
    {
        float size = FullSocket;
        if (sign < 0)
        {
            // Count only visible portraits. A hero awaiting their debut takes no space.
            var zones = View["zones"]!;
            int count = Math.Max(zones["p0:fountain"]!.AsArray().Count, zones["p1:fountain"]!.AsArray().Count);
            if (count >= 3) size = 24;
            else if (DeploymentStage || count == 2) size = 36;
        }
        return Center(AxisEnd(sign), Vector2.One * size);
    }

    private void SetupBattlefield()
    {
        TextureRect Background(string image, string shader)
        {
            var layer = new TextureRect
            {
                Texture = GD.Load<Texture2D>("res://assets/" + image),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = ScreenRect.Size,
                Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://ui/" + shader) },
                ShowBehindParent = true, MouseFilter = MouseFilterEnum.Ignore, Visible = false
            };
            AddChild(layer);
            return layer;
        }
        _valley = Background("arena.png", "Twilight.gdshader");
        _observatory = Background("observatory.webp", "Observatory.gdshader");
        ((ShaderMaterial)_observatory.Material).SetShaderParameter("axis_y", AxisY / ScreenRect.Size.Y);
        _socket = GD.Load<Texture2D>("res://assets/astrolabe-socket.webp");
    }

    private void UpdateBattlefield(float dt)
    {
        bool match = _page == Page.Match;
        bool board = match && !_handover && View["draft"] == null;
        _valley.Visible = match && !board;
        _observatory.Visible = board && !StoryBattle;
        if (!board) return;

        _astrolabe ??= new(this);
        _astrolabe.Turn(_clock, dt, _prismTarget);
    }

    private void DrawAstrolabes()
    {
        if (_astrolabe == null) return;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var socket = AstrolabeBox(sign);
            var center = socket.GetCenter();
            float size = socket.Size.X;
            Glow(center, size * 1.6f, size * 1.6f, Shadow);
            DrawTextureRect(_socket, Offset(socket, 0, 3), false, Shadow);
            DrawTextureRect(_socket, socket, false, new Color("dadbdf"));
            if (size < FullSocket)
            {
                Diamond(center, size / 6, Ally, Ivory, 1.55f);
                continue;
            }
            Glow(center, 84, 84, Alpha(Ally, .32f + .1f * Mathf.Sin(1.7f * _clock)));
            DrawSetTransform(center, 0, new(sign, 1));
            var glass = Center(Vector2.Zero, new(92, 92));
            DrawTextureRect(_astrolabe.Texture, Offset(glass, 0, 4), false, Alpha(Shadow, .82f));
            DrawTextureRect(_astrolabe.Texture, glass, false);
            DrawSetTransformMatrix(Transform2D.Identity);
        }
    }
}
