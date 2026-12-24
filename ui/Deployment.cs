using Godot;

namespace Prismfront;

public partial class Front
{
    // Only _draft goes over the wire. Hovering or cancelling a drag never
    // changes a placement, nor does it advance the queue.
    private readonly Dictionary<int, int> _draft = [];
    private readonly Dictionary<int, int> _projected = [];
    private (int Hero, int Lane)? _landing;
    private (int Lane, int From, float Time)? _placed;
    private Vector2? _previewOrigin;
    private bool DeploymentStage => !Watching && (string?)View["phase"] == "deploy" && !ResolvingCombat;
    private bool CanArrange => Active && Deploying;
    private bool SuppressDeploymentHover => _previewOrigin != null && DeploymentStage && CanArrange;
    private IEnumerable<int> DeploymentOrder => Legal["deploy"]!["heroes"]!.AsArray().Select(id => (int)id!);
    private int NextHero => DeploymentOrder.FirstOrDefault(id => !_draft.ContainsValue(id));
    private int StagingHero => _selected > 0 ? _selected : NextHero;
    // The player can arrange the heroes in any order, but a submitted queue cannot skip anyone.
    private bool DraftReady => _draft.Count >= Required && DeploymentOrder.Take(_draft.Count).All(_draft.ContainsValue);
    private bool CanConfirmDeployment => CanArrange && !_drag && _selected == 0 && DraftReady;

    private void ResetDeployment(bool keepDraft = false)
    {
        if (!keepDraft) _draft.Clear();
        _projected.Clear();
        _landing = null;
        _placed = null;
        _previewOrigin = _pointer;
    }

    // Include the half-gaps between cards but stop above the floating heroes.
    private Rect2 DeploymentHit(int lane)
    {
        var box = Lane(true, lane);
        float left = Mathf.Round(LaneX(lane - .5f)), right = Mathf.Round(LaneX(lane + .5f));
        return new(left, box.Position.Y - 10, right - left, box.Size.Y + 10);
    }
    private int LaneUnderPointer()
    {
        for (int i = 0; i < LaneCount; i++)
            if (DeploymentHit(i).HasPoint(_pointer)) return i;
        return -1;
    }

    private bool Eligible(int hero) => CanArrange && hero > 0 && DeploymentOrder.Contains(hero);

    private bool CanStage(int hero, int lane) => lane >= 0 && Eligible(hero) &&
        (!_draft.ContainsKey(lane) || _draft.ContainsValue(hero)) &&
        Legal["deploy"]!["slots"]!.AsArray().Any(slot => (int)slot! == lane);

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

    private void PreviewDeployment()
    {
        _projected.Clear();
        foreach (var (lane, id) in _draft) _projected[lane] = id;
        _landing = null;
        if (!CanArrange)
        {
            _previewOrigin = _pointer;
            return;
        }
        // The menu button, last round's move or a withdrawal can leave the
        // cursor over an empty lane. Wait for a deliberate hover or a click.
        if (_previewOrigin is { } origin)
        {
            if (_selected == 0 && origin.DistanceTo(_pointer) < 5) return;
            _hoverTime = 0;
            _previewOrigin = null;
        }
        if (_drag && ReserveArea.HasPoint(_pointer))
        {
            _projected.Remove(Location(_draft, _selected));
            return;
        }
        int hero = StagingHero;
        int to = LaneUnderPointer();
        if (!CanStage(hero, to)) return;
        _landing = (hero, to);
        Arrange(_projected, hero, to);
    }

    private void StageHero(int hero, int lane)
    {
        if (!CanStage(hero, lane)) return;
        _placed = (lane, Location(_draft, hero), _clock);
        _previewOrigin = _pointer;
        _hoverTime = 0;
        Arrange(_draft, hero, lane);
        _selected = 0;
        _audio.Play(Sound.Place);
    }

    private void Withdraw(int lane)
    {
        if (!CanArrange || !_draft.Remove(lane)) return;
        _previewOrigin = _pointer;
        _placed = null;
        _selected = 0;
        _audio.Play(Sound.Back);
    }

    private void ChooseHero(int hero)
    {
        if (Eligible(hero) && !_draft.ContainsValue(hero)) _selected = _selected == hero ? 0 : hero;
    }

    private void ChooseLane(int lane)
    {
        if (!CanArrange) return;
        if (_draft.ContainsKey(lane)) Withdraw(lane);
        else StageHero(StagingHero, lane);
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
                Notify(_draft.ContainsKey(lane) ? "这里已有暂放英雄" : "不能顶替小兵，请选空位或己方英雄");
                _audio.Play(Sound.Invalid);
            }
            else _audio.Play(Sound.Back);
            _selected = 0;
        }
    }

    private void FillDeployment()
    {
        if (!CanArrange || DraftReady) return;
        foreach (var pick in MatchBot.CompleteDeployment(View, Legal, _draft))
            _draft[(int)pick!["slot"]!] = (int)pick["hero"]!;
        _selected = 0;
        _audio.Play(Sound.Place);
    }

    // Required arrivals always contribute. A replacement preview removes the outgoing hero's color.
    private HashSet<string> DeploymentColors() => Zone(Seat, "board")
        .Where(id => !_projected.ContainsKey((int)Entity(id)["slot"]!))
        .Concat(DeploymentOrder.Take(Required)).Concat(_projected.Values)
        .Select(Face).Where(c => c.Hero).Select(c => c.Faction).ToHashSet();

    private string DeploymentHint()
    {
        if (!Deploying) return "等待对手完成部署，双方同时揭示站位";
        if (_landing is { } preview)
        {
            string name = Face(preview.Hero).Name;
            if (_draft.TryGetValue(preview.Lane, out int other) && other != preview.Hero)
                return $"{name}与{Face(other).Name}换位";
            if (View["slots"]![Seat]![preview.Lane] is { } occupant)
                return $"{name}顶替{Face((int)occupant).Name}   ·   原英雄被弹开，回到泉水，下轮可重新部署";
            return $"{name}   ·   第 {preview.Lane + 1} 格   ·   {(_drag ? "松开" : "点击")}部署";
        }
        if (_drag && _draft.ContainsValue(_selected))
            return ReserveArea.HasPoint(_pointer) ? "松开撤回英雄" : "拖到空位移动，拖到另一位暂放英雄上换位";
        int hero = StagingHero;
        if (hero > 0 && DraftReady)
            return $"{Face(hero).Name}可顶替己方英雄，未部署的英雄将顺延";
        if (hero > 0 && Zone(Seat, "board").Any(id => Face(id).Hero))
            return $"{Face(hero).Name}   ·   拖到下排空位，或顶替己方英雄将其弹开";
        if (hero > 0)
            return _selected == 0 ? "拖动英雄到下排空位，或点击空位依次部署" : $"{Face(hero).Name}   ·   选择下排空位";
        return "拖动换位，点击撤回   ·   双方确认后同时揭示";
    }
}
