using Godot;

namespace Prismfront;

public partial class Front
{
    // Only _draft goes over the wire. The projected arrangement includes the
    // current hover so moving or cancelling a drag never destroys a placement.
    private readonly Dictionary<int, int> _draft = [];
    private readonly Dictionary<int, int> _projected = [];
    private (int Hero, int Lane)? _landing;
    private (int Lane, int From, float Time)? _placed;
    private int _chosenLane = -1;
    private bool DeploymentStage => !Watching && (string?)View["phase"] == "deploy" && !ResolvingCombat;
    private bool CanArrange => Active && Deploying && _detail == null;

    private void ResetDeployment(bool keepDraft = false)
    {
        if (!keepDraft) _draft.Clear();
        _projected.Clear();
        _landing = null;
        _placed = null;
        _chosenLane = -1;
    }

    // Sides meet halfway across the gap between cards, with a little extra
    // room above and below. Clicking and dragging share this same hit area.
    private static Rect2 DeploymentHit(int lane) => Center(Lane(true, lane).GetCenter(), new(150, 204));
    private int LaneUnderPointer()
    {
        for (int i = 0; i < 9; i++)
            if (DeploymentHit(i).HasPoint(_pointer)) return i;
        return -1;
    }

    private bool Eligible(int hero) => CanArrange && Legal["deploy"]!["heroes"]!.AsArray().Any(id => (int)id! == hero);

    private bool CanStage(int hero, int lane) => lane >= 0 && View["slots"]![Seat]![lane] == null && Eligible(hero) &&
        (_draft.Count < Required || _draft.ContainsKey(lane) || _draft.ContainsValue(hero));

    private static int Location(Dictionary<int, int> plan, int hero)
    {
        foreach (var (lane, id) in plan)
            if (id == hero) return lane;
        return -1;
    }

    private static void Arrange(Dictionary<int, int> plan, int hero, int lane)
    {
        int from = Location(plan, hero);
        if (from == lane) return;
        if (from >= 0)
        {
            if (plan.TryGetValue(lane, out int displaced)) plan[from] = displaced;
            else plan.Remove(from);
        }
        plan[lane] = hero;
    }

    private int ReserveHover(int[] heroes)
    {
        for (int i = 0; i < heroes.Length; i++)
            if (DeploymentCardBox(true, i, heroes.Length).HasPoint(_pointer)) return heroes[i];
        return 0;
    }

    private void PreviewDeployment(int hover)
    {
        _projected.Clear();
        foreach (var (lane, id) in _draft) _projected[lane] = id;
        _landing = null;
        if (!CanArrange) return;
        if (_drag && ReserveArea.HasPoint(_pointer))
        {
            _projected.Remove(Location(_draft, _selected));
            return;
        }
        int hero = _chosenLane >= 0 ? hover : _selected;
        int to = _chosenLane >= 0 ? _chosenLane : LaneUnderPointer();
        if (hero == 0 || !CanStage(hero, to)) return;
        _landing = (hero, to);
        Arrange(_projected, hero, to);
    }

    private void StageHero(int hero, int lane)
    {
        if (!CanStage(hero, lane)) return;
        _placed = (lane, Location(_draft, hero), _clock);
        _hoverTime = 0;
        Arrange(_draft, hero, lane);
        _selected = 0;
        _chosenLane = -1;
        _audio.Play(Sound.Place);
    }

    private void Withdraw(int lane)
    {
        if (!CanArrange || !_draft.Remove(lane)) return;
        _selected = 0;
        _chosenLane = -1;
        _audio.Play(Sound.Back);
    }

    private void ChooseHero(int hero)
    {
        if (!Eligible(hero)) return;
        int from = Location(_draft, hero);
        if (_chosenLane >= 0) StageHero(hero, _chosenLane);
        else if (from >= 0) Withdraw(from);
        else _selected = _selected == hero ? 0 : hero;
    }

    private void ChooseLane(int lane)
    {
        if (!CanArrange) return;
        if (_selected > 0)
        {
            if (CanStage(_selected, lane)) StageHero(_selected, lane);
            else Notify("名额已满，点击待部署的英雄即可替换");
        }
        else if (_draft.ContainsKey(lane)) Withdraw(lane);
        else if (_draft.Count < Required) _chosenLane = _chosenLane == lane ? -1 : lane;
    }

    private void DropHero()
    {
        int lane = LaneUnderPointer();
        int from = Location(_draft, _selected);
        if (CanStage(_selected, lane)) StageHero(_selected, lane);
        else if (from >= 0 && ReserveArea.HasPoint(_pointer)) Withdraw(from);
        else
        {
            if (lane >= 0)
            {
                Notify(View["slots"]![Seat]![lane] != null ? "这里已有友军，请选择空位" : "名额已满，拖到待部署的英雄上即可替换");
                _audio.Play(Sound.Invalid);
            }
            else _audio.Play(Sound.Back);
            _selected = 0;
        }
    }

    private void FillDeployment()
    {
        if (!CanArrange || _draft.Count >= Required) return;
        foreach (var pick in MatchBot.CompleteDeployment(View, Legal, _draft))
            _draft[(int)pick!["slot"]!] = (int)pick["hero"]!;
        _selected = 0;
        _chosenLane = -1;
        _audio.Play(Sound.Place);
    }

    private HashSet<string> DeploymentColors(int hover)
    {
        var colors = Zone(Seat, "board").Select(Face).Where(c => c.Hero).Select(c => c.Faction).ToHashSet();
        foreach (int id in _projected.Values) colors.Add(Face(id).Faction);
        int candidate = _selected > 0 ? _selected : hover;
        if (_landing == null && _draft.Count < Required && !_draft.ContainsValue(candidate) && Eligible(candidate))
            colors.Add(Face(candidate).Faction);
        return colors;
    }

    private string DeploymentHint()
    {
        if (!Deploying) return "等待对手完成部署，双方同时揭示站位";
        if (_landing is { } preview)
        {
            string name = Face(preview.Hero).Name;
            if (_draft.TryGetValue(preview.Lane, out int other) && other != preview.Hero)
                return _draft.ContainsValue(preview.Hero) ? $"{name}与{Face(other).Name}交换位置" : $"用{name}替换{Face(other).Name}";
            return $"{name}   ·   第 {preview.Lane + 1} 格   ·   右键取消";
        }
        if (_chosenLane >= 0) return $"已选第 {_chosenLane + 1} 格   ·   点击下方英雄部署   ·   右键取消";
        if (_selected > 0)
        {
            if (_draft.ContainsValue(_selected)) return ReserveArea.HasPoint(_pointer) ? "松开撤回英雄" : "拖到空位移动，拖到另一位英雄上换位";
            return _draft.Count == Required ? "选择要替换的英雄   ·   右键取消" : "选择高亮位置部署   ·   右键取消";
        }
        return _draft.Count == Required ? "拖动换位，点击撤回   ·   确认后双方同时揭示" :
            "拖动英雄到下排空位，或依次点击英雄和空位";
    }
}
