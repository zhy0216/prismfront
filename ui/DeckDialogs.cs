using Godot;
using System.Text.Json;

namespace Prismfront;

public partial class Front
{
    private enum DeckDialog { None, List, History, Pick, PickOpponent, Tower, Name, Confirm }
    private DeckDialog _deckDialog, _previousDialog;
    private (string Prompt, string Label, Action Accept, string Hint) _deckConfirmation;
    private LineEdit _deckName = null!;
    private DeckStore _deckStore = null!;
    private readonly List<SavedDeck> _decks = [];
    private const int DecksPerPage = 5;
    private int _deckPage;
    private string _deckError = "", _importStatus = "";
    private SavedDeck CurrentDeck => _decks[_deckIndex];
    private bool IsPreset => _deckIndex < Presets.Length;
    private string? ActiveSaveName => IsPreset ? null : CurrentDeck.Name;
    private string SaveDeckLabel => _composition.Ready ? "保存并使用" :
        _composition.CountError is { Difference: > 0 } ? "检查张数" : "仅保存";
    // A saved deck can predate a preset with the same display name.
    private string? SavedSourceName => _sourceDeck is { } source && !_decks.Take(Presets.Length).Contains(source)
        ? source.Name : null;

    private LineEdit TextField(Rect2 box, string placeholder, int limit)
    {
        var field = new LineEdit
        {
            Position = box.Position, Size = box.Size, Visible = false,
            PlaceholderText = placeholder, MaxLength = limit,
            Alignment = HorizontalAlignment.Center, SelectAllOnFocus = true
        };
        field.AddThemeFontOverride("font", _sans);
        field.AddThemeFontSizeOverride("font_size", 23);
        field.AddThemeColorOverride("font_color", Ivory);
        field.AddThemeColorOverride("caret_color", Gold);
        field.AddThemeColorOverride("selection_color", new("146571"));
        foreach (var state in new[] { "normal", "focus" })
        {
            var style = new StyleBoxFlat { BgColor = Shadow, BorderColor = state == "focus" ? Gold : Mist };
            style.SetBorderWidthAll(state == "focus" ? 2 : 1);
            style.SetCornerRadiusAll(6);
            field.AddThemeStyleboxOverride(state, style);
        }
        AddChild(field);
        return field;
    }

    private void SetupDecks(string directory)
    {
        _deckName = TextField(new(550, 405, 500, 54), "输入牌组名称", DeckStore.MaxNameLength);
        _deckName.TextSubmitted += _ => SaveDeck();
        _deckName.TextChanged += _ => _deckError = "";
        for (int i = 0; i < Presets.Length; i++)
            _decks.Add(new(DeckNames[i], GameMatch.Presets.GetProperty(Presets[i]).Deserialize<string[]>()!));
        _deckDirectory = directory;
        _deckStore = new(directory);
        ReadDecks();
    }

    // A newer revision (including one synced from elsewhere) can turn the
    // active deck into a draft. Only playable decks may be selected for battle.
    private void RestoreActiveDeck(string? name)
    {
        if (name != null)
            _deckIndex = Math.Max(0, _decks.FindIndex(Presets.Length, deck => deck.Name == name && deck.Playable));
    }

    private void ReadDecks()
    {
        try
        {
            var saved = _deckStore.Load(out int skipped);
            string? active = ActiveSaveName;
            _decks.RemoveRange(Presets.Length, _decks.Count - Presets.Length);
            _decks.AddRange(saved);
            _deckPage = Math.Clamp(_deckPage, 0, Math.Max(0, saved.Count - 1) / DecksPerPage);
            RestoreActiveDeck(active);
            if (skipped > 0) _deckError = $"已跳过 {skipped} 份损坏或不兼容的牌组";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _deckError = "无法读取牌组目录，请检查文件权限";
        }
    }

    private void ShowDeckDialog(DeckDialog dialog)
    {
        _hits.Clear();
        _pressed = null;
        _deckDialog = dialog;
        _deckError = _importStatus = "";
        _deckName.Visible = dialog == DeckDialog.Name;
        if (_page == Page.Online) _address.Visible = dialog == DeckDialog.None;
        if (_deckName.Visible)
        {
            _deckName.GrabFocus();
            _deckName.SelectAll();
        }
    }

    private void ConfirmDeckAction(string prompt, string label, Action accept, string hint = "")
    {
        _previousDialog = _deckDialog;
        _deckConfirmation = (prompt, label, accept, hint);
        ShowDeckDialog(DeckDialog.Confirm);
    }

    private void CancelDeckDialog() =>
        ShowDeckDialog(_deckDialog switch
        {
            DeckDialog.Confirm => _previousDialog,
            DeckDialog.History => DeckDialog.List,
            _ => DeckDialog.None
        });

    private void OpenDeckList()
    {
        ShowDeckDialog(DeckDialog.List);
        ReadDecks();
        RequestDeckSync();
        _deckPage = Math.Max(0, (HighlightedDeck ?? 0) - Presets.Length) / DecksPerPage;
    }

    private int? HighlightedDeck => _deckDialog switch
    {
        DeckDialog.PickOpponent => _lineup!.Opponent,
        DeckDialog.Pick => _lineup?.Player ?? _deckIndex,
        DeckDialog.List when _sourceDeck is { Playable: false } draft =>
            _decks.FindIndex(Presets.Length, deck => deck.Name == draft.Name),
        _ => _deckIndex
    };

    private void PickDeck(bool opponent = false)
    {
        ShowDeckDialog(opponent ? DeckDialog.PickOpponent : DeckDialog.Pick);
        // Both sides use the same deck list, even if saves change on disk.
        if (_lineup == null)
        {
            ReadDecks();
            RequestDeckSync();
        }
        _deckPage = Math.Max(0, (HighlightedDeck ?? 0) - Presets.Length) / DecksPerPage;
    }

    private void ChooseDeck(int index)
    {
        var deck = _decks[index];
        if (_deckDialog is DeckDialog.Pick or DeckDialog.PickOpponent)
        {
            if (!deck.Playable) return;
            if (_lineup == null) _deckIndex = index;
            else if (_deckDialog == DeckDialog.PickOpponent) _lineup.Opponent = index;
            else _lineup.Player = index;
            ShowDeckDialog(DeckDialog.None);
            return;
        }
        LeaveEditor(() =>
        {
            ShowDeckDialog(DeckDialog.None);
            if (deck.Playable) _deckIndex = index;
            EditDeck(deck);
        });
    }

    private void OpenDeckName()
    {
        if (_composition.CountError is { Difference: > 0 } error)
        {
            SelectHero(_library.Heroes[error.Hero]);
            // Bring the whole group into view without moving already visible groups.
            int group = _roster.IndexOf(error.Hero);
            ScrollDeck(Math.Clamp(FirstDeckRow, GroupStart(group + 1) - VisibleRows, GroupStart(group)));
            string name = _library.Get(error.Card ?? error.Hero).Name;
            int limit = error.Card == null ? GameMatch.CardsPerHero : GameMatch.MaxCopies;
            _deckError = $"{name}超出 {error.Difference} 张，限 {limit} 张";
            return;
        }
        _deckName.Text = SavedSourceName ?? "";
        ShowDeckDialog(DeckDialog.Name);
    }

    private void SaveDeck()
    {
        if (_deckDialog != DeckDialog.Name) return;
        string name = _deckName.Text.Trim();
        int existing = _decks.FindIndex(Presets.Length, d => d.Name == name);
        if (name.Length == 0 || (DeckNames.Contains(name) && SavedSourceName != name))
        {
            _deckError = name.Length == 0 ? "请输入牌组名称" : "此名称已用于预构筑，请换一个名称";
            return;
        }
        var deck = _composition.Snapshot(name);
        if (existing >= 0 && SavedSourceName != name) ConfirmDeckAction($"为「{name}」保存新版本？", "保存新版本", Save);
        else Save();

        void Save()
        {
            try
            {
                _deckStore.Save(deck);
                FlushDecks();
                RequestDeckSync();
                string? active = deck.Playable ? name : ActiveSaveName;
                if (existing >= 0) _decks.RemoveAt(existing);
                _decks.Insert(Presets.Length, deck);
                RestoreActiveDeck(active);
                ShowDeckDialog(DeckDialog.None);
                FinishDeckEdit();
                string message = deck.Playable ? $"已保存并选用「{name}」" :
                    active == name ? $"已保存「{name}」，出战改用「{CurrentDeck.Name}」" : $"已保存「{name}」，补齐后可出战";
                Notify(message + (_cloudProfile != null ? "，正在同步" : ""));
            }
            catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                _deckError = "保存失败，请更换名称或检查文件权限";
            }
        }
    }

    private void HideDeck(int index)
    {
        string name = _decks[index].Name;
        ConfirmDeckAction($"在本机隐藏「{name}」？", "确认隐藏", () =>
        {
            try
            {
                _deckStore.Hide(name);
                FlushDecks();
                if (_deckIndex == index) _deckIndex = 0;
                else if (_deckIndex > index) _deckIndex--;
                _decks.RemoveAt(index);
                if (_deckPage > 0 && _deckPage * DecksPerPage >= _decks.Count - Presets.Length) _deckPage--;
            }
            catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                _deckError = "隐藏失败，请检查存档和文件权限";
            }
        }, "所有版本都会保留，可在「全部版本」中找回");
    }

    private void DrawDeckDialog()
    {
        _hits.Clear();
        DrawRect(ScreenRect, Alpha(Shadow, .84f));
        if (_deckDialog == DeckDialog.History)
        {
            DrawVersions();
            return;
        }
        if (_deckDialog == DeckDialog.Tower)
        {
            DeckTowerPicker();
            return;
        }
        if (_deckDialog is DeckDialog.List or DeckDialog.Pick or DeckDialog.PickOpponent)
        {
            DeckList();
            return;
        }
        bool save = _deckDialog == DeckDialog.Name;
        Panel(new(410, 257, 780, 386), Ink, Gold, 23, 2);
        Text(save ? "保存牌组" : _deckConfirmation.Prompt, 800, save ? 316 : 391, 34, Ivory, width: 694);
        Rule(800, save ? 370 : 455, 360);
        if (save)
        {
            string hint = _composition.Ready ? $"最多 {DeckStore.MaxNameLength} 个字符   ·   同名保存为新版本，旧版可随时载入" :
                _deckName.Text.Trim() == ActiveSaveName ? $"牌组尚未配齐，保存后将改用「{DeckNames[0]}」出战" :
                "牌组尚未配齐，保存后可继续编辑，补齐后才能出战";
            Text(_deckError == "" ? hint : _deckError, 800, 495, 19, _deckError == "" ? Mist : Coral, false);
        }
        else Text(_deckConfirmation.Hint, 800, 495, 19, Mist, false);
        Button(new(538, 540, 247, 58), "取消", CancelDeckDialog);
        Button(new(815, 540, 247, 58), save ? SaveDeckLabel : _deckConfirmation.Label, () =>
        {
            if (save) SaveDeck();
            else
            {
                CancelDeckDialog();
                _deckConfirmation.Accept();
            }
        }, true);
    }

    private static Rect2 MixedPresetBox(int index) => new(380 + index % 6 * 141, 218 + index / 6 * 58, 135, 50);

    private void DeckList()
    {
        bool manage = _deckDialog == DeckDialog.List;
        int? selected = HighlightedDeck;
        string title = manage ? "载入牌组" : _lineup == null ? "选择出战牌组" :
            LineupTitle(_deckDialog == DeckDialog.PickOpponent);
        Panel(new(348, 52, 904, 768), Ink, Gold, 24, 2);
        Text(title, 800, 103, 36, Ivory);
        if (manage)
        {
            if (_cloudProfile != null) Button(new(380, 81, 182, 45), "导入游客牌组", ImportGuestDecks, size: 19);
            Button(new(1038, 81, 182, 45), "全部版本", () => OpenVersions(), enabled: _deckStore.History.Length > 0, size: 19);
        }
        for (int i = 0; i < Presets.Length - GameMatch.MixedPresets.Length; i++)
        {
            int index = GameMatch.MixedPresets.Length + i;
            var box = new Rect2(380 + i * 284, 150, 272, 57);
            Button(box, $"{DeckNames[index]} · {DeckNotes[index]}", () => ChooseDeck(index), index == selected, size: 19);
            Diamond(new(box.Position.X + 16, box.GetCenter().Y), 6, Card.FactionTint(Factions[i]), Ivory, 1);
        }
        for (int i = 0; i < GameMatch.MixedPresets.Length; i++)
        {
            int index = i;
            Button(MixedPresetBox(i), $"{DeckNames[i]} · {DeckNotes[i]}", () => ChooseDeck(index),
                i == selected, size: 16);
        }
        int count = _decks.Count - Presets.Length;
        Text($"我的牌组   ·   {count}", 800, 354, 23, Gold);
        if (count == 0)
        {
            Text("还没有保存的牌组", 800, 475, 24, Ivory);
            Text("选择一套预构筑，在编辑牌组中调整并保存", 800, 525, 19, Mist, false);
        }
        for (int row = 0; row < DecksPerPage; row++)
        {
            int index = Presets.Length + _deckPage * DecksPerPage + row;
            if (index >= _decks.Count) break;
            int y = 381 + row * 61;
            var deck = _decks[index];
            string lineup = string.Join(" · ", DeckPortraits(deck).Select(hero => hero.Name));
            var box = new Rect2(387, y, manage ? 624 : 826, 52);
            bool enabled = manage || deck.Playable;
            Button(box, "", () => ChooseDeck(index), selected == index, enabled);
            Text(deck.Name, manage ? 499 : 572, y + 25, 22, enabled ? Ivory : Mist, width: manage ? 208 : 294);
            Text(TowerInfo(deck.TowerSkill).Name, manage ? 645 : 750, y + 25, 18, Aqua);
            if (deck.Playable)
                Text(lineup, manage ? 842 : 978, y + 25, 18, Mist, false, manage ? 304 : 390);
            else
            {
                int x = manage ? 790 : 937;
                Text(lineup, x, y + 15, 16, Mist, false, manage ? 204 : 290);
                Text($"未完成   ·   {deck.Cards.Length} / {GameMatch.DeckSize} 张", x, y + (lineup == "" ? 25 : 36), 16, Gold, false);
                var badge = Center(new(box.End.X - 62, y + 26), new(96, 32));
                Panel(badge, Alpha(Coral, .12f), Alpha(Coral, .7f), 7);
                Text("不可出战", badge.GetCenter().X, y + 25, 18, Coral);
            }
            if (manage)
            {
                Button(new(1021, y, 91, 52), "版本", () => OpenVersions(deck.Name), size: 19);
                Button(new(1122, y, 91, 52), "隐藏", () => HideDeck(index), size: 19);
            }
        }
        if (_deckError != "") Text(_deckError, 800, 703, 19, Coral, false);
        else if (_cloudProfile == null)
            Text("游客牌组保存在本机，邮箱登录后可导入并同步", 800, 703, 18, Mist, false);
        else if (_deckSyncError != "")
        {
            Text(_deckSyncError, 729, 703, 18, Coral, false, 628);
            Button(new(1061, 683, 132, 40), "重试同步", RequestDeckSync, size: 18);
        }
        else
        {
            string status = _deckSync != null || _syncRequested ? "正在同步牌组…" : "牌组已同步至云端";
            Text(_importStatus + status, 800, 703, 18, Aqua, false);
        }
        if (count > DecksPerPage)
        {
            Button(new(407, 735, 132, 53), "上一页", () => _deckPage--, enabled: _deckPage > 0, size: 19);
            Button(new(1061, 735, 132, 53), "下一页", () => _deckPage++, enabled: (_deckPage + 1) * DecksPerPage < count, size: 19);
        }
        if (_deckDialog == DeckDialog.PickOpponent)
        {
            Button(new(604, 735, 208, 53), "随机牌组", RandomizeOpponent, selected == null);
            Button(new(828, 735, 168, 53), "取消", CancelDeckDialog);
        }
        else Button(new(678, 735, 244, 53), "取消", CancelDeckDialog);
    }
}
