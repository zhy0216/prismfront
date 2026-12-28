using Godot;

namespace Prismfront;

public partial class Front
{
    private StoryProgress _storyProgress, _guestStory;
    private bool CanImportStory => _cloudProfile != null && _storyProgress.Merge(_guestStory) != _storyProgress;
    private bool _storySaveFailed;
    private RankedClient? _storySync;
    private long? _nextStorySync;
    private string _storySyncError = "";

    // Older saves have no owner. Keep the original guest file and only copy
    // its progress to an account when the player explicitly imports it.
    private string GuestStorySave => _testFolder == null ? "user://story.cfg" : Path.Combine(_testFolder.FullName, "story.cfg");
    private string StorySave => _cloudProfile == null ? GuestStorySave : _cloudProfile.BasePath(_profiles) + ".story.cfg";

    private StoryProgress ReadStoryProgress(string? path = null)
    {
        path ??= StorySave;
        using var config = new ConfigFile();
        if (!Godot.FileAccess.FileExists(path) || config.Load(path) != Error.Ok) return default;
        var value = config.GetValue("grey_road", "cleared", 0);
        int cleared = value.VariantType == Variant.Type.Int ? (int)Math.Clamp(value.AsInt64(), 0, RankedProtocol.StoryChapters) : 0;
        if (cleared < RankedProtocol.StoryChapters) return new(cleared);
        int ReadBits(string key, int mask)
        {
            var bits = config.GetValue("grey_road", key, 0);
            return bits.VariantType == Variant.Type.Int && bits.AsInt64() >= 0 && bits.AsInt64() <= mask ? bits.AsInt32() : 0;
        }
        return new(cleared, ReadBits("puzzles", RankedProtocol.ClassicPuzzleMask) |
            ReadBits("heroPuzzles", RankedProtocol.HeroPuzzleMask) << RankedProtocol.ClassicPuzzleCount);
    }

    private void RefreshStoryProgress()
    {
        _storyProgress = _storyProgress.Merge(ReadStoryProgress());
        _guestStory = _cloudProfile == null ? default : ReadStoryProgress(GuestStorySave);
    }

    private void UseStoryAccount()
    {
        _storySync?.Dispose();
        _storySync = null;
        _nextStorySync = null;
        _storySyncError = "";
        _storySaveFailed = false;
        _storyProgress = default;
        RefreshStoryProgress();
        RequestStorySync();
    }

    private void SaveStoryProgress(StoryProgress progress)
    {
        _storyProgress = _storyProgress.Merge(progress);
        using var config = new ConfigFile();
        config.SetValue("grey_road", "cleared", _storyProgress.Cleared);
        config.SetValue("grey_road", "puzzles", _storyProgress.ClassicPuzzles);
        config.SetValue("grey_road", "heroPuzzles", _storyProgress.HeroPuzzles);
        _storySaveFailed = config.Save(StorySave) != Error.Ok;
        if (!_storySaveFailed && OperatingSystem.IsBrowser()) JavaScriptBridge.ForceFsSync();
    }

    private void CompleteLevel()
    {
        var win = PuzzleMode ? new StoryProgress(RankedProtocol.StoryChapters, 1 << _puzzleIndex)
            : new StoryProgress(_chapterIndex + 1);
        if (_storyProgress.Merge(win) == _storyProgress && !_storySaveFailed) return;
        SaveStoryProgress(win);
        RequestStorySync();
    }

    private void ImportGuestStory()
    {
        if (!CanImportStory) return;
        SaveStoryProgress(_guestStory);
        if (_page == Page.Story) SelectChapter(Math.Min(_storyProgress.Cleared, _chapters.Length - 1));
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
        _storySync.SyncStory(_cloudProfile, _profiles, _storyProgress, (progress, supportsHeroes) =>
        {
            _storySync = null;
            // A win or import may have happened while this request was in flight.
            var merged = _storyProgress.Merge(progress);
            _storySyncError = !supportsHeroes && merged.HeroPuzzles != 0 ? "服务器暂不支持选将题，仅存本机" : "";
            _nextStorySync = progress != merged.ForServer(supportsHeroes) ? 0 : null;
            if (_storyProgress == merged && !_storySaveFailed) return;
            bool follow = _page == Page.Story && _chapterIndex == _storyProgress.Cleared && _detail == null && _pressed == null;
            SaveStoryProgress(merged);
            if (follow) SelectChapter(Math.Min(_storyProgress.Cleared, _chapters.Length - 1));
        });
    }

    private string StorySyncStatus => _cloudProfile == null ? "游客进度仅存本机，邮箱登录后可导入"
        : _storySyncError != "" ? _storySyncError
        : _storySync != null || _nextStorySync != null ? "正在同步进度…" : "进度已同步";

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
        if (CanImportStory)
        {
            string amount = _guestStory.SolvedCount > 0 ? $"{_guestStory.SolvedCount} 题" : $"{_guestStory.Cleared} 关";
            Button(new(986, 42, 224, 48), $"导入本机进度 · {amount}", ImportGuestStory, size: 19);
        }
        else if (_storySyncError != "")
            Button(new(1062, 42, 148, 48), "重试同步", RequestStorySync, size: 19);
    }
}
