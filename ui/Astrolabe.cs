using Godot;

namespace Prismfront;

// The two ends of the line share one small, supersampled 3D view.
// Godot skips the viewport whenever the board isn't drawing its texture.
internal sealed class Astrolabe
{
    public Texture2D Texture { get; }
    private readonly MeshInstance3D _stone, _inner, _outer;
    private Vector2 _aim;

    public Astrolabe(Node parent)
    {
        var view = new SubViewport
        {
            Size = new(160, 160), OwnWorld3D = true, TransparentBg = true, GuiDisableInput = true,
            Msaa3D = Viewport.Msaa.Msaa2X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible
        };
        parent.AddChild(view);
        view.AddChild(new Camera3D
        {
            Projection = Camera3D.ProjectionType.Orthogonal, Size = 2.24f, Position = new(0, 0, 4)
        });
        Texture = view.GetTexture();
        var shader = GD.Load<Shader>("res://ui/Astrolabe.gdshader");
        var gold = new ShaderMaterial { Shader = shader };
        var glass = new ShaderMaterial { Shader = shader };
        glass.SetShaderParameter("glass", true);

        var bead = new SphereMesh { Radius = .081f, Height = .162f, RadialSegments = 12, Rings = 8, Material = gold };
        MeshInstance3D Orbit(float radius, float width)
        {
            var band = new MeshInstance3D
            {
                Mesh = new TorusMesh
                {
                    InnerRadius = radius - width, OuterRadius = radius + width, Rings = 64, RingSegments = 12,
                    Material = gold
                }
            };
            view.AddChild(band);
            for (int sign = -1; sign <= 1; sign += 2)
                band.AddChild(new MeshInstance3D { Mesh = bead, Position = Vector3.Right * (sign * radius) });
            return band;
        }
        _inner = Orbit(.78f, .027f);
        _outer = Orbit(.96f, .044f);
        _stone = new MeshInstance3D { Mesh = Jewel(), MaterialOverride = glass };
        view.AddChild(_stone);
    }

    public void Turn(float time, float dt, Vector2 pointer)
    {
        _aim = _aim.Lerp(pointer, 1 - Mathf.Exp(-5 * dt));
        _stone.Position = Vector3.Up * (.042f * Mathf.Sin(time * 1.7f));
        _stone.Rotation = new(.12f + _aim.Y * .17f, time * .35f + _aim.X * .51f, .055f * _aim.X);
        _inner.Basis = Basis.FromEuler(new(.49f + .15f * _aim.Y, 0, .59f + .18f * Mathf.Cos(time * .54f)))
            * new Basis(Vector3.Up, time * .48f);
        _outer.Basis = Basis.FromEuler(new(1.07f + .24f * Mathf.Sin(.61f * time), 0, -.72f + .22f * _aim.X))
            * new Basis(Vector3.Up, -time * .32f);
    }

    private static ArrayMesh Jewel()
    {
        // Offset the two octagons by half a facet to cut a band of triangular faces.
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        static Vector3 Ring(float i, float y) =>
            new(.37f * Mathf.Sin(i * Mathf.Tau / 8), y, .37f * Mathf.Cos(i * Mathf.Tau / 8));
        void Facet(Vector3 a, Vector3 b, Vector3 c)
        {
            mesh.SetNormal((c - a).Cross(b - a).Normalized());
            mesh.SetUV(Vector2.Zero);
            mesh.AddVertex(a);
            mesh.SetUV(Vector2.Right);
            mesh.AddVertex(b);
            mesh.SetUV(Vector2.Down);
            mesh.AddVertex(c);
        }
        for (int i = 0; i < 8; i++)
        {
            var a = Ring(i, .12f);
            var b = Ring(i + 1, .12f);
            var c = Ring(i + .5f, -.12f);
            var d = Ring(i + 1.5f, -.12f);
            Facet(Vector3.Up * .71f, b, a);
            Facet(a, b, c);
            Facet(b, d, c);
            Facet(Vector3.Down * .71f, c, d);
        }
        return mesh.Commit();
    }
}
