using Godot;

namespace Prismfront;

public partial class Front
{
    private void AudioControls(float centerX, float centerY)
    {
        var center = new Vector2(centerX, centerY);
        var box = Center(center, new(448, 56));
        bool battle = _page == Page.Match;
        var accent = battle ? Cyan : Gold;
        if (battle) Plate(box, Alpha(Ink, .91f), SlateEdge);
        else Panel(box, Alpha(Ink, .91f), Alpha(accent, .78f), 12);
        DrawLine(center - Vector2.Down * 18, center + Vector2.Down * 18, Alpha(accent, .45f));
        Diamond(center, 4, Ink, accent, 1.6f);
        Channel(centerX - 224, true, _audio.MusicLevel, _audio.ToggleMusic, _audio.SetMusic);
        Channel(centerX, false, _audio.EffectsLevel, _audio.ToggleEffects, _audio.SetEffects);

        void Channel(float x, bool music, int level, Action toggle, Action<int> setLevel)
        {
            var button = new Rect2(x + 8, centerY - 22, 74, 44);
            bool hover = button.HasPoint(_pointer);
            if (hover) Panel(button, Alpha(accent, .16f), default, 7);
            var icon = new Vector2(x + 32, centerY);
            var color = hover ? Ivory : level == 0 ? Mist : accent;
            if (music)
            {
                var top = icon + new Vector2(-7, -9);
                DrawLine(top, top + new Vector2(16, -3), color, 5, true);
                for (int i = 0; i < 2; i++)
                {
                    var stem = top + new Vector2(i * 15, -i * 3);
                    DrawLine(stem, stem + new Vector2(0, 18), color, 2.5f, true);
                    DrawCircle(stem + new Vector2(-3, 18), 4.6f, color, antialiased: true);
                }
            }
            else
            {
                DrawColoredPolygon([icon + new Vector2(-14, -5), icon + new Vector2(-8, -5),
                    icon + new Vector2(0, -12), icon + new Vector2(0, 12),
                    icon + new Vector2(-8, 5), icon + new Vector2(-14, 5)], color);
                for (int radius = 7; level > 0 && radius <= 13; radius += 6)
                    DrawArc(icon, radius, -.81f, .81f, 16, color, 2.4f, true);
            }
            if (level == 0)
            {
                var slash = new Vector2(13, 13);
                DrawLine(icon - slash, icon + slash, Ink, 6, true);
                DrawLine(icon - slash, icon + slash, Coral, 3, true);
            }
            Text(music ? "F7" : "F8", x + 64, centerY, 17, hover ? Ivory : Mist, false);
            _hits.Add(new(button, toggle));

            var bars = new Rect2(x + 84, centerY - 22, 120, 44);
            int PointedLevel() => 1 + (int)((_pointer.X - bars.Position.X) / 12);
            bool preview = bars.HasPoint(_pointer);
            int count = preview ? PointedLevel() : level;
            var tint = preview ? Ivory : Aqua;
            for (int i = 1; i <= 10; i++)
            {
                float h = 7 + 1.8f * i;
                DrawRect(new(bars.Position.X + 12 * i - 10, centerY + 12 - h, 8, h),
                    i <= count ? tint : Alpha(Mist, .31f));
            }
            _hits.Add(new(bars, () => setLevel(PointedLevel())));
        }
    }
}
