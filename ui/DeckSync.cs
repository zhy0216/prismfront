using Godot;

namespace Prismfront;

public partial class Front
{
    private string _deckDirectory = "", _deckSyncError = "";
    private RankedProfile? _deckProfile;
    private RankedClient? _deckSync;
    private bool _syncRequested, _reloadDecks;
    private long _retryDecksAt;

    public override void _ExitTree() => _deckSync?.Dispose();

    // System.IO bypasses Godot's FileAccess notifications for IndexedDB.
    private static void FlushDecks()
    {
        if (OperatingSystem.IsBrowser()) JavaScriptBridge.ForceFsSync();
    }

    private void UseDeckAccount(RankedProfile? profile)
    {
        if (profile?.HasSession(_profiles) != true) profile = null;
        if (_deckProfile == profile) return;
        _deckSync?.Dispose();
        _deckSync = null;
        _deckProfile = profile;
        _syncRequested = _reloadDecks = false;
        _deckSyncError = "";
        _retryDecksAt = 0;

        // Never carry a custom selection or a failed read across accounts.
        _pressed = null;
        _hits.Clear();
        if (!IsPreset) _deckIndex = 0;
        _sourceDeck = null;
        _versions = [];
        _decks.RemoveRange(Presets.Length, _decks.Count - Presets.Length);
        _deckStore = profile == null ? new(_deckDirectory) :
            new(profile.BasePath(Path.Combine(_deckDirectory, "accounts")), cloud: true);
        ReadDecks();
        RequestDeckSync();
    }

    private void RequestDeckSync()
    {
        if (_deckProfile == null) return;
        _syncRequested = true;
        _retryDecksAt = 0;
        _deckSyncError = "";
    }

    private void DeckSyncFailed(string message)
    {
        _deckSync?.Dispose();
        _deckSync = null;
        _deckSyncError = message;
        _retryDecksAt = System.Environment.TickCount64 + 30000;
        _syncRequested = true;
        if (_page == Page.Home) Notify("牌组暂存本机，云端同步失败，将自动重试", 5);
    }

    private void PollDeckSync()
    {
        if (_deckProfile == null) return;
        try
        {
            if (_deckSync != null) _deckSync.Poll();
            else if (_syncRequested && System.Environment.TickCount64 >= _retryDecksAt)
            {
                _syncRequested = false;
                var upload = _deckStore.Pending();
                _deckSync = new();
                _deckSync.Received += packet => DeckSyncFailed(RankedProtocol.Text(packet["status"]) ?? "同步失败");
                _deckSync.SyncDecks(_deckProfile, _profiles, _deckStore.Cursor, upload, page =>
                {
                    _deckSync = null;
                    _deckSyncError = "";
                    _reloadDecks |= _deckStore.Apply(page, upload);
                    if (upload != null || page.Revisions.Length > 0) FlushDecks();
                    _syncRequested |= page.More || upload != null && _deckStore.Pending() != null;
                    if (upload != null && !_syncRequested && _page == Page.Home)
                        Notify($"「{upload.Deck.Name}」已同步至云端");
                });
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            DeckSyncFailed("无法同步牌组，请检查本机存档和文件权限");
        }

        // The lineup and confirmation dialogs capture list indices. Keep them
        // stable, and leave any open editor draft alone during a download.
        if (_reloadDecks && (_deckSyncError != "" || !_syncRequested && _deckSync == null)
            && _lineup == null && _pressed == null && _page != Page.Match &&
            _deckDialog is DeckDialog.None or DeckDialog.List or DeckDialog.Pick &&
            _session.Ranked?.Board?.Queued != true && _session.Ranked?.Room == null && _session.Ranked?.Pending != true)
        {
            _reloadDecks = false;
            ReadDecks();
            _hits.Clear();
        }
    }

    private void ImportGuestDecks()
    {
        ConfirmDeckAction("导入本机的游客牌组？", "导入并同步", () =>
        {
            try
            {
                int added = _deckStore.Import(new(_deckDirectory));
                FlushDecks();
                ReadDecks();
                RequestDeckSync();
                _importStatus = added == 0 ? "没有可导入的新版本   ·   " : $"已导入 {added} 个版本   ·   ";
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                _deckError = "未能完整导入，请检查存档和文件权限后重试";
            }
        }, "将同步所有未隐藏的游客牌组和它们的旧版本，本机原件会保留");
    }
}
