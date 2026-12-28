using Godot;

namespace Prismfront;

public partial class Front
{
    private Texture2D? _storyScene, _storyCast;
    private string? _storySceneName;
    private HttpRequest? _storyDownload;

    private void ReleaseStoryScene()
    {
        _storySceneName = null;
        _storyScene = null;
        _storyDownload?.CancelRequest();
        _storyDownload?.QueueFree();
        _storyDownload = null;
    }

    private void SetStoryScene(string name)
    {
        if (name == _storySceneName && (_storyScene != null || _storyDownload != null)) return;
        ReleaseStoryScene();
        _storySceneName = name;
        if (!OperatingSystem.IsBrowser())
        {
            _storyScene = GD.Load<Texture2D>($"res://assets/story/{name}.webp");
            return;
        }

        // The web export serves paintings next to the game, outside the initial pack.
        // On a slow connection keep the text and puzzle playable over the menu sky.
        string page = JavaScriptBridge.Eval("document.baseURI").AsString();
        var request = new HttpRequest { Timeout = 15, BodySizeLimit = 4 * 1024 * 1024 };
        AddChild(request);
        _storyDownload = request;
        request.RequestCompleted += (result, status, _, bytes) =>
        {
            if (_storyDownload != request) return;
            _storyDownload = null;
            request.QueueFree();
            if (result != (long)HttpRequest.Result.Success || status != 200) return;
            using var image = new Image();
            if (image.LoadWebpFromBuffer(bytes) == Error.Ok) _storyScene = ImageTexture.CreateFromImage(image);
        };
        if (request.Request(new Uri(new Uri(page), $"story/{name}.webp").AbsoluteUri) != Error.Ok)
        {
            _storyDownload = null;
            request.QueueFree();
        }
    }

    private void DrawStoryScene()
    {
        DrawTextureRect(_storyScene ?? _world.Texture, ScreenRect, false);
        if (!StoryBattle) return;
        DrawRect(ScreenRect, Alpha(Ink, .55f));
        GradientBar(new(0, 0, 1600, 175), Alpha(Ink, .96f), Alpha(Ink, 0), true);
        GradientBar(new(0, 500, 1600, 400), Alpha(Ink, 0), Alpha(Ink, .98f), true);
    }

    private CardArt SpeakerArt(string name)
    {
        if (_library.Heroes.TryGetValue(name, out var profile)) return profile.Hero.Thumbnail;
        int index = name switch
        {
            "阿穗" => 0, "谷雨" => 1, "收灯人" => 2, "守坛人" => 3,
            _ => throw new InvalidDataException($"不认识的说话人 {name}")
        };
        _storyCast ??= GD.Load<Texture2D>("res://assets/story-cast.webp");
        var size = _storyCast.GetSize() / 2;
        return new(_storyCast, new Rect2(new Vector2(index % 2, index / 2) * size, size).Grow(-4));
    }

    private void StoryPortrait(CardArt art, Rect2 box, Color tint)
    {
        float cut = box.Size.X * .15f;
        Glow(box.GetCenter(), box.Size.X * 1.65f, box.Size.Y * 1.65f, Alpha(tint, .27f));
        DrawColoredPolygon(Clipped(box.Grow(5), cut), Ink);
        Painting(art, box, cut);
        var edge = Clipped(box.Grow(3), cut);
        DrawPolyline([.. edge, edge[0]], tint, 1.8f, true);
        Diamond(box.Position + new Vector2(0, box.Size.Y), 5, tint, Ivory, 1.25f);
    }
}
