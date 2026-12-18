using Godot;
using System.Text.Json;

namespace Prismfront;

public partial class Front
{
    private enum DeckDialog { None, List, Pick, PickOpponent, Tower, Name, Confirm }
    private DeckDialog _deckDialog, _previousDialog;
    private (string Prompt, string Label, Action Accept) _deckConfirmation;
    private LineEdit _deckName = null!;
    private DeckStore _deckStore = null!;
    private readonly List<SavedDeck> _decks = [];
    private const int DecksPerPage = 5;
    private int _deckPage;
    private string _deckError = "";
    private SavedDeck CurrentDeck => _decks[_deckIndex];
    private bool IsPreset => _deckIndex < Presets.Length;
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
        _deckStore = new(directory);
        ReadDecks();
    }

    private void ReadDecks()
    {
        try
        {
            var saved = _deckStore.Load(out int skipped);
            string? active = IsPreset ? null : CurrentDeck.Name;
            _decks.RemoveRange(Presets.Length, _decks.Count - Presets.Length);
            _decks.AddRange(saved);
            if (active != null)
                _deckIndex = Math.Max(0, _decks.FindIndex(Presets.Length, deck => deck.Name == active));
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
        _deckError = "";
        _deckName.Visible = dialog == DeckDialog.Name;
        if (_page == Page.Online) _address.Visible = dialog == DeckDialog.None;
        if (_deckName.Visible)
        {
            _deckName.GrabFocus();
            _deckName.SelectAll();
        }
    }

    private void ConfirmDeckAction(string prompt, string label, Action accept)
    {
        _previousDialog = _deckDialog;
        _deckConfirmation = (prompt, label, accept);
        ShowDeckDialog(DeckDialog.Confirm);
    }

    private void CancelDeckDialog() =>
        ShowDeckDialog(_deckDialog == DeckDialog.Confirm ? _previousDialog : DeckDialog.None);

    private void OpenDeckList()
    {
        ShowDeckDialog(DeckDialog.List);
        ReadDecks();
        _deckPage = IsPreset ? 0 : (_deckIndex - Presets.Length) / DecksPerPage;
    }

    private int? HighlightedDeck => _deckDialog switch
    {
        DeckDialog.PickOpponent => _lineup!.Opponent,
        DeckDialog.Pick => _lineup?.Player ?? _deckIndex,
        _ => _deckIndex
    };

    private void PickDeck(bool opponent = false)
    {
        ShowDeckDialog(opponent ? DeckDialog.PickOpponent : DeckDialog.Pick);
        // Both sides use the same deck list, even if saves change on disk.
        if (_lineup == null) ReadDecks();
        _deckPage = Math.Max(0, (HighlightedDeck ?? 0) - Presets.Length) / DecksPerPage;
    }

    private void ChooseDeck(int index)
    {
        if (_deckDialog is DeckDialog.Pick or DeckDialog.PickOpponent)
        {
            if (_lineup == null) _deckIndex = index;
            else if (_deckDialog == DeckDialog.PickOpponent) _lineup.Opponent = index;
            else _lineup.Player = index;
            ShowDeckDialog(DeckDialog.None);
            return;
        }
        LeaveEditor(() =>
        {
            ShowDeckDialog(DeckDialog.None);
            _deckIndex = index;
            EditDeck(CurrentDeck);
        });
    }

    private void OpenDeckName()
    {
        if (_composition.CountError is { } error)
        {
            SelectHero(_library.Heroes[error.Hero]);
            // Bring all seven controls for this hero into view without moving visible groups.
            int start = _roster.IndexOf(error.Hero) * GameMatch.KindsPerHero;
            ScrollDeck(Math.Clamp(FirstDeckRow, start + GameMatch.KindsPerHero - VisibleRows, start));
            string name = _library.Get(error.Card ?? error.Hero).Name;
            int limit = error.Card == null ? GameMatch.CardsPerHero : GameMatch.MaxCopies;
            _deckError = error.Difference > 0
                ? $"{name}超出 {error.Difference} 张，限 {limit} 张"
                : $"{name}还缺 {-error.Difference} 张专属卡";
            return;
        }
        if (_roster.Count != GameMatch.HeroesPerDeck)
        {
            _deckError = $"请选满 {GameMatch.HeroesPerDeck} 位英雄";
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
        if (name.Length == 0 || (DeckNames.Contains(name) && (existing < 0 || SavedSourceName != name)))
        {
            _deckError = name.Length == 0 ? "请输入牌组名称" : "此名称已用于预构筑，请换一个名称";
            return;
        }
        var deck = new SavedDeck(name, _composition.Build(), _composition.TowerSkill);
        if (existing >= 0) ConfirmDeckAction($"覆盖牌组「{name}」？", "确认覆盖", Save);
        else Save();

        void Save()
        {
            try
            {
                _deckStore.Save(deck, existing >= 0);
                // System.IO bypasses Godot's FileAccess notifications for IndexedDB.
                if (OperatingSystem.IsBrowser()) JavaScriptBridge.ForceFsSync();
                if (existing >= 0) _decks.RemoveAt(existing);
                _deckIndex = Presets.Length;
                _decks.Insert(_deckIndex, deck);
                ShowDeckDialog(DeckDialog.None);
                Go(Page.Home);
                Notify($"已保存并选用「{name}」");
            }
            catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                _deckError = "保存失败，请更换名称或检查文件权限";
            }
        }
    }

    private void DeleteDeck(int index)
    {
        string name = _decks[index].Name;
        ConfirmDeckAction($"删除牌组「{name}」？", "确认删除", () =>
        {
            try
            {
                _deckStore.Delete(name);
                if (OperatingSystem.IsBrowser()) JavaScriptBridge.ForceFsSync();
                if (_deckIndex == index) _deckIndex = 0;
                else if (_deckIndex > index) _deckIndex--;
                _decks.RemoveAt(index);
                if (SavedSourceName == name) _sourceDeck = null;
                if (_deckPage > 0 && _deckPage * DecksPerPage >= _decks.Count - Presets.Length) _deckPage--;
            }
            catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                _deckError = "删除失败，请检查存档和文件权限";
            }
        });
    }

    private void DrawDeckDialog()
    {
        _hits.Clear();
        DrawRect(ScreenRect, Alpha(Shadow, .84f));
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
            string hint = $"最多 {DeckStore.MaxNameLength} 个字符   ·   使用新名称可另存一份";
            Text(_deckError == "" ? hint : _deckError, 800, 495, 19, _deckError == "" ? Mist : Coral, false);
        }
        Button(new(538, 540, 247, 58), "取消", CancelDeckDialog);
        Button(new(815, 540, 247, 58), save ? "保存并使用" : _deckConfirmation.Label, () =>
        {
            if (save) SaveDeck();
            else
            {
                CancelDeckDialog();
                _deckConfirmation.Accept();
            }
        }, true);
    }

    private void DeckList()
    {
        bool manage = _deckDialog == DeckDialog.List;
        int? selected = HighlightedDeck;
        string title = manage ? "载入牌组" : _lineup == null ? "选择出战牌组" :
            LineupTitle(_deckDialog == DeckDialog.PickOpponent);
        Panel(new(348, 52, 904, 768), Ink, Gold, 24, 2);
        Text(title, 800, 103, 36, Ivory);
        for (int i = 0; i < Presets.Length - GameMatch.MixedPresets.Length; i++)
        {
            int index = GameMatch.MixedPresets.Length + i;
            var box = new Rect2(380 + i * 213, 150, 201, 57);
            Button(box, $"{DeckNames[index]} · {DeckNotes[index]}", () => ChooseDeck(index), index == selected, size: 19);
            Diamond(new(box.Position.X + 16, box.GetCenter().Y), 6, i < Factions.Length ? Card.FactionTint(Factions[i]) : Gold, Ivory, 1);
        }
        for (int i = 0; i < GameMatch.MixedPresets.Length; i++)
        {
            int index = i;
            Button(new(380 + i % 5 * 170, 218 + i / 5 * 58, 160, 50), $"{DeckNames[i]} · {DeckNotes[i]}", () => ChooseDeck(index),
                i == selected, size: 18);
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
            var box = new Rect2(407, y, manage ? 649 : 786, 52);
            Button(box, "", () => ChooseDeck(index), selected == index);
            Text(deck.Name, manage ? 529 : 572, y + 25, 22, Ivory, width: manage ? 208 : 294);
            Text(TowerInfo(deck.TowerSkill).Name, manage ? 664 : 750, y + 25, 18, Aqua);
            Text(lineup, manage ? 868 : 978, y + 25, 18, Mist, false, manage ? 338 : 390);
            if (manage) Button(new(1074, y, 119, 52), "删除", () => DeleteDeck(index), size: 19);
        }
        if (_deckError != "") Text(_deckError, 800, 703, 19, Coral, false);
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
