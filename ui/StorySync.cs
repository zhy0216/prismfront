using Godot;

namespace Prismfront;

public partial class Front
{
    private int _completedChapters, _guestChapters;
    private bool _storySaveFailed;
    private RankedClient? _storySync;
    private long? _nextStorySync;
    private string _storySyncError = "";

    // Older saves have no owner. Keep the original guest file and only copy
    // its progress to an account when the player explicitly imports it.
    private string GuestStorySave => _testFolder == null ? "user://story.cfg" : Path.Combine(_testFolder.FullName, "story.cfg");
    private string StorySave => _cloudProfile == null ? GuestStorySave : _cloudProfile.BasePath(_profiles) + ".story.cfg";

    private int ReadStoryProgress(string? path = null)
    {
        path ??= StorySave;
        using var config = new ConfigFile();
        if (!Godot.FileAccess.FileExists(path) || config.Load(path) != Error.Ok) return 0;
        var value = config.GetValue("grey_road", "cleared", 0);
        return value.VariantType == Variant.Type.Int ? (int)Math.Clamp(value.AsInt64(), 0, RankedProtocol.StoryChapters) : 0;
    }

    private void UseStoryAccount()
    {
        _storySync?.Dispose();
        _storySync = null;
        _nextStorySync = null;
        _storySyncError = "";
        _storySaveFailed = false;
        _guestChapters = 0;
        _completedChapters = ReadStoryProgress();
        RequestStorySync();
    }

    private void SaveStoryProgress(int cleared)
    {
        _completedChapters = Math.Max(_completedChapters, cleared);
        using var config = new ConfigFile();
        config.SetValue("grey_road", "cleared", _completedChapters);
        _storySaveFailed = config.Save(StorySave) != Error.Ok;
        if (!_storySaveFailed && OperatingSystem.IsBrowser()) JavaScriptBridge.ForceFsSync();
    }

    private void CompleteChapter()
    {
        if (_chapterIndex < _completedChapters && !_storySaveFailed) return;
        SaveStoryProgress(_chapterIndex + 1);
        RequestStorySync();
    }

    private void ImportGuestStory()
    {
        if (_cloudProfile == null || _guestChapters <= _completedChapters) return;
        SaveStoryProgress(_guestChapters);
        SelectChapter(Math.Min(_completedChapters, _chapters.Length - 1));
        RequestStorySync();
    }

    private void RequestStorySync()
    {
        if (_cloudProfile == null) return;
        _storySyncError = "";
        _nextStorySync = 0;
    }

    private void PollStorySync()
    {
        if (_storySync != null) { _storySync.Poll(); return; }
        if (_cloudProfile == null || _nextStorySync is not long due || System.Environment.TickCount64 < due) return;

        _nextStorySync = null;
        _storySync = NewSyncClient(message =>
        {
            _storySync = null;
            _storySyncError = message;
            _nextStorySync = System.Environment.TickCount64 + 30000;
        });
        _storySync.SyncStory(_cloudProfile, _profiles, _completedChapters, cleared =>
        {
            _storySync = null;
            _storySyncError = "";
            // A win or import may have happened while this request was in flight.
            _nextStorySync = cleared < _completedChapters ? 0 : null;
            if (cleared <= _completedChapters && !_storySaveFailed) return;
            bool follow = _page == Page.Story && _chapterIndex == _completedChapters && _detail == null && _pressed == null;
            SaveStoryProgress(cleared);
            if (follow) SelectChapter(Math.Min(_completedChapters, _chapters.Length - 1));
        });
    }

    private string StorySyncStatus => _cloudProfile == null ? "游客进度仅存本机，邮箱登录后可导入"
        : _storySyncError != "" ? _storySyncError
        : _storySync != null || _nextStorySync != null ? "正在同步故事进度…" : "故事进度已同步";

    private void DrawStorySync()
    {
        if (_cloudProfile == null)
        {
            Panel(new(1182, 42, 364, 48), Alpha(Ink, .87f), SlateEdge, 10);
            Hud(StorySyncStatus, 1364, 66, 18, Bright);
            return;
        }
        Panel(new(1230, 30, 316, 72), Alpha(Ink, .9f), SlateEdge, 10);
        Hud(_cloudProfile.Name, 1388, 51, 18, Ivory, 286);
        Hud(StorySyncStatus, 1388, 80, 18, _storySyncError == "" ? Aqua : Coral, 286);
        if (_guestChapters > _completedChapters)
            Button(new(986, 42, 224, 48), $"导入本机进度 · {_guestChapters} 关", ImportGuestStory, size: 19);
        else if (_storySyncError != "")
            Button(new(1062, 42, 148, 48), "重试同步", RequestStorySync, size: 19);
    }
}
