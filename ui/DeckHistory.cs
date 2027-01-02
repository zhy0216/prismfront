namespace Prismfront;

public partial class Front
{
    private sealed record VersionRow(DeckRevision Revision, int Number, DeckRevision? Previous, bool Latest)
    {
        public string? Changes;
    }
    private VersionRow[] _versions = [];
    private int _versionPage;
    private const int VersionsPerPage = 6;

    private void OpenVersions(string? name = null)
    {
        _versions = _deckStore.History.Where(r => name == null || r.Deck.Name == name)
            .GroupBy(r => r.Deck.Name)
            .SelectMany(group =>
            {
                var saves = group.ToArray();
                return saves.Select((r, i) => new VersionRow(r, saves.Length - i, saves.ElementAtOrDefault(i + 1), i == 0));
            })
            .OrderByDescending(row => row.Revision.SavedAt)
            .ThenByDescending(row => row.Revision.Id, StringComparer.Ordinal).ToArray();
        _versionPage = 0;
        ShowDeckDialog(DeckDialog.History);
    }

    private void LoadVersion(SavedDeck deck)
    {
        LeaveEditor(() =>
        {
            ShowDeckDialog(DeckDialog.None);
            EditDeck(deck);
        });
    }

    private string VersionChanges(VersionRow row)
    {
        if (row.Previous == null) return "首次保存";
        var before = row.Previous.Deck;
        var deck = row.Revision.Deck;
        var changes = new List<string>();
        if (before.TowerSkill != deck.TowerSkill) changes.Add($"塔技能改为{TowerInfo(deck.TowerSkill).Name}");
        if (!before.Heroes.SequenceEqual(deck.Heroes))
            changes.Add("调整英雄或首发顺序");
        var old = before.Cards.CountBy(id => id).ToDictionary();
        var current = deck.Cards.CountBy(id => id).ToDictionary();
        var diffs = old.Keys.Union(current.Keys)
            .Select(id => (Id: id, Delta: current.GetValueOrDefault(id) - old.GetValueOrDefault(id)))
            .Where(c => c.Delta != 0).ToArray();
        if (diffs.Length is > 0 and <= 3 && changes.Count < 2)
            changes.AddRange(diffs.Select(c => $"{_library.Get(c.Id).Name} {c.Delta:+0;-0}"));
        else if (diffs.Length > 0)
        {
            int added = diffs.Sum(c => Math.Max(0, c.Delta));
            int removed = diffs.Sum(c => Math.Max(0, -c.Delta));
            changes.Add(added == removed ? $"更换 {added} 张牌" : $"增加 {added} 张，移除 {removed} 张");
        }
        return changes.Count == 0 ? "与上版构筑相同" : string.Join("  ·  ", changes);
    }

    private void DrawVersions()
    {
        int inset = (VersionsPerPage - Math.Min(_versions.Length, VersionsPerPage)) * 42;
        Panel(new(310, 52 + inset, 980, 780 - inset * 2), Ink, Gold, 24, 2);
        Text("牌组版本", 800, 106 + inset, 36, Ivory);
        Text("点击版本载入编辑器。再次保存会生成新版本，保留之前的每次修改。", 800, 155 + inset, 19, Mist, false);
        for (int i = 0; i < VersionsPerPage; i++)
        {
            int index = _versionPage * VersionsPerPage + i;
            if (index >= _versions.Length) break;
            var row = _versions[index];
            var deck = row.Revision.Deck;
            var date = DateTimeOffset.FromUnixTimeMilliseconds(row.Revision.SavedAt).LocalDateTime;
            int y = 184 + inset + i * 84;
            Button(new(350, y, 900, 74), "", () => LoadVersion(deck));
            Text(deck.Name, 487, y + 22, 22, Ivory, width: 240);
            Text(date.ToString("yyyy-MM-dd  HH:mm:ss"), 487, y + 51, 17, Mist, false);
            Text($"第 {row.Number} 版", 672, y + 22, 18, row.Latest ? Gold : Mist, width: 106);
            Text(TowerInfo(deck.TowerSkill).Name, 781, y + 22, 18, Aqua);
            Text(string.Join(" · ", DeckPortraits(deck).Select(hero => hero.Name)), 989, y + 22, 18, Ivory, false, 316);
            Text(row.Changes ??= VersionChanges(row), 887, y + 51, 16, Mist, false, 534);
            Text(deck.Playable ? "载入 ›" : "继续编辑 ›", 1197, y + 36, 20, Gold);
        }
        int pages = (_versions.Length + VersionsPerPage - 1) / VersionsPerPage;
        string count = $"共 {_versions.Length} 个版本";
        if (pages > 1)
        {
            count += $"    ·    第 {_versionPage + 1} / {pages} 页";
            Button(new(407, 742, 132, 53), "上一页", () => _versionPage--, enabled: _versionPage > 0, size: 19);
            Button(new(1061, 742, 132, 53), "下一页", () => _versionPage++, enabled: _versionPage + 1 < pages, size: 19);
        }
        Text(count, 800, 707 - inset, 18, Mist, false);
        Button(new(678, 742 - inset, 244, 53), "返回牌组", CancelDeckDialog);
    }
}
