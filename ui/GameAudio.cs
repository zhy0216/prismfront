using Godot;

namespace Prismfront;

internal enum Sound
{
    Click, Back, Pick, Place, Invalid, Deal, Pass, Deploy, Summon, Move, Cast, Bolt,
    Strike, Hit, Base, Shield, Heal, Buff, Curse, Death, Return, Round, Victory, Defeat, Draw
}

internal sealed class GameAudio
{
    private readonly AudioStreamPlayer _citadel, _arena, _effects;
    private readonly Dictionary<Sound, AudioStream> _clips = Enum.GetValues<Sound>().ToDictionary(
        sound => sound, sound => GD.Load<AudioStream>($"res://assets/audio/sfx/{sound.ToString().ToLowerInvariant()}.wav"));
    private readonly Dictionary<Sound, double> _nextAllowed = [];
    private readonly string _path;
    private double _time;
    private float _battleMix, _musicGain;
    private int _musicVolume, _effectsVolume;
    private bool _musicMuted, _effectsMuted;
    public int MusicLevel => _musicMuted ? 0 : _musicVolume;
    public int EffectsLevel => _effectsMuted ? 0 : _effectsVolume;

    public GameAudio(Node parent, string path)
    {
        _path = path;
        using var config = new ConfigFile();
        if (Godot.FileAccess.FileExists(path)) config.Load(path);
        _musicVolume = Math.Clamp((int)config.GetValue("music", "volume", 6), 1, 10);
        _effectsVolume = Math.Clamp((int)config.GetValue("effects", "volume", 8), 1, 10);
        _musicMuted = (bool)config.GetValue("music", "muted", false);
        _effectsMuted = (bool)config.GetValue("effects", "muted", false);

        _citadel = Player("Citadel", GD.Load<AudioStreamOggVorbis>("res://assets/audio/citadel.ogg"));
        _arena = Player("Arena", GD.Load<AudioStreamOggVorbis>("res://assets/audio/arena.ogg"));
        _effects = Player("Effects", new AudioStreamPolyphonic { Polyphony = 16 });
        _effects.VolumeLinear = Gain(EffectsLevel);

        AudioStreamPlayer Player(string name, AudioStream stream)
        {
            var player = new AudioStreamPlayer { Name = name, Stream = stream };
            parent.AddChild(player);
            return player;
        }
    }

    private void Save()
    {
        using var config = new ConfigFile();
        config.SetValue("music", "volume", _musicVolume);
        config.SetValue("music", "muted", _musicMuted);
        config.SetValue("effects", "volume", _effectsVolume);
        config.SetValue("effects", "muted", _effectsMuted);
        if (config.Save(_path) != Error.Ok) GD.PushWarning("Unable to save audio settings.");
    }

    public void ToggleMusic() => SetMusic(_musicMuted ? _musicVolume : 0);
    public void ToggleEffects() => SetEffects(_effectsMuted ? _effectsVolume : 0);

    public void SetMusic(int level)
    {
        _musicMuted = level == 0;
        if (!_musicMuted) _musicVolume = level;
        Save();
    }

    public void SetEffects(int level)
    {
        _effectsMuted = level == 0;
        if (_effectsMuted) StopEffects();
        else _effectsVolume = level;
        _effects.VolumeLinear = Gain(EffectsLevel);
        Save();
    }

    private static float Gain(int level) => level * level * .01f;

    public void Update(float dt, bool battle, bool result)
    {
        if (_time == 0) _battleMix = battle ? 1 : 0;
        _time += dt;
        _battleMix = Mathf.MoveToward(_battleMix, battle ? 1 : 0, dt * 1.2f);
        float target = Gain(MusicLevel) * (result && !_effectsMuted ? .17f : .65f);
        _musicGain = Mathf.MoveToward(_musicGain, target, dt * 2);
        Fade(_citadel, _musicGain * (1 - _battleMix));
        Fade(_arena, _musicGain * _battleMix);
    }

    private static void Fade(AudioStreamPlayer player, float gain)
    {
        if (gain <= 0)
        {
            if (player.Playing) player.Stop();
            return;
        }
        player.VolumeLinear = gain;
        if (!player.Playing) player.Play();
    }

    public void StopEffects()
    {
        _effects.Stop();
        _nextAllowed.Clear();
    }

    public void Stop()
    {
        _citadel.Stop();
        _arena.Stop();
        StopEffects();
    }

    public void Play(Sound sound)
    {
        // Merge simultaneous hits and draws, including cues crossed by a single long frame.
        if (_effectsMuted || _time < _nextAllowed.GetValueOrDefault(sound)) return;
        _nextAllowed[sound] = _time + (sound is Sound.Deploy or Sound.Base or Sound.Death or Sound.Return ? .14 : .055);
        float db = sound switch
        {
            Sound.Deal => -11,
            Sound.Pick or Sound.Pass or Sound.Strike or Sound.Bolt => -8,
            Sound.Victory or Sound.Defeat or Sound.Draw => -3,
            Sound.Base or Sound.Hit or Sound.Shield or Sound.Deploy or Sound.Summon => -4,
            _ => -6
        };
        float pitch = sound is Sound.Deal or Sound.Pick or Sound.Hit or Sound.Strike or Sound.Place
            ? (float)GD.RandRange(.95, 1.05) : 1;
        if (!_effects.Playing) _effects.Play();
        var playback = (AudioStreamPlaybackPolyphonic)_effects.GetStreamPlayback();
        playback.PlayStream(_clips[sound], 0, db, pitch);
    }
}
