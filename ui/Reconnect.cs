namespace Prismfront;

public partial class Front
{
    private RankedResume? _rankedResume;
    private RoomSeat? _roomSeat;
    private bool CanReconnect => _rankedResume != null || _roomSeat != null;
    private bool Reconnecting => _session.Ranked?.Connecting == true || _session.Joining;

    private void SaveRankedResume(RankedResume? resume)
    {
        _rankedResume = resume;
        RankedResume.Save(_profiles, resume);
    }

    private void UpdateReconnect(bool leaving = false)
    {
        var client = _session.Ranked;
        if (client is { Connected: true, Playing: true })
        {
            // A browser refresh can skip shutdown. Keep a bounded recovery window
            // on disk, renewing it every 20 seconds and on a clean departure.
            var until = DateTimeOffset.UtcNow.AddSeconds(client.ReconnectSeconds);
            if (leaving || _rankedResume?.Profile != client.Profile || _rankedResume.Until <= until)
                SaveRankedResume(new(client.Profile, leaving ? until : until.AddSeconds(20), client.CustomMatch));
        }
        else if (_rankedResume != null)
        {
            if (client?.Connected == true) SaveRankedResume(null);
            else if (_rankedResume.Until <= DateTimeOffset.UtcNow)
            {
                SaveRankedResume(null);
                if (_page == Page.Home)
                {
                    _session.Close();
                    Notify("对战重连已超时");
                }
            }
            else if (client?.Connecting == true && _page == Page.Match)
            {
                // A dropped socket starts the grace period even before returning home.
                var deadline = DateTimeOffset.UtcNow.AddSeconds(client.ReconnectSeconds);
                if (_rankedResume.Until > deadline) SaveRankedResume(_rankedResume with { Until = deadline });
            }
        }
        if (_roomSeat != null && System.Environment.TickCount64 >= _roomSeat.Until)
        {
            _roomSeat = null;
            _session.Close();
            Notify("房间重连已超时");
        }
    }

    private void Reconnect()
    {
        _hits.Clear();
        if (_rankedResume is { Profile: var profile })
        {
            _rankedAddress.Text = profile.Address;
            _nickname.Text = profile.Name;
            ConnectRanked();
        }
        else if (_roomSeat != null)
        {
            _mode = "join";
            _session.Rejoin(_roomSeat);
        }
    }

    private void Disconnect()
    {
        _hits.Clear();
        _session.Close();
        if (_rankedResume != null) SaveRankedResume(null);
        _roomSeat = null;
        Notify("已断开连接");
    }
}
